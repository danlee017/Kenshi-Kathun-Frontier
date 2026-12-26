using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Viewer;

internal enum ScreenMode { Window, Borderless, Exclusive }

// Read the installed client's schema, not the machine that built the launcher.
internal sealed class DisplaySettings
{
    const string SchemaHash="C1E8B212372814430A76BA6469EA34BFD26A9C4B1138EDC3ED9FECC448717AC2";
    readonly string home,file;
    readonly byte[] original;
    readonly JsonObject schema;
    internal readonly ScreenMode Mode;
    internal readonly int Fps,MaximumFps;
    internal readonly bool Sync;
    internal readonly string Size,Quality;
    internal readonly string[] Sizes,Qualities;

    static byte[] Read(string path)
    {
        using var stream=File.OpenRead(Guard.Local(path));
        Guard.SingleLink(stream.SafeFileHandle,path);
        if(stream.Length>16*1024*1024) throw new InvalidDataException("Слишком большой файл настроек.");
        var bytes=new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    internal DisplaySettings(Profiles profile)
    {
        Profiles.Idle();
        if(profile.Classic || !profile.Ready()) throw new IOException("Сначала установите Meitou.");
        home=Guard.Local(Path.Combine(profile.Root,@"Play\home"));
        file=Path.Combine(home,"meitou.user.json");
        original=Read(file);
        MeitouClient.ValidatePreferences(original,home);
        var doc=JsonNode.Parse(original)!.AsObject();
        var bytes=Read(Path.Combine(profile.Root,"Play",MeitouRelease.BinFolder,"settings-schema.json"));
        if(Convert.ToHexString(SHA256.HashData(bytes))!=SchemaHash)
            throw new InvalidDataException("Проверьте клиент. Схема настроек Meitou отличается от ожидаемой.");
        schema=JsonNode.Parse(bytes)!.AsObject();
        if((int?)schema["format"]!=1 || (int?)schema["settingsVersion"]!=(int?)doc["version"])
            throw new InvalidDataException("Версия настроек не совпадает с версией клиента.");
        var entries=schema["sections"]!.AsArray().SelectMany(s=>s!["settings"]!.AsArray())
            .Where(s=>!(bool)s!["graphics"]!).ToDictionary(s=>(string)s!["key"]!);
        bool Toggle(string name)=>(bool?)doc[name]??(int)entries[name]!["default"]!!=0;
        Mode=!Toggle("fullScreen")?ScreenMode.Window:Toggle("exclusiveFullScreen")?ScreenMode.Exclusive:ScreenMode.Borderless;
        Sync=Toggle("vSync");
        Fps=(int?)doc["fpsLimit"]??(int)entries["fpsLimit"]!["default"]!;
        MaximumFps=(int)entries["fpsLimit"]!["max"]!;
        Size=(string?)doc["resolution"]??"";
        Sizes=DisplayModes.Sizes((int?)doc["monitor"]??0);
        var presets=schema["presets"]!;
        Qualities=presets["names"]!.AsArray().Select(s=>(string)s!).ToArray();
        Quality=(string?)doc["graphicsPreset"]??(string)presets[doc["graphics"] is JsonObject g && g.Count>0?"custom":"default"]!;
    }

    void SetQuality(JsonObject doc,string name)
    {
        var presets=schema["presets"]!;
        doc["graphicsPreset"]=name;
        if(name==(string)presets["custom"]!) return;
        var values=presets["values"]!.AsArray();
        var tier=values.Single(t=>(string)t!["name"]! == name)!;
        bool faithful=(bool?)doc["faithfulLook"]==true;
        var target=(doc["graphics"]??=new JsonObject()).AsObject();
        var changes=tier[faithful?"faithful":"meitou"]!.AsObject();
        // Low disables a few switches which are implicit on higher tiers.
        if(!faithful)
            foreach(var key in values.SelectMany(t=>t!["meitou"]!.AsObject()).Select(x=>x.Key).Distinct())
                if(key.StartsWith("Meitou: ",StringComparison.Ordinal) && !changes.ContainsKey(key)) target[key]=1;
        foreach(var pair in changes) target[pair.Key]=pair.Value!.DeepClone();
        bool Holds(JsonNode c)
        {
            var value=(float?)target[(string)c["key"]!];
            bool matches=value==null || (Math.Abs(value.Value-(float)c["value"]!)<0.5f)!=((bool?)c["not"]??false);
            return matches && (c["and"] is not JsonNode next || Holds(next));
        }
        foreach(var row in tier["when"]!.AsArray())
            if(Holds(row!["when"]!)) target[(string)row["key"]!]=row["value"]!.DeepClone();
    }

    internal bool Save(ScreenMode mode,string size,int fps,bool sync,string quality)
    {
        Profiles.Idle();
        if(!Enum.IsDefined(mode) || fps<0 || fps>MaximumFps || (quality!=Quality && !Qualities.Contains(quality)))
            throw new InvalidDataException("Проверьте режим, лимит кадров и качество.");
        var doc=JsonNode.Parse(original)!.AsObject();
        if(mode!=Mode)
        {
            doc["fullScreen"]=mode!=ScreenMode.Window;
            if(mode!=ScreenMode.Window) doc["exclusiveFullScreen"]=mode==ScreenMode.Exclusive;
        }
        if(mode!=ScreenMode.Borderless && size!=Size)
        {
            if(size=="") doc.Remove("resolution");
            else if(Sizes.Contains(size)) doc["resolution"]=size;
            else throw new InvalidDataException("Выберите доступное разрешение.");
        }
        if(fps!=Fps) doc["fpsLimit"]=fps;
        if(sync!=Sync) doc["vSync"]=sync;
        if(quality!=Quality) SetQuality(doc,quality);
        if(JsonNode.DeepEquals(doc,JsonNode.Parse(original))) return false;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(doc,new JsonSerializerOptions{WriteIndented=true});
        MeitouClient.ValidatePreferences(bytes,home);
        var backups=Guard.Local(Path.Combine(home,"backups"));
        Directory.CreateDirectory(backups);
        string id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff");
        string temp=Guard.Local(Path.Combine(home,id+".tmp"));
        string backup=Guard.Local(Path.Combine(backups,id+".json"));
        if(File.Exists(backup)) throw new IOException("Резервная копия уже существует.");
        using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            stream.Write(bytes);
        try
        {
            if(!Read(file).AsSpan().SequenceEqual(original))
                throw new IOException("Настройки изменились. Закройте это окно и откройте его заново.");
            File.Replace(temp,file,backup);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
        return true;
    }

    // Called after the new client and its initial settings have been verified, before commit.
    internal static void Preserve(string root,string stage,CancellationToken cancel)
    {
        var home=Guard.Local(Path.Combine(root,@"Play\home"));
        var next=Guard.Local(Path.Combine(stage,@"Play\home"));
        var prefs=Path.Combine(home,"meitou.user.json");
        if(!File.Exists(prefs)) return;
        var bytes=Read(prefs);
        MeitouClient.ValidatePreferences(bytes,home);
        File.WriteAllBytes(Path.Combine(next,"meitou.user.json"),bytes);
        foreach(var name in new[]{"presets","backups"})
        {
            if(!Directory.Exists(Path.Combine(home,name))) continue;
            var dest=Directory.CreateDirectory(Guard.Local(Path.Combine(next,name)));
            Profiles.Transfer(Path.Combine(home,name),dest.FullName,cancel);
        }
    }
}

internal static class DisplayModes
{
    // DEVMODEW, offsets in bytes. No requests to change Windows display settings.
    [StructLayout(LayoutKind.Explicit,Size=220)]
    struct Mode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(168)] public int Bits;
        [FieldOffset(172)] public int Width;
        [FieldOffset(176)] public int Height;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Device
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string? adapter,int index,ref Device device,int flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string adapter,int index,ref Mode mode);

    internal static string[] Sizes(int monitor)
    {
        // GLFW puts the primary display first. The order of other displays can differ,
        // so only offer modes common to the attached displays when a secondary is selected.
        HashSet<(int w,int h)>? result=null;
        var d=new Device{Size=Marshal.SizeOf<Device>()};
        for(int i=0;EnumDisplayDevices(null,i,ref d,0);i++)
        {
            if((d.Flags&1)==0 || (d.Flags&8)!=0 || (monitor<=1 && (d.Flags&4)==0)) continue;
            var modes=new HashSet<(int,int)>();
            var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>()};
            for(int j=0;EnumDisplaySettings(d.Name,j,ref m);j++)
                if(m.Bits==32 && m.Width>0 && m.Height>0) modes.Add((m.Width,m.Height));
            if(result==null) result=modes;
            else result.IntersectWith(modes);
        }
        return (result??[]).OrderDescending().Select(s=>$"{s.w}x{s.h}").ToArray();
    }
}
