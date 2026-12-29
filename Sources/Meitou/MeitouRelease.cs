using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Viewer;

internal static class MeitouRelease
{
    internal const string Folder = "Meitou-0.47.1-win-x64";
    internal const string BinFolder = "Meitou-0.47.1-frontier-ru2";
    internal const string LocalizedClient = "C527E13AAB6AC96834A9751B0A090C56421C3BC79C5DE54B536020534BB67603";
    private const string ZipName = Folder + ".zip";
    private const string Url = "https://github.com/VlcekM/MeitouClient/releases/download/v0.47.1/" + ZipName;
    private const long Bytes = 129735049;
    private const string ZipHash = "52E33D5CCEDDF39BBEF60448E243447342A03907C8CECFA45E174B453622D0ED";
    private const string ExeHash = "ADB5B8CFDFB7E99E0BA188EE087671B26A7A81254337BFB24D540CC4021A4EFD";
    private sealed record Patch(string Resource, string Original, string Modified);
    private static readonly Dictionary<string, Patch> Patches = new()
    {
        ["Meitou.Core.dll"] = new("CorePatch",
            "C218FFFEE75603C842F153D2DA954D1822E896E930C83B444DD46004379065F0",
            "ACE290DDD4CB58F82DA246338E8F42ACA81FD51BE6B05C0A1BA9E9838D28CD10"),
        ["Meitou.Simulation.dll"] = new("SimulationPatch",
            "495E716D956279ED1023CAA0F417F4E0043966CB1F28530CF6E5F04E92E4CB7A",
            "79A6F4CB150DEAA96E6E782B8EE170567297A469BC2DD95B9759F605649F46DC")
    };

    internal static async Task FetchAsync(string play, string? offlineZip, IProgress<string> progress, CancellationToken token)
    {
        var target = Path.Combine(play, ZipName);
        if (!string.IsNullOrWhiteSpace(offlineZip))
        {
            var source = MeitouClient.LocalPath(offlineZip);
            await using var local = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, true);
            if (local.Length != Bytes) throw new InvalidDataException("Неверный размер архива Meitou 0.47.1.");
            await CopyAsync(local, target, progress, token).ConfigureAwait(false);
            return;
        }
        using var http = new HttpClient(new HttpClientHandler
            { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("KathunViewer/1.0");
        var url = new Uri(Url);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(10));
        try
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
                if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
                {
                    url = response.Headers.Location ?? throw new InvalidDataException("В ответе GitHub отсутствует адрес релиза.");
                    if (!url.IsAbsoluteUri || url.Scheme != "https" || !url.IsDefaultPort ||
                        url.Host != "release-assets.githubusercontent.com" || !string.IsNullOrEmpty(url.UserInfo))
                        throw new InvalidDataException("Недопустимый адрес загрузки Meitou.");
                    continue;
                }
                if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength is long n && n != Bytes)
                    throw new InvalidDataException($"GitHub вернул HTTP {(int)response.StatusCode} или неверный размер. Выберите официальный ZIP Meitou 0.47.1.");
                await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
                await CopyAsync(stream, target, progress, deadline.Token).ConfigureAwait(false);
                return;
            }
            throw new InvalidDataException("Слишком много перенаправлений GitHub.");
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Время загрузки истекло. Повторите или выберите официальный архив Meitou 0.47.1.", ex);
        }
    }

    private static async Task CopyAsync(Stream source, string target, IProgress<string> progress, CancellationToken token)
    {
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true);
        var buffer = new byte[131072];
        int last = -1, read;
        while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
        {
            if (output.Position + read > Bytes) throw new InvalidDataException("Превышен размер релиза Meitou.");
            await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
            var pct = (int)(100 * output.Position / Bytes);
            if (last != pct) { progress.Report($"Meitou 0.47.1   {pct}%"); last = pct; }
        }
        if (output.Position != Bytes) throw new InvalidDataException("Архив Meitou получен не полностью.");
    }

    internal static string Hash(Stream stream) => Convert.ToHexString(SHA256.HashData(stream));

    // The verified archive stays open, denying writes from verification through the last entry.
    // The caller supplies a new Play directory for installation, or a link-checked tree for verification.
    internal static void ProcessArchive(string play, bool install, CancellationToken token, bool beforeTranslation = false)
    {
        using var file = File.OpenRead(Path.Combine(play, ZipName));
        if (file.Length != Bytes || Hash(file) != ZipHash)
            throw new InvalidDataException("SHA-256 архива Meitou не совпадает. Нужен официальный Meitou-0.47.1-win-x64.zip.");
        file.Position = 0;
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        if (zip.Entries.Count != 430 || zip.Entries.Sum(e => e.Length) != 277776078L)
            throw new InvalidDataException("Неверный состав Meitou.");
        var bin = Path.Combine(play, BinFolder);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            var parts = e.FullName.Split('/');
            if (parts.Length < 2 || parts[0] != Folder ||
                parts.Any(x => x.Length == 0 || x.EndsWith('.') || x.EndsWith(' ') || x.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) ||
                (e.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 || ((e.ExternalAttributes >> 16) & 0xf000) == 0xa000)
                throw new InvalidDataException("В архиве Meitou недопустимый путь.");
            var name = Path.Combine(parts[1..]);
            if (!names.Add(name)) throw new InvalidDataException("Путь в архиве Meitou повторяется.");
            var path = Path.Combine(bin, name);
            if (install)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (Patches.TryGetValue(name, out var patch))
                {
                    using var original = e.Open();
                    if (Hash(original) != patch.Original) throw new InvalidDataException("Неизвестная версия " + name);
                    using var resource = typeof(MeitouRelease).Assembly.GetManifestResourceStream(patch.Resource)
                        ?? throw new InvalidDataException("В лаунчере нет " + patch.Resource);
                    if (Hash(resource) != patch.Modified) throw new InvalidDataException("Неверный встроенный патч " + name);
                    resource.Position = 0;
                    using var dest = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    resource.CopyTo(dest);
                }
                else e.ExtractToFile(path, false);
            }
            else
            {
                using var actual = File.OpenRead(path);
                using var packed = e.Open();
                var expected = Patches.TryGetValue(name, out var patch) ? patch.Modified : Hash(packed);
                if (!beforeTranslation && name == "MeitouClient.dll") expected = LocalizedClient;
                if (Hash(actual) != expected || name == "MeitouClient.exe" && expected != ExeHash)
                    throw new InvalidDataException("Изменён файл Meitou " + name);
            }
        }
        foreach (var name in new[] { "MeitouClient.exe", "MeitouClient.dll", "Meitou.Core.dll", "Meitou.Simulation.dll", "LICENSE",
                                    "LICENSE-EXCEPTION.md", "THIRD_PARTY_NOTICES.md" })
            if (!names.Contains(name)) throw new InvalidDataException("Нет файла Meitou " + name);
        if (install) return;
        foreach (var path in Directory.EnumerateFiles(bin, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(bin, path);
            if (!names.Contains(name) && name is not ("log.txt" or "log_actions.txt" or "log_dialogue.txt"))
                throw new InvalidDataException("Посторонний файл в клиенте Meitou " + name);
        }
    }
}
