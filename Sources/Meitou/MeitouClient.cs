using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Viewer;

internal static partial class MeitouClient
{
    private const string Mods = "UnknownRegionsAdventures.mod\r\nComDroid.mod\r\nRecruitPrisonersSW.mod\r\nLocalTurretNormal.mod\r\nLocalMoves.mod\r\n";
    private const string Preferences = """{"version":12,"hideKenshiSaves":true,"mainMenuSceneFromSave":false,"disableChristmas":true,"christmasNoticeDismissed":true,"discordPresence":false}""";

    internal static string LocalPath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal))
            throw new InvalidDataException("Для Meitou нужен полный путь на локальном диске.");
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.AsSpan(2).Contains(':') ||
            new DriveInfo(Path.GetPathRoot(path)!).DriveType is not (DriveType.Fixed or DriveType.Removable))
            throw new InvalidDataException("Для Meitou нужен локальный диск.");
        for (string? p = path; p != null; p = Path.GetDirectoryName(p))
            if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Ссылка в пути Meitou " + p);
        return path;
    }

    // FILE_STANDARD_INFO.NumberOfLinks. A writable hard link could be a slot or log outside this profile.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct StandardInfo { [FieldOffset(16)] public uint LinkCount; }
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, out StandardInfo info, uint size);

    private static void CheckTree(DirectoryInfo folder)
    {
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("Ссылка в профиле Meitou.");
        foreach (var item in folder.EnumerateFileSystemInfos())
        {
            if (item.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("Ссылка в профиле Meitou " + item.Name);
            if (item is DirectoryInfo child) CheckTree(child);
            else
            {
                using var handle = File.OpenHandle(item.FullName, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (!GetFileInformationByHandleEx(handle, 1, out var info, 24) || info.LinkCount != 1)
                    throw new InvalidDataException("Нельзя подтвердить независимую копию " + item.Name);
            }
        }
    }

    public static async Task InstallAsync(string stage, string? offlineZip, IProgress<string> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        stage = LocalPath(stage);
        var play = Path.Combine(stage, "Play");
        if (Directory.EnumerateFileSystemEntries(stage, "Play").Any())
            throw new IOException("Папка Play уже существует. Выберите новый временный каталог.");
        Directory.CreateDirectory(play);
        LocalPath(play);
        await MeitouRelease.FetchAsync(play, offlineZip, progress, token).ConfigureAwait(false);
        await Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            progress.Report("Сверяю SHA-256 и устанавливаю Meitou 0.47.1 в отдельный профиль…");
            MeitouRelease.ProcessArchive(play, true, token);
            var home = Path.Combine(play, "home");
            foreach (var sub in new[] { "save", "cache", "temp" }) Directory.CreateDirectory(Path.Combine(home, sub));
            File.WriteAllText(Path.Combine(home, "mods.cfg"), Mods);
            File.WriteAllText(Path.Combine(home, "meitou.user.json"), Preferences);
            File.WriteAllText(Path.Combine(play, "LOCAL.txt"),
                "Frontier Client RC10, modified MeitouClient v0.47.1, GPL-3.0-or-later.\r\n" +
                "Core and Simulation with RU2. Local display strings and Cyrillic loading screen.\r\n" +
                "Source, notices and build instructions in Sources/MeitouSource/README.md.\r\n");
            Verify(stage, token, beforeTranslation: true);
            LocalizeClient(play, progress, token);
        }, token).ConfigureAwait(false);
    }

    public static void Check(string root, CancellationToken token = default) => Verify(LocalPath(root), token);

    private static void Verify(string root, CancellationToken token, bool beforeTranslation = false)
    {
        var play = Path.Combine(root, "Play");
        CheckTree(new DirectoryInfo(play));
        var home = Path.Combine(play, "home");
        string saves = Path.Combine(home, "save");
        if (!Directory.Exists(saves) || !Directory.Exists(Path.Combine(home, "cache")) || !Directory.Exists(Path.Combine(home, "temp")))
            throw new InvalidDataException("Неполная домашняя папка Meitou.");
        var cfg = Path.Combine(home, "mods.cfg");
        if (new FileInfo(cfg).Length != Mods.Length || !File.ReadAllBytes(cfg).AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(Mods)))
            throw new InvalidDataException("Изменён порядок модов Reworked05.");
        var prefs = Path.Combine(home, "meitou.user.json");
        if (new FileInfo(prefs).Length > 16 * 1024 * 1024) throw new InvalidDataException("Слишком большой файл настроек Meitou.");
        ValidatePreferences(File.ReadAllBytes(prefs), home);
        token.ThrowIfCancellationRequested();
        MeitouRelease.ProcessArchive(play, false, token, beforeTranslation);
        if (!beforeTranslation) RussianFiles(root, false, token);
    }

    internal static void ValidatePreferences(byte[] bytes, string home)
    {
        var saves = Path.Combine(home, "save");
        using var doc = JsonDocument.Parse(bytes);
        var settings = doc.RootElement;
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (settings.ValueKind != JsonValueKind.Object || settings.EnumerateObject().Any(p => !keys.Add(p.Name)) ||
            !settings.TryGetProperty("hideKenshiSaves", out var hide) || hide.ValueKind != JsonValueKind.True ||
            !settings.TryGetProperty("mainMenuSceneFromSave", out var scene) || scene.ValueKind != JsonValueKind.False)
            throw new InvalidDataException("Нарушена изоляция сохранений в настройках Reworked05.");
        foreach (var p in settings.EnumerateObject())
        {
            if (!p.Name.Equals("continueSave", StringComparison.OrdinalIgnoreCase) || p.Value.ValueKind == JsonValueKind.Null) continue;
            var slot = p.Value.GetString();
            if (string.IsNullOrEmpty(slot)) continue;
            if (!Path.IsPathFullyQualified(slot) || !string.Equals(Path.GetDirectoryName(slot), saves, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetDirectoryName(Path.GetFullPath(slot)), saves, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(slot).Length == 0 || Path.GetFileName(slot).IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                slot.EndsWith(' ') || slot.EndsWith('.'))
                throw new InvalidDataException("«Продолжить» указывает за пределы текущего профиля. Запуск отменён. Сохранения оставлены на месте.");
        }
    }

    // Build the launch plan only for the final folder accepted by the pinned KathunScope.
    // The launcher separately validates the data manifest before calling Play.
    internal static ProcessStartInfo StartInfo(string root)
    {
        var dir = new DirectoryInfo(LocalPath(root));
        if (dir.Name != "Reworked05" || dir.Parent?.Name != "Meitou" || dir.Parent.Parent?.Name != "Workspace")
            throw new InvalidDataException(@"Ожидается Workspace\Meitou\Reworked05.");
        var play = Path.Combine(dir.FullName, "Play");
        var bin = Path.Combine(play, MeitouRelease.BinFolder);
        var home = Path.Combine(play, "home");
        var cfg = Path.Combine(home, "mods.cfg");
        var game = LocalPath(Path.Combine(dir.FullName, "game"));
        var psi = new ProcessStartInfo(Path.Combine(bin, "MeitouClient.exe"))
            { UseShellExecute = false, WorkingDirectory = bin, CreateNoWindow = true };
        foreach (var key in psi.Environment.Keys.Where(k =>
            new[] { "MEITOU_", "STEAM", "DOTNET_", "CORECLR_", "COR_", "KENSHI_" }
            .Any(prefix => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))).ToArray())
            psi.Environment.Remove(key);
        psi.Environment["MEITOU_DATA_DIR"] = home;
        psi.Environment["MEITOU_MODS_CFG"] = cfg;
        psi.Environment["KENSHI_PATH"] = game;
        psi.Environment["TMP"] = psi.Environment["TEMP"] = Path.Combine(home, "temp");
        foreach (var arg in new[] { "--no-steam-online", "--mods-cfg", cfg, "--cache-root", Path.Combine(home, "cache") })
            psi.ArgumentList.Add(arg);
        return psi;
    }
}
