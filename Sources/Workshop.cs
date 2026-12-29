// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Windows;

namespace Viewer;

internal sealed record Workshop(string Key,Package[] Missing,Sources Source)
{
    // Only set this after reviewing the public collection and its exact three IDs.
    internal static readonly string? CollectionId="3865838831";
    internal static string Page(string id)=>"https://steamcommunity.com/sharedfiles/filedetails/?id="+id;
    internal string[] Links=>CollectionId==null?Missing.Select(p=>Page(p.Id)).ToArray():[Page(CollectionId)];

    internal static Workshop? Scan(string app,string game,InputOptions inputs,string[] roots)
    {
        if(inputs.Offline || !File.Exists(Path.Combine(game,Sources.SteamName)) ||
            File.Exists(Path.Combine(game,Sources.GogName))) return null;
        var mods=new Dictionary<string,string>();
        var missing=new List<Package>();
        var stamp=new List<string>{game};
        bool workshop=false;
        void Observe(string path)
        {
            var file=new FileInfo(Guard.Local(path));
            stamp.Add(file.Exists?$"{file.FullName}|{file.Length}|{file.LastWriteTimeUtc.Ticks}":file.FullName+"|missing");
        }
        foreach(var p in Sources.Needs(false))
        {
            string? found=Sources.FindMod(roots,p,game,inputs);
            if(found==null)
            {
                if(!string.IsNullOrWhiteSpace(inputs.ModPaths.GetValueOrDefault(p.Folder))) return null;
                missing.Add(p);
                stamp.Add(p.Id);
                continue;
            }
            mods.Add(p.Folder,found);
            foreach(string root in roots)
            {
                if(!string.Equals(found,Path.Combine(root,"workshop","content","233860",p.Id),StringComparison.OrdinalIgnoreCase)) continue;
                workshop=true;
                Observe(Path.Combine(root,"workshop","appworkshop_233860.acf"));
                break;
            }
            Observe(Sources.IsZip(found)?found:Path.Combine(found,p.Folder+".mod"));
        }
        if(!workshop && missing.Count==0)return null;
        Observe(Path.Combine(app,"Downloads","Frontier.fcp"));
        Observe(Path.Combine(app,"Viewer05","Workspace","accepted.fcp"));
        return new(string.Join("\n",stamp),missing.ToArray(),new(game,mods,null,"Steam"));
    }
    internal string Check(string app,CancellationToken cancel)
    {
        if(Missing.Length!=0) throw new InvalidDataException("Steam ещё загружает моды.");
        var plan=Compatibility.Select(app,Path.Combine(app,"Viewer05","Workspace"));
        int count=Content.VerifyWorkshop(Source,plan,cancel);
        return (plan==null?"Встроенный комплект":$"Подписанный комплект №{plan.Version}")+$" • сверено файлов: {count:N0}.";
    }
}

internal sealed partial class MainWindow
{
    readonly System.Windows.Threading.DispatcherTimer workshopTimer=new(){Interval=TimeSpan.FromSeconds(4)};
    Workshop? watched;
    CancellationTokenSource? checking;
    string? verified,failed;

    void WatchWorkshop(Workshop? next)
    {
        if(next==null) workshopTimer.Stop();
        else workshopTimer.Start();
        if(next?.Key==watched?.Key) return;
        checking?.Cancel();
        watched=next;
        verified=failed=null;
        if(next!=null && next.Missing.Length==0) VerifyDownloaded(next);
    }
    void PollWorkshop()
    {
        if(watched==null || op!=null || loading || closing || overlay.IsVisible || !IsVisible)return;
        try {
            var inputs=Selection();
            if(inputs.Offline){WatchWorkshop(null);return;}
            libraries=Sources.Roots();
            var latest=Workshop.Scan(app,watched.Source.Game,inputs,libraries);
            if(latest?.Key!=watched.Key) Refresh();
        } catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException) {
            // Steam may be renaming files. Re-evaluate the selection on the next tick.
        }
    }
    async void VerifyDownloaded(Workshop next)
    {
        using var request=new CancellationTokenSource();
        checking=request;
        try {
            var text=await Task.Run(()=>next.Check(app,request.Token),request.Token);
            if(request.IsCancellationRequested)return;
            verified=text;
            Log(text);
        } catch(OperationCanceledException) { return; }
        catch(Exception ex) {
            if(request.IsCancellationRequested)return;
            failed=ex.Message;
            Log("Workshop • "+ex.Message);
        }
        finally {
            if(checking==request) checking=null;
        }
        if(!closing && op==null) Refresh();
    }
    void GetMods()
    {
        if(watched==null || Selection().Offline || op!=null)return;
        Workshop? next;
        try {
            libraries=Sources.Roots();
            next=Workshop.Scan(app,watched.Source.Game,Selection(),libraries);
        } catch(Exception e) { Set(e.Message,true);return; }
        if(next==null || next.Key!=watched.Key || next.Missing.Length==0){Refresh();return;}
        string action=Workshop.CollectionId==null
            ?"Открыть страницы недостающих модов? На каждой нажмите «Подписаться»."
            :"Открыть коллекцию? В Steam выберите «Подписаться на все» → «Добавить к существующим». Не заменяйте подписки.";
        var prompt=action+"\n\n"+string.Join("\n",next.Missing.Select(p=>"• "+p.Name))+
            "\n\nПодписку подтверждаете вы в Steam. Клиент обнаружит загрузку и сверит файлы. В основной Kenshi включать моды не нужно.";
        if(MessageBox.Show(this,prompt,"Мастерская Steam",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        foreach(var url in next.Links) OpenLink(url);
    }
}
