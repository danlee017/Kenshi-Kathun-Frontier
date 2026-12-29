// Frontier Client RC13. Only the local profile, no command-line display overrides.
// SPDX-License-Identifier: GPL-3.0-or-later
// Frontier RU2, 2026-12-26. Five verified mods, separate profile. Loaded only by the separate copy of the client.
using System.Reflection;
using System.Text.Json;

namespace Meitou.Content;

internal static class KathunScope
{
    internal static readonly string Home, Game;
    private static readonly string Report;
    private static int reads, other;
    internal static bool Equal(string? value, string expected) =>
        !string.IsNullOrEmpty(value) && Path.IsPathFullyQualified(value) &&
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(value)),Path.TrimEndingDirectorySeparator(expected),StringComparison.OrdinalIgnoreCase);

    static KathunScope()
    {
        var bin = new DirectoryInfo(AppContext.BaseDirectory);
        var play = bin.Parent!;
        var root = play.Parent!;
        Home = Path.Combine(play.FullName,"home");
        Game = Path.Combine(root.FullName,"game");
        string mods = Path.Combine(Home,"mods.cfg"), cache = Path.Combine(Home,"cache");
        string[] allowed = ["--no-steam-online","--mods-cfg",mods,"--cache-root",cache];
        var actual=Environment.GetCommandLineArgs().Skip(1).ToArray();
        if (bin.Name != "Meitou-0.47.1-frontier-ru2" || play.Name != "Play" || root.Name != "Reworked05" ||
            root.Parent?.Name != "Meitou" || root.Parent.Parent?.Name != "Workspace" ||
            !Equal(Environment.CurrentDirectory,bin.FullName) ||
            !Equal(Environment.GetEnvironmentVariable(DataFolder.EnvironmentVariable), Home) ||
            !Equal(Environment.GetEnvironmentVariable(GameInstall.EnvironmentVariable), Game) ||
            !Equal(Environment.GetEnvironmentVariable("MEITOU_MODS_CFG"), mods) ||
            actual.Length!=allowed.Length || actual.Where((value,i)=>i is 2 or 4 ? !Equal(value,allowed[i]) : value!=allowed[i]).Any() ||
            !Directory.Exists(Path.Combine(Home,"save")) || !Directory.Exists(cache) ||
            File.ReadAllText(mods) != "UnknownRegionsAdventures.mod\r\nComDroid.mod\r\nRecruitPrisonersSW.mod\r\nLocalTurretNormal.mod\r\nLocalMoves.mod\r\n")
            throw new InvalidDataException("Start the five-mod profile from Frontier Client.");
        Report = Path.Combine(play.FullName,"scope.jsonl");
        File.AppendAllText(Report,JsonSerializer.Serialize(new {pid=Environment.ProcessId,
            core=typeof(KathunScope).Assembly.Location,
            version=typeof(KathunScope).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            home=Home, game=Game, mods, cache, utc=DateTime.UtcNow})+"\n");
    }

    internal static string SaveDirectory
    {
        get
        {
            string path=Path.Combine(Home,"save");
            if(Interlocked.Increment(ref reads)==1) Write("SaveDirectory",path);
            return path;
        }
    }
    internal static IReadOnlyList<string> OtherRoots()
    {
        if(Interlocked.Increment(ref other)==1) Write("UserSaveDirectories",Array.Empty<string>());
        return [];
    }
    private static void Write(string name,object value)
    {
        lock(typeof(KathunScope))
            File.AppendAllText(Report,JsonSerializer.Serialize(new {pid=Environment.ProcessId, name, value})+"\n");
    }
    // SPDX-License-Identifier: GPL-3.0-or-later. Personal RU, 2026-12-26.
    private static readonly Lazy<string> Translation = new(() =>
    {
        string path = Path.Combine(new DirectoryInfo(AppContext.BaseDirectory).Parent!.FullName, "FrontierRU2", "Kathun.ru_RU.translation");
        using var stream = File.OpenRead(path);
        string digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
        if (digest != "5BE083FCEBBC46E674DD140DEBE8DF2D1F7A6C78825A7177BE427170BAE298D5") throw new InvalidDataException("Invalid RU2 translation");
        string ui = Path.Combine(Path.GetDirectoryName(path)!, "Ui");
        var files = new Dictionary<string,string>(StringComparer.Ordinal)
        {
            ["meitou.po"]="DE31049A735B12FBBC4FB21784F5A4FC6B58A1B8BF61ADDF4698E3CD5B2ACEA3",
            ["namesF.txt"]="95F09EC9A2B6BEDA626F746E361A4067576D5C4AB3D280201ABEDCC5D7739842",
            ["namesM.txt"]="45DDCAA451F0F0E9146D43B106455A11770D6EB70D7F06C156BEBC18704AA87D",
            ["namesMF.txt"]="F1F384D13C821BF5205B2A4B9179954D9BC29A8BD0262A64E88639064C2089F4",
            ["tips.txt"]="66965D5C44CA9DC9DA6C9008FD8771E209A93676D72F2A5C6F2DEDECD59FD6B4",
            ["gui/fonts/crashCTT.ttf"]="394A650F6EDA430FD404EAD2D663B074AC9ED7F00071658BEAA5176DB2DCDF64",
            ["gui/fonts/kenshi_fonts.xml"]="12B3B581B5543E74FDB9C301F7C15AC8846CF99F01921DCD05ABAD86B3660050",
            ["gui/fonts/Mount.ttf"]="A4F614A2EA9D13140EFBE4B091E44222566A8F1045FADE54A6A8B1B0EC8D7861",
            ["gui/fonts/pollock2ctt.ttf"]="49C018AF897A6E0A5862545F16305DBD6DCFA7954799CDBB48A99395E5A95C73",
            ["gui/fonts/MailartRubberstamp-Regular.ttf"]="A4F614A2EA9D13140EFBE4B091E44222566A8F1045FADE54A6A8B1B0EC8D7861",
        };
        string[] dirs = ["", "gui", "gui/fonts"];
        int checkedCount = 0;
        foreach (var dir in dirs)
        {
            var root = Path.Combine(ui, dir);
            if (File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException(root);
            foreach (var item in Directory.EnumerateFileSystemEntries(root))
            {
                var name = Path.GetRelativePath(ui, item).Replace('\\','/');
                if (File.GetAttributes(item).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException(name);
                if (dirs.Contains(name) && Directory.Exists(item)) continue;
                if (!files.TryGetValue(name, out string? sha)) throw new InvalidDataException(name);
                using var f = File.OpenRead(item);
                if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f)) != sha)
                    throw new InvalidDataException("Invalid RU2 resource " + name);
                ++checkedCount;
            }
        }
        if (checkedCount != files.Count) throw new InvalidDataException("Missing RU2 resources");
        Write("PersonalUI", new { ui, checkedCount, font=files["gui/fonts/MailartRubberstamp-Regular.ttf"], dictionary=files["meitou.po"] });
        Write("PersonalTranslation", new { path, sha256 = digest });
        return path;
    });
    internal static string PersonalTranslation() => Translation.Value;
}
