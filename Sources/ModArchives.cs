using System.IO;
using System.IO.Compression;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Viewer;

internal sealed class ModArchives : IDisposable
{
    const long GiB = 1L << 30;
    static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();
    readonly Sources sources;
    readonly CancellationToken cancel;
    readonly List<ZipArchive> opened = [];
    readonly Dictionary<string, (string Prefix, Dictionary<string, ZipArchiveEntry> Files)> roots = new(StringComparer.OrdinalIgnoreCase);
    bool disposed;

    internal ModArchives(Sources src, CancellationToken token)
    {
        sources = src;
        cancel = token;
        try
        {
            token.ThrowIfCancellationRequested();
            foreach (var group in src.Mods.GroupBy(p => Guard.Local(p.Value), StringComparer.OrdinalIgnoreCase))
            {
                token.ThrowIfCancellationRequested();
                string path = group.Key;
                if (Directory.Exists(path)) continue;
                if (!File.Exists(path) || !Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Укажите существующую папку мода или файл ZIP — " + path);

                var files = ReadIndex(path);
                foreach (var mod in group)
                {
                    string marker = mod.Key + ".mod";
                    string? prefix = null;
                    foreach (var name in files.Keys)
                    {
                        token.ThrowIfCancellationRequested();
                        int start = name.LastIndexOf('/') + 1;
                        if (!name.AsSpan(start).Equals(marker, StringComparison.OrdinalIgnoreCase)) continue;
                        if (prefix != null) throw new InvalidDataException($"В ZIP несколько файлов {marker}. Оставьте одну версию мода.");
                        if (!name.AsSpan(start).SequenceEqual(marker))
                            throw new InvalidDataException($"Проверьте точное написание имени {marker} в ZIP.");
                        prefix = name[..start];
                    }
                    if (prefix == null) throw new InvalidDataException($"В архиве {Path.GetFileName(path)} нет файла {marker}.");
                    roots.Add(mod.Key, (prefix, files));
                }
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    // ZipArchive.Entries materializes the entire central directory. Bound it before that allocation.
    // ZIP64 is needed for uncompressed copies of Kathun. No member data is read here.
    static int CheckDirectory(FileStream file)
    {
        if (file.Length is < 22 or > 16 * GiB) throw new InvalidDataException("Неверная длина ZIP или размер превышает 16 ГиБ.");
        byte[] tail = new byte[(int)Math.Min(file.Length, 22 + ushort.MaxValue)];
        file.Position = file.Length - tail.Length;
        file.ReadExactly(tail);
        int e = tail.AsSpan().LastIndexOf("PK\u0005\u0006"u8);
        if (e < 0 || e + 22 > tail.Length || e + 22 + ReadUInt16LittleEndian(tail.AsSpan(e + 20)) != tail.Length)
            throw new InvalidDataException("Не найден конец ZIP. Проверьте, что архив загружен полностью.");
        ReadOnlySpan<byte> end = tail.AsSpan(e);
        long limit = file.Length - end.Length;
        long count = ReadUInt16LittleEndian(end[10..]);
        long bytes = ReadUInt32LittleEndian(end[12..]);
        long offset = ReadUInt32LittleEndian(end[16..]);
        if (ReadUInt32LittleEndian(end[4..]) != 0)
            throw new InvalidDataException("Многотомные ZIP не поддерживаются.");
        if (count == ushort.MaxValue || bytes == uint.MaxValue || offset == uint.MaxValue)
        {
            Span<byte> locator = stackalloc byte[20];
            if (limit < 76) throw new InvalidDataException("Повреждён заголовок ZIP64.");
            file.Position = limit - 20;
            file.ReadExactly(locator);
            long start = ReadInt64LittleEndian(locator[8..]);
            if (ReadUInt32LittleEndian(locator) != 0x07064b50 || start < 0 || start > limit - 76 ||
                ReadUInt32LittleEndian(locator[4..]) != 0 || ReadUInt32LittleEndian(locator[16..]) != 1)
                throw new InvalidDataException("Повреждённый или многотомный ZIP64.");
            Span<byte> header = stackalloc byte[56];
            file.Position = limit = start;
            file.ReadExactly(header);
            if (ReadUInt32LittleEndian(header) != 0x06064b50 || ReadInt64LittleEndian(header[16..]) != 0)
                throw new InvalidDataException("Неверный каталог ZIP64.");
            count = ReadInt64LittleEndian(header[32..]);
            bytes = ReadInt64LittleEndian(header[40..]);
            offset = ReadInt64LittleEndian(header[48..]);
        }
        if (count is < 1 or > 32768 || bytes < count * 46 || bytes > 16 * 1024 * 1024 || offset < 0 || offset > limit - bytes)
            throw new InvalidDataException("Неверный каталог ZIP. Допускается до 32 768 записей и 16 МиБ описаний.");
        file.Position = 0;
        return (int)count;
    }

    Dictionary<string, ZipArchiveEntry> ReadIndex(string path)
    {
        ZipArchive zip;
        int count;
        try
        {
            var file = File.OpenRead(path);
            try
            {
                count = CheckDirectory(file);
                zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: false);
                opened.Add(zip);
            }
            catch { file.Dispose(); throw; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new InvalidDataException($"Не удалось открыть ZIP {Path.GetFileName(path)}. {ex.Message}", ex);
        }

        var files = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long remaining = 16 * GiB;
        cancel.ThrowIfCancellationRequested();
        System.Collections.ObjectModel.ReadOnlyCollection<ZipArchiveEntry> entries;
        try { entries = zip.Entries; }
        catch (InvalidDataException ex) { throw new InvalidDataException("Повреждён каталог ZIP — " + Path.GetFileName(path), ex); }
        if (entries.Count != count) throw new InvalidDataException("Число записей ZIP не совпадает с заголовком.");
        foreach (var entry in entries)
        {
            cancel.ThrowIfCancellationRequested();
            string name = entry.FullName.Replace('\\', '/');
            bool directory = name.EndsWith('/');
            if (directory) name = name[..^1];
            Validate(name);
            int kind = (entry.ExternalAttributes >> 28) & 15;
            if ((entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
                kind != 0 && kind != (directory ? 4 : 8) ||
                !directory && (entry.ExternalAttributes & (int)FileAttributes.Directory) != 0)
                throw new InvalidDataException("В ZIP найдена ссылка или специальный файл — " + name);
            if (entry.IsEncrypted) throw new InvalidDataException("Нужен ZIP без пароля.");
            if (entry.Length is < 0 or > GiB || entry.Length > remaining || directory && entry.Length != 0)
                throw new InvalidDataException("Неверный размер записи ZIP. Лимит 1 ГиБ на файл и 16 ГиБ на архив — " + name);
            remaining -= entry.Length;
            if (!names.Add(name) || !directory && folders.Contains(name))
                throw new InvalidDataException("В ZIP повторяется путь — " + name);
            for (int i = name.IndexOf('/'); i >= 0; i = name.IndexOf('/', i + 1))
            {
                string parent = name[..i];
                if (files.ContainsKey(parent)) throw new InvalidDataException("Путь в ZIP одновременно файл и папка — " + parent);
                folders.Add(parent);
            }
            if (!directory) files.Add(name, entry);
        }
        return files;
    }

    static void Validate(string name)
    {
        if (name.Length is 0 or > 512 || name.Count(c => c == '/') > 16 ||
            name.Split('/').Any(s => s.Length is 0 or > 255 || s.EndsWith('.') || s.EndsWith(' ') ||
                s.IndexOfAny(InvalidChars) >= 0 || s.Contains(':') || s.Contains('\uFFFD')))
            throw new InvalidDataException("Недопустимый путь внутри ZIP или индекса модов.");
    }

    bool Find(string rel, out ZipArchiveEntry? entry)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        cancel.ThrowIfCancellationRequested();
        entry = null;
        if (rel.Contains('/') || rel.StartsWith('\\') || rel.Contains(':'))
            throw new InvalidDataException("Некорректный путь индекса — " + rel);
        if (!rel.StartsWith(@"mods\", StringComparison.Ordinal) || rel == @"mods\readme.txt") return false;
        int end = rel.IndexOf('\\', 5);
        if (end <= 5 || !sources.Mods.ContainsKey(rel[5..end]))
            throw new InvalidDataException("Неизвестный мод в индексе — " + rel);
        string name = rel[(end + 1)..].Replace('\\', '/');
        Validate(name);
        if (!roots.TryGetValue(rel[5..end], out var root)) return false;
        root.Files.TryGetValue(root.Prefix + name, out entry);
        return true;
    }

    internal bool Contains(string rel) => Find(rel, out var entry)
        ? entry != null
        : File.Exists(Guard.Local(sources.Resolve(rel)));

    internal Stream? Open(string rel, long expected, long alternate)
    {
        if (!Find(rel, out var entry)) return null;
        if (entry == null) throw new InvalidDataException("В ZIP отсутствует файл — " + rel);
        if (entry.Length != expected && entry.Length != alternate)
            throw new InvalidDataException("Размер файла в ZIP отличается от проверенной версии — " + rel);
        try { return entry.Open(); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException)
        {
            throw new InvalidDataException("Не удалось прочитать файл из ZIP — " + rel, ex);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var zip in opened) zip.Dispose();
        opened.Clear();
        roots.Clear();
    }
}
