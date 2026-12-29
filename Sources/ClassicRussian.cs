// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Viewer;

internal static class ClassicRussian
{
    // A mod locale replaces the core translation and loads after the last mod.
    // Keep the original ru_RU files intact and use our existing last mod.
    internal const string DictionaryPath = @"mods\LocalTurretNormal\locale\ru_RU\ru_RU.translation";
    const string Result = "1331F7195B9A9C978D639CE08B33670A4E775E9C0EC8495F5A2EC957FA9CE8A5";
    static readonly UTF8Encoding Utf8 = new(false, true);

    internal static void Check(string root, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string path = Guard.Local(Path.Combine(root, DictionaryPath));
        if (!File.Exists(path) || Guard.Hash(path) != (Compatibility.Installed(root)?.Merged ?? Result))
            throw new InvalidDataException("Словарь Classic RU2 повреждён или отсутствует. Нажмите «Восстановить». " + path);
    }

    internal static void Install(string root, IProgress<string> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        progress.Report("Classic RU2 • объединяю штатный перевод и 16 288 полей Kathun по ID…");
        var (result,count) = Compose(root,token);
        Verify(result, Compatibility.Installed(root)?.Merged ?? Result, DictionaryPath);
        token.ThrowIfCancellationRequested();
        var destination = Guard.Local(Path.Combine(root, DictionaryPath));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
        output.Write(result);
        progress.Report($"Classic RU2 • {count:N0} записей, включая имена и 9 689 реплик RU2.");
    }

    internal static (byte[] Bytes,int Records) Compose(string root, CancellationToken token)
    {
        byte[] Input(string relative, string hash)
        {
            string path = Guard.Local(Path.Combine(root, relative));
            using var stream = File.OpenRead(path);
            Guard.SingleLink(stream.SafeFileHandle, path);
            if (stream.Length > 10 * 1024 * 1024) throw new InvalidDataException(path);
            var data = new byte[(int)stream.Length];
            stream.ReadExactly(data);
            Verify(data, hash, relative);
            return data;
        }

        var vanilla = Input(@"locale\ru_RU\ru_RU.translation", "917C905FCB6ED2160AA686DD9B8CA194A8CE2DC9BA646BD92ACDD70B2B10DA84");
        var delta = Guard.Embedded("RU2Dictionary");
        Verify(delta, "5BE083FCEBBC46E674DD140DEBE8DF2D1F7A6C78825A7177BE427170BAE298D5", "RU2Dictionary");
        var stock = Read(vanilla, token, out var header);
        var patch = Read(delta, token, out _);
        // Of the five pinned mods only these two override stock Russian fields or remove their records.
        var plan = Compatibility.Installed(root);
        var kathun = Read(Input(@"mods\UnknownRegionsAdventures\UnknownRegionsAdventures.mod",
            plan?.Kathun.Hash ?? "B40A00F00F69D9A0A28CFF2DC30AD51EA5B052B70EF41DE9BC29B46932F624FC"), token, out _);
        var reworked = Read(Input(@"mods\RecruitPrisonersSW\RecruitPrisonersSW.mod",
            plan?.Reworked.Hash ?? "7F7CE157273EED6868D06BABBC4DAB761DF11CC0DDAAC4B6C2B7744701080A51"), token, out _);
        if (stock.Count != 22322 || patch.Count != 8894 ||
            patch.Values.Sum(row => row.Texts.Count + (row.Renamed ? 1 : 0)) != 16288)
            throw new InvalidDataException("Состав русской локализации не совпадает с RU2.");

        using var buffer = new MemoryStream(vanilla.Length + delta.Length);
        using var writer = new BinaryWriter(buffer, Utf8, leaveOpen: true);
        writer.Write(header.Span);
        writer.Write(0); // number of records, excluding those removed by the mods
        int count = 0;
        foreach (var (id, row) in stock)
        {
            token.ThrowIfCancellationRequested();
            kathun.TryGetValue(id, out var first);
            reworked.TryGetValue(id, out var last);
            // Only the stock translation still has this entry. No matching object in
            // the four pinned bases or any of the five mods. Leave the stock file intact.
            if (id == "43675-rebirth.mod")
            {
                if (row.Kind != 7 || row.Name != "Свистун" || first != null || last != null || patch.ContainsKey(id))
                    throw new InvalidDataException("Проверьте состав локали • " + id);
                continue;
            }
            if (first?.Removed == true || last?.Removed == true)
            {
                if (patch.ContainsKey(id)) throw new InvalidDataException("RU2 • удалённая запись " + id);
                continue;
            }
            patch.TryGetValue(id, out var change);
            if (change != null && change.Kind != row.Kind) throw new InvalidDataException("RU2 • тип записи " + id);
            bool rename = change?.Renamed == true ||
                row.Renamed && first?.Renamed != true && last?.Renamed != true;
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (key, value) in row.Texts)
            {
                if (change != null && change.Texts.TryGetValue(key, out string? translated)) fields.Add(key, translated);
                else if (first?.Texts.ContainsKey(key) != true && last?.Texts.ContainsKey(key) != true) fields.Add(key, value);
            }
            if (change != null)
                foreach (var (key, value) in change.Texts) fields.TryAdd(key, value);
            Write(id, row, change?.Renamed == true ? change.Name : row.Name, rename, fields);
        }
        foreach (var (id, row) in patch)
            if (!stock.ContainsKey(id)) Write(id, row, row.Name, row.Renamed, row.Texts);
        buffer.Position = header.Length;
        writer.Write(count);
        var result = buffer.ToArray();
        return (result, count);

        void Write(string id, Row row, string name, bool rename, Dictionary<string, string> fields)
        {
            ++count;
            // Both dictionaries use numeric ID 0. Match the stock FCS 16 size and flag convention.
            writer.Write(0);
            writer.Write(row.Kind);
            writer.Write(0);
            Text(name);
            Text(id);
            writer.Write(0x80000000u | (row.Flags & 1u) | (rename ? 2u : 0u));
            writer.Write(row.Numbers.Span);
            writer.Write(fields.Count);
            foreach (var (key, value) in fields) { Text(key); Text(value); }
            writer.Write(row.Tail.Span);
        }

        void Text(string value)
        {
            byte[] data = Utf8.GetBytes(value);
            writer.Write(data.Length);
            writer.Write(data);
        }
    }

    static void Verify(byte[] data, string digest, string source)
    {
        if (Convert.ToHexString(SHA256.HashData(data)) != digest)
            throw new InvalidDataException("Classic RU2 • не совпадает SHA-256 файла " + source);
    }

    // Preserve all numeric tables, filenames, references and instances byte-for-byte.
    // In particular, stock Russian word swaps have their own conditions and links.
    sealed record Row(int Kind, string Name, uint Flags, bool Removed, Dictionary<string, string> Texts,
        ReadOnlyMemory<byte> Numbers, ReadOnlyMemory<byte> Tail)
    {
        public bool Renamed => (Flags & 2) != 0;
    }

    // Only the four exact, hash-checked inputs above reach this FCS 16/17 reader.
    static Dictionary<string, Row> Read(byte[] data, CancellationToken token, out ReadOnlyMemory<byte> header)
    {
        using var input = new MemoryStream(data, writable: false);
        using var reader = new BinaryReader(input, Utf8);
        int Int() => reader.ReadInt32();
        void Skip(int bytes) => input.Position += bytes;
        void SkipText() => Skip(Int());
        string Text() => Utf8.GetString(reader.ReadBytes(Int()));
        int Position() => (int)input.Position;

        switch (Int())
        {
            case 16:
                Skip(4);
                for (int n = 0; n < 4; n++) SkipText();
                break;
            case 17: Skip(Int()); break;
            default: throw new InvalidDataException("Неизвестный формат FCS.");
        }
        Skip(4); // next numeric ID
        header = data.AsMemory(0, Position());
        int count = Int();
        var rows = new Dictionary<string, Row>(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            if ((i & 255) == 0) token.ThrowIfCancellationRequested();
            Skip(4); // record size may be zero
            int kind = Int();
            if (Int() != 0) throw new InvalidDataException("Неожиданный числовой ID FCS.");
            string name = Text(), id = Text();
            uint flags = reader.ReadUInt32();
            int begin = Position();
            bool removed = false;
            for (int n = Int(); n > 0; n--)
            {
                string key = Text();
                if (reader.ReadBoolean() && key == "REMOVED") removed = true;
            }
            foreach (int width in (ReadOnlySpan<int>)[4, 4, 12, 16])
                for (int n = Int(); n > 0; n--) { SkipText(); Skip(width); }
            var numbers = data.AsMemory(begin, Position() - begin);
            int fields = Int();
            var texts = new Dictionary<string, string>(fields, StringComparer.Ordinal);
            for (int n = 0; n < fields; n++) texts.Add(Text(), Text());
            begin = Position();
            for (int n = Int(); n > 0; n--) { SkipText(); SkipText(); }
            for (int n = Int(); n > 0; n--)
            {
                SkipText();
                for (int j = Int(); j > 0; j--) { SkipText(); Skip(12); }
            }
            for (int n = Int(); n > 0; n--)
            {
                SkipText(); SkipText(); Skip(28);
                for (int j = Int(); j > 0; j--) SkipText();
            }
            rows.Add(id, new(kind, name, flags, removed, texts, numbers, data.AsMemory(begin, Position() - begin)));
        }
        if (input.Position != input.Length) throw new InvalidDataException("Неожиданная длина FCS.");
        return rows;
    }
}
