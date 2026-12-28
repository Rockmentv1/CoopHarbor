using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Diagnostics;
using System.Net.NetworkInformation;
namespace Rockmen {
public sealed class SavedExitProof {
 public int Generation;
 public DateTime SaveUtc;
 public string RunHash,WorldDir,Archive,ArchiveHash;
 public long Bytes;
 public List<EntryHash> Files=new List<EntryHash>();
 public string Summary(){return "Игра завершила сохранение №"+Generation+" в "+SaveUtc.ToLocalTime().ToString("g")+"; "+Files.Count+" файлов ("+SteamMeter.FormatBytes(Bytes)+"), ZIP SHA-256 "+ArchiveHash+"\r\n"+Archive+"\r\nКод завершения диспетчера неизвестен. Это не подтверждение игрового теста или физической независимости диска.";}
}
public static class RecoveryExit {
 static bool Absent(int id){
  if(id<=0)return false;try{using(var p=Process.GetProcessById(id)){return false;}}catch(ArgumentException){return true;}catch{return false;}
 }
 static bool AnyProcess(string name){try{var p=Process.GetProcessesByName(name);try{return p.Length>0;}finally{foreach(var x in p)x.Dispose();}}catch{return true;}}
 static LaunchState Gate(Instance i){
  if(i==null||i.Settings.Schema!=4||i.Settings.GameKey!="valheim")throw new InvalidOperationException("Восстановление статуса доступно только Valheim v0.4.");
  string r=Safe.DataRoot(Path.GetDirectoryName(Path.GetDirectoryName(i.Root))),marker=Engine.DataRootOwner(r);
  if(!File.Exists(marker)||File.ReadAllText(marker)!="ROCKMEN-ROOT-V4")throw new InvalidOperationException("Не совпадает маркер v0.4.");
  var host=Safe.Sub(Engine.AppDir,"Rockmen-v0.4.exe");
  if(!File.Exists(host)||Safe.Hash(host)!="2c0cf68530a89d65fd5204a133cb87382ecce1affac5629c795e1a1ce22986ee")throw new InvalidOperationException("Точная версия хоста не подтверждена.");
  var s=i.Run;var op=i.Operation;
  if(s==null||s.Phase!="Ready"&&s.Phase!="Running"&&s.Phase!="Stopping"&&s.Phase!="Uncertain"||s.HostTicks<=0||s.GameTicks<=0||String.IsNullOrEmpty(s.Nonce)||!Regex.IsMatch(s.Nonce,@"^[a-f0-9]{48}$"))throw new InvalidOperationException("Нет проверяемого неопределённого состояния запуска.");
  if(!Absent(s.HostPid)||!Absent(s.GamePid)||AnyProcess("valheim_server")||AnyProcess("valheim")||AnyProcess("Rockmen-v0.4")||SteamRunner.Active(Engine.SteamExe(r)))throw new InvalidOperationException("Запущена игра/хост/SteamCMD либо PID занят. Полностью закройте старый интерфейс и игру штатно. Не завершаем процессы автоматически.");
  if(op!=null&&(op.Phase=="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks)))throw new InvalidOperationException("Установка не подтверждена завершённой.");
  var tx=Safe.Sub(i.Root,"edit-transaction.xml");if(File.Exists(tx)&&Safe.Read<EditTransaction>(tx).Pending)throw new InvalidOperationException("Есть незавершённая операция изменения данных.");
  if(IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(x=>x.Port==i.Settings.Port||x.Port==i.Settings.Port+1))throw new InvalidOperationException("Игровой UDP-порт ещё занят.");
  return s;
 }
 public static bool CanOffer(Instance i){try{Gate(i);return true;}catch{return false;}}
 static string LastLog(string path){
  Safe.GuardExisting(path);using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){f.Seek(Math.Max(0,f.Length-262144),SeekOrigin.Begin);using(var r=new StreamReader(f,Encoding.UTF8,true)){if(f.Position>0)r.ReadLine();return r.ReadToEnd();}}
 }
 static readonly Regex Stamp=new Regex(@"\b(\d{1,2}/\d{1,2}/\d{4} \d{2}:\d{2}:\d{2}):",RegexOptions.CultureInvariant);
 static DateTime Time(string line){
  var m=Stamp.Match(line);DateTime t;if(!m.Success||!DateTime.TryParseExact(m.Groups[1].Value,new[]{"M/d/yyyy HH:mm:ss","MM/dd/yyyy HH:mm:ss"},CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out t))throw new IOException("Не удалось проверить время сообщения игры.");return t.ToUniversalTime();
 }
 internal static SavedExitProof ParseShutdown(string log,DateTime launch,DateTime now){
  var lines=log.Split('\n');int quit=-1,shutdown=-1,step=0,gen=0,end=-1;DateTime last=DateTime.MinValue;
  for(int n=0;n<lines.Length;n++){string line=lines[n];if(line.Contains("Game - OnApplicationQuit")){quit=n;shutdown=-1;step=0;end=-1;last=Time(line);}
   if(quit>=0&&line.Contains("ZNet Shutdown")){var at=Time(line);if(at<last)throw new IOException("Время остановки не согласовано.");shutdown=n;last=at;}
   if(shutdown>=0){var m=Regex.Match(line,@"World save \(([1-5])/5\)");if(m.Success){
     int k=Int32.Parse(m.Groups[1].Value);if(k!=step+1)throw new IOException("Нарушена последовательность сохранения.");
     var at=Time(line);if(at<last)throw new IOException("Время стадий не согласовано.");last=at;
     if(k==1){var g=Regex.Match(line,@"Save number (\d+)");if(!g.Success||!Int32.TryParse(g.Groups[1].Value,out gen)||gen<=0)throw new IOException("Нет подтверждённого номера сохранения.");}
     if(k==2&&!line.Contains("Chunks writing done")||k==3&&!line.Contains("DB2 writing done")||k==4&&!line.Contains("FWL writing done")||k==5&&!line.Contains("done. Total time"))throw new IOException("Стадия сохранения не подтверждена.");
     step=k;if(k==5)end=n;
    }
   }
   if(end>=0&&n>end&&(line.Contains("Game server connected")||line.Contains("ZNet.LoadWorld")||line.Contains("World save (1/5)")))throw new IOException("После подтверждённого окончания обнаружен новый запуск/сохранение.");
  }
  if(quit<0||shutdown<quit||step!=5||end<0||gen<=0||last<launch||Time(lines[quit])<launch||last>now.AddMinutes(2))throw new IOException("Нет завершённой последовательности ZNet Shutdown и 5/5 стадий сохранения после запуска.");
  return new SavedExitProof{Generation=gen,SaveUtc=last};
 }
 internal static void World(SavedExitProof proof,string dir){
  Safe.GuardExisting(dir);if(!Directory.Exists(dir))throw new IOException("Нет папки нативного мира.");
  string prefix="_main."+proof.Generation.ToString(CultureInfo.InvariantCulture);
  string index=Safe.Sub(dir,prefix+".chunks"),ack=Safe.Sub(dir,prefix+".ok"),db=Safe.Sub(dir,prefix+".db2"),fwl=Safe.Sub(dir,prefix+".fwl2");
  foreach(string p in new[]{index,ack,db,fwl}){if(!File.Exists(p)||new FileInfo(p).Length==0||Math.Abs((File.GetLastWriteTimeUtc(p)-proof.SaveUtc).TotalSeconds)>20)throw new IOException("Неполный комплект файлов сохранения/время не совпадает.");}
  if(new FileInfo(index).Length>2200010||new FileInfo(ack).Length!=4)throw new IOException("Неподтверждённая структура index/ok.");
  byte[] bytes=File.ReadAllBytes(index),ok=File.ReadAllBytes(ack);if(bytes.Length<10||BitConverter.ToUInt16(bytes,0)!=42||BitConverter.ToUInt32(ok,0)!=42)throw new IOException("Проверяется только известный формат Valheim 42.");
  int count=BitConverter.ToInt32(bytes,6);if(count<=0||count>200000||bytes.Length!=10+11*count)throw new IOException("Размер индекса не соответствует числу ссылок.");
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase){prefix+".db2",prefix+".fwl2",prefix+".chunks",prefix+".ok"};
  for(int n=0;n<count;n++){int a=10+11*n;string name=String.Format(CultureInfo.InvariantCulture,"{0:x2}_{1:x2}__{2}_{3}.chunk",bytes[a+1],bytes[a],bytes[a+2],BitConverter.ToUInt32(bytes,a+3));if(!names.Add(name))throw new IOException("Повтор ссылки на чанк.");}
  if(Directory.GetDirectories(dir).Length!=0)throw new IOException("Неизвестная вложенная структура мира.");
  var files=Directory.GetFiles(dir).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToList();if(files.Count!=names.Count)throw new IOException("Число файлов мира не совпадает с индексом.");
  proof.WorldDir=dir;proof.Files.Clear();proof.Bytes=0;
  foreach(string f in files){Safe.GuardExisting(f);var info=new FileInfo(f);DateTime mt=info.LastWriteTimeUtc;long len=info.Length;if(!names.Remove(info.Name)||len<=0)throw new IOException("Лишний/пустой файл мира.");string hash=Safe.Hash(f);info.Refresh();if(info.Length!=len||info.LastWriteTimeUtc!=mt)throw new IOException("Мир изменился во время проверки.");proof.Files.Add(new EntryHash{Path=info.Name,Length=len,Hash=hash});checked{proof.Bytes+=len;}}
  if(names.Count!=0)throw new IOException("Отсутствуют ссылки чанков.");
 }
 internal static bool VerifyStandalone(SavedExitProof proof,string archive,string world){
  try{
   Safe.GuardExisting(archive);if(!File.Exists(archive)||new FileInfo(archive).Length>proof.Bytes+1024*1024)return false;
   string hash=Safe.Hash(archive),receipt=Safe.Sub(Path.GetDirectoryName(archive),"VERIFIED.txt");if(!File.Exists(receipt)||new FileInfo(receipt).Length>65536)return false;
   string claimed=Regex.Match(File.ReadAllText(receipt),@"Archive SHA256: ([a-fA-F0-9]{64})").Groups[1].Value;
   if(!String.Equals(hash,claimed,StringComparison.OrdinalIgnoreCase))return false;
   using(var fs=File.OpenRead(archive))using(var z=new ZipArchive(fs,ZipArchiveMode.Read,false)){
    if(z.Entries.Count!=proof.Files.Count+1)return false;
    var meta=z.GetEntry("SHA256SUMS.txt");if(meta==null||meta.Length>16*1024*1024)return false;
    var refs=new Dictionary<string,string>(StringComparer.Ordinal);
    using(var ms=meta.Open())using(var sr=new StreamReader(ms,Encoding.UTF8,true)){string line;while((line=sr.ReadLine())!=null){if(line.Length==0)continue;var m=Regex.Match(line,@"^([a-fA-F0-9]{64}) \*(.+)$");if(!m.Success||refs.ContainsKey(m.Groups[2].Value))return false;refs.Add(m.Groups[2].Value,m.Groups[1].Value);}}
    if(refs.Count!=proof.Files.Count)return false;
    foreach(var f in proof.Files){string name=world+"/"+f.Path,expected;var e=z.GetEntry(name);if(!refs.TryGetValue(name,out expected)||!String.Equals(expected,f.Hash,StringComparison.OrdinalIgnoreCase)||e==null||e.Length!=f.Length)return false;using(var es=e.Open())if(Safe.Hash(es)!=f.Hash)return false;}
   }
   if(Safe.Hash(archive)!=hash)return false;proof.Archive=archive;proof.ArchiveHash=hash;return true;
  }catch{return false;}
 }
 public static SavedExitProof Inspect(Instance i){
  var run=Gate(i);string runHash=Safe.Hash(i.RunPath);var p=ParseShutdown(LastLog(i.LogPath),new DateTime(run.GameTicks,DateTimeKind.Utc),DateTime.UtcNow);
  World(p,Safe.Sub(i.Data,@"worlds_local\"+i.Settings.World));p.RunHash=runHash;
  string exports=Safe.Sub(Engine.AppDir,"recovery-exports");if(!Directory.Exists(exports))throw new IOException("Нет отдельной копии. Старый статус не изменён.");
  string prefix=i.Settings.World+"-gen"+p.Generation;bool ok=false;
  foreach(string d in Directory.EnumerateDirectories(exports,prefix+"-*").Take(32)){
   try{Safe.GuardExisting(d);string candidate=Safe.Sub(d,prefix+".zip");if(VerifyStandalone(p,candidate,i.Settings.World)){ok=true;break;}}catch{}
  }
  if(!ok)throw new IOException("Не найдена полностью проверенная отдельная копия этого точного поколения в recovery-exports. Старый статус не изменён.");
  Gate(i);if(Safe.Hash(i.RunPath)!=p.RunHash)throw new IOException("Состояние хоста изменилось.");
  return p;
 }
 static bool Same(SavedExitProof a,SavedExitProof b){return a.Generation==b.Generation&&a.SaveUtc==b.SaveUtc&&a.RunHash==b.RunHash&&a.Archive==b.Archive&&a.ArchiveHash==b.ArchiveHash&&a.Files.Count==b.Files.Count&&a.Files.Zip(b.Files,(x,y)=>x.Path==y.Path&&x.Length==y.Length&&x.Hash==y.Hash).All(x=>x);}
 internal static void Commit(Instance i,SavedExitProof proof,Func<SavedExitProof> inspect,Func<LaunchState> gate){
  var next=inspect();if(!Same(proof,next))throw new IOException("Доказательства изменились; ничего не меняем.");
  var run=gate();byte[] before=File.ReadAllBytes(i.RunPath);if(Safe.Hash(i.RunPath)!=proof.RunHash)throw new IOException("Состояние изменилось.");
  string dir=Safe.Sub(i.Root,"recovery-proof-"+Guid.NewGuid().ToString("N").Substring(0,16));Directory.CreateDirectory(dir);
  string orig=Safe.Sub(dir,"run-original.xml");using(var f=new FileStream(orig,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(before,0,before.Length);f.Flush(true);}if(Safe.Hash(orig)!=proof.RunHash)throw new IOException("Резервирование старого состояния не подтверждено.");
  Safe.Write(Safe.Sub(dir,"engine-save-proof.xml"),proof);
  gate();if(Safe.Hash(i.RunPath)!=proof.RunHash)throw new IOException("Состояние изменилось перед записью.");
  run.Phase="Stopped";run.ExitCode=-1;run.UpdatedUtc=DateTime.UtcNow;run.Detail="Сохранение движка №"+proof.Generation+" завершено; код выхода хоста неизвестен. Отдельная копия проверена: "+proof.Archive+"; SHA256 "+proof.ArchiveHash+".";
  Safe.Write(i.RunPath,run);
 }
 public static void Reconcile(Instance i,SavedExitProof proof){Commit(i,proof,()=>Inspect(i),()=>Gate(i));}
}
}