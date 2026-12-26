// MeitouClient v0.47.1, GPL-3.0-or-later. Modified 2026-12-12 for local Kathun.
// No fallback to shared data. Keep API signatures for the pinned game binary.
namespace Meitou.Content;

public static class DataFolder
{
    public const string EnvironmentVariable = "MEITOU_DATA_DIR";
    public static string Default => KathunScope.Home;
    public static string Root => KathunScope.Home;
    public static string Folder(params string[] parts)
    {
        string path = Path.GetFullPath(Path.Combine([Root, .. parts]));
        if (!KathunScope.Equal(path, Root) && !path.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Path outside Kathun data");
        return path;
    }
    public static void Use(string folder)
    {
        if (!KathunScope.Equal(folder,Root)) throw new InvalidDataException("Kathun data folder cannot be redirected.");
    }
}
