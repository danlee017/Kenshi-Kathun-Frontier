// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace Viewer;

internal static class ClassicRelease
{
    internal const string KepName = "KenshiExtensionPlugin.zip";
    internal const string KepTag = "0.18.0-beta3";
    internal const string KepPage = "https://github.com/Lucius64/KenshiExtensionPlugin/releases/tag/v"+KepTag;
    internal const string KepUrl = "https://github.com/Lucius64/KenshiExtensionPlugin/releases/download/v"+KepTag+"/"+KepName;
    internal const string KepHash = "2CB1D8E44B052F148557512A6DC5BC2EFF0AD973E6287E4E3FBD9D11D162698B";
    const int KepBytes = 1312405;
    internal const string ZipName = "RE_Kenshi_v0.3.5_loose.zip";
    internal const string ZipHash = "02245EC39C3A33872579E5D48067619223DFAA63D12B5329AA92D97532A46D6B";
    internal const string Url = "https://github.com/BFrizzleFoShizzle/RE_Kenshi/releases/download/v0.3.5/" + ZipName;
    internal const int ZipBytes = 21811276;
    internal const string Steam65 = "504B362CDE850D56AFB1CEA6F5B7B0EE014D9DD7B47E188599D91C804502CD3E";
    internal const string Steam68 = "A596AB4E407C67B58599C54FFB32DC1BF2B64510CDEBD3FA9359EF05A576AEB1";
    const string Game = "kenshi_x64.exe";
    const int Size65 = 36713984, Size68 = 36718592;
    static readonly (int Size,string Hash) Tool = (630272, "5CB2843588D2CBD9F0F558E7C6C3F86BF6B2CA249BFD6C452D742F5A724471BE");
    static readonly (int Size,string Hash) Delta = (2717121, "6770A631DDFD66FEF9CC879F5461E07EE92A19442267808E1DBA963D6A82AAC3");

    // Official loose install/ payload only. No installer, EXE, patches, tools or debugger data.
    static readonly Dictionary<string,(int Size,string Hash)> Payload = new(StringComparer.Ordinal)
    {
        [@"CompressToolsLib.dll"] = (187392, "94BC6D9444B9650DD57510D92981E0BEF93D626796865EF69C119684430601F8"),
        [@"KenshiLib.dll"] = (951808, "5B6240622D06801DC39896E385EFB834B8E1FE2FCDF86067D071AE7A04F6C83B"),
        [@"RE_Kenshi\game_speed_tutorial.png"] = (386908, "DAF20EB24A1F2CAEDB032DA11B5D9BBF6356AFC117C8125F68887C84081C03A9"),
        [@"RE_Kenshi\locale\de_DE\LC_MESSAGES\re_kenshi.mo"] = (5630, "86F1BD5AE313E05B3E0301F24EF37B7D89A9EFED16465F131F3F22CAC4B51FF7"),
        [@"RE_Kenshi\locale\de_DE\LC_MESSAGES\re_kenshi.po"] = (11427, "47A21683D886E5DE4E4E17A8293F3CE23E8F56F3A4EADEFD2769CF05C1C9AF4C"),
        [@"RE_Kenshi\locale\en_GB\LC_MESSAGES\re_kenshi.pot"] = (8569, "B2D5C7E6E41C5ABC25AEB1AD1209C1CA3D76B2E92F87C8BA6084189285CB6801"),
        [@"RE_Kenshi\locale\fr_FR\LC_MESSAGES\re_kenshi.mo"] = (6812, "B5937201D92740C928E51A31B37C988FAA9407A1C06665911F1B0A325AF2A135"),
        [@"RE_Kenshi\locale\fr_FR\LC_MESSAGES\re_kenshi.po"] = (11548, "B7FA381E2C3856237062DFFCF565992E64BCA45DA8605967B37924D90FEF99C0"),
        [@"RE_Kenshi\locale\ja_JP\LC_MESSAGES\re_kenshi.mo"] = (3176, "368B2925373A53E2AE2D4A89B829D25C3DE64564B85D44DA14393AE1C015B226"),
        [@"RE_Kenshi\locale\ja_JP\LC_MESSAGES\re_kenshi.po"] = (10890, "5520E24F5BDE3BB02277F7AD5EE6DAD1872C7138899967E86D3A71A4B24C9CF3"),
        [@"RE_Kenshi\locale\ru_RU\LC_MESSAGES\re_kenshi.mo"] = (8381, "295263DD5D092636A9BE920486736B5C4303D7E5378097EB15D91228BF7EDF3B"),
        [@"RE_Kenshi\locale\ru_RU\LC_MESSAGES\re_kenshi.po"] = (12983, "5D104495B23D610FAAB98E8C7B4F0CD361C3EEDA168910DD3468C2CD57621066"),
        [@"RE_Kenshi\RVAs\GOG_1.0.65.br"] = (30520, "A2A6394E95312A89E3D3F6842FBFDA9C16E7D79749F1EE796FBD6168600BF347"),
        [@"RE_Kenshi\RVAs\Steam_1.0.65.br"] = (30520, "573C395997ED8D93DD837E27F89A440323089EDD1BA93F68291631B448F9CBD0"),
        [@"RE_Kenshi.dll"] = (1494528, "58900F1678E4EEF407FB19D12527FD8C1D3DBC5BC09903C088DC52A9134A04EE"),
    };

    internal static IEnumerable<string> Files => Payload.Keys.Append(Game);

    static string? SteamVersion(FileStream input)
    {
        if(input.Length is not (Size65 or Size68)) return null;
        var hash = Convert.ToHexString(SHA256.HashData(input));
        return hash is Steam65 or Steam68 ? hash : null;
    }

    internal static string? SelectArchive(string app,InputOptions inputs,bool checkHash)
    {
        var path = Guard.Local(inputs.ReArchive.Length>0?inputs.ReArchive:Path.Combine(app,"Downloads",ZipName));
        if(!File.Exists(path))
        {
            if(inputs.ReArchive.Length>0) throw new FileNotFoundException("Не найден выбранный архив RE_Kenshi — "+path);
            if(inputs.Offline) throw new FileNotFoundException(@"Для установки без сети укажите "+ZipName+@" или поместите его в Downloads рядом с клиентом.");
            return null;
        }
        if(new FileInfo(path).Length!=ZipBytes || checkHash && Guard.Hash(path)!=ZipHash)
            throw new InvalidDataException("Проверьте ZIP. Нужен официальный "+ZipName+" • SHA-256 "+ZipHash);
        return path;
    }

    // Only the caller decides whether network access is allowed. A selected local ZIP
    // must succeed on its own. Both paths use the same bounded, in-memory snapshot.
    internal static async Task InstallAsync(string root,string steamExe,string? localZip,IProgress<string> progress,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        root = Guard.Local(root);
        foreach(string name in Files)
        {
            string target = Guard.Local(Path.Combine(root,name));
            if(File.Exists(target) || Directory.Exists(target))
                throw new IOException("Для RE_Kenshi нужна новая копия. Уже существует файл или папка — "+target);
        }

        // Never pass Steam paths to the compatibility tool. Only this disposable
        // directory contains the tool and patch, and only for an exact 1.0.68.
        string work = Guard.Local(Path.Combine(root,".compat-"+Guid.NewGuid().ToString("N")));
        if(Directory.Exists(work) || File.Exists(work)) throw new IOException("Папка совместимости уже существует.");
        Directory.CreateDirectory(work);
        string stock = Path.Combine(work,"input.exe"), result = Path.Combine(work,"output.exe");
        string tool = Path.Combine(work,"courgette64.exe"), delta = Path.Combine(work,Game+".patch");
        try
        {
            string version;
            using(var source = File.OpenRead(Guard.Local(steamExe)))
            {
                version = SteamVersion(source) ?? throw new InvalidDataException("Для Classic нужен оригинальный Steam EXE Kenshi 1.0.65 или 1.0.68.");
                source.Position = 0;
                await using var copy = new FileStream(stock,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
                await source.CopyToAsync(copy,token).ConfigureAwait(false);
            }

            var archive = await ReadArchiveAsync(localZip,progress,token).ConfigureAwait(false);
            using var buffer = new MemoryStream(archive,writable:false);
            using var zip = new ZipArchive(buffer,ZipArchiveMode.Read);
            if(version==Steam68)
            {
                progress.Report("Steam 1.0.68 • готовлю совместимую копию 1.0.65 официальным патчем RE_Kenshi…");
                Extract(zip,"tools/courgette64.exe",tool,Tool);
                Extract(zip,"tools/kenshi_x64.exe.patch",delta,Delta);
                await ApplyAsync(work,tool,stock,delta,result,token).ConfigureAwait(false);
            }

            string ready = version==Steam68 ? result : stock;
            using(var file = File.OpenRead(Guard.Local(ready))) Verify(file,(Size65,Steam65));
            progress.Report("RE_Kenshi 0.3.5 • устанавливаю проверенные библиотеки и ресурсы…");
            foreach(var (name,pin) in Payload)
            {
                token.ThrowIfCancellationRequested();
                Extract(zip,"install/"+name.Replace('\\','/'),Path.Combine(root,name),pin);
            }
            token.ThrowIfCancellationRequested();
            File.Move(ready,Guard.Local(Path.Combine(root,Game)),overwrite:false);
        }
        finally
        {
            // Courgette can leave its own log and TMP files. This per-install
            // sandbox was created empty and is never a user-selected path.
            if(Path.GetDirectoryName(Guard.Local(work))!=root || !Guard.Inside(work,root))
                throw new IOException("Недопустимый путь временных файлов RE_Kenshi.");
            Guard.PlainTree(work);
            Directory.Delete(work,recursive:true);
        }
    }

    static async Task<byte[]> ReadArchiveAsync(string? localZip,IProgress<string> progress,CancellationToken token)
    {
        byte[] archive;
        if(localZip is null)
            archive = await DownloadAsync(progress,token).ConfigureAwait(false);
        else
        {
            string path = Guard.Local(localZip);
            await using var local = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);
            if(local.Length!=ZipBytes) throw new InvalidDataException("Неверный размер архива. Нужен "+ZipName);
            archive = await ReadAsync(local,progress,token).ConfigureAwait(false);
        }

        token.ThrowIfCancellationRequested();
        if(Convert.ToHexString(SHA256.HashData(archive))!=ZipHash)
            throw new InvalidDataException("Не совпадает SHA-256 архива "+ZipName+". Нужен официальный выпуск RE_Kenshi 0.3.5 loose.");

        return archive;
    }

    static void Extract(ZipArchive zip,string name,string path,(int Size,string Hash) pin)
    {
        // Derive both paths from the allowlist, never from an archive entry.
        var entry = zip.GetEntry(name);
        if(entry==null || entry.Length!=pin.Size)
            throw new InvalidDataException("Неверный состав "+ZipName+" — "+name);
        using var input = entry.Open();
        var bytes = new byte[pin.Size];
        input.ReadExactly(bytes);
        if(input.ReadByte()!=-1 || Convert.ToHexString(SHA256.HashData(bytes))!=pin.Hash)
            throw new InvalidDataException("Не совпадает SHA-256 файла в архиве RE_Kenshi — "+name);

        path = Guard.Local(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var output = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        output.Write(bytes);
    }

    static void Verify(FileStream input,(int Size,string Hash) pin)
    {
        Guard.SingleLink(input.SafeFileHandle,input.Name);
        if(input.Length!=pin.Size || Convert.ToHexString(SHA256.HashData(input))!=pin.Hash)
            throw new InvalidDataException("Classic • не совпадает размер или SHA-256 файла — "+input.Name);
    }

    static async Task ApplyAsync(string work,string tool,string stock,string delta,string result,CancellationToken token)
    {
        // Keep verified files locked against writes for the whole conversion.
        using var exe = File.OpenRead(Guard.Local(tool));
        using var game = File.OpenRead(Guard.Local(stock));
        using var patch = File.OpenRead(Guard.Local(delta));
        Verify(exe,Tool);
        Verify(game,(Size68,Steam68));
        Verify(patch,Delta);
        var start = new ProcessStartInfo(tool) { UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=work };
        start.Environment["TEMP"] = start.Environment["TMP"] = work;
        foreach(string arg in new[]{"-apply",stock,delta,result}) start.ArgumentList.Add(arg);
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new IOException("Не удалось запустить официальный патчер RE_Kenshi.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch(OperationCanceledException ex)
        {
            if(!process.HasExited) process.Kill();
            await process.WaitForExitAsync().ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("Время подготовки Steam 1.0.65 истекло.",ex);
        }
        if(process.ExitCode!=0 || !File.Exists(result))
            throw new InvalidDataException($"Официальный патчер RE_Kenshi не создал Steam 1.0.65 (код {process.ExitCode}).");
    }

    internal static void Check(string root,CancellationToken token)
    {
        foreach(string name in Files)
        {
            token.ThrowIfCancellationRequested();
            string path = Guard.Local(Path.Combine(root,name));
            if(!File.Exists(path)) throw new InvalidDataException("Отсутствует файл RE_Kenshi 0.3.5 — "+name);
            using var input = File.OpenRead(path);
            Verify(input,name==Game ? (Size65,Steam65) : Payload[name]);
        }
    }

    internal static async Task<string> FetchKep(string app,IProgress<string> progress,CancellationToken token)
    {
        var path = Guard.Local(Path.Combine(app,"Downloads",KepName));
        var bytes = await DownloadAsync(progress,token,true).ConfigureAwait(false);
        if(Convert.ToHexString(SHA256.HashData(bytes))!=KepHash)
            throw new InvalidDataException("KEP • SHA-256 не совпадает с выпуском "+KepTag);
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Guard.Local(Path.GetDirectoryName(path)!));
        var temp = Guard.Local(path+"."+Guid.NewGuid().ToString("N")+".tmp");
        using(var file = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            file.Write(bytes);
        try { File.Move(temp,path,overwrite:false); }
        finally { if(File.Exists(temp)) File.Delete(temp); }
        return path;
    }

    internal static void CheckKep(string path)
    {
        if(Directory.Exists(path)) return; // Individual files still go through the full index.
        if(!File.Exists(path) || new FileInfo(path).Length!=KepBytes || Guard.Hash(path)!=KepHash)
            throw new InvalidDataException("Нужен оригинальный ZIP KEP "+KepTag+" от Lucius64. Сбросьте путь к KEP кнопкой «Авто».");
    }

    static async Task<byte[]> ReadAsync(Stream source,IProgress<string> progress,CancellationToken token,bool kep=false)
    {
        var bytes = new byte[kep?KepBytes:ZipBytes];
        string name=kep?"KEP "+KepTag:"RE_Kenshi 0.3.5";
        int offset = 0, last = -1;
        while(offset<bytes.Length)
        {
            int read = await source.ReadAsync(bytes.AsMemory(offset,Math.Min(131072,bytes.Length-offset)),token).ConfigureAwait(false);
            if(read==0) throw new InvalidDataException("Архив "+name+" получен не полностью.");
            offset += read;
            int percent = (int)(100L*offset/bytes.Length);
            if(percent==last) continue;
            progress.Report($"{name}   {percent}%");
            last = percent;
        }
        if(await source.ReadAsync(new byte[1],token).ConfigureAwait(false)!=0)
            throw new InvalidDataException("Превышен размер "+name);
        return bytes;
    }

    static async Task<byte[]> DownloadAsync(IProgress<string> progress,CancellationToken token,bool kep=false)
    {
        using var http = new HttpClient(new HttpClientHandler
            { AllowAutoRedirect=false, UseCookies=false, UseDefaultCredentials=false });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("KathunViewer/1.0");
        var url = new Uri(kep?KepUrl:Url);
        var name=kep?KepName:ZipName;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(10));
        try
        {
            for(int attempt=0;attempt<4;attempt++)
            {
                using var response = await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false);
                if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
                {
                    url = response.Headers.Location ?? throw new InvalidDataException("GitHub не указал адрес архива.");
                    if(!url.IsAbsoluteUri || url.Scheme!="https" || !url.IsDefaultPort ||
                        url.Host!="release-assets.githubusercontent.com" || url.UserInfo.Length!=0)
                        throw new InvalidDataException("Недопустимый адрес загрузки архива.");
                    continue;
                }
                if(response.StatusCode!=HttpStatusCode.OK || response.Content.Headers.ContentLength is long n && n!=(kep?KepBytes:ZipBytes))
                    throw new InvalidDataException($"GitHub вернул HTTP {(int)response.StatusCode} или неверный размер. Выберите локальный {name}.");
                await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
                return await ReadAsync(stream,progress,deadline.Token,kep).ConfigureAwait(false);
            }
            throw new InvalidDataException("Слишком много перенаправлений GitHub при загрузке архива.");
        }
        catch(OperationCanceledException ex) when(!token.IsCancellationRequested)
        {
            throw new TimeoutException("Время загрузки архива истекло. Выберите локальный "+name,ex);
        }
        catch(HttpRequestException ex)
        {
            throw new IOException("Не удалось загрузить архив с GitHub. Выберите локальный "+name,ex);
        }
    }
}
