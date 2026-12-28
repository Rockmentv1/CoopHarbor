using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
namespace Rockmen {
public sealed class ProtectionReceipt {
 public DateTime LastAttemptUtc,LastLocalVerifiedUtc,LastIndependentVerifiedUtc;
 public string LastLocalPath,LastLocalHash,LastIndependentPath,LastIndependentHash,LocalStatus,IndependentStatus,ClientStatus,Quality;
 public bool SameVolume;
}
public static class PostStop {
 public static string ReceiptPath(Instance i){return Safe.Sub(i.Root,"protection.xml");}
 public static ProtectionReceipt Receipt(Instance i){
  string p=ReceiptPath(i);return File.Exists(p)?Safe.Read<ProtectionReceipt>(p):new ProtectionReceipt{LocalStatus="Нет проверенной копии",IndependentStatus="Независимая копия не настроена",ClientStatus="Экспорт не выполнялся"};
 }
 static void Record(Instance i,ProtectionReceipt r){Safe.Write(ReceiptPath(i),r);}
 public static List<string> ModReferences(Instance i){
  var s=i.Settings;var refs=new List<string>();
  try{
   if(s.GameKey=="asa"&&!String.IsNullOrEmpty(s.ArkModIds))refs.Add("CurseForge:"+Mods.NumericIds(s.ArkModIds,","));
   if(s.GameKey=="pz"){string w=Mods.CurrentPzWorkshop(i),m=Mods.CurrentPzMods(i);if(w.Length>0)refs.Add("WorkshopItems:"+w);if(m.Length>0)refs.Add("Mods:"+m);}
   string folder=s.GameKey=="7dtd"?Safe.Sub(i.Install,"Mods"):s.GameKey=="valheim"?Safe.Sub(i.Install,@"BepInEx\plugins"):null;
   if(folder!=null&&Directory.Exists(folder))foreach(string p in Directory.EnumerateDirectories(folder).Take(500)){Safe.GuardExisting(p);refs.Add("Локальная папка мода:"+Path.GetFileName(p));}
  }catch{refs.Add("Некоторые ссылки на моды не прочитаны; проверка состава модов требуется отдельно.");}
  return refs;
 }
 public static string NormalizeDirectory(string raw){
  if(String.IsNullOrWhiteSpace(raw))return "";
  if(!Path.IsPathRooted(raw)||raw.Any(Char.IsControl))throw new InvalidOperationException("Выберите абсолютную папку отдельного диска или NAS.");
  string p=Path.GetFullPath(raw).TrimEnd('\\');
  if(p.IndexOf(@"\userdata\",StringComparison.OrdinalIgnoreCase)>=0||p.EndsWith(@"\userdata",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Запись в Steam userdata/remote cache запрещена.");
  if(p.Length<3)throw new InvalidOperationException("Выберите папку, а не корень диска.");
  return p;
 }
 public static bool SameVolume(string a,string b){return String.Equals(Path.GetPathRoot(a),Path.GetPathRoot(b),StringComparison.OrdinalIgnoreCase);}
 static void Owned(Instance i,LaunchState state){
  var r=i.Run;if(r==null||r.Nonce!=state.Nonce||r.Phase!="BackingUp"||Safe.Alive(r.GamePid,r.GameTicks))throw new InvalidOperationException("Нет подтверждённого завершения собственного игрового процесса.");
  using(var me=Process.GetCurrentProcess())if(r.HostPid!=me.Id||r.HostTicks!=me.StartTime.ToUniversalTime().Ticks)throw new InvalidOperationException("Резервная копия не принадлежит текущему диспетчеру.");
  var op=i.Operation;if(op!=null&&(op.Phase=="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks)))throw new InvalidOperationException("Не завершилась установка SteamCMD.");
 }
 static string IndependentDest(Instance i,string baseRoot){
  string root=NormalizeDirectory(baseRoot);
  if(root.Equals(i.Root,StringComparison.OrdinalIgnoreCase)||root.StartsWith(i.Root+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Независимая копия не должна находиться внутри экземпляра.");
  Safe.GuardExisting(root);if(!Directory.Exists(root))throw new IOException("Выбранная папка независимого хранилища недоступна.");
  string parent=Safe.Sub(root,"RockmenBackups"),dest=Safe.Sub(parent,i.Settings.Id);Directory.CreateDirectory(dest);return dest;
 }
 sealed class MirrorResult {public string Path,Hash,Error;public bool Verified;}
 static readonly object CopySync=new object();
 static readonly Dictionary<string,Task<MirrorResult>> Mirrors=new Dictionary<string,Task<MirrorResult>>(StringComparer.OrdinalIgnoreCase);
 static MirrorResult MirrorWorker(string source,string hash,Instance i,string destBase,CancellationToken cancel,Action pulse){
  try{
   pulse();string dest=IndependentDest(i,destBase);cancel.ThrowIfCancellationRequested();pulse();
   string file=Safe.Sub(dest,Path.GetFileNameWithoutExtension(source)+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".zip");string partial=file+".partial";
   long expected=new FileInfo(source).Length,count=0;string computed;
   using(var sha=SHA256.Create())using(var src=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var dst=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    byte[] b=new byte[1024*1024];int n;while((n=src.Read(b,0,b.Length))>0){cancel.ThrowIfCancellationRequested();dst.Write(b,0,n);sha.TransformBlock(b,0,n,b,0);count+=n;pulse();}
    sha.TransformFinalBlock(new byte[0],0,0);computed=Safe.Hex(sha.Hash);dst.Flush(true);
   }
   if(count!=expected||computed!=hash)throw new IOException("Хеш локальной копии изменился.");
   pulse();string readback;
   using(var sha=SHA256.Create())using(var f=new FileStream(partial,FileMode.Open,FileAccess.Read,FileShare.Read)){
    byte[] b=new byte[1024*1024];int n;long bytes=0;while((n=f.Read(b,0,b.Length))>0){cancel.ThrowIfCancellationRequested();sha.TransformBlock(b,0,n,b,0);bytes+=n;pulse();}
    sha.TransformFinalBlock(new byte[0],0,0);readback=Safe.Hex(sha.Hash);if(bytes!=expected)throw new IOException("Размер независимой копии не совпал.");
   }
   if(readback!=hash)throw new IOException("SHA-256 независимой копии не совпал.");cancel.ThrowIfCancellationRequested();File.Move(partial,file);return new MirrorResult{Verified=true,Path=file,Hash=readback};
  }catch(Exception e){return new MirrorResult{Error=e.Message};}
 }
 static MirrorResult Mirror(Instance i,string source,string hash,string destBase,Action<string> log){
  string key=i.Root+"|"+source;var cancel=new CancellationTokenSource();long progress=DateTime.UtcNow.Ticks;Action pulse=()=>Interlocked.Exchange(ref progress,DateTime.UtcNow.Ticks);
  Task<MirrorResult> task;
  lock(CopySync){Task<MirrorResult> old;if(Mirrors.TryGetValue(key,out old)&&!old.IsCompleted)return new MirrorResult{Error="Предыдущая копия ещё ждёт ответ диска; повтор не запущен."};task=Task.Run(()=>MirrorWorker(source,hash,i,destBase,cancel.Token,pulse));Mirrors[key]=task;}
  log("Копирование проверенного ZIP в отдельное хранилище. Старые поколения не удаляются.");
  while(!task.Wait(500)){
   if(DateTime.UtcNow.Ticks-Interlocked.Read(ref progress)>TimeSpan.FromSeconds(30).Ticks){cancel.Cancel();return new MirrorResult{Error="Независимое хранилище не отвечает более 30 секунд. Финальный файл не подтверждён; локальная копия сохранена."};}
  }
  return task.Result;
 }
 static void UpdateMirror(Instance i,ProtectionReceipt r,Action<string> log){
  if(String.IsNullOrWhiteSpace(i.Settings.IndependentBackupRoot)){r.IndependentStatus="Не настроено. Копия на одном HDD не защищает от физического отказа.";return;}
  r.SameVolume=SameVolume(i.Root,i.Settings.IndependentBackupRoot);
  if(String.IsNullOrEmpty(r.LastLocalPath)||String.IsNullOrEmpty(r.LastLocalHash))throw new InvalidOperationException("Нет локальной проверенной копии.");
  var result=Mirror(i,r.LastLocalPath,r.LastLocalHash,i.Settings.IndependentBackupRoot,log);
  if(result.Verified){r.LastIndependentPath=result.Path;r.LastIndependentHash=result.Hash;r.LastIndependentVerifiedUtc=DateTime.UtcNow;r.IndependentStatus=r.SameVolume?"SHA совпал, но том тот же — не защита от отказа диска.":"SHA совпал. Убедитесь, что назначение действительно на независимом носителе/NAS.";log("Вторая копия проверена SHA-256.");}
  else {r.IndependentStatus="Не подтверждено: "+result.Error;log(r.IndependentStatus);}
 }
 static MirrorResult DirectIndependent(Instance i,LaunchState state,string quality,Action<string> log){
  var cancel=new CancellationTokenSource();long progress=DateTime.UtcNow.Ticks;Action pulse=()=>Interlocked.Exchange(ref progress,DateTime.UtcNow.Ticks);
  var task=Task.Run(()=>{try{string dest=IndependentDest(i,i.Settings.IndependentBackupRoot);pulse();
   string file=Backup.MakeAfterExit(i,x=>{pulse();log(x);},dest,quality,state.ExitCode,()=>{cancel.Token.ThrowIfCancellationRequested();Owned(i,state);});
   cancel.Token.ThrowIfCancellationRequested();return new MirrorResult{Verified=true,Path=file,Hash=Safe.Hash(file)};
  }catch(Exception e){return new MirrorResult{Error=e.Message};}});
  while(!task.Wait(500)){if(DateTime.UtcNow.Ticks-Interlocked.Read(ref progress)>TimeSpan.FromSeconds(90).Ticks){cancel.Cancel();return new MirrorResult{Error="Нет прогресса записи в независимое хранилище; новый архив не подтверждён."};}}
  return task.Result;
 }
 public static string AfterExit(Instance i,LaunchState state,bool requestedGraceful,Action<string> log){
  var r=Receipt(i);bool worldPresent=false;try{worldPresent=Backup.HasNativeWorld(i,Safe.Tree(i.GameDataRoot));}catch{/* quality remains unverified */}r.LastAttemptUtc=DateTime.UtcNow;r.Quality=requestedGraceful&&state.ExitCode==0&&worldPresent?"graceful-requested":"unverified-exit";r.LocalStatus="Создаётся новая версия";
  Record(i,r);
  try{
   Owned(i,state);
   string file=Backup.MakeAfterExit(i,log,i.Backups,r.Quality,state.ExitCode,()=>Owned(i,state));
   string sha=Safe.Hash(file);r.LastLocalPath=file;r.LastLocalHash=sha;r.LastLocalVerifiedUtc=DateTime.UtcNow;
   r.LocalStatus=!worldPresent?"SHA проверен у файлов архива; нативные файлы мира не обнаружены, это не доказательство сохранённой игры.":r.Quality=="graceful-requested"?"SHA проверен; был запрос штатной остановки, код выхода 0 (не доказательство игровой загрузки).":"SHA проверен; остановка/сохранение мира не подтверждены. Предыдущие поколения сохранены.";
   Record(i,r);
  }catch(Exception e){
   r.LocalStatus="Автокопия на локальном диске не создана/не подтверждена: "+e.Message;Record(i,r);log(r.LocalStatus);
   if(!String.IsNullOrWhiteSpace(i.Settings.IndependentBackupRoot)&&!SameVolume(i.Root,i.Settings.IndependentBackupRoot)){
    log("Пробуем создать новый проверенный архив непосредственно во втором хранилище.");
    var direct=DirectIndependent(i,state,r.Quality,log);
    if(direct.Verified){r.LastIndependentPath=direct.Path;r.LastIndependentHash=direct.Hash;r.LastIndependentVerifiedUtc=DateTime.UtcNow;r.IndependentStatus="Создан и проверен новый архив сразу во втором хранилище; локальный архив текущего поколения не создан.";}
    else r.IndependentStatus="Новая копия во втором хранилище не подтверждена: "+direct.Error;
   }
   Record(i,r);return r.LocalStatus+" "+r.IndependentStatus;
  }
  try{UpdateMirror(i,r,log);}catch(Exception e){r.IndependentStatus="Не подтверждено: "+e.Message;}
  Record(i,r);
  if(i.Settings.ClientExportEnabled&&i.Settings.GameKey=="valheim"){
   if(r.Quality!="graceful-requested")r.ClientStatus="Не экспортирован: штатная остановка не подтверждена. Проверенная копия остаётся доступной.";
   else try{
    string client=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"AppData\LocalLow\IronGate\Valheim\worlds_local");
    r.ClientStatus=ClientWorldExport.CopyValheim(i,client,true,log);
   }catch(Exception e){r.ClientStatus="Отложенный экспорт: "+e.Message+"; используйте проверенный ZIP.";}
  }else r.ClientStatus="Клиентский экспорт не включён. Steam Cloud управляется игрой.";
  Record(i,r);return r.LocalStatus+" "+r.IndependentStatus;
 }
 public static void SaveOptions(Instance i,bool automatic,string independentRoot,bool clientExport){
  string root=NormalizeDirectory(independentRoot);
  using(var edit=ProfileEditLease.Open(i)){
   edit.Current.Settings.AutoBackupAfterStop=automatic;edit.Current.Settings.IndependentBackupRoot=root;
   edit.Current.Settings.ClientExportEnabled=edit.Current.Settings.GameKey=="valheim"&&clientExport;edit.CommitSettings();
  }
 }
 public static ProtectionReceipt RetryMirror(Instance i,Action<string> log){
  using(var edit=ProfileEditLease.Open(i)){
   i=edit.Current;var r=Receipt(i);if(String.IsNullOrEmpty(r.LastLocalPath)||Safe.Hash(r.LastLocalPath)!=r.LastLocalHash)throw new InvalidOperationException("Последняя проверенная локальная копия недоступна или её SHA-256 изменился.");
   Backup.Verify(r.LastLocalPath,log);edit.Check();UpdateMirror(i,r,log);edit.Check();Record(i,r);return r;
  }
 }
 public static string Summary(Instance i){
  var r=Receipt(i);
  return "Защита мира: "+(i.Settings.AutoBackupAfterStop?"автокопия при остановке включена":"автокопия выключена")+"\r\nПоследняя проверенная локальная копия: "+(r.LastLocalVerifiedUtc==DateTime.MinValue?"нет":r.LastLocalVerifiedUtc.ToLocalTime().ToString("g"))+"\r\n"+r.LocalStatus+(String.IsNullOrEmpty(r.LastLocalPath)?"":"\r\nZIP: "+r.LastLocalPath)+"\r\nПоследняя независимая копия: "+(r.LastIndependentVerifiedUtc==DateTime.MinValue?"нет":r.LastIndependentVerifiedUtc.ToLocalTime().ToString("g"))+"\r\n"+r.IndependentStatus+(String.IsNullOrEmpty(r.LastIndependentPath)?"":"\r\nВторая копия: "+r.LastIndependentPath)+"\r\n"+r.ClientStatus;
 }
}
public static class ClientWorldExport {
 public static string CopyValheim(Instance i,string clientWorlds,bool checkProcess,Action<string> log){
  if(i.Settings.GameKey!="valheim")throw new InvalidOperationException("Нативный клиентский экспорт доступен только для Valheim.");
  if(checkProcess&&Process.GetProcessesByName("valheim").Any())throw new InvalidOperationException("Клиент Valheim запущен.");
  Safe.GuardExisting(clientWorlds);if(!Directory.Exists(clientWorlds))throw new InvalidOperationException("Нет штатной локальной папки worlds_local клиента.");
  var found=Migration.Discover("valheim",i.Data).Where(c=>c.World.Equals(i.Settings.World,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(c.NativePath).Equals(i.Settings.World,StringComparison.OrdinalIgnoreCase)).ToList();
  if(found.Count!=1)throw new InvalidOperationException("Нет однозначной полной нативной папки мира; legacy-пары и неясные форматы экспортируются вручную.");
  string source=found[0].NativePath,name=i.Settings.World;
  string parent=Path.GetDirectoryName(clientWorlds);string target=Safe.Sub(clientWorlds,name);
  foreach(string dir in new[]{clientWorlds,Safe.Sub(parent,"worlds")}){
   if(!Directory.Exists(dir))continue;Safe.GuardExisting(dir);
   if(Directory.EnumerateFileSystemEntries(dir).Any(p=>Path.GetFileName(p).Equals(name,StringComparison.OrdinalIgnoreCase)||Path.GetFileName(p).StartsWith(name+".",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(p).StartsWith(name+"_backup",StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("В клиенте уже существует мир с этим именем. Ничего не перезаписываем.");
  }
  long total=0;var files=Safe.Tree(source).ToList();foreach(string f in files)checked{total+=new FileInfo(f).Length;}Safe.Space(parent,total+64*1024*1024L);
  string stage=Safe.Sub(parent,"Rockmen-export-pending-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
  foreach(string f in files)VerifiedFiles.Copy(f,Safe.Sub(stage,f.Substring(source.TrimEnd('\\').Length+1)));
  if(checkProcess&&Process.GetProcessesByName("valheim").Any())throw new InvalidOperationException("Клиент запущен в процессе копирования; проверенная копия осталась в "+stage);
  if(Directory.Exists(target)||File.Exists(target)||Directory.EnumerateFileSystemEntries(clientWorlds).Any(p=>Path.GetFileName(p).StartsWith(name+".",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Мир появился в клиенте; копия сохранена отдельно в "+stage);
  Directory.Move(stage,target);log("Нативный мир скопирован без замены в worlds_local. Steam Cloud upload не подтверждён.");
  return "Мир проверенно добавлен в worlds_local. В меню Valheim Manage saves можно перенести его в Cloud; CoopHarbor не пишет в Steam cache и не подтверждает загрузку.";
 }
}
public sealed class ProtectionWindow:Form {
 Instance i;CheckBox auto,client;TextBox dest,report;Button retry;UiLifetime life;
 public ProtectionWindow(Instance instance){
  i=instance;i.EnsureIdle();life=new UiLifetime(this);var frame=DialogLayout.Frame(this,"Защита мира","300+ часов должны пережить отказ диска. После наблюдаемого выхода сервера создаём отдельный ZIP и проверяем SHA-256. Копия на том же HDD не защищает от его отказа.",940,710);
  var grid=DialogLayout.Fields();frame.Controls.Add(grid,0,2);
  auto=new CheckBox{Text="Автоматическая версия после остановки сервера",Checked=i.Settings.AutoBackupAfterStop,AutoSize=true};DialogLayout.Row(grid,"Автокопия",auto);
  dest=Theme.Box(i.Settings.IndependentBackupRoot);DialogLayout.Row(grid,"Отдельный диск / NAS",dest);
  DialogLayout.Row(grid,"",Theme.Button("Обзор…",(o,e)=>{using(var f=new FolderBrowserDialog{Description="Выберите доверенную папку другого физического диска или NAS",ShowNewFolderButton=false})if(f.ShowDialog(this)==DialogResult.OK)dest.Text=f.SelectedPath;}));
  var note=Theme.Label("Например E:\\RockmenBackups. Папка не используется до вашего подтверждения. CoopHarbor проверяет байты независимой копии, но не может доказать физическую независимость всех дисковых томов. Старые версии не удаляются. Для защиты между остановками используйте штатные резервные копии игры либо плановые штатные остановки. Живые игровые файлы не копируются.",10);note.MaximumSize=new Size(500,0);DialogLayout.Row(grid,"",note);
  client=new CheckBox{Text="Valheim: экспортировать нативный мир в worlds_local после штатной остановки, только если имя свободно",Checked=i.Settings.ClientExportEnabled,AutoSize=true,Visible=i.Settings.GameKey=="valheim",MaximumSize=new Size(500,0)};if(i.Settings.GameKey=="valheim")DialogLayout.Row(grid,"Клиентский экспорт",client);
  report=DialogLayout.Area(PostStop.Summary(i),true);report.Height=205;report.MinimumSize=new Size(320,190);DialogLayout.Row(grid,"Последняя проверка",report);
  var bottom=DialogLayout.Footer(frame);bottom.Controls.Add(Theme.Button("Сохранить",Save,true));bottom.Controls.Add(Theme.Button("Закрыть",(o,e)=>Close()));retry=Theme.Button("Повторить вторую копию",Retry);bottom.Controls.Add(retry);
  retry.Enabled=!String.IsNullOrWhiteSpace(i.Settings.IndependentBackupRoot)&&!String.IsNullOrEmpty(PostStop.Receipt(i).LastLocalPath);
 }
 void Save(object o,EventArgs e){try{
  string p=PostStop.NormalizeDirectory(dest.Text);
  if(!auto.Checked&&!Theme.Confirm(this,"Отключить автокопию после выхода? При отказе HDD данные могут быть потеряны."))return;
  if(!String.IsNullOrWhiteSpace(p)&&!Theme.Confirm(this,"Разрешить при остановке сохранять дополнительный проверенный ZIP в выбранное хранилище?\n"+p+"\nВ игровых конфигурациях могут быть пароли/ID. Хранилище должно быть доверенным."))return;
  if(client.Checked&&!Theme.Confirm(this,"Разрешить после штатной остановки добавить копию Valheim мира в локальный worlds_local только при отсутствии одноимённого мира и закрытом клиенте? Steam Cloud cache не изменяется."))return;
  PostStop.SaveOptions(i,auto.Checked,p,client.Checked);DialogResult=DialogResult.OK;Close();
 }catch(Exception ex){Theme.Error(this,ex);}}
 async void Retry(object o,EventArgs e){try{if(!Theme.Confirm(this,"Повторно проверить последнюю локальную копию и создать ещё одну отдельную версию в настроенном хранилище?"))return;life.Busy=true;Enabled=false;await Task.Run(()=>PostStop.RetryMirror(i,x=>{}));life.Busy=false;if(!life.Alive(report))return;Enabled=true;report.Text=PostStop.Summary(i);}catch(Exception ex){life.Busy=false;if(life.Alive()){Enabled=true;Theme.Error(this,ex);}}}
}
}