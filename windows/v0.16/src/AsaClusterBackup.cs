using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.IO.Compression;
using System.Xml.Serialization;
namespace Rockmen {
public sealed class AsaTransferIndex {public int Format=1;public string Cluster,Created;public List<EntryHash> Files=new List<EntryHash>();}
public static partial class AsaCluster {
 public static string BackupTransfers(Instance i){
  string root=Owner(i);var leases=new List<FileStream>();
  using(Lock(root)){try{
   var l=Link(i);if(l==null)throw Err("Сначала создайте кластер.");var members=Members(root,l.Group).OrderBy(m=>m.Settings.Id,StringComparer.OrdinalIgnoreCase).ToList();
   foreach(var m in members){leases.Add(RuntimeBridge.Acquire(m));Idle(new Instance(m.Root));}
   string source=Safe.Sub(Base(root,l.Group),share),archiveRoot=Safe.Sub(Base(root,l.Group),"transfer-backups");Safe.GuardExisting(source);
   var paths=Safe.Tree(source).ToList();if(paths.Count==0)throw Err("В общей папке пока нет файлов переноса; пустой архив не создаётся.");
   long bytes=0;foreach(string p in paths){checked{bytes+=new FileInfo(p).Length;}}Safe.Space(root,bytes+bytes/40+4*1024*1024);
   Directory.CreateDirectory(archiveRoot);string id=DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ")+"-"+Key().Substring(0,8),stage=Safe.Sub(archiveRoot,"pending-"+id),dest=Safe.Sub(archiveRoot,id);Directory.CreateDirectory(stage);
   var idx=new AsaTransferIndex{Cluster=l.Group,Created=DateTime.UtcNow.ToString("o")};string zip=Safe.Sub(stage,"transfer.zip");
   using(var fs=new FileStream(zip,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){using(var z=new ZipArchive(fs,ZipArchiveMode.Create,true)){
    foreach(string p in paths){Safe.GuardExisting(p);string name=p.Substring(source.Length+1).Replace('\\','/');var e=z.CreateEntry("files/"+name,CompressionLevel.Fastest);
     using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read)){long len=f.Length;string sha=Safe.Hash(f);f.Position=0;using(var outp=e.Open())f.CopyTo(outp);idx.Files.Add(new EntryHash{Path=name,Length=len,Hash=sha});}}
   }fs.Flush(true);}
   Safe.Write(Safe.Sub(stage,"sha256.xml"),idx);
   using(var f=File.OpenRead(zip))using(var z=new ZipArchive(f,ZipArchiveMode.Read)){if(z.Entries.Count!=idx.Files.Count)throw Err("Число файлов в архиве не совпало.");
    foreach(var item in idx.Files){var e=z.GetEntry("files/"+item.Path);if(e==null||e.Length!=item.Length)throw Err("Файл пропал из архива.");using(var s=e.Open()){if(Safe.Hash(s)!=item.Hash)throw Err("Хеш файла после чтения из архива не совпал.");}if(Safe.Hash(Safe.Sub(source,item.Path))!=item.Hash)throw Err("Данные переноса изменились во время копирования.");}}
   var after=Safe.Tree(source).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase);if(!after.SequenceEqual(paths.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase),StringComparer.OrdinalIgnoreCase))throw Err("Состав общей папки изменился.");
   foreach(var m in members)Idle(new Instance(m.Root));
   Safe.TextWrite(Safe.Sub(stage,"VERIFIED.txt"),"CoopHarbor ASA cluster transfer backup; archive contents re-read and matched source.\r\nSHA256 transfer.zip: "+Safe.Hash(zip)+"\r\nFiles: "+idx.Files.Count+"\r\nBytes: "+bytes+"\r\nDoes not include map worlds, profiles living outside cluster storage, or server installations.\r\n");
   Directory.Move(stage,dest);return Safe.Sub(dest,"transfer.zip");
  }finally{for(int j=leases.Count-1;j>=0;j--)leases[j].Dispose();}}
 }
}
}