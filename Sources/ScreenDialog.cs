using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Viewer;

internal sealed partial class MainWindow
{
    // One session per open. DisplaySettings owns validation, schema and the on-disk backup.
    sealed class ScreenDialog : StackPanel
    {
        readonly DisplaySettings settings;
        readonly ComboBox mode=new(), size=new(), quality=new();
        readonly TextBlock hint=new(){Margin=new(0,5,0,6),FontSize=13};
        readonly TextBox limit=new(){MaxLength=3};
        readonly CheckBox sync=new(){Content="Вертикальная синхронизация",Margin=new(0,9,0,5)};

        static string Caption(string name)=>name switch{
            "Low"=>"Низкое","Medium"=>"Среднее","High"=>"Высокое","Ultra"=>"Ультра",
            "Extreme"=>"Экстремальное","Custom"=>"Свои параметры",_=>name};

        internal ScreenDialog(Profiles profile)
        {
            settings=new DisplaySettings(profile);
            void Field(string name,Control field,string id)
            {
                var title=new TextBlock{Text=name,FontSize=14,Width=188};
                AutomationProperties.SetName(field,name);
                AutomationProperties.SetAutomationId(field,id);
                Children.Add(new DockPanel{Margin=new(0,5,0,5),Children={title,field}});
            }
            mode.ItemsSource=new[]{"Окно","На весь экран без рамки","Полный экран (эксклюзивный)"};
            mode.SelectedIndex=(int)settings.Mode;
            Field("Режим экрана",mode,"Mode");
            size.Items.Add("Авто");
            foreach(var value in settings.Sizes) size.Items.Add(value);
            if(settings.Size!="" && !settings.Sizes.Contains(settings.Size)) size.Items.Add(settings.Size+"  •  сохранено");
            size.SelectedIndex=settings.Size==""?0:settings.Sizes.Contains(settings.Size)?size.Items.IndexOf(settings.Size):size.Items.Count-1;
            Field("Разрешение",size,"Resolution");
            hint.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
            Children.Add(hint);
            foreach(var key in settings.Qualities) quality.Items.Add(Caption(key));
            int current=Array.IndexOf(settings.Qualities,settings.Quality);
            quality.SelectedIndex=current>=0?current:quality.Items.Add("Оставить как в игре");
            Field("Качество графики",quality,"Quality");
            limit.Text=settings.Fps.ToString();
            Field($"Лимит FPS (0–{settings.MaximumFps})",limit,"FpsLimit");
            sync.IsChecked=settings.Sync;
            AutomationProperties.SetAutomationId(sync,"Sync");
            Children.Add(sync);
            var note=new TextBlock{Text="0 снимает ограничение кадров. При включённой синхронизации лимит FPS не действует. «Свои параметры» сохраняют настройки графики из игры.",FontSize=13,Margin=new(0,6,0,4)};
            note.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
            Children.Add(note);
            void Update()
            {
                size.IsEnabled=mode.SelectedIndex!=(int)ScreenMode.Borderless;
                hint.Text=size.IsEnabled?"«Авто» оставляет выбор разрешения игре.":"В режиме без рамки используется разрешение рабочего стола.";
                limit.IsEnabled=sync.IsChecked!=true;
            }
            Update();
            mode.SelectionChanged+=(_,_)=>Update();
            sync.Click+=(_,_)=>Update();
        }

        internal bool Save()
        {
            if(!int.TryParse(limit.Text,out int fps) || fps<0 || fps>settings.MaximumFps)
            {
                limit.Focus();
                limit.SelectAll();
                throw new ArgumentException($"Укажите целое число от 0 до {settings.MaximumFps}.");
            }
            string resolution=size.SelectedIndex==0?"":size.SelectedIndex>settings.Sizes.Length?
                settings.Size:settings.Sizes[size.SelectedIndex-1];
            string preset=quality.SelectedIndex>=settings.Qualities.Length?settings.Quality:settings.Qualities[quality.SelectedIndex];
            return settings.Save((ScreenMode)mode.SelectedIndex,resolution,fps,sync.IsChecked==true,preset);
        }
    }
}
