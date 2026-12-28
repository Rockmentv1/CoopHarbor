using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
namespace Rockmen {
public static class ArchiveDiscovery {
 sealed class Entry {public string Name;public string[] Parts;public long Length;public DateTime Timestamp;}
 static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Starts(string a,string b){return a.StartsWith(b,StringComparison.OrdinalIgnoreCase);}
 static string Join(string[] p,int n){return String.Join("/",p.Take(n));}
 static string PathName(string[] p){return p[p.Length-1];}
 static string Stem(string f){int x=f.LastIndexOf('.');return x>=0?f.Substring(0,x):f;}
 static string Ext(string f){int x=f.LastIndexOf('.');return x>=0?f.Substring(x):"";}
 static bool Has(IEnumerable<Entry> entries,string n){return entries.Any(e=>Eq(e.Name,n));}
 static string SafeName(string n){
  if(String.IsNullOrEmpty(n)||n.Contains("\\")||n.StartsWith("/")||n.Contains(":")||n.TrimEnd('/').Split('/').Any(s=>s.Length==0||s=="."||s==".."||s.EndsWith(".")||s.EndsWith(" ")))throw new InvalidOperationException("Небезопасный путь ZIP.");
  return n;
 }
 static T Read<T>(ZipArchiveEntry m){if(m==null||m.Length>16*1024*1024)throw new InvalidOperationException("Манифест ZIP превышает лимит.");using(var s=m.Open())using(var x=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16*1024*1024}))return (T)new XmlSerializer(typeof(T)).Deserialize(x);}
 static FoundWorld Found(string zip,string game,string world,string map,string type,string kind,string prefix,List<ArchiveMap> files,DateTime t,string note,bool imp=true){
  if(game=="valheim"&&world.IndexOf("_backup",StringComparison.OrdinalIgnoreCase)>=0){imp=false;type+=" · резервное поколение";note+=" Внутреннее имя мира может отличаться: восстановите выбранное поколение штатным Manage Saves.";}
  return new FoundWorld{Path=zip,GameKey=game,World=world,Map=map??"",Type=type,ArchiveKind=kind,ArchivePrefix=prefix,ArchiveFiles=files,TimestampUtc=t,Confidence="Структура ZIP распознана",Importable=imp,Notes=note};
 }
 static List<ArchiveMap> Mapped(IEnumerable<Entry> files,Func<Entry,string> target){
  var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var result=new List<ArchiveMap>();foreach(var e in files){string rel=target(e);if(rel==null)continue;SafeName(rel);if(!set.Add(rel))throw new InvalidOperationException("Конфликт имён при распознавании ZIP.");result.Add(new ArchiveMap{Name=e.Name,Relative=rel,Length=e.Length});}return result;
 }
 public static List<FoundWorld> Find(string zip,string game,string type){
  Safe.GuardExisting(zip);var result=new List<FoundWorld>();using(var fs=new FileStream(zip,FileMode.Open,FileAccess.Read,FileShare.Read))using(var z=new ZipArchive(fs,ZipArchiveMode.Read,false)){
   if(z.Entries.Count>500000)throw new InvalidOperationException("Слишком много записей ZIP.");
   var migration=z.GetEntry("ROCKMEN-MIGRATION.xml");
   if(migration!=null){
    var ix=Read<MigrationIndex>(migration);if(ix.Format!="ROCKMEN-MIGRATION-2"||ix.GameKey!=game||!Safe.WorldId(ix.GameKey,ix.World)||ix.Files==null||ix.Files.Count==0)return result;
    result.Add(Found(zip,game,ix.World,ix.Map,type,"migration","",null,File.GetLastWriteTimeUtc(zip),"Архив с манифестом SHA-256. Полная проверка перед импортом.",ix.Importable));return result;
   }
   var backup=z.GetEntry("ROCKMEN-MANIFEST.xml");
   if(backup!=null){
    var ix=Read<BackupIndex>(backup);if(ix.GameKey!=game||!Safe.WorldId(ix.GameKey,ix.World)||ix.Files==null||ix.Files.Count==0)return result;
    string backupMap=ix.MapName;bool allow=true;if(game=="asa"){try{backupMap=AsaMigrationLayout.ConfirmManifest(AsaMigrationLayout.Stock(backupMap)?backupMap:null,ix.Files.Select(f=>f.Path));}catch{allow=false;}}
    result.Add(Found(zip,game,ix.World,backupMap,type,"backup","",null,File.GetLastWriteTimeUtc(zip),"Резервная копия CoopHarbor с SHA-256. Полное чтение перед импортом.",allow));return result;
   }
   var entries=new List<Entry>();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var e in z.Entries){
    string n=SafeName(e.FullName);if((e.ExternalAttributes>>16&0xF000)==0xA000)throw new InvalidOperationException("Ссылка внутри ZIP.");
    if(n.EndsWith("/"))continue;if(!names.Add(n))throw new InvalidOperationException("Дублированный путь ZIP.");
    entries.Add(new Entry{Name=n,Parts=n.Split('/'),Length=e.Length,Timestamp=e.LastWriteTime.UtcDateTime});
   }
   if(entries.Count==0)return result;
   if(game=="valheim"){
    var groups=new Dictionary<string,List<Entry>>(StringComparer.OrdinalIgnoreCase);
    foreach(var e in entries){int at=Array.FindIndex(e.Parts,x=>Eq(x,"worlds_local")||Eq(x,"worlds"));if(at<0||at>=e.Parts.Length-1)continue;int len=e.Parts.Length-at-1;string prefix=Join(e.Parts,at+1);
     if(len>1){string k=prefix+"/"+e.Parts[at+1];List<Entry> list;if(!groups.TryGetValue(k,out list))groups[k]=list=new List<Entry>();list.Add(e);}
    }
    foreach(var group in groups){string path=group.Key;string name=path.Split('/').Last();if(!Safe.Slug(name))continue;
     var fs2=group.Value;var pair=fs2.FirstOrDefault(e=>new[]{".db",".db2"}.Contains(Ext(e.Name),StringComparer.OrdinalIgnoreCase)&&Has(fs2,Stem(e.Name)+(Eq(Ext(e.Name),".db2")?".fwl2":".fwl")));
     if(pair==null)continue;
     string parent=path.Substring(0,path.LastIndexOf('/')),root=parent.Contains("/")?parent.Substring(0,parent.LastIndexOf('/')+1):"",worldDir=parent.Split('/').Last();
     var mapped=Mapped(fs2,e=>"data/"+worldDir+"/"+name+"/"+e.Name.Substring(path.Length+1));
     foreach(var extra in entries.Where(e=>new[]{"adminlist.txt","bannedlist.txt","permittedlist.txt"}.Any(k=>Eq(e.Name,root+k))))mapped.Add(new ArchiveMap{Name=extra.Name,Length=extra.Length,Relative="data/"+PathName(extra.Parts)});
     foreach(var extra in entries.Where(e=>Starts(e.Name,root+"characters_local/")||Starts(e.Name,root+"characters/")))mapped.Add(new ArchiveMap{Name=extra.Name,Length=extra.Length,Relative="associated/client-characters/"+extra.Name.Substring(root.Length)});
     result.Add(Found(zip,game,name,"",type,"native",path,mapped,pair.Timestamp,"Полный каталог мира; "+fs2.Count(e=>Eq(Ext(e.Name),".chunk"))+" chunk-файлов. Контрольные суммы исходного ZIP не предполагаются; проверяется копирование."));
    }
    foreach(var e in entries.Where(x=>new[]{".db",".db2"}.Contains(Ext(x.Name),StringComparer.OrdinalIgnoreCase))){
     int at=Array.FindIndex(e.Parts,x=>Eq(x,"worlds_local")||Eq(x,"worlds"));if(at<0||e.Parts.Length!=at+2)continue;
     string world=Stem(PathName(e.Parts));if(!Safe.Slug(world)||!Has(entries,Stem(e.Name)+(Eq(Ext(e.Name),".db2")?".fwl2":".fwl")))continue;
     string parent=Join(e.Parts,at+1);
     var mapped=Mapped(entries.Where(q=>Starts(q.Name,parent+"/"+world+".")||Starts(q.Name,parent+"/"+world+"/")||Starts(q.Name,parent+"/"+world+"_backup")),q=>"data/"+e.Parts[at]+"/"+q.Name.Substring(parent.Length+1));
     result.Add(Found(zip,game,world,"",type,"native",parent+"/"+world,mapped,e.Timestamp,"Нативные файлы мира; SHA-256 рассчитывается при переносе."));
    }
   }else if(game=="7dtd"){
    var groups=new Dictionary<string,List<Entry>>(StringComparer.OrdinalIgnoreCase);
    foreach(var e in entries){int at=Array.FindIndex(e.Parts,x=>Eq(x,"Saves"));if(at<0||e.Parts.Length<at+4)continue;string prefix=Join(e.Parts,at+3);List<Entry> l;if(!groups.TryGetValue(prefix,out l))groups[prefix]=l=new List<Entry>();l.Add(e);}
    foreach(var g in groups){
     string[] p=g.Key.Split('/');string map=p[p.Length-2],name=p[p.Length-1];if(!SevenNative.ValidWorldId(map)||!SevenNative.ValidWorldId(name)||!g.Value.Any(e=>Eq(PathName(e.Parts),"main.ttw")||e.Parts.Any(x=>Eq(x,"Region"))))continue;
     string root=Join(p,p.Length-3);if(root.Length>0)root+="/";
     string gen=root+"GeneratedWorlds/"+map+"/";var mapped=Mapped(g.Value,e=>"data/Saves/"+map+"/"+name+"/"+e.Name.Substring(g.Key.Length+1));
     foreach(var e in entries.Where(x=>Starts(x.Name,gen)))mapped.Add(new ArchiveMap{Name=e.Name,Relative="data/GeneratedWorlds/"+map+"/"+e.Name.Substring(gen.Length),Length=e.Length});
     result.Add(Found(zip,game,name,map,type,"native",g.Key,mapped,g.Value.Max(e=>e.Timestamp),"Сохранения Player/Region; "+(mapped.Any(x=>Starts(x.Relative,"data/GeneratedWorlds/"))?"соответствующая GeneratedWorlds включена.":"требуется та же штатная карта "+map+".")));
    }
   }else if(game=="asa"){
    var roots=entries.Select(e=>{int a=Array.FindIndex(e.Parts,x=>Eq(x,"SavedArks")||Eq(x,"SavedArksLocal"));return a<0?null:Join(e.Parts,a+1);}).Where(x=>x!=null).Distinct(StringComparer.OrdinalIgnoreCase);
    foreach(string parent in roots){
     var set=entries.Where(e=>Starts(e.Name,parent+"/")).ToList();var slots=AsaMigrationLayout.Slots(set.Where(x=>x.Length>0).Select(x=>x.Name.Substring(parent.Length+1)));
     string root=parent.Contains("/")?parent.Substring(0,parent.LastIndexOf('/')+1):"";string cfgType=Eq(parent.Split('/').Last(),"SavedArksLocal")?"Windows":"WindowsServer";
     foreach(string slot in slots){string map=AsaMigrationLayout.MapId(slot);var world=set.Single(e=>Eq(e.Name,parent+"/"+slot));var mapped=Mapped(set,e=>AsaMigrationLayout.Target(e.Name.Substring(parent.Length+1),slot,slots));
      foreach(string cfg in new[]{"Game.ini","GameUserSettings.ini"}){var e0=entries.FirstOrDefault(x=>Eq(x.Name,root+"Config/"+cfgType+"/"+cfg))??entries.FirstOrDefault(x=>Eq(x.Name,root+"Config/WindowsNoEditor/"+cfg));if(e0!=null)mapped.Add(new ArchiveMap{Name=e0.Name,Length=e0.Length,Relative="data/Config/WindowsServer/"+cfg});}
      result.Add(Found(zip,game,map,map,type,"native",world.Name,mapped,world.Timestamp,"Отдельный мир ASA: "+map+". Переносится только выбранная карта; общий неопределённый профиль и LocalPlayer не активируются. Подтвердите формат -usestore.",AsaMigrationLayout.Stock(map)&&AsaMigrationLayout.Unambiguous(slot,slots)));}
    }
   }else if(game=="pz"){
    var groups=new Dictionary<string,List<Entry>>(StringComparer.OrdinalIgnoreCase);
    foreach(var e in entries){int at=Array.FindIndex(e.Parts,x=>Eq(x,"Saves"));if(at<0||e.Parts.Length<at+4||!Eq(e.Parts[at+1],"Multiplayer"))continue;string prefix=Join(e.Parts,at+3);List<Entry> l;if(!groups.TryGetValue(prefix,out l))groups[prefix]=l=new List<Entry>();l.Add(e);}
    foreach(var g in groups){string[] p=g.Key.Split('/');string name=p.Last();if(!Safe.Slug(name))continue;string root=Join(p,p.Length-3);if(root.Length>0)root+="/";
     bool complete=Has(entries,root+"Server/"+name+".ini")&&Has(entries,root+"db/"+name+".db");
     var mapped=Mapped(g.Value,e=>"data/Saves/Multiplayer/"+name+"/"+e.Name.Substring(g.Key.Length+1));
     foreach(var e in entries.Where(e=>Starts(e.Name,root+"Server/"+name+".")||Starts(e.Name,root+"Server/"+name+"_")||Eq(e.Name,root+"db/"+name+".db")||Starts(e.Name,root+"db/"+name+".db-")))mapped.Add(new ArchiveMap{Name=e.Name,Relative="data/"+e.Name.Substring(root.Length),Length=e.Length});
     result.Add(Found(zip,game,name,"",type,"native",g.Key,mapped,g.Value.Max(e=>e.Timestamp),complete?"Мир + Server + база игроков.":"Нет полной связки Server/DB; автоматический импорт блокируется.",complete));
    }
   }
  }return result;
 }
}
}