using Microsoft.Win32;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Viewer;

internal record Package(string Name,string Id,string Folder,string Revision);
internal sealed record InputOptions(bool Offline,Dictionary<string,string> ModPaths,string LocalMods,string Client="",string ReArchive="");
internal sealed record Sources(string Game,Dictionary<string,string> Mods,string? AssetExe,string Platform)
{
    internal static readonly Package[] Packages = [
        new("Project Kathun","2840444811","UnknownRegionsAdventures","7917638167739710456"),
        new("Commando Droid","3009349156","ComDroid","3094976932470278881"),
        new("Project Kathun Reworked","3027579385","RecruitPrisonersSW","3750860104312403296"),
        new("Kenshi Extension Plugin","3638161797","KenshiExtensionPlugin",ClassicRelease.KepTag)];
    internal static IEnumerable<Package> Needs(bool classic) => Packages.Take(classic?4:3);

    internal static string[] Roots()
    {
        var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"})
        {
            // Unreadable HKCU or an invalid library must not hide a valid machine-wide install.
            try
            {
                if(Registry.GetValue(key,key.StartsWith("HKEY_CURRENT")?"SteamPath":"InstallPath",null) is not string path) continue;
                var apps=Guard.Local(Path.Combine(path,"steamapps"));
                if(!roots.Add(apps)) continue;
                string file=Guard.Local(Path.Combine(apps,"libraryfolders.vdf"));
                if(!File.Exists(file)) continue;
                foreach(Match m in Regex.Matches(File.ReadAllText(file),"\"path\"\\s+\"([^\"]+)\""))
                {
                    string p=m.Groups[1].Value.Replace(@"\\",@"\");
                    try { roots.Add(Guard.Local(Path.Combine(p,"steamapps"))); }
                    catch(Exception e) when(PathError(e)) { }
                }
            }
            catch(Exception e) when(PathError(e)) { }
        }
        return roots.ToArray();
    }

    internal const string GogName="kenshi_GOG_x64.exe", SteamName="kenshi_x64.exe";
    internal static string GameFolder(string raw)
    {
        string path=Guard.Local(raw);
        if(string.Equals(Path.GetFileName(path),"data",StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(path,"gamedata.base")))
            path=Path.GetDirectoryName(path)!;
        if(!File.Exists(Guard.Local(Path.Combine(path,@"data\gamedata.base"))))
            throw new InvalidDataException(@"Выберите Kenshi или data. Нужен файл data\gamedata.base.");
        return path;
    }
    static bool PathError(Exception e)=>e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException;
    internal static string[] Detect(bool offline=false)
    {
        var found=new List<string>();
        void Add(string? path)
        {
            if(string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string game=GameFolder(path);
                if(!found.Contains(game,StringComparer.OrdinalIgnoreCase)) found.Add(game);
            }
            catch(Exception e) when(PathError(e)) { }
        }
        Add(Environment.GetEnvironmentVariable("KENSHI_PATH"));
        if(!offline)
        {
            foreach(var apps in Roots())
            {
                try
                {
                    var manifest=Guard.Local(Path.Combine(apps,"appmanifest_233860.acf"));
                    if(!File.Exists(manifest)) continue;
                    string dir=Regex.Match(File.ReadAllText(manifest),"\"installdir\"\\s+\"([^\"]+)\"").Groups[1].Value;
                    if(dir.Length==0 || dir!=Path.GetFileName(dir) || dir is "." or "..") continue;
                    Add(Path.Combine(apps,"common",dir));
                }
                catch(Exception e) when(PathError(e)) { }
            }
        }
        foreach(var hive in new[]{Registry.LocalMachine,Registry.CurrentUser})
        foreach(string prefix in new[]{@"SOFTWARE\",@"SOFTWARE\WOW6432Node\"})
        foreach(string group in new[]{@"GOG.com\Games",@"Microsoft\Windows\CurrentVersion\Uninstall"})
        {
            try
            {
                using var parent=hive.OpenSubKey(prefix+group);
                if(parent==null) continue;
                foreach(var name in parent.GetSubKeyNames())
                {
                    try
                    {
                        using var item=parent.OpenSubKey(name);
                        bool gog=group.StartsWith("GOG");
                        if(item?.GetValue(gog?"GAMENAME":"DisplayName") is not string title ||
                            !title.Equals("Kenshi",StringComparison.OrdinalIgnoreCase)) continue;
                        if(offline && !gog && !name.EndsWith("_is1",StringComparison.OrdinalIgnoreCase)) continue;
                        Add(item.GetValue(gog?"PATH":"InstallLocation") as string);
                        if(!gog) Add(item.GetValue("Inno Setup: App Path") as string);
                    }
                    catch(Exception e) when(PathError(e)) { }
                }
            }
            catch(Exception e) when(PathError(e)) { }
        }
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed))
            foreach(var rel in new[]{@"GOG Games\Kenshi",@"Program Files (x86)\GOG Galaxy\Games\Kenshi",@"Program Files\GOG Galaxy\Games\Kenshi"})
                Add(Path.Combine(drive.Name,rel));
        return found.ToArray();
    }
    internal static bool IsZip(string path)=>path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase) && File.Exists(path);
    internal static string? FindMod(IEnumerable<string> roots,Package p,string game,InputOptions options)
    {
        string? Check(string m)
        {
            if(IsZip(m)) return Guard.Local(m);
            if(File.Exists(Path.Combine(m,p.Folder+".mod"))) return Guard.Local(m);
            return null;
        }
        if(options.ModPaths.TryGetValue(p.Folder,out var specific) && !string.IsNullOrWhiteSpace(specific))
        {
            specific=Guard.Local(specific.Trim());
            return Check(specific) ?? Check(Path.Combine(specific,p.Folder)) ?? Check(Path.Combine(specific,p.Id));
        }
        if(p.Folder=="KenshiExtensionPlugin")
        {
            // Workshop currently supplies 0.17.3. The two dialogue settings require beta3.
            foreach(var path in new[]{Path.Combine(options.LocalMods,ClassicRelease.KepName),
                Path.Combine(Path.GetDirectoryName(options.LocalMods)!,"Downloads",ClassicRelease.KepName),
                Path.Combine(options.LocalMods,p.Folder)})
                if(Check(path) is string found) return found;
            return options.Offline?null:ClassicRelease.KepUrl;
        }
        foreach(var name in new[]{p.Folder,p.Id,p.Folder+".zip",p.Id+".zip"})
            if(Check(Path.Combine(options.LocalMods,name)) is string local) return local;
        // A portable bundle can contain Kenshi, LocalMods and single-module ZIPs beside one another.
        string? bundle=Path.GetDirectoryName(game);
        if(bundle!=null && Path.GetFileName(game).Equals("Kenshi",StringComparison.OrdinalIgnoreCase))
        {
            foreach(var name in new[]{p.Folder+".zip",p.Id+".zip",p.Folder,p.Id})
                if(Check(Path.Combine(bundle,"LocalMods",name)) is string item) return item;
            foreach(var name in new[]{p.Folder+".zip",p.Id+".zip"})
                if(Check(Path.Combine(bundle,name)) is string item) return item;
        }
        if(!options.Offline)
            foreach(var r in roots)
                if(Check(Path.Combine(r,"workshop","content","233860",p.Id)) is string workshop) return workshop;
        return Check(Path.Combine(game,"mods",p.Folder));
    }

    internal static (string? File,string Label) Identify(string game,bool classic)
    {
        string? name=new[]{GogName,SteamName}.FirstOrDefault(n=>File.Exists(Path.Combine(game,n)));
        if(name==null)
        {
            if(classic) throw new InvalidDataException("Для Classic нужен проверенный EXE Steam. Для папки данных выберите Meitou.");
            return (null,"Локальные данные без EXE • часть звуков может отсутствовать");
        }
        var file=Guard.Local(Path.Combine(game,name));
        long length=new FileInfo(file).Length;
        if(length<=0 || length>256L*1024*1024) throw new InvalidDataException("Проверьте размер "+name);
        var hash=Guard.Hash(file);
        if(name==SteamName && hash==ClassicRelease.Steam68) return (name,"Steam 1.0.68");
        if(name==SteamName && hash==ClassicRelease.Steam65) return (name,"Steam 1.0.65");
        string label=name==GogName?"GOG • версия не проверена":"Сборка не распознана";
        if(classic) throw new InvalidDataException(label+". Classic поддерживает только оригинальные Steam 1.0.65 и 1.0.68. Выберите Meitou.");
        using var stream=File.OpenRead(file);
        try
        {
            using var pe=new System.Reflection.PortableExecutable.PEReader(stream);
            if(pe.PEHeaders.CoffHeader.Machine!=System.Reflection.PortableExecutable.Machine.Amd64 || pe.PEHeaders.PEHeader==null || pe.PEHeaders.IsDll)
                throw new BadImageFormatException();
        }
        catch(BadImageFormatException){throw new InvalidDataException("Неверный формат EXE Kenshi x64 — "+name);}
        return (name,label);
    }

    internal static Sources Find(string requested,bool classic,InputOptions options)
    {
        string game=GameFolder(requested);
        var identity=Identify(game,classic);
        string[] roots=options.Offline?[]:Roots();
        var mods=new Dictionary<string,string>();
        var missing=new List<string>();
        foreach(var p in Needs(classic))
        {
            var dir=FindMod(roots,p,game,options);
            if(dir==null) { missing.Add(p.Name); continue; }
            mods.Add(p.Folder,dir);
        }
        if(missing.Count>0) throw new InvalidDataException("Нет локальных файлов — "+string.Join(", ",missing)+". Выберите папки модов или ZIP в разделе «Файлы и пути».");
        return new(game,mods,identity.File,identity.Label);
    }
    internal string Resolve(string rel)
    {
        if(rel.StartsWith(@"mods\"))
        {
            string[] parts=rel.Split('\\',3);
            if(rel==@"mods\readme.txt") return Path.Combine(Game,rel);
            if(parts.Length==3 && Mods.TryGetValue(parts[1],out var folder)) return Path.Combine(folder,parts[2]);
            throw new InvalidDataException("Нет источника для "+rel);
        }
        return Path.Combine(Game,rel);
    }
}

internal static class Guard
{
    internal static string Local(string raw)
    {
        if(string.IsNullOrWhiteSpace(raw) || !Path.IsPathFullyQualified(raw) || raw.StartsWith(@"\\") || raw.StartsWith("//"))
            throw new InvalidDataException("Нужен полный путь на локальном диске.");
        var path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw));
        if(path.AsSpan(2).Contains(':') || path.StartsWith(@"\\")) throw new InvalidDataException("Проверьте путь папки.");
        if(new DriveInfo(Path.GetPathRoot(path)!).DriveType!=DriveType.Fixed) throw new InvalidDataException("Укажите локальный диск.");
        for(string? p=path;p!=null;p=Path.GetDirectoryName(p))
            try { if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Ссылка в пути — "+p); }
            catch(FileNotFoundException){} catch(DirectoryNotFoundException){}
        return path;
    }
    internal static bool Inside(string path,string directory) =>
        path.Equals(directory,StringComparison.OrdinalIgnoreCase) || path.StartsWith(directory+"\\",StringComparison.OrdinalIgnoreCase);
    [System.Runtime.InteropServices.DllImport("kernel32.dll",ExactSpelling=true)]
    static extern bool GetFileInformationByHandleEx(Microsoft.Win32.SafeHandles.SafeFileHandle f,int infoClass,[System.Runtime.InteropServices.Out] byte[] info,uint size);
    internal static void SingleLink(Microsoft.Win32.SafeHandles.SafeFileHandle handle,string path)
    {
        var data=new byte[24];
        if(!GetFileInformationByHandleEx(handle,1,data,24) || BitConverter.ToUInt32(data,16)!=1)
            throw new InvalidDataException("Нет независимой копии "+path);
    }
    internal static void PlainTree(string path)
    {
        Local(path);
        foreach(var info in new DirectoryInfo(path).EnumerateFileSystemInfos("*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=0,IgnoreInaccessible=false}))
        {
            if((info.Attributes&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Ссылка в профиле — "+info.Name);
            if(info is FileInfo)
            {
                using var handle=File.OpenHandle(info.FullName,FileMode.Open,FileAccess.Read,FileShare.Read);
                SingleLink(handle,info.FullName);
            }
        }
    }
    internal static string Hash(string file)
    {
        using var s=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(s));
    }
    internal static byte[] Embedded(string name)
    {
        using var s=typeof(Guard).Assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("Нет ресурса "+name);
        using var b=new MemoryStream();
        s.CopyTo(b);
        return b.ToArray();
    }
}
