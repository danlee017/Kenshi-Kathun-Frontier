// SPDX-License-Identifier: GPL-3.0-or-later
using System.IO;
using System.Net;
using System.Net.Http;

namespace Viewer;

internal static class ClientUpdate
{
    const string Releases="https://github.com/danlee017/Kenshi-Kathun-Frontier/releases/";
    static async Task<byte[]> Fetch(string app,string name,int length,bool offline,CancellationToken cancel)
    {
        async Task<byte[]> Read(Stream stream,CancellationToken token)
        {
            var bytes=new byte[length];
            await stream.ReadExactlyAsync(bytes,token);
            if(await stream.ReadAsync(new byte[1],token)!=0) throw new InvalidDataException("Лишние данные в "+name);
            return bytes;
        }
        if(offline)
        {
            var local=Guard.Local(Path.Combine(app,"Downloads",name));
            if(!File.Exists(local)) throw new IOException(@"Без сети. Нужен файл Downloads\"+name+". Установленная версия сохранена.");
            using var file=File.OpenRead(local);
            Guard.SingleLink(file.SafeFileHandle,local);
            return await Read(file,cancel);
        }
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(90));
        using var http=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false});
        http.DefaultRequestHeaders.UserAgent.ParseAdd("FrontierClient/14");
        var url=new Uri(Releases+"download/frontier-updates-v1/"+name);
        try {
            for(int i=0;i<4;i++)
            {
                using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,limit.Token);
                if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
                {
                    var redirect=response.Headers.Location ?? throw new IOException("Нет адреса обновления.");
                    url=new Uri(url,redirect);
                    if(url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo!="" ||
                       !(url.Host=="release-assets.githubusercontent.com" ||
                         (url.AbsoluteUri.StartsWith(Releases+"download/frontier-updates-v1/",StringComparison.Ordinal) &&
                          url.AbsolutePath.EndsWith("/"+name,StringComparison.Ordinal))))
                        throw new IOException("Неожиданный адрес обновления.");
                    continue;
                }
                if(response.StatusCode!=HttpStatusCode.OK || (response.Content.Headers.ContentLength is long n && n!=length))
                    throw new IOException($"Обновление недоступно (HTTP {(int)response.StatusCode}). Установленная версия сохранена.");
                await using var stream=await response.Content.ReadAsStreamAsync(limit.Token);
                return await Read(stream,limit.Token);
            }
            throw new IOException("Слишком много перенаправлений.");
        } catch(OperationCanceledException) when(!cancel.IsCancellationRequested) {
            throw new IOException("Сервер обновлений не ответил вовремя.");
        }
    }

    internal static async Task<bool> Stage(string app,bool offline,Func<Ticket,uint?,bool> approve,Action<string> report,CancellationToken cancel)
    {
        var session=Environment.GetEnvironmentVariable("FRONTIER_SESSION");
        if(!Guid.TryParseExact(session,"N",out _)) throw new IOException("Откройте Frontier Client.exe.");
        Profiles.Idle();
        report(offline?@"Ищу подписанное обновление в Downloads…":"Проверяю обновление клиента на GitHub…");
        byte[] manifest=await Fetch(app,Ticket.Name,Ticket.Length,offline,cancel);
        var next=new Ticket(manifest);
        if(!next.Source.Equals(Guard.Hash(Guard.Local(Path.Combine(app,"Launcher","KenshiViewer.dll"))),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Обновление предназначено для другой базовой версии.");
        if(next.Number<Brand.Build) throw new InvalidDataException("Устаревшее обновление отклонено.");
        bool same=next.Number==Brand.Build;
        if(same && !next.Target.Equals(Guard.Hash(typeof(ClientUpdate).Assembly.Location),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("У этой версии уже есть другой подписанный комплект.");
        Compatibility? mods=null;
        if(!offline)
        {
            var profile=await Fetch(app,"Frontier.fcp",264,false,cancel);
            mods=Compatibility.Offer(app,profile);
        }
        else Compatibility.Select(app,Path.Combine(app,"Viewer05","Workspace"));
        cancel.ThrowIfCancellationRequested();
        if(same && mods==null) {
            string status="Установлена актуальная версия "+Ticket.Label(Brand.Build)+".";
#if FRONTIER_1401
            var selected=Compatibility.Select(app,Path.Combine(app,"Viewer05","Workspace"));
            status+=selected==null?" Встроенный список совместимости.":$" Подписанный список совместимости №{selected.Version}.";
#endif
            report(status);
            return false;
        }
        if(!approve(next,mods?.Version)) {report("Обновление отложено.");return false;}
        if(same) {
            mods!.Receive(app);
            report($"Комплект №{mods.Version} получен. Профили не изменены.");
            return false;
        }
        report($"{Ticket.Label(next.Number)} • получаю {next.DeltaLength:N0} байт…");
        var patch=await Fetch(app,next.FileName,next.DeltaLength,offline,cancel);
        if(Ticket.Hash(patch)!=next.Patch) throw new InvalidDataException("SHA-256 пакета обновления не совпадает.");
        var dir=Guard.Local(Path.Combine(app,"Updates","pending-"+session));
        if(Directory.Exists(dir)) throw new IOException("Папка обновления уже занята.");
        Directory.CreateDirectory(dir);
        // The bootstrap consumes these files only after the restart exit code.
        using(var output=File.Open(Path.Combine(dir,next.FileName),FileMode.CreateNew,FileAccess.Write,FileShare.None))
            await output.WriteAsync(patch,cancel);
        using(var output=File.Open(Path.Combine(dir,Ticket.Name),FileMode.CreateNew,FileAccess.Write,FileShare.None))
            await output.WriteAsync(manifest,cancel);
        Profiles.Idle();
        cancel.ThrowIfCancellationRequested();
        mods?.Receive(app);
        report("Подпись и SHA-256 проверены. Перезапускаю клиент…");
        return true;
    }
}
