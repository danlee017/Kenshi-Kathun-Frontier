// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Viewer;

internal static partial class MeitouClient
{
    private static void ExtractResource(string resource, string path, string expected)
    {
        using var data = typeof(MeitouClient).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException("Нет ресурса RU2 " + resource);
        if (MeitouRelease.Hash(data) != expected)
            throw new InvalidDataException("Изменён ресурс RU2 " + resource);
        data.Position = 0;
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        data.CopyTo(file);
        file.Position = 0;
        if (MeitouRelease.Hash(file) != expected) throw new IOException("Ошибка записи RU2 " + path);
    }

    // The full archive, the extracted runtime and every file in bin have already been checked.
    // The .NET 11 apphost uses the self-contained runtime of this exact Meitou release.
    private static void LocalizeClient(string play, IProgress<string> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        progress.Report("RU2 • запускаю FrontierRU2.exe в новой копии Meitou. Проверяю 187 строк и кириллицу…");
        var bin = LocalPath(Path.Combine(play, MeitouRelease.BinFolder));
        var exe = Path.Combine(bin, "FrontierRU2.exe");
        var dll = Path.Combine(bin, "FrontierRU2.dll");
        var config = Path.Combine(bin, "FrontierRU2.runtimeconfig.json");
        var output = Path.Combine(bin, "FrontierRU2.tmp");
        ExtractResource("RU2Host", exe, "86300EDDFDF87A6DFE3E705EB65EA5DC54AABF93ECFDB5E89E51CE805C1D10B2");
        ExtractResource("RU2Tool", dll, "2ADC910AA2F51E45E3FCAFAC80A1C85673728D4A600BA545B755FF85B828F16D");
        File.Copy(Path.Combine(bin, "MeitouClient.runtimeconfig.json"), config);
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, WorkingDirectory = bin, CreateNoWindow = true, RedirectStandardError = true
        };
        start.Environment.Clear();
        foreach (var key in new[] { "SystemRoot", "SystemDrive", "WINDIR" })
            start.Environment[key] = Environment.GetEnvironmentVariable(key);
        start.Environment["TEMP"] = start.Environment["TMP"] = Path.Combine(play, "home", "temp");
        start.Environment["DOTNET_ROOT"] = start.Environment["DOTNET_ROOT_X64"] = bin;
        start.Environment["DOTNET_DISABLE_GUI_ERRORS"] = "1";
        using (var child = Process.Start(start) ?? throw new IOException("Не удалось запустить FrontierRU2.exe."))
        {
            // Do not leave a child writing to staging during cancellation or rollback.
            var error = child.StandardError.ReadToEndAsync();
            if (!child.WaitForExit(120000))
            {
                try { child.Kill(); } catch (InvalidOperationException) when (child.HasExited) { }
                child.WaitForExit();
                throw new TimeoutException("Превышено время подготовки RU2.");
            }
            token.ThrowIfCancellationRequested();
            if (child.ExitCode != 0)
                throw new InvalidDataException($"Не удалось применить RU2 ({child.ExitCode}). " + error.GetAwaiter().GetResult().Trim());
        }
        using (var file = File.OpenRead(LocalPath(output)))
            if (MeitouRelease.Hash(file) != MeitouRelease.LocalizedClient)
                throw new InvalidDataException("SHA-256 клиента после перевода не совпал с проверенной RU2.");
        File.Move(output, Path.Combine(bin, "MeitouClient.dll"), true);
        File.Delete(config);
        File.Delete(dll);
        File.Delete(exe);
        progress.Report("RU2 • интерфейс и кириллица проверены по SHA-256. Временный помощник удалён.");
    }

    internal static void InstallRussian(string stage, IProgress<string> progress, CancellationToken token)
    {
        progress.Report("RU2 • подключаю 16 177 полей, навыки и шрифты из вашей Kenshi…");
        RussianFiles(LocalPath(stage), true, token);
    }

    private static void RussianFiles(string stage, bool install, CancellationToken token)
    {
        var destination = Path.Combine(stage, "Play", "FrontierRU2");
        var source = Path.Combine(stage, "game", "locale");
        const string dictionary = "Kathun.ru_RU.translation", messages = "Ui/meitou.po";
        const string mount = "Ui/gui/fonts/Mount.ttf", label = "Ui/gui/fonts/MailartRubberstamp-Regular.ttf";
        const string fontHash = "A4F614A2EA9D13140EFBE4B091E44222566A8F1045FADE54A6A8B1B0EC8D7861";
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [dictionary] = "A17A49DBCB98F1A262BD7C795A33CD56F3A34E90384F9361F04C2028447462E0",
            [messages] = "DE31049A735B12FBBC4FB21784F5A4FC6B58A1B8BF61ADDF4698E3CD5B2ACEA3",
            ["Ui/namesF.txt"] = "95F09EC9A2B6BEDA626F746E361A4067576D5C4AB3D280201ABEDCC5D7739842",
            ["Ui/namesM.txt"] = "45DDCAA451F0F0E9146D43B106455A11770D6EB70D7F06C156BEBC18704AA87D",
            ["Ui/namesMF.txt"] = "F1F384D13C821BF5205B2A4B9179954D9BC29A8BD0262A64E88639064C2089F4",
            ["Ui/tips.txt"] = "66965D5C44CA9DC9DA6C9008FD8771E209A93676D72F2A5C6F2DEDECD59FD6B4",
            ["Ui/gui/fonts/crashCTT.ttf"] = "394A650F6EDA430FD404EAD2D663B074AC9ED7F00071658BEAA5176DB2DCDF64",
            ["Ui/gui/fonts/kenshi_fonts.xml"] = "12B3B581B5543E74FDB9C301F7C15AC8846CF99F01921DCD05ABAD86B3660050",
            ["Ui/gui/fonts/pollock2ctt.ttf"] = "49C018AF897A6E0A5862545F16305DBD6DCFA7954799CDBB48A99395E5A95C73",
            [mount] = fontHash, [label] = fontHash
        };
        if (install)
        {
            if (Directory.Exists(destination)) throw new IOException("Папка FrontierRU2 уже занята.");
            LocalPath(Directory.CreateDirectory(Path.Combine(destination, "Ui/gui/fonts")).FullName);
        }
        foreach (var (name, expected) in files)
        {
            token.ThrowIfCancellationRequested();
            var path = Path.Combine(destination, name);
            if (install)
            {
                if (name == dictionary || name == messages)
                {
                    ExtractResource(name == dictionary ? "RU2Dictionary" : "RU2Interface", path, expected);
                    continue;
                }
                var input = Path.Combine(source, "ru_RU", (name == label ? mount : name)[3..]);
                File.Copy(LocalPath(input), path);
            }
            using var file = File.OpenRead(LocalPath(path));
            if (MeitouRelease.Hash(file) != expected)
                throw new InvalidDataException("Не совпадает файл RU2 " + name + ". Нажмите «Восстановить».");
        }
        if (!install)
            foreach (var file in Directory.EnumerateFiles(destination, "*", SearchOption.AllDirectories))
                if (!files.ContainsKey(Path.GetRelativePath(destination, file).Replace('\\', '/')))
                    throw new InvalidDataException("Посторонний файл в RU2 " + file);
    }
}
