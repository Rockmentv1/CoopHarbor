using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Rockmen {
public sealed class ExternalServer {
 public string GameKey,Path,Source,Status;
 public bool Complete,Stopped;
 public override string ToString(){return Game.By(GameKey).Name+" · "+Source;}
}
public static class Adoption {
 static string ParentRoot(Instance i){return Path.GetDirectoryName(Path.GetDirectoryName(i.Root));}
 public static bool ProcessMayUse(string install,Game game) {
  string[] names=game.Key=="pz"?new[]{"java","javaw","ProjectZomboid64"}:new[]{Path.GetFileNameWithoutExtension(game.Exe)};
  string prefix=Path.GetFullPath(install).TrimEnd('\\')+"\\";
  foreach(string n in names)foreach(var p in Process.GetProcessesByName(n))using(p){
   try{if(p.HasExited)continue;string f=Path.GetFullPath(p.MainModule.FileName);if(f.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return true;
    // Unmanaged PZ can launch java outside the folder. Do not guess its working directory.
    if(game.Key=="pz"){
     if(n=="ProjectZomboid64")continue; // a verified client starts from a different installed path
     // A managed bundled JVM belonging to a different proved server cannot be confused with this installation.
     string otherRoot=Directory.GetParent(Path.GetDirectoryName(f))==null?"":Directory.GetParent(Path.GetDirectoryName(f)).FullName;
     if(!String.IsNullOrEmpty(otherRoot)&&Path.GetFileName(otherRoot).Equals("jre64",StringComparison.OrdinalIgnoreCase)){
      string installOther=Path.GetDirectoryName(otherRoot);
      if(Path.GetFileName(installOther).Equals("server",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(installOther,"StartServer64.bat"))){try{var other=new Instance(Path.GetDirectoryName(installOther));var od=Directory.GetParent(other.Root);if(other.Settings.GameKey=="pz"&&od.Name.Equals("instances",StringComparison.OrdinalIgnoreCase)&&od.Parent!=null&&File.Exists(Engine.DataRootOwner(od.Parent.FullName))&&File.ReadAllText(Engine.DataRootOwner(od.Parent.FullName))=="ROCKMEN-ROOT-V5"&&String.Equals(other.Install,installOther,StringComparison.OrdinalIgnoreCase))continue;}catch{/* fail closed below */}}
     }
     return true; // generic or unreadable Java: no assumption about its server data
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}catch{return true;}
  }return false;
 }
 public static void CheckStopped(Instance i,bool fixture=false){
  if(!i.Legacy)throw new InvalidOperationException("Профиль уже новой версии.");
  var tx=Safe.Sub(i.Root,"edit-transaction.xml");
  if(File.Exists(tx)&&Safe.Read<EditTransaction>(tx).Pending)throw new InvalidOperationException("Предыдущий импорт/настройка ещё не подтверждены.");
  var run=i.Run;var op=i.Operation;
  if(run!=null&&(run.Phase!="Stopped"&&run.Phase!="FailedBeforeStart"||Safe.Alive(run.HostPid,run.HostTicks)||Safe.Alive(run.GamePid,run.GameTicks)))throw new InvalidOperationException("Старый сервер работает или завершение неизвестно.");
  if(op!=null&&(op.Phase=="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks)))throw new InvalidOperationException("SteamCMD ещё работает или прежняя операция не завершилась.");
  if(!fixture){
   string oldRoot=ParentRoot(i),marker=Engine.DataRootOwner(oldRoot);Safe.DataRoot(oldRoot);
   if(!File.Exists(marker)||File.ReadAllText(marker)!="ROCKMEN-ROOT-V"+i.Settings.Schema)throw new InvalidOperationException("Старый каталог не соответствует версии.");
   if(ProcessMayUse(i.Install,i.Settings.Game)||SteamRunner.Active(Engine.SteamExe(oldRoot)))throw new InvalidOperationException("Старый сервер или SteamCMD ещё запущен либо их состояние неизвестно.");
  }
 }
 public static string Status(Instance i){
  var proof=SteamReceipt.Check(i.Install,i.Settings.Game);
  try{CheckStopped(i);return (proof.Complete?proof.Detail:"Нет полной установки: "+proof.Detail)+" · остановлен; перенос возможен после проверки конфигурации.";}
  catch(Exception e){return (proof.Complete?proof.Detail:"Нет подтверждения установки")+" · перенос заблокирован: "+e.Message;}
 }
 static bool ContainsPath(string text,string path) {
  return text.IndexOf(path,StringComparison.OrdinalIgnoreCase)>=0||text.IndexOf(path.Replace('\\','/'),StringComparison.OrdinalIgnoreCase)>=0||text.IndexOf(path.Replace("\\","\\\\"),StringComparison.OrdinalIgnoreCase)>=0;
 }
 static void CheckPaths(Instance i) {
  // Reject any unreviewed live config reference to the old root; historical logs and
  // backup receipts are deliberately not interpreted as operational config.
  if(!String.IsNullOrEmpty(i.Settings.IndependentBackupRoot)&&ContainsPath(i.Settings.IndependentBackupRoot,i.Root))throw new InvalidOperationException("Независимая папка копий ссылается на прежний каталог. Измените её в старой версии.");
  var configs=new List<string>();
  if(i.Settings.GameKey=="asa"){
   string d=Safe.Sub(i.Install,@"ShooterGame\Saved\Config\WindowsServer");if(Directory.Exists(d))configs.AddRange(Directory.GetFiles(d,"*.ini"));
  }
  if(i.Settings.GameKey=="7dtd"){
   if(File.Exists(i.PrivateXml))configs.Add(i.PrivateXml);
   string stock=Safe.Sub(i.Install,"serverconfig.xml");if(File.Exists(stock))configs.Add(stock);
  }
  if(i.Settings.GameKey=="pz"){
   string d=Safe.Sub(i.Data,"Server");if(Directory.Exists(d))configs.AddRange(Directory.GetFiles(d,"*.ini"));
   string script=Safe.Sub(i.Install,"rockmen-start.bat");if(File.Exists(script))configs.Add(script);
  }
  foreach(string f in configs){
   Safe.GuardExisting(f);if(new FileInfo(f).Length>4*1024*1024)throw new IOException("Слишком большой конфигурационный файл; автоматический перенос не выполняется.");
   if(ContainsPath(File.ReadAllText(f),i.Root))throw new InvalidOperationException("В рабочей конфигурации есть абсолютная ссылка на старую папку: "+Path.GetFileName(f)+". Безопаснее перенести мир, не перемещая программу.");
  }
  // With native mods a move may break uninspectable path dependencies.
  if((i.Settings.GameKey=="asa"&&!String.IsNullOrEmpty(i.Settings.ArkModIds))||(i.Settings.GameKey=="pz"&&(!String.IsNullOrEmpty(i.Settings.PzModIds)||!String.IsNullOrEmpty(i.Settings.PzWorkshopItems))))throw new InvalidOperationException("Профиль с активными модами требует ручной проверки зависимостей перед переносом.");
  if(i.Settings.GameKey=="valheim"&&Directory.Exists(Safe.Sub(i.Install,"BepInEx")))throw new InvalidOperationException("Обнаружен сторонний загрузчик модов; перенос программных зависимостей не подтверждён.");
  if(i.Settings.GameKey=="7dtd"&&Directory.Exists(Safe.Sub(i.Install,"Mods"))&&Directory.GetDirectories(Safe.Sub(i.Install,"Mods")).Any(x=>!Path.GetFileName(x).Equals("0_TFP_Harmony",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Есть сторонние моды; перенесите мир отдельно.");
 }
 static void TreeGuard(string path,int depth,ref int count){
  if(depth>32||++count>180000)throw new IOException("Слишком большое/глубокое дерево для безопасной проверки перемещения.");
  Safe.GuardExisting(path);
  foreach(string p in Directory.EnumerateFileSystemEntries(path)){if(++count>180000)throw new IOException("Превышен лимит проверки.");var a=File.GetAttributes(p);if((a&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)throw new IOException("В каталоге есть ссылка или недоступный файл: "+Path.GetFileName(p));if((a&FileAttributes.Directory)!=0)TreeGuard(p,depth+1,ref count);}
 }
 static void ByteWrite(string path,byte[] content){
  Safe.GuardExisting(path);string tmp=path+".restore-"+Guid.NewGuid().ToString("N").Substring(0,16);using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){f.Write(content,0,content.Length);f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
 }
 public static Instance Move(Instance old,string targetRoot,Action<string> log){
  targetRoot=Safe.DataRoot(targetRoot);Engine.InitRoot(targetRoot);
  var issues=new List<string>();foreach(var i in Engine.List(targetRoot,issues)){if(old.Settings.Port<=i.Settings.Port+i.Settings.Game.PortCount-1&&i.Settings.Port<=old.Settings.Port+old.Settings.Game.PortCount-1)throw new InvalidOperationException("Порт пересекается с новым профилем. Сначала устраните конфликт.");}
  if(issues.Count>0)throw new InvalidOperationException("Есть нечитаемые новые профили. Перенос заблокирован.");
  return Transfer(old,Safe.Sub(targetRoot,"instances"),log,false);
 }
 // Also used by isolated fixture tests; only Move() is exposed in application UI.
 internal static Instance Transfer(Instance old,string targetInstances,Action<string> log,bool fixture){
  CheckStopped(old,fixture);CheckPaths(old);int entries=0;TreeGuard(old.Root,0,ref entries);
  string target=Safe.Sub(targetInstances,old.Settings.Id);
  if(!String.Equals(Path.GetPathRoot(old.Root),Path.GetPathRoot(target),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Перенос без копирования возможен только на том же томе.");
  if(Directory.Exists(target)||File.Exists(target))throw new InvalidOperationException("Новый каталог уже существует.");
  var proof=SteamReceipt.Check(old.Install,old.Settings.Game);
  byte[] settings=File.ReadAllBytes(old.Config),op=File.Exists(old.OperationPath)?File.ReadAllBytes(old.OperationPath):null;string oldProtection=PostStop.ReceiptPath(old);byte[] protection=File.Exists(oldProtection)?File.ReadAllBytes(oldProtection):null;
  string beforeCfg=Safe.Hash(old.Config),beforeExe=proof.Complete?Safe.Hash(old.Exe):null;
  string mf=proof.Complete?Safe.Sub(old.Install,@"steamapps\appmanifest_"+old.Settings.Game.AppId+".acf"):null;
  string beforeManifest=mf==null?null:Safe.Hash(mf);
  CheckStopped(old,fixture);if(Safe.Hash(old.Config)!=beforeCfg)throw new IOException("Конфигурация источника изменилась во время проверки.");
  log("Каталог остановлен; переносим управление на том же томе без копирования игровых файлов.");
  Directory.Move(old.Root,target);
  string cfg=Safe.Sub(target,"instance.xml"),operation=Safe.Sub(target,"operation.xml"),receipt=Safe.Sub(target,"adoption-v05-"+Guid.NewGuid().ToString("N").Substring(0,16));
  try{
   Directory.CreateDirectory(receipt);ByteWrite(Safe.Sub(receipt,"instance-original.xml"),settings);if(op!=null)ByteWrite(Safe.Sub(receipt,"operation-original.xml"),op);if(protection!=null)ByteWrite(Safe.Sub(receipt,"protection-original.xml"),protection);
   Safe.TextWrite(Safe.Sub(receipt,"source.txt"),"Original: "+old.Root+"\r\nMoved: "+DateTime.UtcNow.ToString("o")+"\r\nConfig SHA256: "+beforeCfg+"\r\nManifest SHA256: "+beforeManifest+"\r\nExecutable SHA256: "+beforeExe);
   var s=Safe.Read<ServerSettings>(cfg);s.Schema=5;Safe.Validate(s);Safe.Write(cfg,s);
   var next=new Instance(target);
   if(proof.Complete){
    var after=SteamReceipt.Check(next.Install,s.Game);
    if(!after.Complete||after.Build!=proof.Build||Safe.Hash(next.Exe)!=beforeExe||Safe.Hash(Safe.Sub(next.Install,@"steamapps\appmanifest_"+s.Game.AppId+".acf"))!=beforeManifest)throw new IOException("Повторная проверка установки после перемещения не пройдена.");
    Engine.SaveOp(next,new InstallState(),"Installed","Принят ранее установленный сервер: "+after.Detail);
   }
   if(protection!=null){var pr=PostStop.Receipt(next);string prefix=old.Root.TrimEnd('\\')+"\\";if(!String.IsNullOrEmpty(pr.LastIndependentPath)&&pr.LastIndependentPath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("Независимая копия ошибочно находится внутри перемещаемого каталога.");if(!String.IsNullOrEmpty(pr.LastLocalPath)&&pr.LastLocalPath.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){string rebased=Safe.Sub(next.Root,pr.LastLocalPath.Substring(prefix.Length));if(!File.Exists(rebased)||String.IsNullOrEmpty(pr.LastLocalHash)||!String.Equals(Safe.Hash(rebased),pr.LastLocalHash,StringComparison.OrdinalIgnoreCase))throw new IOException("Не удалось перепроверить локальную резервную копию после переноса.");pr.LastLocalPath=rebased;Safe.Write(PostStop.ReceiptPath(next),pr);}}
   next.EnsureIdle();
   log("Управление перенесено; старый профиль больше не отображается в прежней версии. Повторное скачивание не запускалось.");
   return next;
  }catch(Exception e){
   try{ByteWrite(cfg,settings);if(op!=null)ByteWrite(operation,op);else if(File.Exists(operation))File.Delete(operation);if(protection!=null)ByteWrite(Safe.Sub(target,"protection.xml"),protection);if(Directory.Exists(old.Root))throw new IOException("Старый путь занят.");Directory.Move(target,old.Root);if(Safe.Hash(old.Config)!=beforeCfg)throw new IOException("Контрольная сумма старой конфигурации изменилась.");}
   catch(Exception rollback){throw new IOException("Перенос остановлен, автоматический откат не подтверждён. Сохраните оба пути: "+old.Root+" и "+target+". Ошибка отката: "+rollback.Message,e);}
   throw new IOException("Перенос отменён, исходный путь восстановлен и конфигурация проверена: "+e.Message,e);
  }
 }
 public static List<ExternalServer> FindExternal(string key,DiscoveryScope scope){
  var result=new List<ExternalServer>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var g=Game.By(key);
  foreach(string steam in scope.SteamRoots.Take(8))try{
   foreach(string lib in SteamCatalog.Libraries(steam).Take(32))try{
    var a=SteamCatalog.Manifest(lib,g.AppId,true);
    if(a==null||!seen.Add(a.Path))continue;
    bool exe=File.Exists(Safe.Sub(a.Path,g.Exe)),stopped=!ProcessMayUse(a.Path,g);
    result.Add(new ExternalServer{GameKey=key,Path=a.Path,Source="Выделенный сервер Steam (AppID "+g.AppId+")",Complete=exe&&a.State=="4",Stopped=stopped,Status=(exe&&a.State=="4"?"Manifest Fully Installed + файл запуска":"Установка не подтверждена")+" · "+(stopped?"процесс по пути не найден":"возможно запущен")});
   }catch{}
  }catch{}
  return result;
 }
}
sealed class ExternalWindow:Form{
 readonly ListBox list;readonly Label detail;List<ExternalServer> found=new List<ExternalServer>();string game;UiLifetime life;
 public ExternalWindow(string key){
  game=key;life=new UiLifetime(this);Theme.Base(this);Text="CoopHarbor · Другие выделенные серверы";Size=new System.Drawing.Size(850,485);
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),RowCount=4,ColumnCount=1};panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(panel);
  panel.Controls.Add(Theme.Label("Установки из библиотек Steam",20,true));list=new ListBox{Dock=DockStyle.Fill,Font=Theme.Font(11),BorderStyle=BorderStyle.FixedSingle};panel.Controls.Add(list);
  detail=Theme.Label("Поиск…",11);detail.MaximumSize=new System.Drawing.Size(780,0);panel.Controls.Add(detail);
  var b=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};b.Controls.Add(Theme.Button("Открыть папку",(s,e)=>{var a=list.SelectedItem as ExternalServer;if(a!=null)Process.Start("explorer.exe",Safe.Quote(a.Path));}));b.Controls.Add(Theme.Button("Закрыть",(s,e)=>Close()));panel.Controls.Add(b);
  list.SelectedIndexChanged+=(s,e)=>{var a=list.SelectedItem as ExternalServer;if(a!=null)detail.Text=a.Path+"\n"+a.Status+"\nЭто сторонняя установка. Не захватываем чужой процесс и не перезаписываем каталог Steam. Создайте новый профиль и перенесите обнаруженный мир." ;};
  Shown+=async(s,e)=>{var task=Task.Run(()=>Adoption.FindExternal(game,DiscoveryScope.Current(game)));var done=await Task.WhenAny(task,Task.Delay(10000));if(!life.Alive(detail))return;if(done!=task){detail.Text="Часть библиотек недоступна. Повторите поиск позже.";return;}try{found=task.Result;foreach(var x in found)list.Items.Add(x);if(found.Count>0)list.SelectedIndex=0;else detail.Text="Выделенные серверы в проверенных библиотеках Steam не найдены. Старые профили CoopHarbor показаны в основном списке; миры можно найти автоматически.";}catch(Exception ex){detail.Text=ex.Message;}};
 }
}
}
