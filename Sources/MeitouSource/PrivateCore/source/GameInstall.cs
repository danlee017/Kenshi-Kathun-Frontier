// MeitouClient v0.47.1, GPL-3.0-or-later. Modified 2026-12-12 for local Kathun.
// Private install only. Never enumerate original game folders, user saves, Steam or Wine.
namespace Meitou.Content;

public sealed class GameInstall
{
    public const string EnvironmentVariable = "KENSHI_PATH";
    public const string LocalConfigFile = "meitou.local.json";
    GameInstall(string root) => Root = root;
    public string Root { get; }
    public string DataDirectory => Path.Combine(Root, "data");
    public string ModsDirectory => Path.Combine(Root, "mods");
    public string SaveDirectory => KathunScope.SaveDirectory;
    public IReadOnlyList<string> UserSaveDirectories => KathunScope.OtherRoots();
    // KSE RC4, 2026-12-24. Keep the original file name for the read-only Wwise codebook lookup.
    public string Executable => File.Exists(Path.Combine(Root,"kenshi_GOG_x64.exe"))
        ? Path.Combine(Root,"kenshi_GOG_x64.exe") : Path.Combine(Root,"kenshi_x64.exe");
    public string? WorkshopDirectory => null;
    internal string? WorkshopDirectoryPath => null;
    public static bool IsValid(string root) =>
        KathunScope.Equal(root, KathunScope.Game) && File.Exists(Path.Combine(root,"data","gamedata.base"));
    public static GameInstall Open(string root) => IsValid(root)
        ? new GameInstall(KathunScope.Game)
        : throw new DirectoryNotFoundException("Kathun requires the local game copy.");
    public static GameInstall? Locate() => Open(KathunScope.Game);
    public static GameInstall? LocateOrAsk() => Locate();
    public static void SaveLocalConfig(string directory, string root) =>
        throw new NotSupportedException("The private install cannot be redirected.");
    public static IEnumerable<string> SteamLibraries() => [];
    public static IEnumerable<string> SteamFolders() => [];
}
