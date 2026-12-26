using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Viewer;

internal static class Content
{
    internal const string Marker=".kse-viewer";
    internal const string Owner="Kathun Frontier RC9";
    internal const string Order="KenshiExtensionPlugin.mod\r\nUnknownRegionsAdventures.mod\r\nComDroid.mod\r\nRecruitPrisonersSW.mod\r\nLocalTurretNormal.mod\r\n";
    const string Plugins="# Defines plugins to load\r\n\r\n# Define plugin folder\r\nPluginFolder=.\\\r\n\r\n# Define plugins\r\nPlugin=RenderSystem_Direct3D11_x64\r\nPlugin=Plugin_ParticleUniverse_x64\r\nPlugin=Plugin_Terrain_x64\nPlugin=RE_Kenshi\n";
    const string Droid=@"mods\ComDroid\ComDroid.mod", Layout=@"data\gui\layout\Kenshi_InventoryAnimalWindow.layout";
    const string Turret=@"mods\LocalTurretNormal\LocalTurretNormal.mod", Moves=@"mods\LocalMoves\LocalMoves.mod";
    internal const string ExtensionHash="77731A4CAA5BB74CFBD1C4C8EBF08CEC5BFF0FF87B5F548C982FA7EDD27E7E37";
    internal static byte[] ReadExtension(string app,string module="")
    {
        string path=Guard.Local(string.IsNullOrWhiteSpace(module)?Path.Combine(app,"Downloads","RE07","RE_Kenshi.dll"):module);
        if(!File.Exists(path)) throw new InvalidDataException(@"Для Classic нужна отдельная проверенная RE07 в Downloads\RE07. Обычная RE_Kenshi не подходит. Выберите Meitou.");
        using var stream=File.OpenRead(path);
        Guard.SingleLink(stream.SafeFileHandle,path);
        if(stream.Length!=1443328) throw new InvalidDataException("Неверный размер RE07. Выберите Meitou.");
        byte[] data=new byte[1443328];
        stream.ReadExactly(data);
        Assert(Hash(data)==ExtensionHash,"RE07 • нужна проверенная DLL профиля. Выберите Meitou.");
        return data;
    }
    const string Settings=@"mods\KenshiExtensionPlugin\plugin\kep_settings.json";
    record Entry(string Modes,string Name,long Size,string Hash,long Size2,string? Alt)
    {
        internal bool Accept(long size,string hash)=>(size==Size && hash==Hash) || (size==Size2 && hash==Alt);
    }
    static readonly Lazy<Entry[]> Index=new(()=>Encoding.UTF8.GetString(Guard.Embedded("Content")).Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(line=>
    {
        var a=line.TrimEnd('\r').Split('\t'); var b=a[4].Split(':');
        if(Path.IsPathRooted(a[1]) || a[1].Contains(':') || a[1].Split('\\').Any(n=>n is "" or "." or "..")) throw new InvalidDataException("Путь индекса");
        return new Entry(a[0],a[1],long.Parse(a[2]),a[3],b.Length==2?long.Parse(b[0]):-1,b.Length==2?b[1]:null);
    }).ToArray());
    static Entry[] Entries(bool classic)=>Index.Value.Where(i=>i.Modes.Contains(classic?'C':'M')).ToArray();
    static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    static void Assert(bool value,string path)
    {
        if(!value) throw new InvalidDataException("Файл отсутствует или отличается от проверенной версии — "+path);
    }
    internal static string Game(string root,bool classic)=>classic?root:Path.Combine(root,"game");
    static bool Derived(Entry e,bool classic)=>classic?e.Name==Droid:e.Name==Layout;

    const string ResourceHash="65DD803D64A18958EA30DDB7EC5F0512B6EF15971A5801F1B446B07B3494028A";
    internal static string Preflight(Sources src,bool classic,ModArchives archives)
    {
        if(archives.Contains(@"mods\UnknownRegionsAdventures\Weapons\ranged\BlasterRifles_normal2.dds"))
            throw new InvalidDataException("В Kathun появилась новая текстура турели. Требуется проверка совместимости.");
        foreach(var e in Entries(classic).Where(e=>e.Name is @"data\gamedata.base" or @"data\Newwworld.mod" or @"data\Dialogue.mod" or @"data\rebirth.mod" or Layout
            or @"locale\en_GB\LC_MESSAGES\main.pot" or "KenshiLib.dll" or "CompressToolsLib.dll" or @"RE_Kenshi\RVAs\Steam_1.0.65.br" ||
            e.Name.StartsWith(@"mods\KenshiExtensionPlugin\",StringComparison.Ordinal) && e.Name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase) ||
            e.Name.StartsWith(@"mods\",StringComparison.Ordinal) && e.Name.EndsWith(".mod",StringComparison.OrdinalIgnoreCase)))
        {
            using var zipped=archives.Open(e.Name,e.Size,e.Size2);
            if(zipped!=null)
            {
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                byte[] chunk=new byte[65536];
                int n;
                long length=0;
                while((n=zipped.Read(chunk))!=0)
                {
                    length+=n;
                    Assert(length<=Math.Max(e.Size,e.Size2),e.Name);
                    digest.AppendData(chunk,0,n);
                }
                Assert(e.Accept(length,Convert.ToHexString(digest.GetHashAndReset())),e.Name);
                continue;
            }
            var file=new FileInfo(Guard.Local(src.Resolve(e.Name)));
            Assert(file.Exists && (file.Length==e.Size || file.Length==e.Size2) && e.Accept(file.Length,Guard.Hash(file.FullName)),file.FullName);
        }
        if(classic) return "";
        string resources=Guard.Local(Path.Combine(src.Game,"resources.cfg"));
        if(!File.Exists(resources) || new FileInfo(resources).Length>=1024*1024)
            throw new InvalidDataException("Для Meitou укажите корень установленной Kenshi с data, locale и resources.cfg.");
        var lines=File.ReadLines(resources).Select(l=>l.Trim())
            .Where(s=>(s.StartsWith('[') && s.EndsWith(']')) || s.StartsWith("FileSystem=./data",StringComparison.Ordinal));
        var result=string.Join("\r\n",lines)+"\r\n";
        Assert(Hash(Encoding.UTF8.GetBytes(result))==ResourceHash,resources);
        return result;
    }
    internal static string[] Missing(string root,bool classic)
    {
        var game=Game(root,classic);
        return Entries(classic).Where(e=>!Derived(e,classic) && e.Name!=Settings && !File.Exists(Path.Combine(game,e.Name)))
            .Select(e=>e.Name).ToArray();
    }
    internal static void CopyGame(Sources src,string root,bool classic,ModArchives archives,string resources,byte[]? extension,IProgress<string> progress,CancellationToken cancel,string[]? missing=null)
    {
        string game=Game(root,classic);
        var all=Entries(classic);
        Assert(all.Length==(classic?18838:18672),"Content.tsv");
        if(missing!=null)
        {
            var filter=missing.ToHashSet(StringComparer.OrdinalIgnoreCase);
            all=all.Where(e=>filter.Contains(e.Name)).ToArray();
            Assert(all.Length==filter.Count,"Состав восстановления");
        }
        long needed=all.Sum(i=>Math.Max(i.Size,i.Size2))+(missing==null?3L*1024*1024*1024:32L*1024*1024);
        if(new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace<needed) throw new IOException("Недостаточно места. Освободите не менее 19 ГиБ.");
        var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var data=new byte[512*1024];
        Stream OpenFile(Entry entry)
        {
            if(archives.Open(entry.Name,entry.Size,entry.Size2) is Stream zipped) return zipped;
            string origin=src.Resolve(entry.Name);
            string parent=Path.GetDirectoryName(origin)!;
            if(dirs.Add(parent)) Guard.Local(parent);
            var file=new FileInfo(origin);
            Assert(file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint) && (file.Length==entry.Size||file.Length==entry.Size2),origin);
            return new FileStream(origin,FileMode.Open,FileAccess.Read,FileShare.Read,4096,FileOptions.SequentialScan);
        }
        int i=0;
        foreach(var entry in all)
        {
            cancel.ThrowIfCancellationRequested();
            using var input=OpenFile(entry);
            var path=Path.Combine(game,entry.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if(Derived(entry,classic) || (classic && entry.Name==Settings))
            {
                var bytes=new byte[checked((int)entry.Size)];
                input.ReadExactly(bytes);
                Assert(input.ReadByte()==-1 && entry.Accept(bytes.Length,Hash(bytes)),entry.Name);
                if(entry.Name==Settings)
                {
                    var kep=System.Text.Json.Nodes.JsonNode.Parse(bytes)!.AsObject();
                    kep["combat_techniques_ex"]=true;
                    Put(Settings,JsonSerializer.SerializeToUtf8Bytes(kep));
                }
                else Put(entry.Name,classic?LocalFix.ComDroid(bytes):LocalFix.Layout(bytes));
            }
            else
            {
                using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                int n;
                while((n=input.Read(data))>0)
                {
                    cancel.ThrowIfCancellationRequested();
                    Assert(output.Length+n<=Math.Max(entry.Size,entry.Size2),entry.Name);
                    digest.AppendData(data,0,n);
                    output.Write(data,0,n);
                }
                Assert(entry.Accept(output.Length,Convert.ToHexString(digest.GetHashAndReset())),entry.Name);
            }
            if(++i%128==0) progress.Report($"Проверка и копирование   {i:N0} / {all.Length:N0}    •    {100*i/all.Length}%");
        }
        progress.Report($"Проверка и копирование   {i:N0} / {all.Length:N0}    •    100%");
        if(missing!=null) return;
        void Put(string name,byte[] content)
        {
            string path=Path.Combine(game,name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
            stream.Write(content);
        }
        void Text(string name,string value)=>Put(name,Encoding.UTF8.GetBytes(value));
        Put(Turret,LocalFix.Turret());
        if(classic)
        {
            Directory.CreateDirectory(Path.Combine(game,"save"));
            Directory.CreateDirectory(Path.Combine(game,@"profile-extra\save"));
            Text(".viewer-re07","viewer-re07-v1");
            Text("Plugins_x64.cfg",Plugins);
            Text(@"data\mods.cfg",Order);
            Text(@"data\__mods.list",string.Concat(Order.Split("\r\n",StringSplitOptions.RemoveEmptyEntries).Select(x=>Path.GetFileNameWithoutExtension(x)+"\r\n")));
            Text("settings.cfg","language=ru_RU\r\nsteam_language=english\r\nUser save location=0\r\n");
            Text("RE_Kenshi.ini",JsonSerializer.Serialize(new{CheckUpdates=false,IgnoreHash=false,AlwaysReportCrashes=false,
                EnableEmergencySaves=false,OpenSettingOnStart=false,HeightmapMode=2,SkipSplashScreens=true}));
            Put("RE_Kenshi.dll",extension ?? throw new InvalidDataException("Нет RE07."));
        }
        else
        {
            // The Meitou client reads the original binary only as Wwise data. Never start it or rename it.
            var name=src.AssetExe;
            string? sha=null;
            if(name!=null)
            {
                var original=Guard.Local(Path.Combine(src.Game,name));
                using var input=File.OpenRead(original);
                Assert(input.Length>0 && input.Length<=256L*1024*1024,original);
                sha=Convert.ToHexString(SHA256.HashData(input));
                input.Position=0;
                using var output=new FileStream(Path.Combine(game,name),FileMode.CreateNew,FileAccess.Write,FileShare.None);
                input.CopyTo(output);
            }
            Text("audio-input.json",JsonSerializer.Serialize(new{name,sha}));
            Put(Moves,LocalFix.Moves());
            Text("resources.cfg",resources);
            Text("settings.cfg","language=ru_RU\r\nsteam_language=russian\r\n");
            Text(@"data\mods.cfg","");
        }
    }

    internal static void Check(string root,bool classic,CancellationToken token,bool full=false,IProgress<string>? progress=null)
    {
        Guard.PlainTree(root);
        var game=Game(root,classic);
        Assert(!File.Exists(Path.Combine(game,@"mods\UnknownRegionsAdventures\locale\en_GB\LC_MESSAGES\main.mo")),
            "Локаль Kathun меняет язык меню. Нажмите «Восстановить»");
        var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Pin(string rel,string pin)
        {
            string path=Path.Combine(game,rel);
            Assert(File.Exists(path) && Guard.Hash(path)==pin,path);
            known.Add(rel);
        }
        var entries=Entries(classic);
        int checkedCount=0;
        foreach(var e in entries)
        {
            token.ThrowIfCancellationRequested();
            if(++checkedCount%256==0) progress?.Report($"Сверка файлов   {checkedCount:N0} / {entries.Length:N0}    •    {100*checkedCount/entries.Length}%");
            if(Derived(e,classic)) continue;
            var f=new FileInfo(Path.Combine(game,e.Name));
            known.Add(e.Name);
            if(classic && e.Name==Settings)
            {
                Assert(f.Exists && f.Length<64000,f.FullName);
                using var json=JsonDocument.Parse(File.ReadAllText(f.FullName));
                Assert(json.RootElement.TryGetProperty("animal_armor",out var armor) && armor.ValueKind==JsonValueKind.True &&
                    json.RootElement.TryGetProperty("combat_techniques_ex",out var moves) && moves.ValueKind==JsonValueKind.True,
                    e.Name+" (Animal Armor Slots, Special Combat Techniques)");
                continue;
            }
            Assert(f.Exists && (f.Length==e.Size || f.Length==e.Size2),e.Name);
            if(full || f.Extension.ToLowerInvariant() is ".dll" or ".exe" or ".mod" or ".base" or ".br" or ".json" or ".cfg" or ".mo" or ".translation" or ".txt" or ".bnk")
                Assert(e.Accept(f.Length,Guard.Hash(f.FullName)),e.Name);
        }
        progress?.Report($"Сверка файлов   {entries.Length:N0} / {entries.Length:N0}    •    100%");
        Pin(Turret,Hash(LocalFix.Turret()));
        if(classic)
        {
            Pin("RE_Kenshi.dll",ExtensionHash);
            Pin(Droid,"FF01D50A9054A31EEDB66561EFC6E52F4ECC423A0F74E23395E82E89C5ECCB3A");
            Pin("Plugins_x64.cfg",Hash(Encoding.ASCII.GetBytes(Plugins)));
            Pin(".viewer-re07",Hash("viewer-re07-v1"u8.ToArray()));
            byte[] order=File.ReadAllBytes(Path.Combine(game,@"data\mods.cfg"));
            Assert(order.SequenceEqual(Encoding.ASCII.GetBytes(Order)) || order.SequenceEqual(Encoding.ASCII.GetBytes(Order.Replace("\r\n","\n"))),"mods.cfg");
            string kep=Path.Combine(game,@"mods\KenshiExtensionPlugin\kep_core_settings.json");
            if(File.Exists(kep))
            {
                using var flags=JsonDocument.Parse(File.ReadAllText(kep));
                Assert(flags.RootElement.GetProperty("enable_kep").GetBoolean() && !flags.RootElement.GetProperty("enable_patch_system").GetBoolean(),kep);
            }
            var cfg=File.ReadAllLines(Path.Combine(game,"settings.cfg")).Select(x=>x.Split('=',2,StringSplitOptions.TrimEntries)).Where(p=>p.Length==2).ToArray();
            Assert(cfg.Where(x=>x[0].Equals("User save location",StringComparison.OrdinalIgnoreCase)).Select(x=>x[1]).SequenceEqual(["0"]),"User save location");
            foreach(var pair in cfg.Where(x=>x[0].Equals("continue",StringComparison.OrdinalIgnoreCase)))
                Assert(pair[1].IndexOfAny(Path.GetInvalidFileNameChars())<0 && !pair[1].EndsWith('.'),"continue");
            using var re=JsonDocument.Parse(File.ReadAllText(Path.Combine(game,"RE_Kenshi.ini")));
            Assert(!re.RootElement.GetProperty("IgnoreHash").GetBoolean(),"IgnoreHash");
            Assert(Directory.Exists(Path.Combine(root,"save")) && Directory.Exists(Path.Combine(root,@"profile-extra\save")),"save");
        }
        else
        {
            Assert(File.ReadAllLines(Path.Combine(game,"settings.cfg")).SequenceEqual(["language=ru_RU","steam_language=russian"]),"settings.cfg");
            using var audio=JsonDocument.Parse(File.ReadAllText(Path.Combine(game,"audio-input.json")));
            var asset=audio.RootElement.GetProperty("name").GetString();
            if(asset!=null)
            {
                Assert(asset is Sources.SteamName or Sources.GogName,"audio-input.json");
                Pin(asset,audio.RootElement.GetProperty("sha").GetString()??"");
            }
            Pin(Moves,Hash(LocalFix.Moves()));
            Pin(Layout,"3843CACA7026538D10A6F42F4F8D700F5FCBD98654D5EA756D6F0591FC7C9415");
            Pin("resources.cfg",ResourceHash);
            Assert(File.ReadAllText(Path.Combine(game,@"data\mods.cfg")).Length==0,"game/data/mods.cfg");
        }
        foreach(var f in Directory.EnumerateFiles(game,"*",SearchOption.AllDirectories))
        {
            string rel=Path.GetRelativePath(game,f);
            if(known.Contains(rel)) continue;
            if(Path.GetExtension(f).ToLowerInvariant() is ".mod" or ".dll" or ".exe" or ".asi" or ".br" or ".bnk" or ".mo" or ".translation" or ".bat" or ".cmd"
                || Path.GetFileName(f).Equals("meitou.po",StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).Equals("RE_Kenshi.json",StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).Equals("meitou.json",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Неизвестный файл в изолированной копии — "+rel);
        }
    }
}
