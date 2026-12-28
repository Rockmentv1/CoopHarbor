using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace Rockmen {
public static partial class AsaCluster {
 [StructLayout(LayoutKind.Sequential)]sealed class MemoryStatus{public uint Len=(uint)Marshal.SizeOf(typeof(MemoryStatus)),Load;public ulong Total,Available,TotalPage,AvailablePage,Virtual,AvailableVirtual,Extended;}
 [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]static extern bool GlobalMemoryStatusEx([In,Out]MemoryStatus b);
 const ulong GiB64=1073741824;
 internal static string[] ValidateBatch(Instance i,bool live){
  var link=Link(i);if(link==null)throw Err("Сначала создайте кластер.");ValidateMember(i);var all=Members(Owner(i),link.Group);
  if(all.Count<2)throw Err("Для кластера нужны хотя бы две карты.");var todo=new List<string>();
  foreach(var m in all.OrderBy(x=>Link(x).Map,StringComparer.OrdinalIgnoreCase)){
   if(!SteamReceipt.Check(m.Install,m.Settings.Game).Complete)throw Err("Сначала установите карту "+m.Settings.Name+". Ничего не запущено.");
   AsaPlan.Tokens(m);
   if(live){if(RuntimeBridge.CanControl(m))continue;RuntimeBridge.CheckStopped(m);}
   else RuntimeBridge.IdleCore(m);
   todo.Add(m.Root);
  }
  return todo.ToArray();
 }
 internal static void StartBatch(Instance i,Action<string> progress,CancellationToken cancel){
  string root=Owner(i);using(Lock(root)){
   var profiles=ValidateBatch(new Instance(i.Root),true);if(profiles.Length==0){progress("Все карты уже имеют проверенные работающие процессы.");return;}
   var ram=new MemoryStatus();if(!GlobalMemoryStatusEx(ram)||ram.Available<(ulong)(8*profiles.Length+4)*GiB64)throw Err("Для запуска всех карт одновременно недостаточно доступной RAM по консервативной оценке (8 ГиБ на карту + 4 ГиБ резерв). Запускайте отдельную карту после освобождения памяти.");
   int done=0;foreach(string p in profiles){cancel.ThrowIfCancellationRequested();if(ResourcePreflight.FreeRam()<12UL*1073741824UL)throw Err("Доступная память снизилась. Оставшиеся карты не запускаем; уже запущенные не останавливаем принудительно.");var m=new Instance(p);progress("Запуск "+(done+1)+"/"+profiles.Length+" · "+m.Settings.Name);RuntimeBridge.Launch(m);
    var until=DateTime.UtcNow.AddMinutes(2);while(!RuntimeBridge.CanControl(m)){if(cancel.IsCancellationRequested)throw new OperationCanceledException("Следующие карты не запущены. Уже запрошенные процессы не прерывались.");var run=m.Run;if(run!=null&&(run.Phase=="FailedBeforeStart"||run.Phase=="Stopped"||run.Phase=="Uncertain"))throw Err("Запуск карты "+m.Settings.Name+" не подтверждён: "+run.Detail+". Остальные карты не запускались.");if(DateTime.UtcNow>=until)throw Err("Хост карты "+m.Settings.Name+" не подтвердил процесс за 2 минуты. Проверьте его журнал. Уже запущенные карты не останавливаем автоматически.");Thread.Sleep(750);}
    done++;progress("Процессы подтверждены: "+done+"/"+profiles.Length+". Подключение игроков проверяется в игре.");
   }
  }
 }
 internal static string ClusterStopGuide(Instance i){var l=Link(i);if(l==null)return "Сначала создайте кластер.";var lines=Members(Owner(i),l.Group).Select(m=>Link(m).Map+" · "+m.Settings.Name+" · "+m.StateLabel());return String.Join("\r\n",lines)+"\r\n\r\nRockmen не открывает RCON автоматически. Если в уже запущенном сервере отдельно подтверждён существующий loopback RCON, используйте локальную консоль ARK. Для каждой работающей карты администратор входит в игру, включает права своей карты, выполняет cheat SaveWorld, дожидается подтверждения, затем cheat DoExit. Не закрывайте игровые процессы крестиком. После остановки всех карт создайте общую копию передачи.";}
 public static string BatchTests(string sandbox){string home=Safe.Sub(sandbox,"batch-"+Key().Substring(0,8));Directory.CreateDirectory(Safe.Sub(home,"instances"));File.WriteAllText(Engine.DataRootOwner(home),"ROCKMEN-ROOT-V5");
  var a=FeatureSmoke.Fixture(Safe.Sub(home,"instances"),"asa","one");a.Settings.AsaMap="TheIsland_WP";Safe.Write(a.Config,a.Settings);Create(a,"test","TheIsland_WP");a=new Instance(a.Root);
  RejectFixture(()=>ValidateBatch(a,false),"single map");var b=AddMap(a,"ScorchedEarth_WP","Two");RejectFixture(()=>ValidateBatch(a,false),"missing server install");
  Directory.CreateDirectory(Path.GetDirectoryName(b.Exe));File.WriteAllText(b.Exe,"SYNTHETIC");string m=@"steamapps\appmanifest_"+b.Settings.Game.AppId+".acf";Directory.CreateDirectory(Path.GetDirectoryName(Safe.Sub(b.Install,m)));File.Copy(Safe.Sub(a.Install,m),Safe.Sub(b.Install,m));
  var launch=ValidateBatch(a,false);AssertFixture(launch.Length==2&&launch.Contains(a.Root)&&launch.Contains(b.Root),"complete plans both maps");
  Safe.Write(b.RunPath,new LaunchState{Phase="Uncertain"});RejectFixture(()=>ValidateBatch(a,false),"unknown runtime blocks all requests");AssertFixture(a.Run==null&&ClusterStopGuide(a).Contains("cheat SaveWorld"),"no mutation; explicit safe stop instructions");
  return "PASS: batch validates every map and install before start, single/missing/uncertain blocked, accurate stop guidance. No actual processes launched.";
 }
}
}