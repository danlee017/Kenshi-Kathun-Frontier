using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Viewer;

internal sealed class Profiles
{
    internal readonly string Work,Root,Backup;
    internal readonly bool Classic;
    internal bool Installed=>Directory.Exists(Root);
    readonly string App;
    string Name=>Classic?"ClassicRE07":"Reworked05";
    string Signature=>Content.Owner+" / "+Name;
    public Profiles(string app,bool classic)
    {
        if(classic) throw new NotSupportedException("Classic в разработке и пока недоступен. Выберите Meitou.");
        Classic=classic;
        App=Guard.Local(app);
        Work=Guard.Local(Path.Combine(App,"Viewer05","Workspace"));
        Backup=Guard.Local(Path.Combine(Work,"Backup"));
        Root=Guard.Local(Path.Combine(Work,classic?"Classic":"Meitou",Name));
        if(Root.Length>117 || classic && Root.Any(c=>c<32 || c>126))
            throw new InvalidDataException(@"Распакуйте в короткий путь, например D:\KSE. Для Classic нужны латинские буквы.");
    }
    internal bool Ready()
    {
        if(!Installed) return false;
        Own(Root);
        return true;
    }
    void Own(string path)
    {
        var marker=Guard.Local(Path.Combine(path,Content.Marker));
        if(!File.Exists(marker) || File.ReadAllText(marker)!=Signature) throw new InvalidDataException("Папка не принадлежит этой версии. Распакуйте в отдельный каталог.");
    }
    internal string[] History=>Directory.Exists(Backup)?Directory.EnumerateDirectories(Backup,Name+"-*").OrderDescending(StringComparer.Ordinal).ToArray():[];
    public string? Last=>History.FirstOrDefault();
    internal static void Idle()
    {
        foreach(string name in new[]{"RE_Kenshi","kenshi_x64","kenshi_GOG_x64","MeitouClient"})
            foreach(var p in Process.GetProcessesByName(name))
            {
                p.Dispose();
                throw new InvalidOperationException("Сначала закройте игру. Файлы запущенной игры не меняются.");
            }
    }
    internal string Archive()
    {
        Idle();
        Own(Root);
        Guard.PlainTree(Root);
        Directory.CreateDirectory(Guard.Local(Backup));
        var dest=Path.Combine(Backup,Name+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff"));
        Directory.Move(Root,dest);
        return dest;
    }
    internal void Restore(string? selected=null)
    {
        Idle();
        if(Installed) throw new IOException("Сначала уберите действующий профиль в резерв.");
        var backup=(selected==null?Last:History.SingleOrDefault(x=>x==selected)) ?? throw new IOException("Нет резервной копии.");
        Own(backup);
        Guard.PlainTree(backup);
        Directory.CreateDirectory(Guard.Local(Path.GetDirectoryName(Root)!));
        Directory.Move(backup,Root);
    }
    void Commit(string stage)
    {
        Idle();
        Own(stage);
        var parent=Guard.Local(Path.GetDirectoryName(Root)!);
        Directory.CreateDirectory(parent);
        string? previous=Installed?Archive():null;
        try { Directory.Move(stage,Root); }
        catch { if(previous!=null && !Installed) Restore(previous); throw; }
    }
    internal static void Transfer(string from,string to,CancellationToken cancel)
    {
        if(!Directory.Exists(from)) return;
        Guard.PlainTree(from);
        Guard.PlainTree(to);
        foreach(var dir in Directory.EnumerateDirectories(from,"*",SearchOption.AllDirectories))
        {
            cancel.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.Combine(to,Path.GetRelativePath(from,dir)));
        }
        foreach(var file in Directory.EnumerateFiles(from,"*",SearchOption.AllDirectories))
        {
            cancel.ThrowIfCancellationRequested();
            var dest=Path.Combine(to,Path.GetRelativePath(from,file));
            File.Copy(file,dest,false);
            if(Guard.Hash(file)!=Guard.Hash(dest)) throw new IOException("Не удалось сверить копию сохранения.");
        }
    }
    internal async Task Install(string game,string extension,InputOptions inputs,IProgress<string> progress,CancellationToken token,bool missingOnly=false,Func<bool>? confirmDownload=null)
    {
        token.ThrowIfCancellationRequested();
        Idle();
        progress.Report("Проверяю игру, зависимости и свободное место…");
        var extensionBytes=Classic?Content.ReadExtension(App,inputs.Module):null;
        var sources=Sources.Find(game,extension,Classic,inputs);
        progress.Report(sources.Platform+" • проверяю файлы "+(Classic?"Classic":"Meitou"));
        foreach(var mod in sources.Mods) progress.Report(mod.Key+"  —  "+mod.Value);
        if(Classic) progress.Report("RE07 проверена. Проверяю Steam 1.0.65 и библиотеки в "+sources.Extensions);
        foreach(var dir in sources.Mods.Values.Append(sources.Game).Append(sources.Extensions))
            if(Guard.Inside(Work,dir)||Guard.Inside(dir,Work)) throw new IOException("Распакуйте лаунчер отдельно от игры и её модов.");
        if(Installed) { Own(Root); Guard.PlainTree(Root); }
        using var archives=new ModArchives(sources,token);
        var resources=Content.Preflight(sources,Classic,archives);
        var missing=Installed?Content.Missing(Root,Classic):[];
        if(missingOnly && missing.Length==0) throw new IOException("Состав профиля изменился. Повторите проверку.");
        if(missing.Length==0 && new DriveInfo(Path.GetPathRoot(Work)!).AvailableFreeSpace<20L*1024*1024*1024)
            throw new IOException("Освободите 20 ГиБ под новую копию.");
        token.ThrowIfCancellationRequested();
        string stage=Guard.Local(Path.Combine(Work,".install-"+Guid.NewGuid().ToString("N")));
        if(Directory.Exists(stage)) throw new IOException("Временная папка уже существует.");
        Directory.CreateDirectory(stage);
        File.WriteAllText(Path.Combine(stage,Content.Marker),Signature);
        try
        {
            // A missing stock resource needs no second copy of the entire game. Never overwrite an existing file.
            if(missing.Length!=0)
            {
                progress.Report($"Проверяю недостающие файлы ({missing.Length})…");
                Content.CopyGame(sources,stage,Classic,archives,resources,extensionBytes,progress,token,missing);
                token.ThrowIfCancellationRequested();
                Idle();
                Own(Root);
                Guard.PlainTree(Root);
                foreach(var name in missing)
                {
                    var dest=Guard.Local(Path.Combine(Content.Game(Root,Classic),name));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Move(Path.Combine(Content.Game(stage,Classic),name),dest,false);
                }
                progress.Report("Недостающие файлы возвращены. Проверяю весь профиль…");
                Check(token,progress:progress);
                return;
            }
            if(!Classic)
            {
                var zip=MeitouRelease.Folder+".zip";
                var offline=Guard.Local(inputs.Client.Length==0?Path.Combine(App,"Downloads",zip):inputs.Client);
                if(inputs.Client.Length>0 && !File.Exists(offline)) throw new FileNotFoundException("Не найден выбранный архив Meitou — "+offline);
                var previous=Guard.Local(Path.Combine(Root,"Play",zip));
                string? cached=File.Exists(offline)?offline:File.Exists(previous) && Guard.Hash(previous)=="52E33D5CCEDDF39BBEF60448E243447342A03907C8CECFA45E174B453622D0ED"?previous:null;
                if(cached==null)
                {
                    if(inputs.Offline)
                        throw new FileNotFoundException(@"Автономно нужен оригинальный Downloads\"+zip+" рядом с Frontier Client.exe. Для загрузки с GitHub снимите «Без сети».");
                    token.ThrowIfCancellationRequested();
                    if(confirmDownload!=null && !confirmDownload()) throw new OperationCanceledException();
                    progress.Report("Загрузка с GitHub • VlcekM/MeitouClient v0.47.1 • "+zip);
                }
                else progress.Report("Локальный архив Meitou • "+cached);
                await MeitouClient.InstallAsync(stage,cached,progress,token).ConfigureAwait(false);
            }
            progress.Report("Копирую данные Kenshi и моды с проверкой SHA-256…");
            Content.CopyGame(sources,stage,Classic,archives,resources,extensionBytes,progress,token);
            if(!Classic) MeitouClient.InstallRussian(stage,progress,token);
            if(Installed)
            {
                progress.Report("Копирую сохранения этого профиля и сверяю SHA-256…");
                foreach(var sub in Classic?new[]{"save",@"profile-extra\save"}:new[]{@"Play\home\save"})
                    Transfer(Path.Combine(Root,sub),Path.Combine(stage,sub),token);
            }
            progress.Report("Проверяю порядок модов, изоляцию и итоговые файлы…");
            Content.Check(stage,Classic,token,progress:progress);
            if(!Classic)
            {
                progress.Report("Сверяю клиент Meitou 0.47.1, перевод RU2 и файлы профиля…");
                MeitouClient.Check(stage,token);
                // A continue slot belongs to the final home, never to the staging directory.
                if(Installed) DisplaySettings.Preserve(Root,stage,token);
            }
            token.ThrowIfCancellationRequested();
            File.WriteAllText(Path.Combine(stage,"installation.json"),JsonSerializer.Serialize(new{profile=Name,installedUtc=DateTime.UtcNow,
                manifest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Guard.Embedded("Content"))),
                selection=new Setup(game,extension,inputs),source=sources.Platform,audioFile=Classic?null:sources.AssetExe,offline=inputs.Offline,
                mods=Sources.Needs(Classic).Select(p=>new{p.Id,p.Name,reference=p.Revision,localZip=Sources.IsZip(sources.Mods[p.Folder])}),client=Classic?"Steam 1.0.65 + RE07":"0.47.1 Frontier RU2",
                module=Guard.Hash(Path.Combine(stage,Classic?"RE_Kenshi.dll":@"Play\"+MeitouRelease.BinFolder+@"\Meitou.Core.dll"))}));
            Commit(stage);
        }
        finally
        {
            if(Directory.Exists(stage) && Guard.Inside(stage,Work) && Path.GetDirectoryName(stage)==Work)
            {
                Own(stage);
                Guard.PlainTree(stage);
                Directory.Delete(stage,true);
            }
        }
    }
    internal Setup? Previous()
    {
        if(!Ready()) return null;
        string file=Guard.Local(Path.Combine(Root,"installation.json"));
        if(!File.Exists(file) || new FileInfo(file).Length>65536) return null;
        try
        {
            using var json=JsonDocument.Parse(File.ReadAllText(file));
            if(json.RootElement.TryGetProperty("selection",out var saved))
                return saved.Deserialize<Setup>();
        }
        catch(JsonException) { }
        return null;
    }
    internal void Check(CancellationToken token,bool full=true,IProgress<string>? progress=null)
    {
        Idle();
        Own(Root);
        Content.Check(Root,Classic,token,full,progress);
        if(!Classic)
        {
            progress?.Report("Проверяю Meitou 0.47.1, перевод RU2 и изоляцию сохранений…");
            MeitouClient.Check(Root,token);
        }
    }
    // RE07 appends to one log across restarts. A reused PID is insufficient.
    static bool KepStarted(string log,long offset,int pid,string root)
    {
        if(!File.Exists(log)) return false;
        try
        {
            using var stream=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
            if(stream.Length<=offset) return false;
            stream.Position=offset;
            using var reader=new StreamReader(stream);
            string prefix=$@"{pid} started {root}\mods\KenshiExtensionPlugin\";
            bool preload=false;
            while(reader.ReadLine() is { } line)
            {
                if(line==prefix+"kep-core-preload-x64.dll 324a5c2626a813c03d95a507f770f1dfc1aec62c5dde6b08cfb494e582f25a9a") preload=true;
                if(preload && line==prefix+@"plugin\KenshiExtensionPlugin.dll 74c028ae13c1d9584857e1f5c0945782c5c40989f9bbb4caa07541a1724c2e59") return true;
            }
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException) { return false; }
        return false;
    }

    // The pinned Steam 1.0.65 also returns 1 on menu exit without RE or mods.
    // Require both shutdown records from this session and keep the raw OS result.
    static bool MenuExit(string saveLog,string guiLog,long offset,DateTime started)
    {
        if(File.GetLastWriteTimeUtc(saveLog)<started || File.GetLastWriteTimeUtc(guiLog)<started) return false;
        using var stream=File.OpenRead(saveLog);
        if(stream.Length<=offset) return false;
        stream.Position=offset;
        using var reader=new StreamReader(stream);
        bool inSession=false,exited=false;
        while(reader.ReadLine() is { } line)
        {
            if(line.EndsWith("[Info] Session start.",StringComparison.Ordinal)) inSession=true;
            exited=inSession && line.EndsWith("[Info] Exit.",StringComparison.Ordinal);
        }
        return exited && File.ReadLines(guiLog).LastOrDefault()?.Contains("Gui successfully shutdown",StringComparison.Ordinal)==true;
    }

    internal int Play(IProgress<string> progress,CancellationToken token,Action starting)
    {
        progress.Report("Сверяю профиль перед запуском…");
        Check(token,false,progress);
        if(Classic && Process.GetProcessesByName("steam").Length==0)
            throw new IOException("Откройте Steam, войдите и снова нажмите «Играть».");
        token.ThrowIfCancellationRequested();
        var psi=Classic?new ProcessStartInfo(Path.Combine(Root,"RE_Kenshi.exe")){WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true}:MeitouClient.StartInfo(Root);
        psi.RedirectStandardOutput=psi.RedirectStandardError=!Classic;
        var session=Guard.Local(Path.Combine(Root,"Play","Sessions",Guid.NewGuid().ToString("N")));
        if(!Classic) Directory.CreateDirectory(session);
        using var output=Classic?null:new FileStream(Path.Combine(session,"out.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        using var errors=Classic?null:new FileStream(Path.Combine(session,"err.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        var saveLog=Classic?Guard.Local(Path.Combine(Root,"save.log")):"";
        var guiLog=Classic?Guard.Local(Path.Combine(Root,"MyGUI.log")):"";
        long offset=Classic && File.Exists(saveLog)?new FileInfo(saveLog).Length:0;
        var log=Classic?Guard.Local(Path.Combine(Root,"RE07.log")):"";
        long logOffset=Classic && File.Exists(log)?new FileInfo(log).Length:0;
        progress.Report("Журнал игры • "+(Classic?log:session));
        starting();
        token.ThrowIfCancellationRequested();
        using var proc=Process.Start(psi) ?? throw new IOException("Не удалось запустить игру.");
        var copyOut=Classic?Task.CompletedTask:proc.StandardOutput.BaseStream.CopyToAsync(output!);
        var copyErr=Classic?Task.CompletedTask:proc.StandardError.BaseStream.CopyToAsync(errors!);
        progress.Report($"Игра запущена   •   PID {proc.Id}. Закройте её через меню, чтобы вернуться.");
        bool active=false;
        while(!proc.WaitForExit(900))
        {
            if(Classic && !active && KepStarted(log,logOffset,proc.Id,Root))
            {
                active=true;
                progress.Report($"Classic   •   PID {proc.Id}   •   RE07 и KEP подключены.");
            }
        }
        if(Classic && !active) active=KepStarted(log,logOffset,proc.Id,Root);
        Task.WaitAll(copyOut,copyErr);
        bool menuExit=false;
        if(Classic && active && proc.ExitCode==1)
        {
            try { menuExit=MenuExit(saveLog,guiLog,offset,proc.StartTime.ToUniversalTime()); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException) { /* report original code below */ }
        }
        if(proc.ExitCode!=0 && !menuExit) throw new IOException($"Игра завершилась с кодом 0x{proc.ExitCode:X8}. Журнал — {(Classic?log:session)}");
        if(Classic && !active) throw new IOException("Нет подтверждения запуска KEP. См. RE07.log в профиле.");
        return proc.ExitCode;
    }
}
