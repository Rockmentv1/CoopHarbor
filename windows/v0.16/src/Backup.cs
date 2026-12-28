using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
namespace Rockmen {
public static class Backup {
 const string Manifest="ROCKMEN-MANIFEST.xml";
 static IEnumerable<string> Files(string root) {return Safe.Tree(root).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase);}
 static string Relative(string root,string full){return full.Substring(root.TrimEnd('\\').Length+1).Replace('\\','/');}
 internal static bool HasNativeWorld(Instance i,IEnumerable<string> files){
  string g=i.Settings.GameKey;var relevant=files.Select(x=>Relative(i.GameDataRoot,x).Replace('\\','/')).ToArray();var names=new HashSet<string>(relevant,StringComparer.OrdinalIgnoreCase);
  if(g=="valheim")return names.Any(x=>x.StartsWith("worlds",StringComparison.OrdinalIgnoreCase)&&(x.EndsWith(".db",StringComparison.OrdinalIgnoreCase)&&names.Contains(x.Substring(0,x.Length-3)+".fwl")||x.EndsWith(".db2",StringComparison.OrdinalIgnoreCase)&&names.Contains(x.Substring(0,x.Length-4)+".fwl2")));
  if(g=="asa")return names.Any(x=>x.StartsWith("SavedArks/",StringComparison.OrdinalIgnoreCase)&&x.EndsWith(".ark",StringComparison.OrdinalIgnoreCase));
  if(g=="7dtd")return names.Any(x=>x.StartsWith("Saves/",StringComparison.OrdinalIgnoreCase)&&(x.EndsWith("/main.ttw",StringComparison.OrdinalIgnoreCase)||x.IndexOf("/Region/",StringComparison.OrdinalIgnoreCase)>=0));
  return g=="pz"&&names.Any(x=>x.StartsWith("Saves/",StringComparison.OrdinalIgnoreCase)&&(x.EndsWith(".bin",StringComparison.OrdinalIgnoreCase)||x.EndsWith("map_t.bin",StringComparison.OrdinalIgnoreCase)));
 }
 static long Total(IEnumerable<string> files){long t=0;foreach(string f in files)checked{t+=new FileInfo(f).Length;}return t;}
 static string CopyHash(string src,Stream dst) {
  Safe.GuardExisting(src);
  var fi=new FileInfo(src);long size=fi.Length;DateTime mt=fi.LastWriteTimeUtc;long count=0;
  using(var sha=SHA256.Create())using(var fs=new FileStream(src,FileMode.Open,FileAccess.Read,FileShare.Read)){
   byte[] b=new byte[1024*1024];int n;while((n=fs.Read(b,0,b.Length))>0){dst.Write(b,0,n);sha.TransformBlock(b,0,n,b,0);count+=n;}
   sha.TransformFinalBlock(new byte[0],0,0);fi.Refresh();
   if(count!=size||fi.Length!=size||fi.LastWriteTimeUtc!=mt)throw new IOException("Исходный файл изменился во время копирования: "+src);
   return Safe.Hex(sha.Hash);
  }
 }
 internal static string MakeScheduled(Instance i,Action<string> log,Action gate){return MakeCore(i,log,i.Backups,"scheduled","offline-scheduled",null,gate);}
 public static string Make(Instance i,Action<string> log){using(var lease=ProfileEditLease.Open(i)){return MakeCore(lease.Current,log,lease.Current.Backups,"save",null,null,lease.Check);}}
 internal static string MakeUnderLease(Instance i,Action<string> log){return MakeCore(i,log,i.Backups,"before-update",null,null,()=>i.EnsureIdle());}
 internal static string MakeBeforeCompatibleLaunch(Instance i,Action<string> log,Action gate){return MakeCore(i,log,i.Backups,"before-compatible-launch","pre-launch",null,gate); }
 internal static string MakeAfterExit(Instance i,Action<string> log,string destination,string quality,int exit,Action gate){
  return MakeCore(i,log,destination,quality=="graceful-requested"?"auto-graceful-requested":"auto-unverified-exit",quality,exit,gate);
 }
 static string MakeCore(Instance i,Action<string> log,string destination,string prefix,string quality,int? exit,Action gate){
  gate();
  string root=i.GameDataRoot;
  List<string> files=Files(root).ToList();
  if(files.Count==0)throw new InvalidOperationException("Нет сохранений и конфигураций для архива.");
  long total=Total(files);Safe.GuardExisting(destination);Directory.CreateDirectory(destination);Safe.Space(destination,total+64*1024*1024L);
  var index=new BackupIndex{GameKey=i.Settings.GameKey,World=i.Settings.World,MapName=AsaSaveIdentity.BackupId(i),Name=i.Settings.Name,CreatedUtc=DateTime.UtcNow.ToString("o"),ShutdownQuality=quality,WorldEvidence=HasNativeWorld(i,files)?"native-world-files-present":"config-or-other-files-only",RuntimeExitCode=exit,ModReferences=PostStop.ModReferences(i)};
  string final=Safe.Sub(destination,prefix+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,16).Substring(0,8)+".zip");
  string partial=final+".partial";
  log("Резервная копия: "+files.Count+" файлов, "+Safe.Size(total)+". Сервер остановлен.");
  using(var f=new FileStream(partial,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
   using(var zip=new ZipArchive(f,ZipArchiveMode.Create,false)){
    foreach(string file in files){
     string rel=Relative(root,file);string name="data/"+rel;var entry=zip.CreateEntry(name,CompressionLevel.Optimal);
     long len=new FileInfo(file).Length;string hash;
     using(var es=entry.Open())hash=CopyHash(file,es);
     index.Files.Add(new EntryHash{Path=name,Length=len,Hash=hash});
     if(index.Files.Count%25==0)log("Архив: "+index.Files.Count+"/"+files.Count);
    }
    var manifest=zip.CreateEntry(Manifest,CompressionLevel.NoCompression);using(var ms=manifest.Open())new XmlSerializer(typeof(BackupIndex)).Serialize(ms,index);
   }
  // Read every entry from disk after archive close, and hash again. Check tree membership, duplicates, size and digest.
  Verify(partial,log);gate();File.Move(partial,final);log("Архив полностью проверен: "+Path.GetFileName(final)+(index.WorldEvidence=="native-world-files-present"?" · найдены нативные файлы мира; игровой запуск не проверялся":" · нативные файлы мира не обнаружены (конфигурация/служебные данные)."));return final;
 }
 public static BackupIndex Verify(string path,Action<string> log){
  Safe.GuardExisting(path);
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
  using(var z=new ZipArchive(f,ZipArchiveMode.Read,false)){
   var meta=z.GetEntry(Manifest);if(meta==null||meta.Length>12*1024*1024)throw new InvalidOperationException("Не найден правильный манифест Rockmen.");
   BackupIndex ix;using(var ms=meta.Open())using(var xr=XmlReader.Create(ms,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16*1024*1024}))ix=(BackupIndex)new XmlSerializer(typeof(BackupIndex)).Deserialize(xr);
   Game.By(ix.GameKey);if(!Safe.WorldId(ix.GameKey,ix.World)||ix.Files==null||ix.Files.Count==0||ix.Files.Count>200000)throw new InvalidOperationException("Манифест неполный.");
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var e in ix.Files){
    if(e.Path==null||!e.Path.StartsWith("data/",StringComparison.Ordinal)||e.Path.Contains("\\")||e.Path.Contains(":")||e.Path.Split('/').Any(s=>s=="."||s==".."||s.Length==0)||!names.Add(e.Path)||e.Length<0||e.Hash==null||e.Hash.Length!=64)throw new InvalidOperationException("Некорректная запись манифеста.");
    var ze=z.GetEntry(e.Path);if(ze==null||ze.Length!=e.Length)throw new InvalidOperationException("Не совпадает размер: "+e.Path);
    using(var s=ze.Open())if(Safe.Hash(s)!=e.Hash)throw new InvalidOperationException("Не совпадает контрольная сумма: "+e.Path);
   }
   if(z.Entries.Count!=names.Count+1)throw new InvalidOperationException("Лишние записи в архиве.");
   if(log!=null)log("SHA-256 совпал у "+names.Count+" файлов.");
   return ix;
  }
 }
 public static void RestoreZip(Instance i,string path,Action<string> log){using(var lease=ProfileEditLease.Open(i)){RestoreZipCore(lease.Current,path,log,lease.Check);}}
 static void RestoreZipCore(Instance i,string path,Action<string> log,Action gate){
  i.EnsureIdle();var ix=Verify(path,log);
  if(ix.GameKey!=i.Settings.GameKey||ix.World!=i.Settings.World||i.Settings.GameKey=="7dtd"&&ix.MapName!=i.Settings.MapName)throw new InvalidOperationException("Игра или имя мира не совпадает. Создайте новый экземпляр с правильными параметрами.");
  AsaSaveIdentity.CheckZip(i,ix);string dest=i.GameDataRoot;EnsureEmpty(dest);long total=0;foreach(var e in ix.Files)checked{total+=e.Length;}
  Safe.Space(i.Root,total+64*1024*1024L);
  string stage=Safe.Sub(i.Root,"restore-"+Guid.NewGuid().ToString("N").Substring(0,16));foreach(var e in ix.Files){Safe.PlanPath(stage,e.Path.Substring(5));Safe.PlanPath(dest,e.Path.Substring(5));}Directory.CreateDirectory(stage);
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))using(var z=new ZipArchive(f,ZipArchiveMode.Read)){
   foreach(var e in ix.Files){
    string target=Safe.Sub(stage,e.Path.Substring(5).Replace('/','\\'));
    Directory.CreateDirectory(Path.GetDirectoryName(target));using(var es=z.GetEntry(e.Path).Open())using(var dst=new FileStream(target,FileMode.CreateNew,FileAccess.Write)){es.CopyTo(dst);dst.Flush(true);}
    if(new FileInfo(target).Length!=e.Length||Safe.Hash(target)!=e.Hash)throw new InvalidOperationException("Проверка восстановленного файла не пройдена.");
   }
  }
  gate();FinishImport(stage,dest);log("Восстановлено "+ix.Files.Count+" файлов. Запуск игры не проверен.");
 }
 public static void ImportFolder(Instance i,string source,Action<string> log){using(var lease=ProfileEditLease.Open(i)){ImportFolderCore(lease.Current,source,log,lease.Check);}}
 static void ImportFolderCore(Instance i,string source,Action<string> log,Action gate){
  i.EnsureIdle();source=Path.GetFullPath(source).TrimEnd('\\');Safe.GuardExisting(source);
  string dest=i.GameDataRoot;
  if(source.Equals(dest,StringComparison.OrdinalIgnoreCase)||source.StartsWith(i.Root+"\\",StringComparison.OrdinalIgnoreCase)||i.Root.StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Нельзя импортировать папку внутри текущего экземпляра или содержащую его.");
  EnsureEmpty(dest);
  // Reject arbitrary wrong folders, while supporting whole native save roots; no claim that particular game build can load them.
  if(i.Settings.GameKey=="valheim"&&!Directory.Exists(Path.Combine(source,"worlds"))&&!Directory.Exists(Path.Combine(source,"worlds_local")))throw new InvalidOperationException("Ожидается корневая папка Valheim со worlds или worlds_local. Не выбирайте отдельный мир.");
  if(i.Settings.GameKey=="asa"&&!Directory.Exists(Path.Combine(source,"SavedArks")))throw new InvalidOperationException("Ожидается ShooterGame\\Saved с SavedArks.");
  if(i.Settings.GameKey=="7dtd"&&!Directory.Exists(Path.Combine(source,"Saves",i.Settings.MapName,i.Settings.World)))throw new InvalidOperationException("Не найдена папка Saves\\"+i.Settings.MapName+"\\"+i.Settings.World+". Выберите нужную карту и имя мира.");
  if(i.Settings.GameKey=="pz"&&(!Directory.Exists(Path.Combine(source,"Saves"))||!File.Exists(Path.Combine(source,"Server",i.Settings.World+".ini"))))throw new InvalidOperationException("Ожидается полная папка Zomboid с Saves и Server\\"+i.Settings.World+".ini.");
  var files=Files(source).ToList();AsaSaveIdentity.CheckFolder(i,source,files);if(files.Count==0)throw new InvalidOperationException("Папка пуста.");
  Safe.Space(i.Root,Total(files)+64*1024*1024L);
  string stage=Safe.Sub(i.Root,"import-"+Guid.NewGuid().ToString("N").Substring(0,16));foreach(var path in files){string rel=Relative(source,path);Safe.PlanPath(stage,rel);Safe.PlanPath(dest,rel);}Directory.CreateDirectory(stage);
  foreach(string p in files){
   string d=Safe.Sub(stage,Relative(source,p).Replace('/','\\'));Directory.CreateDirectory(Path.GetDirectoryName(d));
   string hash;using(var outp=new FileStream(d,FileMode.CreateNew,FileAccess.Write)){hash=CopyHash(p,outp);outp.Flush(true);}
   if(hash!=Safe.Hash(d))throw new InvalidOperationException("Контрольная сумма копии не совпала: "+d);
  }
  gate();FinishImport(stage,dest);log("Импортировано и проверено "+files.Count+" файлов. Источник не изменён. Совместимость с версией игры нужно проверить.");
 }
 static void EnsureEmpty(string p){
  Safe.GuardExisting(p);if(File.Exists(p)||Directory.Exists(p)&&Directory.EnumerateFileSystemEntries(p).Any())throw new InvalidOperationException("Для импорта нужна пустая папка данных нового экземпляра. Существующие файлы никогда не перезаписываются.");
 }
 static void FinishImport(string stage,string dest){
  EnsureEmpty(dest);Directory.CreateDirectory(Path.GetDirectoryName(dest));
  // Preserve even the empty previous folder, rather than deleting it.
  if(Directory.Exists(dest))Directory.Move(dest,dest+".empty-"+Guid.NewGuid().ToString("N").Substring(0,16));
  Directory.Move(stage,dest);
 }
}
}