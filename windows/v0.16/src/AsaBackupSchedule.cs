using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Rockmen {
public sealed class AsaBackupOptions {
 public int Version=1,Hours=24,MaxBackupGiB=20;
 public string Owner="",LastArchive="",LastStatus="";
 public bool Enabled;
 public DateTime NextUtc,LastAttemptUtc,LastVerifiedUtc;
}
public static class AsaBackupSchedule {
 const long GiB=1073741824L,Reserve=10*GiB;
 const string FileName="asa-backup-schedule.xml";
 static readonly object Sync=new object();
 static readonly Queue<string> Pending=new Queue<string>();
 static readonly Dictionary<string,DateTime> Defer=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
 static DateTime nextScan=DateTime.MinValue;
 static bool scanning;
 static int busy;
 public static bool IsBusy { get {return Interlocked.CompareExchange(ref busy,0,0)!=0;} }
 internal static string PathFor(Instance i){return Safe.Sub(i.Root,FileName);}
 static string RootOf(Instance i) {
  if(i==null||i.Settings.GameKey!="asa"||i.Settings.Schema!=6)throw new IOException("Расписание поддерживается только для управляемого профиля ASA формата 0.6.");
  var p=Directory.GetParent(i.Root);
  if(p==null||p.Parent==null||!p.Name.Equals("instances",StringComparison.OrdinalIgnoreCase))throw new IOException("Это не управляемый каталог Rockmen.");
  string r=p.Parent.FullName;Safe.GuardExisting(r);
  if(r.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(r)).DriveType!=DriveType.Fixed)throw new IOException("Расписание разрешено только для локального диска. Для NAS используется отдельная ручная копия.");
  string marker=Engine.DataRootOwner(r);
  if(!File.Exists(marker)||File.ReadAllText(marker)!="ROCKMEN-ROOT-V5")throw new IOException("Не подтверждён владелец рабочего каталога Rockmen.");
  return r;
 }
 static void Validate(Instance i,AsaBackupOptions s){
  if(s==null||s.Version!=1||s.Owner!=i.Settings.Id||s.Hours<1||s.Hours>72||s.MaxBackupGiB<1||s.MaxBackupGiB>1000||s.LastStatus==null||s.LastStatus.Length>1000||s.LastArchive==null||s.LastArchive.Length>150||s.LastArchive.IndexOfAny(Path.GetInvalidFileNameChars())>=0||s.LastArchive.Contains("/")||s.LastArchive.Contains(@"\")||s.LastArchive== "."||s.LastArchive=="..")throw new InvalidDataException("Параметры расписания повреждены.");
  if(s.Enabled&&(s.NextUtc==DateTime.MinValue||s.NextUtc.Kind!=DateTimeKind.Utc))throw new InvalidDataException("Не задана корректная дата следующей копии.");
 }
 internal static AsaBackupOptions Load(Instance i){
  RootOf(i);string p=PathFor(i);if(!File.Exists(p))return new AsaBackupOptions{Owner=i.Settings.Id};
  if(new FileInfo(p).Length>16384)throw new IOException("Файл расписания превышает допустимый размер.");
  var s=Safe.Read<AsaBackupOptions>(p);Validate(i,s);return s;
 }
 internal static string Fingerprint(Instance i){string p=PathFor(i);return File.Exists(p)?Safe.Hash(p):"";}
 internal static void Save(Instance i,bool enabled,int hours,int cap,string expected){
  if(hours<1||hours>72||cap<1||cap>1000)throw new IOException("Проверьте интервал и лимит места.");
  RootOf(i);using(RuntimeBridge.Acquire(i)){
   i=new Instance(i.Root);i.EnsureIdle();
   if(Fingerprint(i)!=expected)throw new IOException("Расписание изменилось. Откройте окно заново.");
   var s=Load(i);if(s.Enabled==enabled&&s.Hours==hours&&s.MaxBackupGiB==cap)return;
   s.Enabled=enabled;s.Hours=hours;s.MaxBackupGiB=cap;s.NextUtc=enabled?DateTime.UtcNow.AddHours(hours):DateTime.MinValue;
   s.LastStatus=enabled?"Расписание включено. Первая копия по истечении интервала, только при остановленном сервере.":"Расписание выключено. Архивы сохранены.";
   Safe.Write(PathFor(i),s);
   lock(Sync){nextScan=DateTime.MinValue;Defer.Remove(i.Root);}
  }
 }
 static bool Due(AsaBackupOptions s,DateTime now){return s.Enabled&&s.NextUtc<=now;}
 static void Log(Action<string> log,string text){try{if(log!=null)log(text);}catch{}}
 static void Idle(Instance i){
  string r=RootOf(i);i.EnsureIdle();
  if(Adoption.ProcessMayUse(i.Install,i.Settings.Game)||SteamRunner.Active(Engine.SteamExe(r)))throw new IOException("Работает игровой процесс или SteamCMD, либо их состояние неизвестно.");
 }
 sealed class Stamp {public string Name;public long Length,Ticks;}
 sealed class Inventory {
  public List<Stamp> Files=new List<Stamp>();public long Bytes;
  public bool World,Gus,Game;
 }
 static Inventory ReadInventory(Instance i){
  string root=i.GameDataRoot;var a=new Inventory();
  foreach(string p in Safe.Tree(root)){
   var f=new FileInfo(p);string name=p.Substring(root.TrimEnd('\\').Length+1);
   a.Files.Add(new Stamp{Name=name,Length=f.Length,Ticks=f.LastWriteTimeUtc.Ticks});
   checked{a.Bytes+=f.Length;}
   if(a.Files.Count>100000)throw new IOException("Слишком много файлов для автоматического архива. Создайте ручную копию.");
   if(name.StartsWith(@"SavedArks\",StringComparison.OrdinalIgnoreCase)&&name.EndsWith(".ark",StringComparison.OrdinalIgnoreCase)&&f.Length>0)a.World=true;
   if(name.Equals(@"Config\WindowsServer\GameUserSettings.ini",StringComparison.OrdinalIgnoreCase)&&f.Length>0)a.Gus=true;
   if(name.Equals(@"Config\WindowsServer\Game.ini",StringComparison.OrdinalIgnoreCase))a.Game=true;
  }
  a.Files=a.Files.OrderBy(f=>f.Name,StringComparer.OrdinalIgnoreCase).ToList();
  if(!a.World||!a.Gus||!a.Game)throw new IOException("Не найден полный набор SavedArks, GameUserSettings.ini и Game.ini. Автоматический архив пропущен.");
  return a;
 }
 static bool Same(Inventory a,Inventory b){
  if(a.Bytes!=b.Bytes||a.Files.Count!=b.Files.Count)return false;
  for(int n=0;n<a.Files.Count;n++){var x=a.Files[n];var y=b.Files[n];if(!String.Equals(x.Name,y.Name,StringComparison.OrdinalIgnoreCase)||x.Length!=y.Length||x.Ticks!=y.Ticks)return false;}return true;
 }
 static long Used(string folder){
  long total=0;int n=0;foreach(string p in Safe.Tree(folder)){if(++n>200000)throw new IOException("Слишком много элементов в каталоге резервов.");checked{total+=new FileInfo(p).Length;}}return total;
 }
 // ZIP upper allowance: uncompressed input + surplus for deflate, ZIP headers and manifest.
 // It is intentionally conservative. No pruning, no extra archive is produced first.
 static long Estimate(long bytes,int count){checked{return bytes+bytes/10+count*4096L+64*1024*1024L;}}
 static void Budget(long existing,long estimated,long available,int limitGiB){
  if(existing<0||estimated<0||available<0)throw new IOException("Не удалось определить объём.");
  if(existing>limitGiB*GiB||estimated>limitGiB*GiB-existing)throw new IOException("Каталог резервов достиг установленного лимита; ни один файл не удалён.");
  if(available<Reserve||estimated>available-Reserve)throw new IOException("После новой копии должно оставаться не менее 10 ГиБ на локальном диске; архив не создан.");
 }
 static void Delay(string root,DateTime now){lock(Sync){Defer[root]=now.AddMinutes(15);}}
 static void Execute(string root,DateTime now,Action<string> log){
  Instance i=null;AsaBackupOptions s=null;string fp="";
  try{
   i=new Instance(root);s=Load(i);if(!Due(s,now))return;
   // A lease prevents starts controlled by Rockmen. An already active profile is never stopped.
   using(RuntimeBridge.Acquire(i)){
    i=new Instance(root);s=Load(i);if(!Due(s,now))return;fp=Fingerprint(i);
    try{Idle(i);}catch(Exception e){Delay(root,now);Log(log,"ASA · расписание «"+i.Settings.Name+"»: пропущено, "+e.Message+" Повторная проверка не раньше 15 мин.");return;}
    s.LastAttemptUtc=DateTime.UtcNow;
    string configHash=Safe.Hash(i.Config),archive=null;
    try{
     var before=ReadInventory(i);long estimated=Estimate(before.Bytes,before.Files.Count);
     Budget(Used(i.Backups),estimated,Safe.Free(i.Root),s.MaxBackupGiB);
     bool started=false;
     Action gate=()=>{
      var current=new Instance(root);Idle(current);
      if(Fingerprint(current)!=fp||Safe.Hash(current.Config)!=configHash)throw new IOException("Настройки изменились в процессе архивации.");
      if(!Same(before,ReadInventory(current)))throw new IOException("Игровые файлы изменились в процессе архивации.");
      if(started){if(Used(current.Backups)>s.MaxBackupGiB*GiB||Safe.Free(current.Root)<Reserve)throw new IOException("Достигнут предел пространства. Частичный ZIP не подтверждён; без удаления.");}
      else {Budget(Used(current.Backups),estimated,Safe.Free(current.Root),s.MaxBackupGiB);started=true;}
     };
     Log(log,"ASA · расписание «"+i.Settings.Name+"»: "+before.Files.Count+" файлов, "+Safe.Size(before.Bytes)+". Проверенная копия начата.");
     archive=Backup.MakeScheduled(i,x=>{},gate);
     s.LastVerifiedUtc=DateTime.UtcNow;s.LastArchive=Path.GetFileName(archive);
     s.LastStatus="ZIP завершён и прочитан повторно, SHA-256 каждого файла совпал. Загрузка мира движком не проверялась.";
     Log(log,"ASA · расписание «"+i.Settings.Name+"»: "+s.LastStatus+" "+s.LastArchive);
    }catch(Exception e){
     s.LastStatus="Копия не подтверждена: "+e.Message;if(s.LastStatus.Length>900)s.LastStatus=s.LastStatus.Substring(0,900);
     Log(log,"ASA · расписание «"+i.Settings.Name+"»: "+s.LastStatus);
    }
    // Never overwrite another editor's newer opt-in or opt-out.
    if(Fingerprint(i)==fp){s.NextUtc=DateTime.UtcNow.AddHours(s.Hours);Safe.Write(PathFor(i),s);}
   }
  }catch(Exception e){Delay(root,now);Log(log,"ASA · плановая копия пропущена: "+e.Message);}
 }
 // UI call. Only snapshots the already loaded profiles; all local disk reads on the worker.
 // Scan/poll cannot race a scheduled worker; IsBusy becomes true synchronously before dispatch.
 public static void Poll(IEnumerable<Instance> instances,Action<string> log){
  if(instances==null||IsBusy)return;
  var roots=instances.Where(i=>i!=null&&i.Settings.Schema==6&&i.Settings.GameKey=="asa").Select(i=>i.Root).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  var now=DateTime.UtcNow;
  lock(Sync){
   if(IsBusy)return;
   while(Pending.Count>0){
    string root=Pending.Dequeue();
    if(!roots.Contains(root,StringComparer.OrdinalIgnoreCase))continue;
    if(Interlocked.CompareExchange(ref busy,1,0)!=0)return;
    Task.Run(()=>{try{Execute(root,DateTime.UtcNow,log);}finally{Interlocked.Exchange(ref busy,0);}});
    return;
   }
   if(scanning||nextScan>now||roots.Length==0)return;
   scanning=true;nextScan=now.AddMinutes(1);
   Task.Run(()=>{
    try{
     var ready=new List<Tuple<string,DateTime>>();
     foreach(string root in roots){
      try{
       lock(Sync){DateTime later;if(Defer.TryGetValue(root,out later)&&later>now)continue;}
       var i=new Instance(root);var schedule=Load(i);if(Due(schedule,now))ready.Add(Tuple.Create(root,schedule.NextUtc));
      }catch{Delay(root,now);}
     }
     lock(Sync){
      foreach(var p in ready.OrderBy(x=>x.Item2))Pending.Enqueue(p.Item1);
      foreach(var k in Defer.Keys.Where(k=>Defer[k]<=now).ToArray())Defer.Remove(k);
     }
    }finally{lock(Sync){scanning=false;}}
   });
  }
 }
 internal static string Summary(AsaBackupOptions s){
  return (s.Enabled?"Включено":"Выключено")+"\r\nСледующая проверка: "+(s.Enabled?s.NextUtc.ToLocalTime().ToString("g")+" (если CoopHarbor открыт и сервер остановлен)":"—")+"\r\nПоследняя попытка: "+(s.LastAttemptUtc==DateTime.MinValue?"—":s.LastAttemptUtc.ToLocalTime().ToString("g"))+"\r\nПоследний проверенный ZIP: "+(s.LastVerifiedUtc==DateTime.MinValue?"—":s.LastVerifiedUtc.ToLocalTime().ToString("g")+" · "+s.LastArchive)+"\r\n"+s.LastStatus;
 }
 static void Assert(bool ok,string message){if(!ok)throw new Exception("FAIL schedule: "+message);}
 public static string Tests(string sandboxRoot){
  string r=Safe.Sub(sandboxRoot,"asa-schedule-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(r);
  string instances=Safe.Sub(r,"instances");Directory.CreateDirectory(instances);File.WriteAllText(Engine.DataRootOwner(r),"ROCKMEN-ROOT-V5");
  string id="schedule-test",dir=Safe.Sub(instances,id);Directory.CreateDirectory(dir);foreach(string n in new[]{"data","server","logs","backups"})Directory.CreateDirectory(Safe.Sub(dir,n));
  var ss=new ServerSettings{Schema=6,Id=id,Name="Synthetic ASA",World="TheIsland_WP",AsaMap="TheIsland_WP",Port=18077,GameKey="asa",PasswordProtected=Safe.Encrypt("123456"),AdminProtected=Safe.Encrypt("local-fixture"),MaxPlayers=2};
  Safe.Write(Safe.Sub(dir,"instance.xml"),ss);var i=new Instance(dir);string opts=PathFor(i);DateTime now=DateTime.UtcNow;
  Assert(!Load(i).Enabled&&!File.Exists(opts),"default disabled / no writes");
  using(var w=new AsaBackupWindow(i)){w.CreateControl();Assert(w.Controls.Count>0&&!File.Exists(opts),"real form read only");}
  Budget(0,1024,Reserve+1024,1);bool rejected=false;try{Budget(GiB,1,Reserve+GiB,1);}catch(IOException){rejected=true;}Assert(rejected,"quota blocks");
  rejected=false;try{Budget(0,4096,Reserve,1);}catch(IOException){rejected=true;}Assert(rejected,"free reserve blocks");
  string native=i.GameDataRoot,world=Safe.Sub(native,@"SavedArks\TheIsland_WP.ark"),gus=Safe.Sub(native,@"Config\WindowsServer\GameUserSettings.ini"),game=Safe.Sub(native,@"Config\WindowsServer\Game.ini");
  foreach(string p in new[]{world,gus,game}){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,p==world?"Synthetic world bytes; no game engine.":"[fixture]");}
  string source=Safe.Hash(world),config=Safe.Hash(i.Config);
  Execute(dir,now,x=>{});Assert(!Directory.EnumerateFiles(i.Backups).Any()&&!File.Exists(opts),"disabled no writes");
  Save(i,true,2,2,"");var plan=Load(i);Assert(plan.Enabled&&plan.NextUtc>=now.AddHours(2),"first backup delayed");
  Execute(dir,DateTime.UtcNow,x=>{});Assert(!Directory.EnumerateFiles(i.Backups).Any(),"not immediately after opt-in");
  plan.NextUtc=now.AddMinutes(-1);Safe.Write(opts,plan);string before=Safe.Hash(opts);
  Safe.Write(i.RunPath,new LaunchState{Phase="Ready",Nonce="not-live"});Execute(dir,now,x=>{});Assert(!Directory.EnumerateFiles(i.Backups).Any()&&Safe.Hash(opts)==before,"ambiguous launch status blocks");
  Safe.Write(i.RunPath,new LaunchState{Phase="Stopped"});
  using(RuntimeBridge.Acquire(i)){Execute(dir,now,x=>{});Assert(!Directory.EnumerateFiles(i.Backups).Any(),"runtime lease blocks overlap");}
  Execute(dir,now,x=>{});plan=Load(i);
  Assert(plan.LastVerifiedUtc>now&&File.Exists(Safe.Sub(i.Backups,plan.LastArchive))&&plan.NextUtc>DateTime.UtcNow,"scheduled verified receipt");
  var index=Backup.Verify(Safe.Sub(i.Backups,plan.LastArchive),null);Assert(index.Files.Count==3&&index.ShutdownQuality=="offline-scheduled"&&Safe.Hash(world)==source&&Safe.Hash(i.Config)==config,"read-back and original unchanged");
  Save(i,false,2,2,Fingerprint(i));Assert(!Load(i).Enabled&&File.Exists(Safe.Sub(i.Backups,plan.LastArchive)),"disable retains archive");
  Execute(dir,now.AddDays(10),x=>{});Assert(Directory.EnumerateFiles(i.Backups,"*.zip").Count()==1,"no auto-delete/no extra copies while disabled");
  lock(Sync){Defer.Remove(dir);}
  return "PASS: default off; real WinForms read-only constructor; quota and 10 GiB reserve; no immediate archive; ambiguous runtime state and lease rejected; verified offline scheduled ZIP (three files, per-entry SHA-256), source/config unchanged; opt-out preserves archive. Synthetic only.";
 }
}
public sealed class AsaBackupWindow:Form {
 readonly Instance i;readonly string fingerprint;readonly CheckBox enabled;readonly NumericUpDown hours,cap;readonly AsaBackupOptions original;
 public AsaBackupWindow(Instance instance){
  i=instance;original=AsaBackupSchedule.Load(i);fingerprint=AsaBackupSchedule.Fingerprint(i);
  var frame=DialogLayout.Frame(this,"Резервы ASA по расписанию","Дополнительная локальная защита. Работает только пока открыт CoopHarbor, только на полностью остановленном сервере. Не останавливает игру и не создаёт службу Windows.",890,650);
  var grid=DialogLayout.Fields();frame.Controls.Add(grid,0,2);
  enabled=new CheckBox{Text="Включить плановый архив",Checked=original.Enabled,AutoSize=true};DialogLayout.Row(grid,"Расписание",enabled);
  hours=new NumericUpDown{Minimum=1,Maximum=72,Value=original.Hours,Width=100};DialogLayout.Row(grid,"Интервал (часов)",hours);
  cap=new NumericUpDown{Minimum=1,Maximum=1000,Value=original.MaxBackupGiB,Width=100};DialogLayout.Row(grid,"Лимит папки backups (ГиБ)",cap);
  var note=Theme.Label("Первая копия не раньше выбранного интервала. Если сервер работает, установка активна или состояние неизвестно, проверка будет отложена. Перед созданием ZIP учитывается весь каталог backups, включая предыдущие и незавершённые архивы. После архива оставляем ≥10 ГиБ свободными. Ни один старый архив не удаляется автоматически.",10);note.MaximumSize=new Size(520,0);DialogLayout.Row(grid,"Как работает",note);
  var extra=Theme.Label("В ZIP входят локальные SavedArks и нативные конфигурации. Это не копия всего сервера, модов или общей папки обмена кластера. Последнюю сохраняйте кнопкой в разделе кластеров. Копии на одном HDD не защищают от его выхода из строя.",10);extra.MaximumSize=new Size(520,0);DialogLayout.Row(grid,"Важно",extra);
  var report=DialogLayout.Area(AsaBackupSchedule.Summary(original),true);report.Height=125;report.MinimumSize=new Size(280,125);DialogLayout.Row(grid,"Состояние",report);
  var footer=DialogLayout.Footer(frame);footer.Controls.Add(Theme.Button("Сохранить",Save,true));footer.Controls.Add(Theme.Button("Закрыть",(o,e)=>Close()));
 }
 void Save(object o,EventArgs e){
  try{
   int cadence=(int)hours.Value,quota=(int)cap.Value;bool want=enabled.Checked;
   if(want==original.Enabled&&cadence==original.Hours&&quota==original.MaxBackupGiB){Close();return;}
   if(want&&!Theme.Confirm(this,"Разрешить CoopHarbor создавать проверенные локальные архивы ASA не чаще чем каждые "+cadence+" ч, только для остановленного профиля? Лимит всего каталога backups: "+quota+" ГиБ, резерв диска: 10 ГиБ. Старые ZIP не удаляются."))return;
   AsaBackupSchedule.Save(i,want,cadence,quota,fingerprint);DialogResult=DialogResult.OK;Close();
  }catch(Exception ex){Theme.Error(this,ex);}
 }
}
}
