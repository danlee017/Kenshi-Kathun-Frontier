// Windows .NET Framework bootstrap. No .NET Desktop 10, installer or console required to open this window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

[assembly: AssemblyTitle("Frontier Client")]
[assembly: AssemblyProduct("Kenshi: Kathun Frontier")]
[assembly: AssemblyCompany("Dantos50")]
[assembly: AssemblyVersion("0.7.0.14")]
[assembly: AssemblyInformationalVersion("0.7.0-rc.14")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

internal static partial class Prepare
{
    const string Version = "10.0.16";
    const string TreeHash = "b3ec4cda549da81295ff82f2630c476f6552b89ed64e5f7eaf11dec54ac457aa";
    static readonly string App = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Root = Path.Combine(App, "Runtime-" + Version);
    static string Launcher = Path.Combine(App, "Launcher", "KenshiViewer.exe");
    static readonly CancellationTokenSource Stop = new CancellationTokenSource();
    static Action<string,int> Report = (text, percent) => { if (text.Length != 0) Console.WriteLine(text); };
    static string Hex(byte[] data) => BitConverter.ToString(data).Replace("-", "").ToLowerInvariant();

    static void Plain(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Ссылка в пути • " + path);
    }

    static void CheckPackage()
    {
        Report("Проверяю SHA-256 комплекта • " + App, 0);
        if (!Environment.Is64BitOperatingSystem || App.StartsWith(@"\\") ||
            new DriveInfo(Path.GetPathRoot(App)).DriveType != DriveType.Fixed)
            throw new IOException("Нужны Windows x64 и локальный диск.");
        for (var d = new DirectoryInfo(App); d != null; d = d.Parent) Plain(d.FullName);
        var index = Path.Combine(App, "SHA256SUMS.txt");
        Plain(index);
        var entries = File.ReadAllLines(index);
        var required = new HashSet<string>(StringComparer.Ordinal)
        {
            "Frontier Client.exe", "README.md", "MANIFEST.json", "LICENSE", "NOTICES.md", "С чего начать.txt",
            "Sources/ClientUpdate.cs", "Sources/Bootstrap/Ticket.cs", "Sources/Bootstrap/Activate.cs", "Sources/Bootstrap/ClientIssuer.cs",
            "Sources/Workshop.cs", "Sources/Compatibility.cs", "Sources/Issuer.cs", "Sources/FrontierProfile/SignedProfile.h", "Sources/FrontierProfile/Issuer.h",
            "Sources/Content.tsv", "Sources/MeitouSource/LICENSE", "Sources/MeitouSource/SHA256SUMS.txt",
            "Sources/ClassicRussian.cs", "Sources/ClassicInterface.cs", "Sources/ClassicRelease.cs",
            "Sources/FrontierProfile/FrontierProfile.cpp", "Sources/FrontierProfile/ProfileRoot.h",
            "Sources/FrontierProfile/KenshiLib.def", "Sources/FrontierProfile/Build.ps1",
            "Sources/Bootstrap/Prepare.cs", "Sources/Setup.cs", "Sources/MainWindow.xaml", "Sources/Theme.xaml",
            "Sources/Assets/Frontier.ico", "Sources/Assets/Mark.png", "Sources/Assets/Frontier.png"
        };
        var pinned = new Dictionary<string,string>(StringComparer.Ordinal);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Launcher.sha256"))
        using (var reader = new StreamReader(stream))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                pinned.Add(line.Substring(66), line.Substring(0,64));
                Pins.Add(Path.GetFileName(line.Substring(66)),line.Substring(0,64).ToLowerInvariant());
                required.Add(line.Substring(66));
            }
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var sha = SHA256.Create())
        foreach (var line in entries)
        {
            Stop.Token.ThrowIfCancellationRequested();
            if (line.Length <= 66 || line.Substring(64,2) != "  ") throw new IOException("Повреждён SHA256SUMS.txt.");
            var name = line.Substring(66);
            if (name.Contains("\\") || name.Contains(":") ||
                name.Split('/').Any(s => s.Length == 0 || s.EndsWith(".") || s.EndsWith(" ")) ||
                !(name.StartsWith("Sources/", StringComparison.Ordinal) || pinned.ContainsKey(name) || required.Contains(name)) ||
                !names.Add(name))
                throw new IOException("Неожиданная запись в SHA256SUMS.txt • " + name);
            required.Remove(name);
            var file = Path.GetFullPath(Path.Combine(App, name));
            if (!file.StartsWith(App, StringComparison.OrdinalIgnoreCase)) throw new IOException("Недопустимый путь • " + name);
            for (var d = Directory.GetParent(file); d != null && directories.Add(d.FullName); d = d.Parent) Plain(d.FullName);
            Plain(file);
            using (var stream = File.OpenRead(file))
            {
                var hash = Hex(sha.ComputeHash(stream));
                string pin;
                if (!hash.Equals(line.Substring(0,64), StringComparison.OrdinalIgnoreCase) ||
                    (pinned.TryGetValue(name, out pin) && !hash.Equals(pin, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("SHA-256 не совпадает • " + name);
            }
            if (names.Count % 50 == 0) Report("", names.Count * 100 / entries.Length);
        }
        if (required.Count != 0) throw new IOException("Нет в списке файлов • " + required.First());
        foreach (var path in Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(Launcher)))
            if (!pinned.ContainsKey("Launcher/" + Path.GetFileName(path)))
                throw new IOException("Лишний файл или каталог в Launcher • " + Path.GetFileName(path));
        Report("SHA-256 совпал для всех файлов • " + names.Count, 100);
    }

    static void Index(string path, string root, SortedDictionary<string,string> files)
    {
        Plain(path);
        foreach (var dir in Directory.EnumerateDirectories(path)) Index(dir, root, files);
        foreach (var file in Directory.EnumerateFiles(path))
        {
            Stop.Token.ThrowIfCancellationRequested();
            Plain(file);
            using (var stream = File.OpenRead(file))
            using (var sha = SHA256.Create())
                files.Add(file.Substring(root.Length + 1).Replace('\\','/'), Hex(sha.ComputeHash(stream)));
            if (files.Count % 20 == 0) Report("", Math.Min(100,files.Count * 100 / 480));
        }
    }

    static void Verify(string root)
    {
        Report("Проверяю 480 файлов .NET Desktop " + Version + " x64…", 0);
        var files = new SortedDictionary<string,string>(StringComparer.Ordinal);
        Index(root, root, files);
        var text = new StringBuilder();
        foreach (var f in files) text.Append(f.Value).Append("  ").Append(f.Key).Append('\n');
        using (var sha = SHA256.Create())
            if (files.Count != 480 || Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))) != TreeHash)
                throw new IOException("Среда отличается от эталона Microsoft. Закройте клиент, переименуйте папку " + root + " и повторите.");
        Report("Файлы локальной среды проверены.", 100);
    }

    // Inspect shared framework files without running dotnet.exe or searching PATH.
    static bool HasFramework(string root, string folder, string file)
    {
        var path = Path.Combine(root, folder);
        return Directory.Exists(path) && Directory.EnumerateDirectories(path, "10.0.*").Any(d =>
            System.Version.TryParse(Path.GetFileName(d), out var v) && v.Major == 10 && v.Minor == 0 &&
            File.Exists(Path.Combine(d, file)));
    }

    static string FindRuntime()
    {
        Report("Ищу .NET Desktop 10 x64…", -1);
        var configured = Environment.GetEnvironmentVariable("DOTNET_ROOT_X64");
        var system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");
        foreach (var dir in new[] { configured, system })
        {
            if (string.IsNullOrWhiteSpace(dir) || !Path.IsPathRooted(dir) || dir.StartsWith(@"\\") ||
                !File.Exists(Path.Combine(dir,"dotnet.exe"))) continue;
            var path = Path.GetFullPath(dir).TrimEnd('\\');
            if (path.Equals(Root, StringComparison.OrdinalIgnoreCase)) continue;
            if (HasFramework(path, @"shared\Microsoft.WindowsDesktop.App", "PresentationFramework.dll") &&
                HasFramework(path, @"shared\Microsoft.NETCore.App", "System.Private.CoreLib.dll") &&
                HasFramework(path, @"host\fxr", "hostfxr.dll"))
            {
                if (Path.GetFileName(path).Equals("Runtime-" + Version, StringComparison.OrdinalIgnoreCase)) Verify(path);
                Report(".NET Desktop 10 x64 • " + path, 100);
                return path;
            }
        }
        if (Directory.Exists(Root)) { Verify(Root); return Root; }
        Report(".NET Desktop 10 x64 не найдена.", 0);
        return null;
    }

    sealed class Archive
    {
        internal readonly string Url, Pin, Name, Local;
        internal readonly int Size;
        internal bool Available => File.Exists(Local);
        internal Archive(string path, int size, string pin)
        {
            Url = "https://builds.dotnet.microsoft.com/dotnet/" + path;
            Name = Path.GetFileName(Url);
            Local = Path.Combine(App, "Downloads", Name);
            Size = size;
            Pin = pin;
        }
    }

    static readonly Archive[] Runtime =
    {
        new Archive("Runtime/10.0.16/dotnet-runtime-10.0.16-win-x64.zip", 36983775,
            "49d59abed15d08c1369a9b8b4441dc472ef95a915d38c0c1090d0b2d6b5fa9e430cf4e6a410629afeab54dac4b3b0d102ebcdc07ae3930f5954dcf8fe0c30858"),
        new Archive("WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.zip", 39173088,
            "081637c3a6da892d79d44b7590bbfb5d773788999b91b56dc3a944bc292f5c52a158861b3d71f685037702604aec89e48b2d938407d44b582eb80513de361a76")
    };

    static void Fetch(string stage, Archive archive, bool download, List<string> made)
    {
        Stop.Token.ThrowIfCancellationRequested();
        using (var data = new MemoryStream(archive.Size))
        {
            if (!download)
            {
                Report("Читаю • " + archive.Local, 0);
                Plain(Path.GetDirectoryName(archive.Local));
                Plain(archive.Local);
                using (var source = File.OpenRead(archive.Local))
                {
                    if (source.Length != archive.Size) throw new IOException("Неверный размер • " + archive.Local);
                    source.CopyTo(data);
                }
            }
            else
            {
                Report("Загружаю • " + archive.Url, 0);
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create(archive.Url);
                request.Timeout = 30000;
                request.ReadWriteTimeout = 30000;
                request.AllowAutoRedirect = false;
                using (Stop.Token.Register(request.Abort))
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var input = response.GetResponseStream())
                {
                    if (response.StatusCode != HttpStatusCode.OK) throw new IOException("Microsoft вернул " + (int)response.StatusCode);
                    byte[] buf = new byte[131072];
                    int n, last = -1;
                    var end = DateTime.UtcNow.AddMinutes(6);
                    while ((n = input.Read(buf, 0, buf.Length)) > 0)
                    {
                        Stop.Token.ThrowIfCancellationRequested();
                        if (DateTime.UtcNow > end || n + data.Length > archive.Size)
                            throw new IOException("Проверьте размер и доступность архива • " + archive.Name);
                        data.Write(buf, 0, n);
                        int pct = (int)(data.Length * 100 / archive.Size);
                        if (pct > last) { last = pct; Report("", pct); }
                    }
                }
            }
            data.Position = 0;
            using (var sha = SHA512.Create())
                if (data.Length != archive.Size || Hex(sha.ComputeHash(data)) != archive.Pin)
                    throw new IOException("Ошибка SHA-512 • " + archive.Name);
            Report("SHA-512 совпал. Распаковываю • " + archive.Name, 0);
            data.Position = 0;
            using (var zip = new ZipArchive(data, ZipArchiveMode.Read))
            {
                int count = 0;
                foreach (var entry in zip.Entries)
                {
                    Stop.Token.ThrowIfCancellationRequested();
                    string dest = Path.GetFullPath(Path.Combine(stage, entry.FullName));
                    if (!dest.StartsWith(stage + @"\",StringComparison.Ordinal) || entry.FullName.Contains(":"))
                        throw new IOException(archive.Name);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using (var input = entry.Open())
                    using (var output = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    { made.Add(dest); input.CopyTo(output); }
                    if (++count % 20 == 0) Report("", count * 100 / zip.Entries.Count);
                }
            }
        }
    }

    static void Install(Archive[] downloads)
    {
        Stop.Token.ThrowIfCancellationRequested();
        string stage = Path.Combine(App, ".runtime-" + Guid.NewGuid().ToString("N"));
        if (Directory.Exists(stage)) throw new IOException(stage);
        var made = new List<string>();
        Directory.CreateDirectory(stage);
        try
        {
            foreach (var item in Runtime) Fetch(stage, item, downloads.Contains(item), made);
            Verify(stage);
            Stop.Token.ThrowIfCancellationRequested();
            Directory.Move(stage, Root);
            Report(".NET Desktop готова • " + Root, 100);
        }
        finally
        {
            // Remove only our staged files and empty ancestors inside this unique directory.
            if (Directory.Exists(stage))
            {
                Plain(stage);
                var parents = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { stage };
                foreach (var file in made)
                {
                    for (var d = Directory.GetParent(file); d != null && d.FullName != stage; d = d.Parent)
                    {
                        Plain(d.FullName);
                        parents.Add(d.FullName);
                    }
                    File.Delete(file);
                }
                foreach (var dir in parents.OrderByDescending(path => path.Length))
                    if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
        }
    }

    static int RunClient(string runtime, string arguments)
    {
        var info = new ProcessStartInfo(Launcher, arguments)
        {
            WorkingDirectory = App, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = arguments.Length != 0, RedirectStandardError = arguments.Length != 0
        };
        info.EnvironmentVariables["FRONTIER_SESSION"]=Session;
        info.EnvironmentVariables["DOTNET_ROOT_X64"] = runtime;
        info.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.EnvironmentVariables["DOTNET_NOLOGO"] = "1";
        using (var client = Process.Start(info))
        {
            if (arguments.Length == 0)
            {
                client.WaitForExit();
                if(client.ExitCode!=0 && client.ExitCode!=Ticket.Restart)
                    throw new IOException("Клиент завершился с кодом "+client.ExitCode);
                return client.ExitCode;
            }
            var output = client.StandardOutput.BaseStream.CopyToAsync(Console.OpenStandardOutput());
            var errors = client.StandardError.BaseStream.CopyToAsync(Console.OpenStandardError());
            if(arguments.StartsWith("--probe ") && !client.WaitForExit(30000))
            {
                client.Kill();
                client.WaitForExit();
                throw new TimeoutException("Время самопроверки истекло.");
            }
            client.WaitForExit();
            Task.WaitAll(output, errors);
            return client.ExitCode;
        }
    }

    static int Command(string[] args)
    {
        var utf8 = new UTF8Encoding(false);
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });
        if (args.Length != 1) return 2;
        var mode = args[0].ToLowerInvariant();
        string command = null;
        foreach (var action in new[] { "install", "verify", "repair" })
        foreach (var edition in new[] { "classic", "meitou" })
            if (mode == "/" + action + "-" + edition) command = "--" + action + " " + edition;
        if (mode == "/check-classic") command = "--check classic";
        if(mode=="/update" || mode=="/update-check" || mode=="/client-info" || mode=="/workshop") command="--"+mode.Substring(1);
        if (command == null && mode != "/check" && mode != "/runtime") return 2;
        try { CheckPackage(); }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 10; }
        try
        {
            if (mode == "/runtime")
            {
                if (Directory.Exists(Root)) Verify(Root);
                else
                {
                    foreach (var file in Runtime)
                        if (!file.Available) throw new IOException("Нужен архив Microsoft • " + file.Local);
                    Install(new Archive[0]);
                }
                return 0;
            }
            var runtime = FindRuntime();
            if (runtime == null) return 11;
            if(command==null) { ResolveClient(Current()); return 0; }
            return SessionRun(runtime,command);
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 12; }
    }

    sealed class StartWindow : Window
    {
        static Brush Color(string hex) => (Brush)new BrushConverter().ConvertFromString(hex);
        static readonly Brush Gold = Color("#D9BC82"), Ink = Color("#10191D"), White = Color("#F3F4EF");
        readonly TextBlock title = new TextBlock { FontSize = 23, FontWeight = FontWeights.SemiBold };
        readonly TextBlock help = new TextBlock { FontSize = 15, TextWrapping = TextWrapping.Wrap, MinHeight = 62 };
        readonly TextBox log = new TextBox
        {
            IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = Color("#0B1317"), Foreground = Color("#B2C1C3"), BorderBrush = Color("#405056"),
            Padding = new Thickness(12,9,12,9), FontSize = 13, IsUndoEnabled = false
        };
        readonly ProgressBar progress = new ProgressBar
        {
            Height = 6, Foreground = Color("#6DD8CF"), Background = Color("#405056"), BorderThickness = new Thickness(0)
        };
        readonly Button prepare = new Button
        {
            Content = "Подготовить .NET", Visibility = Visibility.Collapsed, Background = Gold, Foreground = Ink,
            FontWeight = FontWeights.SemiBold, Padding = new Thickness(19,8,19,8), BorderThickness = new Thickness(0)
        };
        readonly Button cancel = new Button
        {
            Content = "Отмена", Margin = new Thickness(12,0,0,0), Padding = new Thickness(18,7,18,7),
            Background = Color("#B2C1C3"), Foreground = Ink, BorderBrush = Color("#B2C1C3")
        };
        readonly TaskCompletionSource<bool> consent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool busy = true;
        int code = 10;

        internal StartWindow()
        {
            Title = "Frontier Client  •  Kenshi: Kathun Frontier";
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = 676; Height = 500; MinWidth = 540; MinHeight = 425;
            Background = Ink; Foreground = White; FontFamily = new FontFamily("Segoe UI"); FontSize = 15;
            var panel = new DockPanel { Margin = new Thickness(26,20,26,22) };
            panel.Children.Add(new TextBlock
            {
                Text = "FRONTIER CLIENT     /     RC14+", Foreground = Gold, FontSize = 13, FontWeight = FontWeights.SemiBold
            });
            title.Margin = new Thickness(0,8,0,6);
            panel.Children.Add(title);
            panel.Children.Add(help);
            progress.Margin = new Thickness(0,10,0,14);
            panel.Children.Add(progress);
            foreach (UIElement line in panel.Children) DockPanel.SetDock(line, Dock.Top);
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0,18,0,0), Children = { prepare, cancel }
            };
            DockPanel.SetDock(actions, Dock.Bottom);
            panel.Children.Add(actions);
            panel.Children.Add(log);
            Content = panel;
            AutomationProperties.SetAutomationId(prepare, "Prepare");
            AutomationProperties.SetAutomationId(cancel, "Cancel");
            AutomationProperties.SetAutomationId(log, "BootstrapLog");
            AutomationProperties.SetAutomationId(title, "BootstrapTitle");
            AutomationProperties.SetAutomationId(help, "BootstrapHelp");
            AutomationProperties.SetAutomationId(progress, "BootstrapProgress");
            title.Text = "Проверяю комплект";
            help.Text = "Сверяю файлы клиента и ищу подходящую версию .NET Desktop 10 x64.";
            prepare.Click += (_, __) => consent.TrySetResult(true);
            cancel.Click += (_, __) => Close();
            PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
            Closing += (_, e) =>
            {
                if (!busy) { Application.Current.Shutdown(code); return; }
                e.Cancel = true;
                if (!cancel.IsEnabled) return;
                cancel.IsEnabled = false;
                title.Text = "Отменяю подготовку…";
                Stop.Cancel();
                consent.TrySetResult(false);
            };
            // Finish each entry before the next stage writes its own status on the UI thread.
            Report = (text, value) => Dispatcher.Invoke(() => Append(text, value));
        }

        void Append(string message, int value)
        {
            if (value >= 0) progress.Value = value;
            if (message.Length == 0) return;
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "   " + message + Environment.NewLine);
            log.ScrollToEnd();
        }

        Archive[] OfferRuntime()
        {
            var downloads = Runtime.Where(a => !a.Available).ToArray();
            foreach (var item in Runtime)
                Append(downloads.Contains(item) ? "Нужен архив • " + item.Url : "Найден • " + item.Local, 0);
            if (downloads.Length > 0 && Environment.GetEnvironmentVariable("KSE_OFFLINE") == "1")
                throw new IOException("Режим без сети. Скопируйте оба ZIP Microsoft в Downloads рядом с Frontier Client.exe и повторите.");
            title.Text = "Нужна .NET Desktop 10 x64";
            help.Text = (downloads.Length == 0
                ? "Оба архива Microsoft найдены в Downloads. Сеть не нужна."
                : "Скачать с builds.dotnet.microsoft.com около " +
                    Math.Ceiling(downloads.Sum(x => x.Size) / 1048576d) + " МиБ?") +
                " После подтверждения клиент проверит архивы и распакует версию " + Version +
                " рядом с собой. Права администратора не нужны.";
            Append("Папка для .NET • " + Root, 0);
            prepare.Visibility = Visibility.Visible;
            return downloads;
        }

        async Task RequestRuntime()
        {
            var downloads = OfferRuntime();
            if (!IsVisible) Show();
            cancel.Focus();
            if (!await consent.Task) throw new OperationCanceledException();
            prepare.Visibility = Visibility.Collapsed;
            title.Text = "Подготавливаю .NET Desktop";
            help.Text = "Проверю SHA-512 обоих архивов и SHA-256 распакованных файлов. Затем открою Frontier Client.";
            await Task.Run(() => Install(downloads));
        }

        internal async void Start(object sender, StartupEventArgs args)
        {
            try
            {
                var ready = Task.Run(() => { CheckPackage(); code = 12; return FindRuntime(); });
                if (await Task.WhenAny(ready, Task.Delay(500)) != ready) Show();
                var runtime = await ready;
                Stop.Token.ThrowIfCancellationRequested();
                if (runtime == null) { await RequestRuntime(); runtime = Root; }
                Stop.Token.ThrowIfCancellationRequested();
                cancel.IsEnabled = false;
                title.Text = "Открываю Frontier Client";
                help.Text = "Файлы проверены. В основном окне выбран Meitou.";
                Append(Launcher, 100);
                Hide();
                code=13;
                await Task.Run(() => SessionRun(runtime, ""));
                busy = false;
                Application.Current.Shutdown(0);
            }
            catch (Exception ex)
            {
                busy = false;
                if (Stop.IsCancellationRequested) { Application.Current.Shutdown(20); return; }
                title.Text = code == 10 ? "Проверьте распаковку" : "Не удалось открыть клиент";
                title.Foreground = Color("#FF9287");
                help.Text = code == 10
                    ? @"Распакуйте весь ZIP в новую короткую папку, например D:\KSE. Запустите Frontier Client.exe из неё."
                    : "Проверьте файлы и свободное место. Можно установить .NET Desktop 10 x64 с сайта Microsoft и повторить запуск.";
                if(code==13) { title.Text="Клиент остановлен"; help.Text="См. журнал ниже. После отката откройте Frontier Client.exe снова."; }
                if (code == 12) Append("https://dotnet.microsoft.com/download/dotnet/10.0", -1);
                Append(ex.Message, -1);
                cancel.Content = "Закрыть";
                cancel.IsEnabled = true;
                if (!IsVisible) Show();
            }
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            using(var gate=LockUpdates())
            {
            if (args.Length != 0) return Command(args);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var window = new StartWindow();
            app.Startup += window.Start;
            return app.Run();
            }
        }
        catch (Exception ex)
        {
            if(args.Length!=0){Console.Error.WriteLine(ex.Message);return 12;}
            MessageBox.Show(ex.Message, "Frontier Client", MessageBoxButton.OK, MessageBoxImage.Error);
            return 12;
        }
    }
}
