using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
namespace Rockmen {
public sealed class RuntimeTicket {
 public string NativeHash,AsaArgsHash,Nonce,ConfigPath,ConfigHash,ManifestHash,ServerHash,RootMarker,HostPath,HostHash;
 public int Schema;
 public DateTime CreatedUtc;
}
public static class RuntimeBridge {
 static string CurrentHostPath(){return Path.GetFullPath(Application.ExecutablePath);}
 static string TicketPath(Instance i){return Safe.Sub(i.Root,"runtime-launch-v053.xml");}
 static string Owner(Instance i){return Path.GetDirectoryName(Path.GetDirectoryName(i.Root));}
 static string ManifestPath(Instance i){return Safe.Sub(i.Install,@"steamapps\appmanifest_"+i.Settings.Game.AppId+".acf");}
 internal static bool MarkerMatches(int schema,string marker){return schema==6||schema==7?marker=="ROCKMEN-ROOT-V5":schema>=1&&schema<=5&&marker=="ROCKMEN-ROOT-V"+schema;}
 internal static string CheckOwner(Instance i,bool fixture=false){
  string owner=Owner(i);if(!fixture)owner=Safe.DataRoot(owner);if(QaBoundary.IsQaRoot(owner))QaBoundary.CheckProfile(i);string marker=Engine.DataRootOwner(owner);
  if(!File.Exists(marker)||!MarkerMatches(i.Settings.Schema,File.ReadAllText(marker)))throw new InvalidOperationException("Схема и маркер каталога CoopHarbor не совпадают.");
  Safe.GuardExisting(i.Root);Safe.Validate(i.Settings);
  foreach(string p in new[]{i.Install,i.Data,i.Logs,i.Backups})if(!Directory.Exists(p))throw new InvalidOperationException("В старом профиле отсутствует необходимая папка.");
  if(!SteamReceipt.Check(i.Install,i.Settings.Game).Complete)throw new InvalidOperationException("Не подтверждена полная установка Steam. Файлы не заменяем и не перекачиваем автоматически.");
  if(i.Settings.GameKey=="7dtd"&&String.IsNullOrEmpty(i.Settings.MapName))throw new InvalidOperationException("В профиле не выбрана проверенная карта 7DTD.");
  if(i.Settings.GameKey=="valheim")ValheimModifiers.Args(i.Settings);
  return File.ReadAllText(marker);
 }
 internal static void IdleCore(Instance i){
  SevenModeRuntime.EnsureNoPending(i);
  string tx=Safe.Sub(i.Root,"edit-transaction.xml");if(File.Exists(tx)&&Safe.Read<EditTransaction>(tx).Pending)throw new InvalidOperationException("Есть незавершённое изменение/импорт.");
  var r=i.Run;
  if(r!=null&&(r.Phase!="Stopped"&&r.Phase!="FailedBeforeStart"||Safe.Alive(r.HostPid,r.HostTicks)||Safe.Alive(r.GamePid,r.GameTicks)))throw new InvalidOperationException("Сервер не подтверждён остановленным. Повторный запуск заблокирован.");
  var op=i.Operation;if(op!=null&&(op.Phase=="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks)))throw new InvalidOperationException("Установка ещё не подтверждена завершённой.");
 }
 static void ProcessGate(Instance i){
  if(Adoption.ProcessMayUse(i.Install,i.Settings.Game))throw new InvalidOperationException("В этом каталоге найден работающий игровой процесс либо его идентичность неизвестна.");
  if(SteamRunner.Active(Engine.SteamExe(Owner(i))))throw new InvalidOperationException("SteamCMD ещё работает либо его состояние неясно.");
  Adapters.CheckPorts(i);
 }
 public static void CheckStopped(Instance i){CheckOwner(i);IdleCore(i);ProcessGate(i);}
 public static bool CanStart(Instance i){try{CheckStopped(i);return true;}catch{return false;}}
 public static bool CanRecoverStart(Instance i){try{CheckOwner(i);return RecoveryExit.CanOffer(i);}catch{return false;}}
 public static string Why(Instance i){try{CheckStopped(i);return "Совместимый профиль: можно запустить на месте, без переноса и загрузки.";}catch(Exception e){if(CanRecoverStart(i))return "Можно проверить завершённое сохранение и отдельно подтвердить запуск на месте.";return e.Message;}}
 internal static FileStream Acquire(Instance i,int waitMs=0){
  string path=Safe.Sub(i.Root,"runtime-owner-v053.lock");DateTime until=DateTime.UtcNow.AddMilliseconds(waitMs);
  while(true){try{return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}catch(IOException){if(DateTime.UtcNow>=until)throw new IOException("Этот экземпляр уже занят другим хостом. Не запускаем одновременно.");Thread.Sleep(100);}}
 }
 static void CopyMeta(string source,string destination){if(!File.Exists(source))return;Safe.GuardExisting(source);using(var r=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var w=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None)){r.CopyTo(w);w.Flush(true);}if(Safe.Hash(source)!=Safe.Hash(destination))throw new IOException("Не удалось проверить сохранённые исходные метаданные.");}
 static string ArgHash(Instance i){if(i.Settings.GameKey!="asa")return "";using(var h=System.Security.Cryptography.SHA256.Create()){return Convert.ToBase64String(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Safe.Args(AsaPlan.Tokens(i)))));}}
 internal static RuntimeTicket PrepareCore(Instance i,string host,Action gate,bool fixture){
  gate();string marker=CheckOwner(i,fixture);IdleCore(i);host=Path.GetFullPath(host);
  if(!File.Exists(host))throw new IOException("Хост текущей версии недоступен.");
  if(!fixture&&!String.Equals(host,CurrentHostPath(),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Запуск допускается только текущим исполняемым файлом CoopHarbor.");
  string nh=NativeLaunchPin.Hash(i),ah=ArgHash(i),configHash=Safe.Hash(i.Config),manifestHash=Safe.Hash(ManifestPath(i)),serverHash=Safe.Hash(i.Exe),hostHash=Safe.Hash(host);
  string receipt=Safe.Sub(i.Root,"launch-meta-v053-"+Guid.NewGuid().ToString("N").Substring(0,16));Directory.CreateDirectory(receipt);
  CopyMeta(i.Config,Safe.Sub(receipt,"instance-original.xml"));CopyMeta(i.RunPath,Safe.Sub(receipt,"run-original.xml"));CopyMeta(i.OperationPath,Safe.Sub(receipt,"operation-original.xml"));CopyMeta(TicketPath(i),Safe.Sub(receipt,"ticket-original.xml"));
  gate();if(NativeLaunchPin.Hash(i)!=nh||ArgHash(i)!=ah||Safe.Hash(i.Config)!=configHash||Safe.Hash(ManifestPath(i))!=manifestHash||Safe.Hash(i.Exe)!=serverHash)throw new IOException("Данные установки или профиль изменились до запуска.");
  // A complete, independently checked Steam manifest can correct an old false
  // installer status after this explicit start. This is metadata only.
  if(!i.Installed)Engine.SaveOp(i,new InstallState(),"Installed","Проверенный существующий Steam manifest · без загрузки; исходные метаданные сохранены.");
  var ticket=new RuntimeTicket{NativeHash=nh,AsaArgsHash=ah,Nonce=Safe.NewNonce(),Schema=i.Settings.Schema,RootMarker=marker,ConfigPath=i.Config,ConfigHash=configHash,ManifestHash=manifestHash,ServerHash=serverHash,HostPath=host,HostHash=hostHash,CreatedUtc=DateTime.UtcNow};
  Safe.Write(TicketPath(i),ticket);
  var state=new LaunchState{Nonce=ticket.Nonce,Phase="Launching",UpdatedUtc=DateTime.UtcNow,Detail="Запуск текущим совместимым хостом на существующем месте."};
  Safe.Write(i.RunPath,state);return ticket;
 }
 internal static ProcessStartInfo Plan(Instance i,RuntimeTicket t){return new ProcessStartInfo{FileName=t.HostPath,Arguments=Safe.Args(new[]{"--host",i.Config,t.Nonce}),WorkingDirectory=i.Root,UseShellExecute=false,CreateNoWindow=false};}
 public static void Launch(Instance i){
  CheckStopped(i);
  using(var owner=Acquire(i)){
   i=new Instance(i.Root);CheckStopped(i);ResourcePreflight.BeforeLaunch(i);if(i.Settings.GameKey=="pz")PzWorkshopPlan.Prepare(i,new Dictionary<string,string>());
   // No binary copy. Back up the world's native data before any compatibility
   // path that may write config or explicitly reset Valheim modifiers.
   if((i.Legacy&&i.Settings.GameKey!="valheim"||i.Settings.GameKey=="valheim"&&i.Settings.ValheimApplyModifiers)&&Safe.Tree(i.GameDataRoot).Any())
     Backup.MakeBeforeCompatibleLaunch(i,x=>{},()=>CheckStopped(i));
   var t=PrepareCore(i,Application.ExecutablePath,()=>CheckStopped(i),false);
   try{using(var p=Process.Start(Plan(i,t))){if(p==null)throw new IOException("Не удалось запустить хост.");}}
   catch(Exception e){var s=i.Run;if(s!=null&&s.Nonce==t.Nonce&&s.HostPid==0){s.Phase="FailedBeforeStart";s.Detail=e.Message;s.UpdatedUtc=DateTime.UtcNow;Safe.Write(i.RunPath,s);}throw;}
  }
 }
 internal static RuntimeTicket AcceptCore(Instance i,LaunchState s,string nonce,string host,bool fixture){
  string marker=CheckOwner(i,fixture);if(s==null||s.Phase!="Launching"||s.HostPid!=0||s.GamePid!=0||s.Nonce!=nonce||!Regex.IsMatch(nonce??"",@"^[a-f0-9]{48}$"))throw new InvalidOperationException("Нет новой однозначной заявки на запуск.");
  var t=Safe.Read<RuntimeTicket>(TicketPath(i));
  if(t==null||t.Nonce!=nonce||NativeLaunchPin.Hash(i)!=t.NativeHash||ArgHash(i)!=(t.AsaArgsHash??"")||t.Schema!=i.Settings.Schema||t.RootMarker!=marker||!String.Equals(t.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)||!String.Equals(Path.GetFullPath(t.HostPath),Path.GetFullPath(host),StringComparison.OrdinalIgnoreCase)||DateTime.UtcNow-t.CreatedUtc>TimeSpan.FromMinutes(5)||t.CreatedUtc>DateTime.UtcNow.AddSeconds(5)||Safe.Hash(i.Config)!=t.ConfigHash||Safe.Hash(ManifestPath(i))!=t.ManifestHash||Safe.Hash(i.Exe)!=t.ServerHash||Safe.Hash(host)!=t.HostHash)throw new InvalidOperationException("Заявка на совместимый запуск или контрольные суммы изменились.");
  if(!i.Installed)throw new InvalidOperationException("Статус установленного сервера не подтверждён.");
  if(!fixture)ProcessGate(i);return t;
 }
 public static void Accept(Instance i,LaunchState s,string nonce){AcceptCore(i,s,nonce,Application.ExecutablePath,false);}
 public static void FailPending(Instance i,string nonce,string detail){try{var s=i.Run;var t=Safe.Read<RuntimeTicket>(TicketPath(i));if(s==null||t==null||s.Nonce!=nonce||t.Nonce!=nonce||s.HostPid!=0||s.GamePid!=0||s.Phase!="Launching"||t.Schema!=i.Settings.Schema||!String.Equals(t.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)||!String.Equals(t.HostPath,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)||Safe.Hash(Application.ExecutablePath)!=t.HostHash)return;s.Phase="FailedBeforeStart";s.Detail=Safe.Clean(detail,i.Settings);s.UpdatedUtc=DateTime.UtcNow;Safe.Write(i.RunPath,s);}catch{}}
 static bool ExactProcess(int pid,long ticks,string path){if(pid<=0||ticks<=0)return false;try{using(var p=Process.GetProcessById(pid))return !p.HasExited&&p.StartTime.ToUniversalTime().Ticks==ticks&&String.Equals(Path.GetFullPath(p.MainModule.FileName),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 sealed class Pin{public int Schema;public string Name,Hash;}
 static readonly Pin[] pins={
  new Pin{Schema=1,Name="Rockmen.exe",Hash="190c6288288097ec843c6499c2cf6fa87071fa0413439cdcb326dacd421d1840"},
  new Pin{Schema=2,Name="Rockmen-v0.2.exe",Hash="9152f3b6c25439e6231d412ce668a7e6691862b53c20f2e3e093d661c0df450c"},
  new Pin{Schema=3,Name="Rockmen-v0.3.exe",Hash="48731956b479a1ebbddaf6b41da5300ccce93b75194f0b100ab04817b0481d37"},
  new Pin{Schema=4,Name="Rockmen-v0.4.exe",Hash="2c0cf68530a89d65fd5204a133cb87382ecce1affac5629c795e1a1ce22986ee"},
  new Pin{Schema=5,Name="Rockmen-v0.5.exe",Hash="212947f1d2a1d4645b5e775610c96b15ee265523744cbe9f9c926fae3a193fb5"},
  new Pin{Schema=5,Name="Rockmen-v0.5.1.exe",Hash="e2046f8795f5de20c8c80197bf6abeae5953c563c36bb7cd668efd6dcfeda2b4"},
  new Pin{Schema=5,Name="Rockmen-v0.5.2.exe",Hash="04ad34f00a482d0011540cfb5acc71e7fcd75822ae47552e720bee11beb54497"}
 };
 static LaunchState Active(Instance i){
  CheckOwner(i);var s=i.Run;
  if(s==null||s.Phase!="Ready"&&s.Phase!="Running"&&s.Phase!="FailedActive"&&s.Phase!="StopTimedOut"||!Regex.IsMatch(s.Nonce??"",@"^[a-f0-9]{48}$"))throw new InvalidOperationException("Нет подтверждённого активного сервера.");
  string game=i.Settings.GameKey=="pz"?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"cmd.exe"):i.Exe;
  if(!ExactProcess(s.GamePid,s.GameTicks,game))throw new InvalidOperationException("Идентичность игрового процесса не подтверждена.");
  string host=CurrentHostPath();bool owned=false;
  if(File.Exists(host)&&ExactProcess(s.HostPid,s.HostTicks,host)&&File.Exists(TicketPath(i))){
   var t=Safe.Read<RuntimeTicket>(TicketPath(i));owned=t.Nonce==s.Nonce&&t.Schema==i.Settings.Schema&&String.Equals(t.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)&&String.Equals(t.HostPath,host,StringComparison.OrdinalIgnoreCase)&&t.HostHash==Safe.Hash(host);
  }
  if(!owned&&File.Exists(TicketPath(i))){string old12=Safe.Sub(Engine.AppDir,"CoopHarbor-v0.12.exe");if(File.Exists(old12)&&ExactProcess(s.HostPid,s.HostTicks,old12)&&Safe.Hash(old12)=="8dd4ac99cb90cbba55b4e5825d5c355ed199158ce5b7203abd9a39547a7d6c85"){var t12=Safe.Read<RuntimeTicket>(TicketPath(i));owned=t12.Nonce==s.Nonce&&t12.Schema==i.Settings.Schema&&String.Equals(t12.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)&&String.Equals(t12.HostPath,old12,StringComparison.OrdinalIgnoreCase)&&t12.HostHash==Safe.Hash(old12);}}
  if(!owned&&File.Exists(TicketPath(i))){string old11=Safe.Sub(Engine.AppDir,"CoopHarbor-v0.11.exe");if(File.Exists(old11)&&ExactProcess(s.HostPid,s.HostTicks,old11)&&Safe.Hash(old11)=="c305ae847a51d4a8889978c5b0b25f2b2233245564775441da655d467350e664"){var t11=Safe.Read<RuntimeTicket>(TicketPath(i));owned=t11.Nonce==s.Nonce&&t11.Schema==i.Settings.Schema&&String.Equals(t11.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)&&String.Equals(t11.HostPath,old11,StringComparison.OrdinalIgnoreCase)&&t11.HostHash==Safe.Hash(old11);}}
  if(!owned&&File.Exists(TicketPath(i))){string old10=Safe.Sub(Engine.AppDir,"CoopHarbor-v0.10.exe");if(File.Exists(old10)&&ExactProcess(s.HostPid,s.HostTicks,old10)&&Safe.Hash(old10)=="fe0ee5870024ca487ff5f3282d5cb4051ebd3c5574cc6f276481d7202fe21fc1"){var t10=Safe.Read<RuntimeTicket>(TicketPath(i));owned=t10.Nonce==s.Nonce&&t10.Schema==i.Settings.Schema&&String.Equals(t10.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)&&String.Equals(t10.HostPath,old10,StringComparison.OrdinalIgnoreCase)&&t10.HostHash==Safe.Hash(old10);}}
  if(!owned&&File.Exists(TicketPath(i))){string old9=Safe.Sub(Engine.AppDir,"CoopHarbor-v0.9.exe");if(File.Exists(old9)&&ExactProcess(s.HostPid,s.HostTicks,old9)&&Safe.Hash(old9)=="28a63f44c68988464e3e3cddd0c81531b45af23afa2c8b1bd358c8bc632efb4e"){var t9=Safe.Read<RuntimeTicket>(TicketPath(i));owned=t9.Nonce==s.Nonce&&t9.Schema==i.Settings.Schema&&String.Equals(t9.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)&&String.Equals(t9.HostPath,old9,StringComparison.OrdinalIgnoreCase)&&t9.HostHash==Safe.Hash(old9);}}
  if(!owned&&File.Exists(TicketPath(i))){string previous=Safe.Sub(Engine.AppDir,"Rockmen-v0.5.3.exe");if(File.Exists(previous)&&ExactProcess(s.HostPid,s.HostTicks,previous)&&Safe.Hash(previous)=="f07311e5970770b98bac4942fc1f70421da9975b826818e57ed8d0d540ab7969"){var old=Safe.Read<RuntimeTicket>(TicketPath(i));owned=old.Nonce==s.Nonce&&old.Schema==i.Settings.Schema&&String.Equals(old.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)&&String.Equals(old.HostPath,previous,StringComparison.OrdinalIgnoreCase)&&old.HostHash==Safe.Hash(previous);}}
  if(!owned&&File.Exists(TicketPath(i))){string prev6=Safe.Sub(Engine.AppDir,"Rockmen-v0.6.exe");if(File.Exists(prev6)&&ExactProcess(s.HostPid,s.HostTicks,prev6)&&Safe.Hash(prev6)=="fde521694424cf0fc0dba8e89ee55c87688870d4994324d55ab466e59df9ef84"){var old6=Safe.Read<RuntimeTicket>(TicketPath(i));owned=old6.Nonce==s.Nonce&&old6.Schema==i.Settings.Schema&&String.Equals(old6.ConfigPath,i.Config,StringComparison.OrdinalIgnoreCase)&&String.Equals(old6.HostPath,prev6,StringComparison.OrdinalIgnoreCase)&&old6.HostHash==Safe.Hash(prev6);}}
  if(!owned)foreach(var pin in pins.Where(x=>x.Schema==i.Settings.Schema)){string p=Safe.Sub(Engine.AppDir,pin.Name);if(File.Exists(p)&&ExactProcess(s.HostPid,s.HostTicks,p)&&Safe.Hash(p)==pin.Hash){owned=true;break;}}
  if(!owned)throw new InvalidOperationException("Хост не совпадает с проверенным протоколом; оставляем только просмотр.");
  return s;
 }
 public static bool CanControl(Instance i){try{Active(i);return true;}catch{return false;}}
 public static bool AutomaticStopFor(Instance i){
  if(!Adapters.AutomaticStopFor(i))return false;
  if(i.Settings.GameKey!="7dtd")return true;
  try{var s=Active(i);string host=CurrentHostPath();return ExactProcess(s.HostPid,s.HostTicks,host);}catch{return false;}
 }
 public static void RequestStop(Instance i){var s=Active(i);if(!AutomaticStopFor(i))throw new InvalidOperationException(Adapters.StopAdvice(i.Settings.GameKey));var check=i.Run;if(check.Nonce!=s.Nonce||check.HostPid!=s.HostPid||check.HostTicks!=s.HostTicks||check.GamePid!=s.GamePid||check.GameTicks!=s.GameTicks||check.Phase!=s.Phase)throw new IOException("Состояние изменилось.");Safe.Write(i.StopPath,new StopRequest{Nonce=s.Nonce,Utc=DateTime.UtcNow});}
}
}
