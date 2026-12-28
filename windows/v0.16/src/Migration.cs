using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
namespace Rockmen {
public static class VerifiedFiles {
 public static EntryHash Copy(string source,string target){
  Safe.GuardExisting(source);Safe.GuardExisting(target);Directory.CreateDirectory(Path.GetDirectoryName(target));
  var fi=new FileInfo(source);long len=fi.Length;DateTime mt=fi.LastWriteTimeUtc;
  string hash;long count=0;
  using(var src=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
  using(var dst=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
  using(var sha=SHA256.Create()){
   byte[] b=new byte[1024*1024];int n;while((n=src.Read(b,0,b.Length))>0){sha.TransformBlock(b,0,n,b,0);dst.Write(b,0,n);count+=n;}
   sha.TransformFinalBlock(new byte[0],0,0);hash=Safe.Hex(sha.Hash);dst.Flush(true);fi.Refresh();
   if(count!=len||fi.Length!=len||fi.LastWriteTimeUtc!=mt)throw new IOException("Исходный файл изменился во время копирования: "+source);
  }
  if(new FileInfo(target).Length!=len||Safe.Hash(target)!=hash)throw new IOException("SHA-256 копии не совпал: "+target);
  return new EntryHash{Length=len,Hash=hash};
 }
 public static string CopyToStream(string source,Stream target,long expected){
  Safe.GuardExisting(source);var fi=new FileInfo(source);long len=fi.Length;DateTime mt=fi.LastWriteTimeUtc;long count=0;
  if(len!=expected)throw new IOException("Файл изменился после предпросмотра: "+source);
  using(var src=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var sha=SHA256.Create()){
   byte[] b=new byte[1024*1024];int n;while((n=src.Read(b,0,b.Length))>0){target.Write(b,0,n);sha.TransformBlock(b,0,n,b,0);count+=n;}
   sha.TransformFinalBlock(new byte[0],0,0);fi.Refresh();
   if(count!=len||fi.Length!=len||fi.LastWriteTimeUtc!=mt)throw new IOException("Файл изменился во время архивации: "+source);
   return Safe.Hex(sha.Hash);
  }
 }
}
public sealed class MigrationCandidate {
 public string GameKey,SourceRoot,World,Map,Kind,NativePath,ExtraPath,Info;
 public bool Importable=true,ArkUseStore;
 public override string ToString(){return World+(String.IsNullOrEmpty(Map)?"":" · "+Map)+" · "+Kind+(Importable?"":" · только архив");}
}
public sealed class MigrationFile {
 public string Source,Relative;public long Length;
}
public sealed class MigrationPlan {
 public MigrationCandidate Candidate;public List<MigrationFile> Files=new List<MigrationFile>();public List<string> Warnings=new List<string>();internal HashSet<string> Seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public long Total{get{long n=0;foreach(var f in Files)checked{n+=f.Length;}return n;}}
 public string Summary(){return Candidate+" \r\n"+Files.Count+" файлов · "+Safe.Size(Total)+"\r\nАктивные данные: "+Files.Count(f=>f.Relative.StartsWith("data/"))+" файлов; отдельно (клиентские/связанные): "+Files.Count(f=>f.Relative.StartsWith("associated/"))+" файлов\r\n\r\n"+String.Join("\r\n",Warnings.Select(x=>"• "+x));}
}
public sealed class MigrationIndex {
 public string Format="ROCKMEN-MIGRATION-2";
 public string GameKey,World,Map,Kind,CreatedUtc;
 public bool Importable,ArkUseStore;
 public List<string> Warnings=new List<string>();public List<EntryHash> Files=new List<EntryHash>();
}
public static class Migration {
 const string Manifest="ROCKMEN-MIGRATION.xml";
 static IEnumerable<string> Dirs(string p){if(!Directory.Exists(p))yield break;Safe.GuardExisting(p);foreach(string x in Directory.EnumerateDirectories(p)){Safe.GuardExisting(x);yield return x;}}
 static IEnumerable<string> RootFiles(string p){if(!Directory.Exists(p))yield break;Safe.GuardExisting(p);foreach(string x in Directory.EnumerateFiles(p)){Safe.GuardExisting(x);yield return x;}}
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Inside(string p,string root){return Same(p,root)||p.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
 static string Parent(string p){if(String.IsNullOrEmpty(p))return null;p=Path.GetFullPath(p);if(Same(p.TrimEnd('\\'),Path.GetPathRoot(p).TrimEnd('\\')))return null;return Path.GetDirectoryName(p.TrimEnd('\\'));}
 static string Base(string p){return String.IsNullOrEmpty(p)?"":Path.GetFileName(p.TrimEnd('\\'));}
 static string FindAncestor(string p,string name,int max){
  for(int n=0;n<=max&&p!=null;n++,p=Parent(p))if(Same(Base(p),name))return p;return null;
 }
 static string Existing(string root,string relative){return Safe.Sub(root,relative);}
 static bool HasFile(string p,string name){return File.Exists(Existing(p,name));}
 static bool Pair(string dir,string name,string db,string fwl){return HasFile(dir,name+db)&&HasFile(dir,name+fwl);}
 static bool HasWorldPair(string dir){
  foreach(string f in RootFiles(dir)){
   string ext=Path.GetExtension(f);string n=Path.GetFileNameWithoutExtension(f);
   if(ext.Equals(".db",StringComparison.OrdinalIgnoreCase)&&Pair(dir,n,".db",".fwl")||ext.Equals(".db2",StringComparison.OrdinalIgnoreCase)&&Pair(dir,n,".db2",".fwl2"))return true;
  }return false;
 }
 static MigrationCandidate Candidate(string game,string root,string world,string map,string kind,string data,string extra=null,bool imp=true){
  return new MigrationCandidate{GameKey=game,SourceRoot=root,World=world,Map=map,Kind=kind,NativePath=data,ExtraPath=extra,Importable=imp};
 }
 public static List<MigrationCandidate> Discover(string game,string path){
  Game.By(game);string src=Path.GetFullPath(path).TrimEnd('\\');if(!Directory.Exists(src))throw new InvalidOperationException("Папка источника не найдена.");
  Safe.GuardExisting(src);var result=new List<MigrationCandidate>();
  if(game=="valheim"){
   var worldFolders=new List<string>();
   if(Same(Base(src),"worlds_local")||Same(Base(src),"worlds"))worldFolders.Add(src);
   else if(Directory.Exists(Existing(src,"worlds_local"))||Directory.Exists(Existing(src,"worlds"))){foreach(string n in new[]{"worlds_local","worlds"})if(Directory.Exists(Existing(src,n)))worldFolders.Add(Existing(src,n));}
   else if(Same(Base(Parent(src)),"worlds_local")||Same(Base(Parent(src)),"worlds"))worldFolders.Add(Parent(src));
   foreach(string w in worldFolders){
    string root=Parent(w);
    foreach(string f in RootFiles(w)){
     string ext=Path.GetExtension(f),n=Path.GetFileNameWithoutExtension(f);if(!Safe.Slug(n))continue;
     if((ext.Equals(".db",StringComparison.OrdinalIgnoreCase)&&Pair(w,n,".db",".fwl"))||(ext.Equals(".db2",StringComparison.OrdinalIgnoreCase)&&Pair(w,n,".db2",".fwl2")))
      result.Add(Candidate(game,root,n,"","Мир "+Base(w),w,Base(w)));
    }
    foreach(string d in Dirs(w)){
     if(!Same(src,root)&&!Same(src,w)&&!Same(src,d))continue;
     if(!Safe.Slug(Base(d))||!HasWorldPair(d))continue;
     result.Add(Candidate(game,root,Base(d),"","Полная папка мира",d,Base(w)));
    }
   }
   if(result.Count==0&&Safe.Slug(Base(src))&&HasWorldPair(src))result.Add(Candidate(game,src,Base(src),"","Отдельная полная папка мира; размещение требует проверки",src,"worlds_local"));
  }else if(game=="7dtd"){
   string saves=Directory.Exists(Existing(src,"Saves"))?Existing(src,"Saves"):FindAncestor(src,"Saves",3);
   if(saves!=null){
    string root=Parent(saves);
    foreach(string map in Dirs(saves))foreach(string world in Dirs(map)){
     if(!Same(src,root)&&!Same(src,saves)&&!Same(src,map)&&!Same(src,world))continue;
     if(!SevenNative.ValidWorldId(Base(map))||!SevenNative.ValidWorldId(Base(world))||!Safe.Tree(world).Any())continue;
     string gen=Existing(root,@"GeneratedWorlds\"+Base(map));
     result.Add(Candidate(game,root,Base(world),Base(map),"Мир 7 Days to Die",world,Directory.Exists(gen)?gen:null));
    }
   }
  }else if(game=="pz"){
   string root=null;bool narrowed=false;
   if(Directory.Exists(Existing(src,"Saves"))&&Directory.Exists(Existing(src,"Server")))root=src;
   else {string saves=FindAncestor(src,"Saves",3);if(saves!=null){root=Parent(saves);narrowed=!Same(src,saves);}}
   if(root!=null){
    string multi=Existing(root,@"Saves\Multiplayer");
    foreach(string world in Dirs(multi)){
     string name=Base(world);if(narrowed&&!Same(src,multi)&&!Same(src,world))continue;
     if(!Safe.Slug(name)||name.EndsWith("_player",StringComparison.OrdinalIgnoreCase)||!File.Exists(Existing(root,@"Server\"+name+".ini"))||!File.Exists(Existing(root,@"db\"+name+".db")))continue;
     result.Add(Candidate(game,root,name,"","Host/Multiplayer + Server + db",world));
    }
    if(result.Count==0&&narrowed&&Directory.Exists(src)&&Safe.Tree(src).Any()&&!Same(src,multi)&&!Inside(src,multi)&&Safe.Slug(Base(src)))
     result.Add(Candidate(game,root,Base(src),"","Одиночное сохранение: только архив, не конвертация",src,null,false));
   }
  }else if(game=="asa"){
   string saveRoot=null, native=null;
   if(Directory.Exists(Existing(src,"SavedArksLocal"))||Directory.Exists(Existing(src,"SavedArks")))saveRoot=src;
   else {string arks=FindAncestor(src,"SavedArksLocal",3)??FindAncestor(src,"SavedArks",3);if(arks!=null){saveRoot=Parent(arks);native=arks;}}
   if(saveRoot!=null){
    foreach(string dir in new[]{Existing(saveRoot,"SavedArksLocal"),Existing(saveRoot,"SavedArks")}){
     if(!Directory.Exists(dir)||native!=null&&!Same(native,dir))continue;
     var files=RootFiles(dir).Concat(Dirs(dir).SelectMany(d=>RootFiles(d))).ToList();
     var slots=AsaMigrationLayout.Slots(files.Where(f=>new FileInfo(f).Length>0).Select(f=>f.Substring(dir.Length+1)));
     foreach(string slot in slots){string map=AsaMigrationLayout.MapId(slot);
      if(!Same(src,saveRoot)&&!Same(src,dir)&&!Inside(Existing(dir,slot),src))continue;
      result.Add(Candidate(game,saveRoot,map,map,Same(Base(dir),"SavedArksLocal")?"Локальный/кооперативный ASA":"Выделенный ASA",dir,slot,AsaMigrationLayout.Stock(map)&&AsaMigrationLayout.Unambiguous(slot,slots)));}
    }
   }
  }
  return result.OrderBy(x=>x.World,StringComparer.OrdinalIgnoreCase).ToList();
 }
 static void AddFile(MigrationPlan p,string source,string rel){
  if(!File.Exists(source))return;Safe.GuardExisting(source);string path=rel.Replace('\\','/');
  if(!path.StartsWith("data/",StringComparison.Ordinal)&&!path.StartsWith("associated/",StringComparison.Ordinal))throw new InvalidOperationException("Некорректная роль файла.");
  if(path.Contains(":")||path.Split('/').Any(s=>s==".."||s=="."||s==""||s.EndsWith(".")||s.EndsWith(" ")))throw new InvalidOperationException("Некорректный путь миграции: "+path);
  if(!p.Seen.Add(path))throw new InvalidOperationException("Конфликт имён при переносе: "+path);
  p.Files.Add(new MigrationFile{Source=source,Relative=path,Length=new FileInfo(source).Length});
 }
 static void AddTree(MigrationPlan p,string root,string prefix,Func<string,bool> associated=null){
  if(!Directory.Exists(root))return;string full=Path.GetFullPath(root).TrimEnd('\\');
  foreach(string f in Safe.Tree(full)){
   string rel=f.Substring(full.Length+1).Replace('\\','/');
   string pre=associated!=null&&associated(f)?"associated/ark-local-identities":prefix;
   AddFile(p,f,pre+"/"+rel);
  }
 }
 public static MigrationPlan Plan(MigrationCandidate c,bool includeClient,bool arkStore){
  if(c==null||!Safe.WorldId(c.GameKey,c.World))throw new InvalidOperationException("Мир не выбран.");
  var p=new MigrationPlan{Candidate=c};Safe.GuardExisting(c.NativePath);c.ArkUseStore=arkStore;
  if(c.GameKey=="valheim"){
   string prefix="data/"+c.ExtraPath;
   if(Same(Base(c.NativePath),"worlds")||Same(Base(c.NativePath),"worlds_local")){
    foreach(string f in RootFiles(c.NativePath)){string n=Base(f);if(n.StartsWith(c.World+".",StringComparison.OrdinalIgnoreCase)||n.StartsWith(c.World+"_backup",StringComparison.OrdinalIgnoreCase))AddFile(p,f,prefix+"/"+n);}
    foreach(string d in Dirs(c.NativePath)){string n=Base(d);if(Same(n,c.World)||n.StartsWith(c.World+".",StringComparison.OrdinalIgnoreCase)||n.StartsWith(c.World+"_backup",StringComparison.OrdinalIgnoreCase))AddTree(p,d,prefix+"/"+n);}
   }else AddTree(p,c.NativePath,prefix+"/"+Base(c.NativePath));
   foreach(string n in new[]{"adminlist.txt","bannedlist.txt","permittedlist.txt"})AddFile(p,Existing(c.SourceRoot,n),"data/"+n);
   if(includeClient)foreach(string n in new[]{"characters_local","characters"})AddTree(p,Existing(c.SourceRoot,n),"associated/client-characters/"+n);
   p.Warnings.Add("Копируется полный нативный мир (пары, каталоги и chunks в выбранном источнике). Версия игры и моды должны быть совместимы.");
   p.Warnings.Add("Персонажи Valheim принадлежат клиентам. Их копии хранятся отдельно, сервер их не подменяет. Steam Cloud cache не изменяется.");
  }else if(c.GameKey=="7dtd"){
   AddTree(p,c.NativePath,"data/Saves/"+c.Map+"/"+c.World);
   if(c.ExtraPath!=null)AddTree(p,c.ExtraPath,"data/GeneratedWorlds/"+c.Map);
   else p.Warnings.Add("GeneratedWorlds для карты отсутствует: после установки требуется подтверждённая штатная карта с таким именем. Никакой регенерации по seed.");
   p.Warnings.Add("Копируются Player/Region и остальные файлы мира без переименования. EOS/Steam ID не преобразуются автоматически. Сохраните исходные файлы.");
   p.Warnings.Add("Для V3.x настройки SandboxCode экспортируйте через игровое меню и вставьте в профессиональные настройки; старые значения из меню не конвертируются программой.");
   string cfg=Existing(c.SourceRoot,"serverconfig.rockmen.xml");if(File.Exists(cfg))AddFile(p,cfg,"associated/old-config/serverconfig.xml");
  }else if(c.GameKey=="pz"){
   if(!c.Importable){AddTree(p,c.NativePath,"associated/singleplayer");p.Warnings.Add("Одиночный мир не преобразуется в Multiplayer. Только переносимый архив для ручной процедуры, без активации.");}
   else{
    AddTree(p,c.NativePath,"data/Saves/Multiplayer/"+c.World);
    foreach(string f in RootFiles(Existing(c.SourceRoot,"Server"))){string n=Base(f);if(n.StartsWith(c.World+".",StringComparison.OrdinalIgnoreCase)||n.StartsWith(c.World+"_",StringComparison.OrdinalIgnoreCase))AddFile(p,f,"data/Server/"+n);}
    foreach(string f in RootFiles(Existing(c.SourceRoot,"db"))){string n=Base(f);if(Same(n,c.World+".db")||Same(n,c.World+".db-wal")||Same(n,c.World+".db-shm")||Same(n,c.World+".db-journal"))AddFile(p,f,"data/db/"+n);}
    if(includeClient)AddTree(p,Existing(c.SourceRoot,@"Saves\Multiplayer\"+c.World+"_player"),"associated/client-player/"+c.World+"_player");
    p.Warnings.Add("Копируются серверные базы, настройки, мир, карты и игроки. Используйте тот же Steam-аккаунт/имя игрока. B41/B42 не конвертируются.");
    p.Warnings.Add("Пароль admin из старой БД может остаться прежним. WorkshopItems/Mods/Map сохраняются; установите соответствующие моды и версии.");
   }
  }else if(c.GameKey=="asa"){
   var files=Safe.Tree(c.NativePath).ToList();var slots=AsaMigrationLayout.Slots(files.Where(f=>new FileInfo(f).Length>0).Select(f=>f.Substring(c.NativePath.Length+1)));
   var choices=slots.Where(x=>Same(AsaMigrationLayout.MapId(x),c.Map)).ToList();string slot=choices.FirstOrDefault(x=>Same(x,c.ExtraPath))??(choices.Count==1?choices[0]:null);
   if(slot==null||!Same(c.World,c.Map))throw new InvalidOperationException("Файл выбранной карты не найден однозначно.");
   c.Importable=c.Importable&&AsaMigrationLayout.Stock(c.Map)&&AsaMigrationLayout.Unambiguous(slot,slots);
   foreach(string f in files){string rel=f.Substring(c.NativePath.Length+1);string target=AsaMigrationLayout.Target(rel,slot,slots);if(target!=null)AddFile(p,f,target);}
   if(slots.Length>1)p.Warnings.Add("Выбрана только карта "+c.Map+"; данные соседних карт не активируются. Общие файлы без установленного владельца хранятся отдельно в associated/ark-shared-unassigned.");
   string configRoot=Existing(c.SourceRoot,"Config");string cfg=Existing(configRoot,Same(Base(c.NativePath),"SavedArksLocal")?"Windows":"WindowsServer");
   if(!Directory.Exists(cfg))cfg=Existing(configRoot,"WindowsNoEditor");
   foreach(string n in new[]{"Game.ini","GameUserSettings.ini"})AddFile(p,Existing(cfg,n),"data/Config/WindowsServer/"+n);
   p.Warnings.Add("Сохраняются файлы мира, племён и профилей. LocalPlayer.arkprofile переносится отдельно; точный идентификатор аккаунта Steam/EOS нужно установить вручную. Не переименовываем.");
   p.Warnings.Add("Включайте -usestore только если исходный мир использовал именно этот формат. CoopHarbor не выполняет односторонний -converttostore.");
   p.Warnings.Add("Нативная карта: "+c.Map+". Импорт возможен только в пустой профиль той же карты. Содержимое общей папки CrossARK переносится отдельно.");
  }
  if(p.Files.Count==0)throw new InvalidOperationException("Не обнаружены файлы выбранного мира.");
  p.Warnings.Add("Источник не изменяется. Формат и игровой запуск проверяются только совместимым клиентом. В настройках архивов могут быть пароли/идентификаторы; храните архив локально.");
  return p;
 }
 public static void CheckSourceStopped(MigrationCandidate c){
  string p=c.SourceRoot;
  for(int n=0;n<12&&p!=null;n++,p=Parent(p)){
   if(File.Exists(Existing(p,"instance.xml"))){
    var old=new Instance(p);var r=old.Run;var op=old.Operation;
    if(r!=null&&(r.Phase!="Stopped"&&r.Phase!="FailedBeforeStart"||Safe.Alive(r.HostPid,r.HostTicks)||Safe.Alive(r.GamePid,r.GameTicks))||op!=null&&(op.Phase=="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks)))
      throw new InvalidOperationException("Исходный экземпляр работает либо его остановка не подтверждена.");
    break;
   }
  }
  string[] names=c.GameKey=="valheim"?new[]{"valheim","valheim_server"}:c.GameKey=="asa"?new[]{"ArkAscended","ArkAscendedServer"}:c.GameKey=="7dtd"?new[]{"7DaysToDie","7DaysToDieServer"}:new[]{"ProjectZomboid64","ProjectZomboid32","ProjectZomboid","java","javaw"};
  foreach(string name in names)if(Process.GetProcessesByName(name).Any())throw new InvalidOperationException("На ПК обнаружен "+name+". Закройте игру/сервер и убедитесь, что все сохранения завершены. Источник не копируется во время работы.");
 }
 static void SafeTarget(Instance i,MigrationCandidate c){
  i.EnsureIdle();
  if(!c.Importable)throw new InvalidOperationException("Этот источник допускает только архив; автоматическая конвертация не подтверждена.");
  if(c.GameKey!=i.Settings.GameKey)throw new InvalidOperationException("Игра источника не совпадает с новым экземпляром.");
  if(c.GameKey=="asa"){AsaMigrationLayout.CheckDestination(i,c.Map);if(AsaCluster.HasLink(i)&&i.Settings.ArkUseStore!=c.ArkUseStore)throw new InvalidOperationException("Режим -usestore источника отличается от текущего кластера. Не меняем формат игроков.");}
  if(Same(c.SourceRoot,i.Root)||Inside(c.SourceRoot,i.Root)||Inside(i.Root,c.SourceRoot))throw new InvalidOperationException("Источник и назначение должны быть раздельными.");
  if(Directory.Exists(i.GameDataRoot)&&Directory.EnumerateFileSystemEntries(i.GameDataRoot).Any())throw new InvalidOperationException("Импорт выполняется только в пустой каталог данных нового экземпляра. Создайте новый экземпляр, не удаляйте существующий мир.");
 }
 static MigrationIndex MakeIndex(MigrationPlan p){var c=p.Candidate;return new MigrationIndex{GameKey=c.GameKey,World=c.World,Map=c.Map,Kind=c.Kind,Importable=c.Importable,ArkUseStore=c.ArkUseStore,Warnings=new List<string>(p.Warnings),CreatedUtc=DateTime.UtcNow.ToString("o")};}
 static void ValidateIndex(MigrationIndex ix){
  if(ix==null||ix.Format!="ROCKMEN-MIGRATION-2"||!Safe.WorldId(ix.GameKey,ix.World)||ix.Files==null||ix.Files.Count==0||ix.Files.Count>500000)throw new InvalidOperationException("Некорректный манифест миграции.");
  Game.By(ix.GameKey);if(ix.GameKey=="asa"&&ix.Importable)ix.Map=AsaMigrationLayout.ConfirmManifest(ix.Map,ix.Files.Select(f=>f.Path));
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var e in ix.Files){
   if(e.Path==null||!(e.Path.StartsWith("data/",StringComparison.Ordinal)||e.Path.StartsWith("associated/",StringComparison.Ordinal))||e.Path.Contains("\\")||e.Path.Contains(":")||e.Path.Split('/').Any(x=>x.Length==0||x=="."||x==".."||x.EndsWith(".")||x.EndsWith(" "))||!seen.Add(e.Path)||e.Length<0||e.Hash==null||e.Hash.Length!=64||e.Hash.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidOperationException("Некорректная запись манифеста.");
  }
 }
 static MigrationIndex ReadIndex(ZipArchive z){
  var meta=z.GetEntry(Manifest);if(meta==null||meta.Length>64*1024*1024)throw new InvalidOperationException("Не найден манифест миграции Rockmen v0.2.");
  MigrationIndex ix;using(var s=meta.Open())using(var xr=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64*1024*1024}))ix=(MigrationIndex)new XmlSerializer(typeof(MigrationIndex)).Deserialize(xr);
  ValidateIndex(ix);if(z.Entries.Count!=ix.Files.Count+1)throw new InvalidOperationException("В архиве отсутствуют или добавлены файлы.");
  foreach(var e in ix.Files){var ze=z.GetEntry(e.Path);if(ze==null||ze.Length!=e.Length)throw new InvalidOperationException("Размер не совпал: "+e.Path);}
  return ix;
 }
 public static MigrationIndex VerifyPackage(string file,Action<string> log){
  Safe.GuardExisting(file);using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))using(var z=new ZipArchive(fs,ZipArchiveMode.Read,false)){
   var ix=ReadIndex(z);foreach(var e in ix.Files){using(var es=z.GetEntry(e.Path).Open())if(Safe.Hash(es)!=e.Hash)throw new InvalidOperationException("SHA-256 не совпал: "+e.Path);}
   if(log!=null)log("Архив полностью проверен: "+ix.Files.Count+" файлов.");return ix;
  }
 }
 public static string Export(MigrationPlan plan,string output,Action<string> log,bool checkLive=true){
  if(checkLive)CheckSourceStopped(plan.Candidate);
  output=Path.GetFullPath(output);if(new DriveInfo(Path.GetPathRoot(output)).DriveType!=DriveType.Fixed)throw new InvalidOperationException("Для экспорта выберите локальный фиксированный диск.");
  Safe.GuardExisting(output);if(File.Exists(output)||Directory.Exists(output)||File.Exists(output+".partial"))throw new InvalidOperationException("Файл экспорта уже существует.");
  Safe.Space(Path.GetDirectoryName(output),plan.Total+64*1024*1024L);var ix=MakeIndex(plan);
  using(var fs=new FileStream(output+".partial",FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))using(var z=new ZipArchive(fs,ZipArchiveMode.Create,false)){
   foreach(var f in plan.Files){
    var ze=z.CreateEntry(f.Relative,CompressionLevel.Optimal);string hash;using(var es=ze.Open())hash=VerifiedFiles.CopyToStream(f.Source,es,f.Length);
    ix.Files.Add(new EntryHash{Path=f.Relative,Hash=hash,Length=f.Length});
   }
   using(var ms=z.CreateEntry(Manifest).Open())new XmlSerializer(typeof(MigrationIndex)).Serialize(ms,ix);
  }
  VerifyPackage(output+".partial",log);File.Move(output+".partial",output);return output;
 }
 static void PreflightPaths(Instance i,string stage,IEnumerable<string> relatives){string associated=Path.Combine(i.Root,"migration-receipt-0123456789abcdef");foreach(var rel in relatives){Safe.PlanPath(stage,rel);if(rel.StartsWith("data/",StringComparison.Ordinal))Safe.PlanPath(i.GameDataRoot,rel.Substring(5));else Safe.PlanPath(associated,rel);}Safe.PlanPath(associated,Manifest);}
 static void Commit(Instance i,string stage,MigrationIndex ix){
  if(ix.GameKey=="asa"){AsaMigrationLayout.CheckDestination(new Instance(i.Root),ix.Map);AsaMigrationLayout.ConfirmManifest(ix.Map,ix.Files.Select(f=>f.Path));}
  string data=Existing(stage,"data"), assoc=Existing(stage,"associated");
  if(!Directory.Exists(data)||!Safe.Tree(data).Any())throw new InvalidOperationException("В плане нет активных данных.");
  i.EnsureIdle();if(Directory.Exists(i.GameDataRoot)&&Directory.EnumerateFileSystemEntries(i.GameDataRoot).Any())throw new InvalidOperationException("Назначение стало непустым.");
  string target=i.GameDataRoot;Directory.CreateDirectory(Path.GetDirectoryName(target));
  string tx=Safe.Sub(i.Root,"edit-transaction.xml");Safe.Write(tx,new EditTransaction{Pending=true,Kind="migration",Utc=DateTime.UtcNow});
  if(Directory.Exists(target))Directory.Move(target,target+".empty-"+Guid.NewGuid().ToString("N").Substring(0,16));
  Directory.Move(data,target);
  string receipt=Safe.Sub(i.Root,"migration-receipt-"+Guid.NewGuid().ToString("N").Substring(0,16));Directory.CreateDirectory(receipt);
  if(Directory.Exists(assoc))Directory.Move(assoc,Safe.Sub(receipt,"associated"));
  Safe.Write(Safe.Sub(receipt,Manifest),ix);
  bool linked=i.Settings.Name==i.Settings.World;i.Settings.World=ix.World;if(linked)i.Settings.Name=ix.World;
  if(ix.GameKey=="7dtd"){i.Settings.MapName=ix.Map;i.Settings.WorldGenSeed="";i.Settings.WorldGenSize="";}
  if(ix.GameKey=="asa"){i.Settings.ArkUseStore=ix.ArkUseStore;if(i.Settings.Schema>=6)i.Settings.AsaMap=ix.Map;}
  if(ix.GameKey=="valheim")i.Settings.ValheimApplyModifiers=false; // preserve imported world's stored keys
  if(ix.GameKey=="pz")i.Settings.PzModsConfigured=false; // use migrated native INI lists
  Safe.Validate(i.Settings);Safe.Write(i.Config,i.Settings);Safe.Write(tx,new EditTransaction{Pending=false,Kind="migration",Utc=DateTime.UtcNow});
 }
 public static void Apply(Instance i,MigrationPlan plan,Action<string> log,bool checkLive=true){using(var lease=ProfileEditLease.Open(i)){ApplyCore(lease.Current,plan,log,checkLive,lease.Check);}}
 static void ApplyCore(Instance i,MigrationPlan plan,Action<string> log,bool checkLive,Action gate){
  if(plan.Candidate.GameKey=="asa"&&plan.Candidate.Importable)AsaMigrationLayout.ConfirmManifest(plan.Candidate.Map,plan.Files.Select(f=>f.Relative));
  SafeTarget(i,plan.Candidate);if(checkLive)CheckSourceStopped(plan.Candidate);Safe.Space(i.Root,plan.Total+64*1024*1024L);
  string stage=Safe.Sub(i.Root,"migration-stage-"+Guid.NewGuid().ToString("N").Substring(0,16));PreflightPaths(i,stage,plan.Files.Select(f=>f.Relative));Directory.CreateDirectory(stage);var ix=MakeIndex(plan);
  foreach(var f in plan.Files){var h=VerifiedFiles.Copy(f.Source,Existing(stage,f.Relative.Replace('/','\\')));if(h.Length!=f.Length)throw new InvalidOperationException("Размер исходника изменился после предпросмотра.");h.Path=f.Relative;ix.Files.Add(h);}
  ValidateIndex(ix);if(checkLive)CheckSourceStopped(plan.Candidate);gate();Commit(i,stage,ix);log("Перенесено и проверено "+ix.Files.Count+" файлов. Исходник не изменялся.");
 }
 public static MigrationIndex ImportFoundArchive(Instance i,FoundWorld selected,bool arkStore,Action<string> log){
  if(selected==null||!selected.Importable||String.IsNullOrEmpty(selected.ArchiveKind))throw new InvalidOperationException("Архив не допускает автоматический импорт.");
  if(selected.ArchiveKind=="migration")return ImportPackage(i,selected.Path,log);
  using(var lease=ProfileEditLease.Open(i))return ImportFoundArchiveCore(lease.Current,selected,arkStore,log,lease.Check);
 }
 static MigrationIndex ImportFoundArchiveCore(Instance i,FoundWorld selected,bool arkStore,Action<string> log,Action gate){
  var c=new MigrationCandidate{GameKey=selected.GameKey,World=selected.World,Map=selected.Map,SourceRoot=Path.GetDirectoryName(Path.GetFullPath(selected.Path)),Importable=true,ArkUseStore=arkStore};
  SafeTarget(i,c);var ix=new MigrationIndex{GameKey=c.GameKey,World=c.World,Map=c.Map,Importable=true,ArkUseStore=arkStore,Kind="Архив "+selected.ArchiveKind,CreatedUtc=DateTime.UtcNow.ToString("o"),Warnings=new List<string>{selected.Notes??""}};
  List<ArchiveMap> mapping;Dictionary<string,string> expectedHashes=null;
  if(selected.ArchiveKind=="backup"){
   var prior=Backup.Verify(selected.Path,log);if(prior.GameKey!=c.GameKey||prior.World!=c.World)throw new InvalidOperationException("Архив изменился после предпросмотра.");
   ix.Map=c.GameKey=="asa"?AsaMigrationLayout.ConfirmManifest(c.Map,prior.Files.Select(f=>f.Path)):prior.MapName;expectedHashes=prior.Files.ToDictionary(e=>e.Path,e=>e.Hash,StringComparer.OrdinalIgnoreCase);mapping=prior.Files.Select(e=>new ArchiveMap{Name=e.Path,Relative=e.Path,Length=e.Length}).ToList();
  }else{
   var fresh=ArchiveDiscovery.Find(selected.Path,selected.GameKey,selected.Type).SingleOrDefault(x=>x.World==selected.World&&x.Map==selected.Map&&x.ArchivePrefix==selected.ArchivePrefix&&x.ArchiveKind=="native"&&x.Importable);
   if(fresh==null||fresh.ArchiveFiles==null)throw new InvalidOperationException("Структура выбранного мира изменилась в ZIP.");
   mapping=fresh.ArchiveFiles;
  }
  if(c.GameKey=="asa")AsaMigrationLayout.ConfirmManifest(ix.Map,mapping.Select(f=>f.Relative));
  long total=0;foreach(var e in mapping)checked{total+=e.Length;}Safe.Space(i.Root,total+64*1024*1024L);
  string stage=Existing(i.Root,"migration-stage-"+Guid.NewGuid().ToString("N").Substring(0,16));PreflightPaths(i,stage,mapping.Select(f=>f.Relative));Directory.CreateDirectory(stage);
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  using(var fs=new FileStream(selected.Path,FileMode.Open,FileAccess.Read,FileShare.Read))using(var z=new ZipArchive(fs,ZipArchiveMode.Read,false)){
   foreach(var e in mapping){
    if(!seen.Add(e.Relative)||!(e.Relative.StartsWith("data/")||e.Relative.StartsWith("associated/")))throw new InvalidOperationException("Конфликт путей мира.");
    var ze=z.GetEntry(e.Name);if(ze==null||ze.Length!=e.Length)throw new InvalidOperationException("ZIP изменился после предпросмотра.");
    string dest=Existing(stage,e.Relative.Replace('/','\\'));Directory.CreateDirectory(Path.GetDirectoryName(dest));string hash;
    using(var sha=System.Security.Cryptography.SHA256.Create())using(var es=ze.Open())using(var o=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     byte[] b=new byte[1024*1024];int n;long count=0;while((n=es.Read(b,0,b.Length))>0){o.Write(b,0,n);sha.TransformBlock(b,0,n,b,0);count+=n;if(count>e.Length)throw new IOException("Размер ZIP не совпал.");}sha.TransformFinalBlock(new byte[0],0,0);hash=Safe.Hex(sha.Hash);if(count!=e.Length)throw new IOException("ZIP неполный.");o.Flush(true);
    }
    if(Safe.Hash(dest)!=hash||expectedHashes!=null&&expectedHashes[e.Relative]!=hash)throw new IOException("Контрольная сумма извлечённого файла не совпала.");
    ix.Files.Add(new EntryHash{Path=e.Relative,Length=e.Length,Hash=hash});
   }
  }
  ValidateIndex(ix);gate();Commit(i,stage,ix);log("Из выбранного архива перенесено и проверено "+ix.Files.Count+" файлов. Мир не запускался.");return ix;
 }
 public static MigrationIndex ImportPackage(Instance i,string file,Action<string> log){using(var lease=ProfileEditLease.Open(i))return ImportPackageCore(lease.Current,file,log,lease.Check);}
 static MigrationIndex ImportPackageCore(Instance i,string file,Action<string> log,Action gate){
  var ix=VerifyPackage(file,log);var c=new MigrationCandidate{GameKey=ix.GameKey,World=ix.World,Map=ix.Map,SourceRoot=Path.GetDirectoryName(Path.GetFullPath(file)),Importable=ix.Importable,ArkUseStore=ix.ArkUseStore};
  SafeTarget(i,c);long total=0;foreach(var e in ix.Files)checked{total+=e.Length;}Safe.Space(i.Root,total+64*1024*1024L);
  string stage=Existing(i.Root,"migration-stage-"+Guid.NewGuid().ToString("N").Substring(0,16));PreflightPaths(i,stage,ix.Files.Select(f=>f.Path));Directory.CreateDirectory(stage);
  using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))using(var z=new ZipArchive(fs,ZipArchiveMode.Read,false)){
   foreach(var e in ix.Files){string dest=Existing(stage,e.Path.Replace('/','\\'));Directory.CreateDirectory(Path.GetDirectoryName(dest));using(var es=z.GetEntry(e.Path).Open())using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write)){es.CopyTo(output);output.Flush(true);}if(new FileInfo(dest).Length!=e.Length||Safe.Hash(dest)!=e.Hash)throw new IOException("Копия не совпала: "+e.Path);}
  }
  gate();Commit(i,stage,ix);log("Пакет импортирован. Совместимость с версией игры проверяется отдельно.");return ix;
 }
}
}