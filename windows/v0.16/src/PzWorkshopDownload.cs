using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace Rockmen {
public static class PzWorkshopDownload {
 public static void Run(Instance i,IEnumerable<string> requested,Action<string> log){
  var ids=requested.Select(PzWorkshop.Id).Distinct().ToList();if(ids.Count==0)return;if(ids.Count>60)throw new IOException("Скачивайте не более 60 недостающих элементов за один запуск.");
  // Verify public accessibility and app before requesting files. No credentials; no ownership bypass.
  var publicItems=PzWorkshop.VerifyItems(ids,System.Threading.CancellationToken.None);
  if(publicItems.Any(x=>!x.Available))throw new IOException("Среди элементов есть недоступные или не относящиеся к PZ. Исключите их из списка.");
  using(var lease=RuntimeBridge.Acquire(i))using(var shared=new FileStream(Safe.Sub(Engine.OwnerRoot(i),"steam-operation.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){var fresh=new Instance(i.Root);fresh.EnsureIdle();if(Adoption.ProcessMayUse(i.Install,i.Settings.Game))throw new IOException("Сервер может быть запущен вне Rockmen.");
   long bytes=0;foreach(var x in publicItems)checked{bytes+=Math.Max(0,x.Size);}Safe.Space(i.Root,Math.Max(10L*1024*1024*1024,checked(bytes+10L*1024*1024*1024)));
   string cache=Safe.Sub(i.Root,"pz-workshop-cache");Directory.CreateDirectory(cache);string steam=Engine.InstallSteam(cache,log);
   bool ready=false;for(int n=0;n<3;n++){Engine.VerifyValve(steam);var a=SteamRunner.Run(steam,new[]{"+quit"},PzWorkshop.App,true,p=>{},x=>{},x=>{});if(a.Timeout)throw new IOException("SteamCMD ещё работает; остановлено без запуска второго процесса.");if(a.Restart)continue;if(a.ExitCode==0&&!a.Fatal){ready=true;break;}throw new IOException("SteamCMD не подготовлен.");}if(!ready)throw new IOException("SteamCMD не закончил самообновление.");
   int done=0;foreach(string id in ids){fresh=new Instance(i.Root);fresh.EnsureIdle();Safe.Space(i.Root,10L*1024*1024*1024+Math.Max(0,publicItems.First(x=>x.Id==id).Size));Engine.VerifyValve(steam);log("Workshop "+(done+1)+"/"+ids.Count+" · "+id+" · загрузка...");
    var a=SteamRunner.Run(steam,new[]{"+@ShutdownOnFailedCommand","1","+@NoPromptForPassword","1","+login","anonymous","+workshop_download_item",PzWorkshop.App,id,"+quit"},PzWorkshop.App,false,p=>{},x=>{},x=>{});if(a.Timeout||a.ExitCode!=0||a.Fatal)throw new IOException("SteamCMD не подтвердил загрузку "+id+". Ничего не активировано; проверьте доступность. Файлы кэша сохранены.");
    string item=Safe.Sub(cache,@"tools\steamcmd\steamapps\workshop\content\108600\"+id);if(!Directory.Exists(item))throw new IOException("SteamCMD завершился, но точный каталог "+id+" не найден.");done++;log("Workshop "+done+"/"+ids.Count+" · данные в кэше. Следующий шаг — проверка mod.info.");
   }
  }
 }
}
}
