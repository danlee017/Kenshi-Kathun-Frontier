using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Shape = System.Windows.Shapes.Path;

namespace Viewer;

internal sealed partial class MainWindow : Window
{
    readonly string app;
    readonly TextBox reZip=new(),client=new();
    readonly Dictionary<bool,Setup> drafts=[];
    readonly Dictionary<string,TextBox> manual=[];
    readonly Dictionary<string,FrameworkElement> modRows=[];
    FrameworkElement reRow=null!,clientRow=null!;
    string[] libraries=[];
    bool isClassic,loading,closing,running;
    CancellationTokenSource? op;
    Button? previous;
    Action? resolve;
    Brush Tone(string id)=>(Brush)FindResource(id);
    static Visibility ShowIf(bool value)=>value?Visibility.Visible:Visibility.Collapsed;

    internal MainWindow(string root)
    {
        app=Guard.Local(root);
        InitializeComponent();
        var area=SystemParameters.WorkArea;
        MinHeight=Math.Min(402,area.Height); MinWidth=Math.Min(770,area.Width);
        Width=Math.Min(area.Width,area.Width>=1800?1280:Width); Height=Math.Min(area.Height,area.Height>=990?831:Height);
        Fit(Width,Height);
        SizeChanged+=(_,e)=>Fit(e.NewSize.Width,e.NewSize.Height);
        StateChanged+=(_,_)=>{
            bool full=WindowState==WindowState.Maximized;
            frame.Margin=full?SystemParameters.WindowResizeBorderThickness:new Thickness(0);
            zoomIcon.Data=(Geometry)FindResource(full?"RestoreSize":"Maximize");
            zoom.ToolTip=full?"Восстановить размер":"Развернуть";
        };
        clientUpdate.Click+=(_,_)=>UpdateClient();
        Watch(game);
        pickGame.Click+=(_,_)=>Folder(game,"Папка Kenshi или data");
        detect.Click+=(_,_)=>AutoDetect();
        refresh.Click+=(_,_)=>{try { if(!Selection().Offline) libraries=Sources.Roots(); if(failed!=null) WatchWorkshop(null); Refresh(); } catch(Exception e){Set(e.Message,true);} };
        offline.Click+=(_,_)=>{ if(!Selection().Offline) libraries=Sources.Roots(); Refresh(); };
        workshopTimer.Tick+=(_,_)=>PollWorkshop();
        Closed+=(_,_)=>WatchWorkshop(null);
        MakeInputs();
        meitou.Click+=(_,_)=>Switch(false);
        classic.Click+=(_,_)=>Switch(true);
        files.Click+=(_,_)=>OpenSheet(paths,files);
        manage.Click+=(_,_)=>OpenSheet(maintenance,manage);
        about.Click+=(_,_)=>OpenSheet(credits,about);
        journal.Click+=(_,_)=>OpenSheet(events,journal,events);
        back.Click+=(_,_)=>CloseSheet();
        discard.Click+=(_,_)=>CloseSheet();
        done.Click+=(_,_)=>{
            if(graphics.Content is ScreenDialog screen)
            {
                try {
                    bool changed=screen.Save();
                    CloseSheet();
                    if(changed) Set(@"Настройки сохранены. Предыдущий файл — в Play\home\backups.");
                } catch(Exception e){panelHint.Foreground=Tone("Fault");panelHint.Text=e.Message;}
            }
            else CloseSheet();
        };
        fix.Click+=(_,_)=>resolve?.Invoke();
        play.Click+=(_,_)=>Run("play");
        install.Click+=(_,_)=>Run("install");
        repair.Click+=(_,_)=>Run("install");
        verify.Click+=(_,_)=>Run(isClassic && install.Visibility==Visibility.Visible?"check":"verify");
        reserve.Click+=(_,_)=>Run("archive");
        restore.Click+=(_,_)=>Run("restore");
        cancel.Click+=(_,_)=>{op?.Cancel();cancel.IsEnabled=false;Set("Отменяю операцию…");};
        display.Click+=(_,_)=>{
            if(op!=null || isClassic) return;
            try
            {
                graphics.Content=new ScreenDialog(new Profiles(app,false));
                OpenSheet(graphics,display);
            }
            catch(Exception e){Set(e.Message,true);}
        };
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape && overlay.IsVisible && Keyboard.FocusedElement is not ComboBox { IsDropDownOpen:true })
            {CloseSheet();e.Handled=true;}
        };
        Closing+=(_,e)=>{
            if(op==null)return;
            e.Cancel=true;
            if(running){Set("Сначала выйдите из игры через её меню.");return;}
            closing=true;op.Cancel();Set("Завершаю операцию перед выходом…");
        };
        Log(Brand.Name+"   /   "+Brand.Edition+"   •   "+Environment.Version);
        Log("Папка клиента  —  "+app);
        if(Environment.GetEnvironmentVariable("KSE_OFFLINE")!="1") libraries=Sources.Roots();
        Switch(false,true);
    }

    void Fit(double width,double height)
    {
        // Let the dashboard grow with a maximized desktop while keeping native window controls.
        double scale=Math.Clamp(Math.Min(width/1350,(height-46)/800),1,1.7);
        dashboard.LayoutTransform=scale>1?new ScaleTransform(scale,scale):Transform.Identity;
        width/=scale;
        height=46+(height-46)/scale;
        channel.Visibility=ShowIf(ActualWidth>=960);
        bool slim=width<976, low=height<660, tiny=height<550;
        topHeight.Height=new(low?41:46);
        footHeight.Height=new(low?44:54);
        double h=Math.Clamp(height-(tiny?390:low?411:475),tiny?70:low?102:164,Math.Min(355,width*.245));
        bannerHeight.Height=new(h);
        wordmark.Width=Math.Min(width*.345, Math.Min(400,(h-(h<145?19:62))*2.6));
        subtitle.Visibility=ShowIf(h>=145);
        subtitle.FontSize=slim?14:16;
        masthead.Margin=new(slim?24:40,0,0,0);
        work.Margin=new(slim?16:34,low?9:20,slim?18:36,low?9:20);
        aisle.Width=new(slim?15:30);
        footer.Margin=new(slim?10:28,0,slim?10:28,0);
        face.Margin=new(slim?15:23,low?12:22,slim?15:23,low?12:22);
        headline.FontSize=slim||low?22:27;
        status.FontSize=slim?14:15;
        work.MaxWidth=1440;
        work.MaxHeight=505;
        isolation.Visibility=ShowIf(!tiny);
        platform.Visibility=ShowIf(!tiny);
        pathLine.Margin=new(0,tiny?3:8,0,0);
        foreach(Button b in links.Children) FitMod(b,width,height);
        planet.Visibility=ShowIf(!tiny);
        pathLine.Height=low?36:43;
        recommended.Visibility=ShowIf(width>=990);
        meitouHint.Text=slim?"Перевод RU2. Без Steam.":"Перевод RU2. Запуск без Steam.";
        classicHint.Text=slim?"Steam  •  RE 0.3.5":"Steam  •  RE 0.3.5  •  RU2";
        events.Height=Math.Clamp((ActualHeight>0?ActualHeight:Height)-258,126,460);
        foreach(var b in new[]{meitou,classic}) b.Padding=low?new(10,6,9,7):new(14,11,13,12);
    }

    void MinimizeWindow(object sender,RoutedEventArgs e)=>SystemCommands.MinimizeWindow(this);
    void ZoomWindow(object sender,RoutedEventArgs e)
    {
        if(WindowState==WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    void CloseWindow(object sender,RoutedEventArgs e)=>Close();
    void Channel(object sender,RoutedEventArgs e)=>OpenLink(Brand.Channel);

    void OpenLink(string url)
    {
        try {Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception ex){
            if(overlay.IsVisible)panelHint.Text=ex.Message;
            else Set(ex.Message,true);
        }
    }

    void OpenSheet(FrameworkElement page,Button source,Control? focus=null)
    {
        if(op!=null && page!=events) return;
        previous=Keyboard.FocusedElement is Button trigger && trigger.IsVisible ? trigger : source;
        paths.Visibility=ShowIf(page==paths);
        maintenance.Visibility=ShowIf(page==maintenance);
        credits.Visibility=ShowIf(page==credits);
        events.Visibility=ShowIf(page==events);
        bool screen=page==graphics;
        graphics.Visibility=discard.Visibility=ShowIf(screen);
        done.Content=screen?"Сохранить":"Готово";
        AutomationProperties.SetAutomationId(done,screen?"SaveDisplay":"Done");
        AutomationProperties.SetAutomationId(back,"Back");
        panelHint.Foreground=Tone("Muted");
        panelTitle.Text=screen?"Экран и графика  /  Meitou":page==paths?"Файлы и пути":page==maintenance?"Управление профилем":page==events?"Журнал клиента":"О сборке";
        if(page==paths) Refresh();
        else if(page==events) panelHint.Text="За этот сеанс. Чтобы скопировать журнал, нажмите Ctrl+A, затем Ctrl+C.";
        else panelHint.Text=screen?"Настройки применятся при следующем запуске.":page==credits?Brand.Client+"   /   "+Brand.Edition:"Изменения профиля требуют подтверждения.";
        dashboard.IsEnabled=channel.IsEnabled=clientUpdate.IsEnabled=false;
        overlay.Visibility=Visibility.Visible;
        // Wait for WPF to lay out the newly visible fields and release the old focus.
        Dispatcher.InvokeAsync(() => {
            if(!page.IsVisible) return;
            var target=focus??back;
            if(focus==null)sheet.ScrollToTop();
            else target.BringIntoView();
            if(!target.Focus())back.Focus();
            if(page==events) events.ScrollToEnd();
        },System.Windows.Threading.DispatcherPriority.Loaded);
    }
    void CloseSheet()
    {
        if(overlay.Visibility!=Visibility.Visible)return;
        overlay.Visibility=Visibility.Collapsed;
        graphics.Content=null;
        dashboard.IsEnabled=channel.IsEnabled=clientUpdate.IsEnabled=true;
        if(previous?.IsVisible!=true || !previous.Focus())files.Focus();
    }

    InputOptions Selection()=>new(offline.IsChecked==true,
        manual.Where(pair=>Sources.Needs(isClassic).Any(p=>p.Folder==pair.Key)).ToDictionary(p=>p.Key,p=>p.Value.Text.Trim()),
        Path.Combine(app,"LocalMods"),isClassic?"":client.Text.Trim(),isClassic?reZip.Text.Trim():"");

    void Watch(TextBox input)
    {
        input.TextChanged+=(_,_)=>{
            if(!loading && op==null) Refresh();
        };
    }
    void Folder(TextBox input,string title)
    {
        var dialog=new OpenFolderDialog{Title=title,Multiselect=false};
        if(dialog.ShowDialog(this)==true)input.Text=dialog.FolderName;
    }
    void AutoDetect()
    {
        try
        {
            bool local=Selection().Offline;
            var found=Sources.Detect(local);
            if(!local)libraries=Sources.Roots();
            if(found.Length==0){Set("Поиск не нашёл Kenshi. Нажмите «Выбрать» и укажите папку с игрой.",true);return;}
            if(found.Length==1){game.Text=found[0];Refresh();return;}
            var menu=new ContextMenu{PlacementTarget=detect};
            foreach(var path in found)
            {
                var item=new MenuItem{Header=new TextBlock{Text=path}};
                item.Click+=(_,_)=>game.Text=path;
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        }
        catch(Exception error){Set(error.Message,true);}
    }

    FrameworkElement SourceLine(string label,string id,TextBox input,bool allowFolder,string? filter,string hint)
    {
        string suffix=id.StartsWith("Path",StringComparison.Ordinal)?id[4..]:id;
        var row=new DockPanel{Margin=new(0,4,0,4)};
        row.Children.Add(new TextBlock{Text=label,Width=194,FontSize=14,ToolTip=hint});
        void Add(string caption,string action,Action run)
        {
            var b=new Button{Content=caption,Margin=new(7,0,0,0),Padding=new(10,4,10,4),FontSize=13};
            AutomationProperties.SetAutomationId(b,action+suffix);
            AutomationProperties.SetName(b,label+" — "+caption);
            b.Click+=(_,_)=>run();
            DockPanel.SetDock(b,Dock.Right);
            row.Children.Add(b);
        }
        Add("Авто","Reset",input.Clear);
        if(filter!=null)Add(allowFolder?"ZIP":"Выбрать",allowFolder?"Zip":"Pick",()=>{
            var dialog=new OpenFileDialog{Title=label,Filter=filter,CheckFileExists=true};
            if(dialog.ShowDialog(this)==true)input.Text=dialog.FileName;
        });
        if(allowFolder)Add("Папка",filter==null?"Pick":"Folder",()=>Folder(input,label));
        input.ToolTip=hint;
        AutomationProperties.SetName(input,label);
        AutomationProperties.SetAutomationId(input,id);
        Watch(input);
        row.Children.Add(input);
        sources.Children.Add(row);
        return row;
    }
    void MakeInputs()
    {
        foreach(var p in Sources.Packages)
        {
            var input=new TextBox();
            manual.Add(p.Folder,input);
            modRows.Add(p.Folder,SourceLine(p.Name,"Path"+p.Id,input,true,"ZIP (*.zip)|*.zip",p.Folder+".mod"));
        }
        clientRow=SourceLine("MeitouClient 0.47.1","Client",client,false,"Meitou 0.47.1 (*.zip)|*.zip","Пусто — скачать с GitHub или взять ZIP из Downloads.");
        reRow=SourceLine("RE_Kenshi 0.3.5","ReArchive",reZip,false,"RE_Kenshi 0.3.5 loose (*.zip)|*.zip","Пусто — скачать с GitHub или взять "+ClassicRelease.ZipName+" из Downloads.");
    }
    void Switch(bool classicMode,bool first=false)
    {
        if(!first && classicMode==isClassic) return;
        loading=true;
        try
        {
            if(!first) drafts[isClassic]=new(game.Text.Trim(),Selection());
            isClassic=classicMode;
            if(!drafts.TryGetValue(isClassic,out var setup))
                setup=new Profiles(app,isClassic).Previous()??Setup.FromEnvironment(app,isClassic);
            if(setup is {Game:not null,Inputs:{ModPaths:not null}})
            {
                game.Text=setup.Game;
                reZip.Text=setup.Inputs.ReArchive??"";
                client.Text=setup.Inputs.Client??"";
                offline.IsChecked=setup.Inputs.Offline;
                foreach(var field in manual)
                    field.Value.Text=setup.Inputs.ModPaths.GetValueOrDefault(field.Key)??"";
            }
        }
        catch(Exception ex)
        {
            // An unsupported installation path can fail before the selection is drawn.
            loading=false;
            Refresh();
            install.IsEnabled=repair.IsEnabled=verify.IsEnabled=reserve.IsEnabled=restore.IsEnabled=play.IsEnabled=display.IsEnabled=false;
            Log(ex.Message);
            if(isClassic) Notice("Classic недоступен",ex.Message,"Warn","Выбрать Meitou  →",()=>Switch(false));
            else Set(ex.Message,true);
            return;
        }
        finally {loading=false;}
        Refresh();
        Log((isClassic?"Classic":"Meitou 0.47.1 + Frontier RU2")+"   •   "+headline.Text+". "+status.Text);
    }

    void Identity(Button button,System.Windows.Shapes.Ellipse ring,UIElement dot,bool selected,string name)
    {
        button.Tag=selected?"active":"";
        ring.Stroke=Tone(selected?"Mint":"Muted");
        dot.Visibility=ShowIf(selected);
        AutomationProperties.SetName(button,name+(selected?" — выбран":""));
    }
    static void FitMod(Button b,double width,double height)
    {
        b.Padding=width<940?new(6,3,6,3):new(10,4,10,4);
        b.MinHeight=height<550?28:33;
        b.Margin=new(0,2,width<940?4:7,3);
        if(b.Tag is string name && b.Content is StackPanel row && row.Children[1] is TextBlock title)
            title.Text=width<940?name.Replace("Project Kathun Reworked","Reworked"):name;
    }

    void ModLink(Package p,string? path,bool local,int index)
    {
        bool found=path!=null, zipped=found && Sources.IsZip(path!);
        bool kep=p.Folder=="KenshiExtensionPlugin";
        string label=kep?(path==ClassicRelease.KepUrl?"KEP · GitHub":"KEP"):p.Name;
        var line=new StackPanel{Orientation=Orientation.Horizontal};
        line.Children.Add(new Shape{Data=(Geometry)FindResource(found?"Tick":"Plus"),Stretch=Stretch.Uniform,
            Stroke=Tone(found?"Mint":"Warn"),Width=13,Height=13,VerticalAlignment=VerticalAlignment.Center,StrokeThickness=1.8});
        line.Children.Add(new TextBlock{Text=(zipped?"ZIP · ":"")+label,Margin=new(7,0,0,0)});
        if(!found && !local)
            line.Children.Add(new Shape{Data=(Geometry)FindResource("External"),Stretch=Stretch.Uniform,Stroke=Tone("Warn"),Width=10,Height=10,Margin=new(7,0,0,0),VerticalAlignment=VerticalAlignment.Center,StrokeThickness=1.4});
        var b=new Button{Content=line,FontWeight=FontWeights.Normal,FontSize=13,Margin=new(0,2,7,3),MinHeight=33,
            Padding=new(10,4,10,4),TabIndex=7+index,Foreground=Tone(found?"White":"Warn"),
            ToolTip=(path??"Нужен "+p.Folder+".mod")+"\n"+(local?"Выбрать локальные файлы":kep?"Версия 0.18.0-beta3 на GitHub":"Открыть страницу мода в Steam")};
        b.Tag=((TextBlock)line.Children[1]).Text;
        FitMod(b,ActualWidth>0?ActualWidth:Width,ActualHeight>0?ActualHeight:Height);
        AutomationProperties.SetAutomationId(b,"Mod"+p.Id);
        AutomationProperties.SetName(b,p.Name+(found?" найден. ":" не найден. ")+(local?"Указать файлы":kep?"Открыть GitHub":"Открыть Steam Workshop"));
        b.Click+=(_,_)=>{
            if(local) OpenSheet(paths,files,manual[p.Folder]);
            else OpenLink(kep?ClassicRelease.KepPage:Workshop.Page(p.Id));
        };
        links.Children.Add(b);
    }

    void Notice(string title,string text,string color="Mint",string? link=null,Action? action=null)
    {
        signal.Text=isClassic?"CLASSIC  /  RU2":"MEITOU  /  RU2";
        lamp.Fill=signal.Foreground=Tone(color);
        headline.Text=title;
        status.Text=text;
        status.Foreground=color=="Fault"?Tone("Fault"):Tone("White");
        fix.Content=link;
        resolve=action;
        fix.Visibility=ShowIf(action!=null);
        messages.ScrollToTop();
    }
    void Log(string line)
    {
        events.AppendText($"{DateTime.Now:HH:mm:ss}  {line}{Environment.NewLine}");
        if(events.IsVisible && events.SelectionLength==0) events.ScrollToEnd();
    }

    void Set(string line,bool error=false)
    {
        Log((error?"Ошибка • ":"")+line);
        if(error)
        {
            Notice("Проверьте файлы",line,"Fault","Файлы и пути  →",()=>OpenSheet(paths,files));
            panelHint.Text=line;
        }
        else {status.Text=line; messages.ScrollToTop();}
    }
    void Refresh()
    {
        if(loading) return;
        Identity(meitou,meitouRing,meitouDot,!isClassic,"Meitou, рекомендуется");
        Identity(classic,classicRing,classicDot,isClassic,"Classic, Frontier RU2 для Steam, RE_Kenshi 0.3.5 и KEP");
        clientRow.Visibility=ShowIf(!isClassic);
        reRow.Visibility=ShowIf(isClassic);
        modRows[Sources.Packages[^1].Folder].Visibility=ShowIf(isClassic);
        display.Visibility=play.Visibility=cancel.Visibility=history.Visibility=Visibility.Collapsed;
        install.Visibility=Visibility.Visible;
        install.IsEnabled=repair.IsEnabled=play.IsEnabled=display.IsEnabled=verify.IsEnabled=reserve.IsEnabled=restore.IsEnabled=false;
        placeholder.Visibility=ShowIf(string.IsNullOrWhiteSpace(game.Text));
        filesHint.Text="Пустое поле включает автопоиск. В папке или ZIP нужен файл .mod."+
            (isClassic?" Без сети укажите три мода, ZIP KEP 0.18.0-beta3 и RE_Kenshi 0.3.5 loose. Для игры нужен Steam.":" В режиме «Без сети» укажите и архив Meitou.");
        info.Text=isClassic?
            "Подходят Steam 1.0.65 и 1.0.68. RE_Kenshi 0.3.5 загрузим с GitHub. Для 1.0.68 подготовим совместимую копию 1.0.65. KEP 0.18.0-beta3 для новых диалогов берём с GitHub автора или из локального ZIP.":
            "Укажите только то, что не нашлось автоматически. Без сети лаунчер использует локальные файлы и не ищет моды в Steam.";
        links.Children.Clear();
        var inputs=Selection();
        try
        {
            var path=game.Text.Trim();
            bool valid=false;
            try {path=Sources.GameFolder(path);valid=true;}
            catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException or NotSupportedException) { }
            bool gog=valid && File.Exists(Path.Combine(path,Sources.GogName));
            bool hasExe=valid && File.Exists(Path.Combine(path,Sources.SteamName));
            bool layout=valid && File.Exists(Path.Combine(path,"resources.cfg")) && Directory.Exists(Path.Combine(path,"locale","ru_RU")) &&
                File.Exists(Path.Combine(path,@"locale\en_GB\LC_MESSAGES\main.pot"));
            bool compatible=!isClassic || (!gog && hasExe);
            platform.Text=!valid?@"Нужна папка Kenshi с файлом data\gamedata.base.":!layout?@"Нужны locale\ru_RU, en_GB с main.pot и resources.cfg.":
                !compatible?"Для этой папки выберите Meitou.":gog?"Найден EXE GOG. Совместимость с GOG не проверена.":
                hasExe?"Kenshi найдена. Исходная папка останется без изменений.":"Только данные Kenshi. Часть звуков может отсутствовать.";
            platform.Foreground=Tone(layout && compatible?"Muted":"Warn");
            pathTick.Visibility=ShowIf(layout && compatible);
            game.ToolTip=valid?path:platform.Text;
            var missing=new List<Package>();
            var packages=Sources.Needs(isClassic).ToArray();
            int i=0;
            foreach(var p in packages)
            {
                string? source=null;
                try {if(valid)source=Sources.FindMod(libraries,p,path,inputs);}
                catch(Exception e) when(e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException or NotSupportedException) { }
                if(source==null) missing.Add(p);
                ModLink(p,source,inputs.Offline || (!hasExe || gog) && p.Folder!="KenshiExtensionPlugin",i++);
            }
            modCount.Text=!valid?"":$"{packages.Length-missing.Count} из {packages.Length}"+(inputs.Offline?"  ·  без сети":"");
            var pfn=new Profiles(app,isClassic);
            bool ready=pfn.Ready();
            WatchWorkshop(!ready && layout && compatible ? Workshop.Scan(app,path,inputs,libraries):null);
            long space=new DriveInfo(Path.GetPathRoot(pfn.Work)!).AvailableFreeSpace;
            location.Text=pfn.Root;
            detail.Text=ready?$"Свободно {space>>30} ГиБ":$"Нужно 20 ГиБ   ·   Свободно {space>>30} ГиБ";
            detail.ToolTip=pfn.Root;
            play.Visibility=ShowIf(ready);
            install.Visibility=ShowIf(!ready);
            play.IsEnabled=verify.IsEnabled=reserve.IsEnabled=ready;
            verify.Content=isClassic && !ready?"Проверить источники":"Проверить";
            if(isClassic && !ready) verify.IsEnabled=true;
            display.Visibility=ShowIf(display.IsEnabled=ready && !isClassic);
            var saved=ready?Array.Empty<string>():pfn.History;
            copies.ItemsSource=saved;
            copies.SelectedIndex=saved.Length>0?0:-1;
            history.Visibility=ShowIf(restore.IsEnabled=saved.Length>0);
            backupHint.Text=ready?"«В резерв» перенесёт всю редакцию вместе с сохранениями. Вернуть копию можно, когда нет активного профиля.":
                saved.Length>0?"Выберите профиль, который хотите вернуть вместе с его сохранениями.":"Резервных копий этой редакции пока нет.";
            bool haveClient=isClassic || (inputs.Client.Length>0?File.Exists(inputs.Client):!inputs.Offline || File.Exists(Path.Combine(app,"Downloads",MeitouRelease.Folder+".zip")) ||
                (ready && File.Exists(Path.Combine(pfn.Root,"Play",MeitouRelease.Folder+".zip"))));
            string? problem=null;
            string title="Можно установить",link="Файлы и пути  →";
            Action resolveProblem=()=>OpenSheet(paths,files);
            if(!layout)
            {
                title=valid?"Неполная папка":"Выберите папку";
                problem=valid?@"Проверьте data, resources.cfg, locale\ru_RU и locale\en_GB\LC_MESSAGES\main.pot в установленной игре.":"Нажмите «Выбрать» и укажите установленную Kenshi или её каталог data.";
                link="Выбрать папку  →";resolveProblem=()=>Folder(game,"Папка Kenshi или data");
            }
            else if(!compatible)
            {
                title="Нужна Steam-версия";problem="Выберите Meitou для этой установки или укажите Steam-версию Kenshi.";
                link="Выбрать Meitou  →"; resolveProblem=()=>Switch(false);
            }
            else if(isClassic && !ready && ClassicProblem(inputs) is string issue)
            {
                title="Нужен официальный ZIP RE_Kenshi";
                problem=issue;
                link="Указать ZIP  →";resolveProblem=()=>OpenSheet(paths,files,reZip);
            }
            else if(space<20L*1024*1024*1024 && !ready)
            {
                title="Недостаточно места";problem="Освободите 20 ГиБ на диске с лаунчером и обновите список.";
                link="Обновить  →"; resolveProblem=Refresh;
            }
            else if(missing.Count>0)
            {
                title=missing.Count==1?"Нужен мод":"Нужны моды";
                if(watched is { Missing.Length:>0 })
                {
                    problem="Подпишитесь в Steam. Клиент сам найдёт и проверит загруженные моды. Свои ZIP можно указать в «Файлы и пути».";
                    link=Workshop.CollectionId==null?"Получить моды в Steam  →":"Открыть коллекцию Steam  →";
                    resolveProblem=GetMods;
                    modCount.Text+=$"  ·  жду Steam";
                }
                else
                {
                    problem=string.Join(", ",missing.Select(m=>m.Name))+". Укажите папки модов или ZIP.";
                    link="Указать файлы модов  →";resolveProblem=()=>OpenSheet(paths,files,manual[missing[0].Folder]);
                }
            }
            else if(watched!=null && verified==null)
            {
                title=failed==null?"Проверяю моды":"Проверьте загрузку";
                problem=failed==null?"Сверяю SHA-256 файлов трёх модов. Дождитесь окончания проверки.":failed+" Дождитесь Steam и нажмите «Обновить».";
                modCount.Text+=failed==null?"  ·  проверка":"  ·  не проверены";
                if(failed!=null){link="Проверить ещё раз  →";resolveProblem=()=>{WatchWorkshop(null);Refresh();};}
            }
            else if(!haveClient)
            {
                title="Нужен ZIP клиента";
                problem="Выберите архив MeitouClient 0.47.1. Для загрузки с GitHub нажмите «Авто» у клиента и снимите «Без сети».";
                link="Указать ZIP  →";resolveProblem=()=>OpenSheet(paths,files,client);
            }
            if(verified!=null && watched!=null) {
                modCount.Text+="  ·  SHA-256 ✓";
                modCount.ToolTip=verified;
            }
            else modCount.ToolTip=null;
            bool available=problem==null;
            install.IsEnabled=available && !ready;
            repair.IsEnabled=ready && available;
            if(events.Visibility!=Visibility.Visible)
                panelHint.Text=problem==null?"Пути выбраны. Содержимое проверим при установке.":
                    title is "Нужны моды" or "Нужен мод"?"Не найдены "+string.Join(", ",missing.Select(p=>p.Name)):title+".";
            diagnostic.Text=ready?"Проверка сверит файлы. Восстановление вернёт недостающие ресурсы или создаст новую копию."+
                (available?"":" Для восстановления нужны источники. "+problem):isClassic?
                "До установки можно сверить версию Steam, моды, русскую локаль и местный ZIP без копирования игры.":
                "Профиль ещё не установлен. Здесь можно будет проверить файлы, восстановить их и убрать профиль в резерв.";
            if(ready)
                Notice(isClassic?"Профиль Classic установлен":"Готово к игре",isClassic?"Войдите в Steam. Перед запуском проверим RE_Kenshi 0.3.5, KEP, перевод RU2 и отдельные папки сохранений.":"Meitou 0.47.1 с переводом RU2. Настройки экрана можно изменить до входа в игру.","Mint","Проверить файлы  →",()=>Run("verify"));
            else if(!available) Notice(title,problem!,"Warn",link,resolveProblem);
            else Notice(title,isClassic?"Установим RE_Kenshi 0.3.5, KEP 0.18.0-beta3 и RU2 в отдельную копию. Для Steam 1.0.68 применим средство совместимости автора RE.":
                inputs.Offline?"Проверим локальные файлы и установим Meitou 0.47.1 с переводом RU2 без подключения к сети.":
                inputs.Client.Length>0||File.Exists(Path.Combine(app,"Downloads",MeitouRelease.Folder+".zip"))?
                    "Проверим моды и установим Meitou 0.47.1 из местного ZIP. Перевод RU2 включится автоматически.":
                    "Проверим моды, запросим загрузку Meitou 0.47.1 с GitHub и установим перевод RU2 в отдельный профиль.");
            if(!ready && saved.Length>0)
                Notice("Есть резервная копия","Можно вернуть прежний профиль вместе с сохранениями или подготовить новый. "+problem,"Gold","К резервным копиям  →",()=>OpenSheet(maintenance,manage));
        }
        catch(Exception ex)
        {
            WatchWorkshop(null);
            install.IsEnabled=repair.IsEnabled=play.IsEnabled=display.IsEnabled=verify.IsEnabled=reserve.IsEnabled=restore.IsEnabled=false;
            Set(ex.Message,true);
        }
    }
    string? ClassicProblem(InputOptions inputs)
    {
        try
        {
            // Do the expensive checks off the UI thread during source verification or install.
            ClassicRelease.SelectArchive(app,inputs,false);
            return null;
        }
        catch(Exception ex) when(ex is InvalidDataException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    async void UpdateClient()
    {
        if(op!=null || overlay.IsVisible)return;
        var offlineMode=Selection().Offline || Environment.GetEnvironmentVariable("KSE_OFFLINE")=="1";
        op=new CancellationTokenSource();
        var token=op.Token;
        bool restart=false;
        form.IsEnabled=footer.IsEnabled=clientUpdate.IsEnabled=false;
        install.Visibility=play.Visibility=storage.Visibility=Visibility.Collapsed;
        busy.Visibility=cancel.Visibility=Visibility.Visible;
        busy.IsIndeterminate=cancel.IsEnabled=true;
        Notice("Обновление клиента","Проверяю версию…");
        try {
            restart=await ClientUpdate.Stage(app,offlineMode,(next,data)=>{
                string text=next.Number==Brand.Build?"":$"Доступен Frontier Client {Ticket.Label(next.Number)}. "+
                    (offlineMode?"Применить из Downloads":"Скачать с GitHub")+$" пакет размером {next.DeltaLength:N0} байт и перезапустить клиент?\n\n";
                if(data!=null) text+=$"Получить подписанный список совместимости №{data} для следующих установок?\n\n";
                return !token.IsCancellationRequested && MessageBox.Show(this,text+
                    "Игра, моды, настройки и сохранения останутся в прежних папках.",
                    Brand.Name,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
            },
                s=>Set(s),token);
        }
        catch(OperationCanceledException){Set("Проверка отменена.");}
        catch(Exception ex){Log(ex.ToString());Set(ex.Message,true);}
        finally {
            var message=status.Text;
            var tone=status.Foreground;
            op.Dispose();op=null;
            form.IsEnabled=footer.IsEnabled=clientUpdate.IsEnabled=true;
            busy.IsIndeterminate=false;
            busy.Visibility=cancel.Visibility=Visibility.Collapsed;
            storage.Visibility=Visibility.Visible;
            if(restart) Application.Current.Shutdown(Ticket.Restart);
            else if(closing) Close();
            else { Refresh();status.Text=message;status.Foreground=tone; }
        }
    }

    async void Run(string action)
    {
        if(op!=null) return;
        try
        {
            var p=new Profiles(app,isClassic);
            string? chosen=copies.SelectedItem as string;
            if(action=="archive" || action=="restore" || (action=="install" && p.Installed))
            {
                var question=action switch{
                    "archive"=>"Переместить профиль вместе с сохранениями в Viewer05\\Workspace\\Backup?",
                    "restore"=>"Вернуть копию "+Path.GetFileName(chosen)+" вместе с её сохранениями?",
                    _=>"Вернуть недостающие ресурсы? Если пропусков нет, создадим новую копию с сохранениями и совместимыми настройками. Предыдущая останется в Viewer05\\Workspace\\Backup."};
                if(MessageBox.Show(this,question,Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            }
            CloseSheet();
            op=new CancellationTokenSource();
            var token=op.Token;
            form.IsEnabled=footer.IsEnabled=clientUpdate.IsEnabled=false;
            install.Visibility=play.Visibility=storage.Visibility=Visibility.Collapsed;
            busy.Visibility=Visibility.Visible;busy.IsIndeterminate=true;
            bool interruptible=action is "install" or "check" or "verify" or "play";
            cancel.Visibility=interruptible?Visibility.Visible:Visibility.Collapsed;cancel.IsEnabled=true;
            string source=game.Text.Trim();
            Notice(action switch{"install"=>p.Installed?"Восстановление":"Установка","archive"=>"В резерв","restore"=>"Возврат копии","play"=>"Запуск игры",_=>"Проверка файлов"},"Проверяю файлы…");
            Log(headline.Text+"   •   "+p.Root);
            if(action=="install") Log("Источник Kenshi  —  "+source);
            int previousStep=-1;
            var progress=new Progress<string>(s=>{
                if(token.IsCancellationRequested || op?.Token!=token) return;
                int start=s.LastIndexOf(' ')+1;
                if(s.EndsWith('%') && int.TryParse(s.AsSpan(start,s.Length-1-start),out int percent) && percent is >=0 and <=100)
                {
                    busy.IsIndeterminate=false;
                    busy.Value=percent;
                    status.Text=s;
                    if(previousStep!=percent/10) Log(s);
                    previousStep=percent/10;
                }
                else {previousStep=-1;busy.IsIndeterminate=true;Set(s);}
            });

            var selectedInputs=Selection();
            int exitCode=0;
            await Task.Run(async ()=>{
                switch(action)
                {
                    case "install":await p.Install(source,selectedInputs,progress,token,confirmDownload:()=>Dispatcher.Invoke(()=>
                        !token.IsCancellationRequested && MessageBox.Show(this,
                            p.Classic?"Скачать недостающие архивы с GitHub авторов? RE_Kenshi 0.3.5 loose и KEP 0.18.0-beta3 для диалогов Reworked 124, до 23 МиБ.\n\nПроверим SHA-256. Для Steam 1.0.68 запустим средство совместимости из архива только на копии. Исходная Kenshi останется без изменений. Свой ZIP можно выбрать в «Файлы и пути».":
                            "Скачать Meitou 0.47.1 для Windows x64 с GitHub (VlcekM/MeitouClient, 124 МиБ)?\n\nПроверим SHA-256 и установим клиент в отдельную папку. Чтобы выбрать свой ZIP в «Файлы и пути», нажмите «Нет».",
                            Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes));break;
                    case "archive":p.Archive();break;
                    case "restore":p.Restore(chosen);break;
                    case "check":await p.Install(source,selectedInputs,progress,token,checkSources:true);break;
                    case "verify":p.Check(token,progress:progress);break;
                    case "play":
                        exitCode=p.Play(progress,token,()=>Dispatcher.Invoke(()=>{
                            token.ThrowIfCancellationRequested();
                            running=true;
                            headline.Text="Игра запущена";
                            busy.Visibility=Visibility.Collapsed;
                            cancel.Visibility=Visibility.Collapsed;
                        }));
                        break;
                }
            });
            Refresh();
            Set(action switch{"install"=>isClassic?"Готово. Для запуска нажмите «Играть».":"Готово. Откройте «Экран и графика» или нажмите «Играть».","archive"=>"Копия сохранена в Viewer05\\Workspace\\Backup. Выберите копию и нажмите «Вернуть».",
                "restore"=>"Профиль возвращён. Перед запуском проверим файлы.","check"=>"Основные зависимости Classic проверены. Остальные файлы сверим при копировании.","verify"=>"Файлы и пути проверены.","play"=>exitCode==1?"Classic • сеанс завершён, интерфейс закрыт. Код игры 0x00000001.":"Игра закрыта штатно.",_=>""});
        }
        catch(OperationCanceledException){Refresh();Set("Отменено. Можно повторить действие.");}
        catch(Exception ex)
        {
            Log(ex.ToString());
            Refresh();
            if(action is "verify" or "play" && play.IsEnabled)
                Notice("Проверьте файлы",ex.Message,"Fault","Управление профилем  →",()=>OpenSheet(maintenance,manage));
            else Set(ex.Message,true);
        }
        finally
        {
            running=false; busy.IsIndeterminate=false;
            busy.Visibility=cancel.Visibility=Visibility.Collapsed;
            storage.Visibility=Visibility.Visible;
            form.IsEnabled=footer.IsEnabled=clientUpdate.IsEnabled=true;
            op?.Dispose(); op=null;
            if(closing) Close();
        }
    }
    [STAThread] public static int Main(string[] args)
    {
        try
        {
            using var mutex=new Mutex(true,@"Local\KenshiStarWarsEdition_ViewerRC1",out var first);
            if(args.Length>0) Console.OutputEncoding=new System.Text.UTF8Encoding(false);
            if(args is ["--workshop"])
            {
                if(!first)return 1;
                string home=Guard.Local(Path.Combine(AppContext.BaseDirectory,".."));
                var setup=Setup.FromEnvironment(home,false);
                var selection=Workshop.Scan(home,Sources.GameFolder(setup.Game),setup.Inputs,
                    setup.Inputs.Offline?[]:Sources.Roots());
                if(selection==null){Console.WriteLine("Автопоиск Workshop не требуется.");return 0;}
                if(selection.Missing.Length!=0){Console.WriteLine(string.Join("\n",selection.Links));return 21;}
                Console.WriteLine(selection.Check(home,CancellationToken.None));
                return 0;
            }
            if(args is ["--update" or "--update-check"])
            {
                if(!first)return 1;
                return ClientUpdate.Stage(Guard.Local(Path.Combine(AppContext.BaseDirectory,"..")),
                    Environment.GetEnvironmentVariable("KSE_OFFLINE")=="1",
                    (next,data)=>{Console.WriteLine($"{Ticket.Label(next.Number)} • {next.DeltaLength} B • профиль {data}");return args[0]=="--update";},
                    Console.WriteLine,CancellationToken.None).GetAwaiter().GetResult()?Ticket.Restart:0;
            }
            if(args is ["--client-info"] or ["--probe",_])
            {
                if(!first || (args.Length==2 && args[1]!=Brand.Build.ToString())) return 2;
                var application=new Application();
                var window=new MainWindow(Path.Combine(AppContext.BaseDirectory,".."));
                if(window.clientUpdate.Content as string!="Обновить клиент") return 3;
                Console.WriteLine(Brand.Edition+" • "+window.clientUpdate.Content);
                window.Close();
                application.Shutdown();
                return 0;
            }
            if(args is [("--install" or "--verify" or "--repair" or "--check") and var action, ("classic" or "meitou") and var edition])
            {
                Console.OutputEncoding=new System.Text.UTF8Encoding(false);
                if(action=="--check" && edition!="classic") return 2;
                if(!first){Console.Error.WriteLine("Лаунчер уже открыт.");return 1;}
                return Setup.Run(Guard.Local(Path.Combine(AppContext.BaseDirectory,"..")),action[2..],edition=="classic");
            }
            if(args.Length>0) return 2;
            if(!first){MessageBox.Show("Лаунчер уже открыт.");return 1;}
            return new Application().Run(new MainWindow(Path.Combine(AppContext.BaseDirectory,"..")));
        }
        catch(Exception ex)
        {
            if(args.Length>0) Console.Error.WriteLine(ex.Message);
            else MessageBox.Show(ex.Message,Brand.Name);
            return 1;
        }
    }
}
