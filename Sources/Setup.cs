using System.IO;

namespace Viewer;

internal sealed record Setup(string Game,InputOptions Inputs)
{
    internal static Setup FromEnvironment(string app,bool classic)
    {
        static string Read(string key)=>Environment.GetEnvironmentVariable(key)?.Trim()??"";
        var offline=Read("KSE_OFFLINE")=="1";
        var game=Read("KENSHI_PATH");
        if(game=="") game=Sources.Detect(offline).FirstOrDefault()??"";
        var paths=Sources.Needs(classic).ToDictionary(p=>p.Folder,p=>Read("KSE_MOD_"+p.Id));
        return new(game,
            new(offline,paths,Path.Combine(app,"LocalMods"),classic?"":Read("KSE_CLIENT"),classic?Read("KSE_RE_ZIP"):""));
    }

    sealed class Output : IProgress<string>
    {
        public void Report(string message)=>Console.WriteLine(message);
    }

    // Same installation and validation as the window. No overwrite of an existing profile from the command line.
    internal static int Run(string app,string action,bool classic)
    {
        using var cts=new CancellationTokenSource();
        Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cts.Cancel();};
        try
        {
            var profile=new Profiles(app,classic);
            if(action=="verify") profile.Check(cts.Token);
            else
            {
                if(action=="install" && profile.Installed) throw new IOException("Профиль уже установлен. Откройте лаунчер для восстановления.");
                if(action=="repair" && (!profile.Ready() || Content.Missing(profile.Root,classic).Length==0))
                    throw new IOException("Нет недостающих ресурсов. Для полной переустановки откройте лаунчер.");
                var setup=FromEnvironment(app,classic);
                if(string.IsNullOrEmpty(setup.Game)) throw new IOException("Укажите свою папку Kenshi в KENSHI_PATH.");
                profile.Install(setup.Game,setup.Inputs,new Output(),cts.Token,action=="repair",checkSources:action=="check").GetAwaiter().GetResult();
            }
            Console.WriteLine(action=="check"?"Проверены локальные источники Classic. Установка и загрузка из сети не выполнялись.":"Готово  •  "+profile.Root);
            return 0;
        }
        catch(OperationCanceledException){Console.Error.WriteLine("Отменено.");return 20;}
        catch(Exception ex){Console.Error.WriteLine(ex.Message);return 21;}
    }
}
