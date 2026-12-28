using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.Win32;
namespace Rockmen {
public sealed class VdfNode {
 public string Text;public Dictionary<string,VdfNode> Children;
 public VdfNode Get(string key){VdfNode v;return Children!=null&&Children.TryGetValue(key,out v)?v:null;}
 public string Value(string key){var v=Get(key);return v==null?null:v.Text;}
}
public static class Vdf {
 sealed class Reader {
  readonly string input;int pos,tokens;public Reader(string s){input=s;if(s.Length>4*1024*1024)throw new FormatException("VDF слишком большой.");}
  void White(){while(pos<input.Length){if(Char.IsWhiteSpace(input[pos])||input[pos]=='\uFEFF'){pos++;continue;}if(pos+1<input.Length&&input[pos]=='/'&&input[pos+1]=='/'){while(pos<input.Length&&input[pos]!='\n')pos++;continue;}break;}}
  sealed class Tok {public string Text;public int Kind;}
  Tok Token(){White();if(pos>=input.Length)return null;if(++tokens>150000)throw new FormatException("Превышен лимит VDF.");char c=input[pos++];
   if(c=='{'||c=='}')return new Tok{Text=c.ToString(),Kind=c=='{'?1:2};
   if(c!='"')throw new FormatException("Ожидалась строка VDF.");
   var b=new StringBuilder();
   while(pos<input.Length){c=input[pos++];if(c=='"')return new Tok{Text=b.ToString(),Kind=0};if(c=='\\'&&pos<input.Length){char next=input[pos];if(next=='\\'||next=='"'){b.Append(next);pos++;}else if(next=='n'){b.Append('\n');pos++;}else if(next=='t'){b.Append('\t');pos++;}else b.Append(c);}else b.Append(c);if(b.Length>65536)throw new FormatException("Строка VDF слишком длинная.");}
   throw new FormatException("Незакрытая кавычка VDF.");
  }
  VdfNode Object(bool nested,int depth){if(depth>32)throw new FormatException("Слишком глубокий VDF.");var d=new Dictionary<string,VdfNode>(StringComparer.OrdinalIgnoreCase);
   while(true){Tok k=Token();if(k==null){if(nested)throw new FormatException("Незакрытый блок VDF.");break;}if(k.Kind==2){if(!nested)throw new FormatException("Лишняя } в VDF.");break;}if(k.Kind!=0||d.ContainsKey(k.Text))throw new FormatException("Некорректный дублированный ключ VDF.");Tok v=Token();if(v==null||v.Kind==2)throw new FormatException("Нет значения VDF.");
    d.Add(k.Text,v.Kind==1?Object(true,depth+1):new VdfNode{Text=v.Text});
   }return new VdfNode{Children=d};
  }
  public VdfNode Read(){return Object(false,0);}
 }
 public static VdfNode Parse(string data){return new Reader(data).Read();}
 public static VdfNode FileNode(string path){Safe.GuardExisting(path);var f=new FileInfo(path);if(f.Length>4*1024*1024)throw new FormatException("VDF больше лимита.");using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var r=new StreamReader(s,Encoding.UTF8,true))return Parse(r.ReadToEnd());}
}
public sealed class SteamInstall {
 public string AppId,Path,Library,State;
 public bool Dedicated;
}
public static class SteamCatalog {
 public static string[] IDs(string key){
  switch(key){case "valheim":return new[]{"892970","896660"};case "asa":return new[]{"2399830","2430930"};case "7dtd":return new[]{"251570","294420"};case "pz":return new[]{"108600","380870"};default:throw new InvalidOperationException("Неизвестная игра.");}
 }
 static void Add(List<string> roots,string value){
  if(String.IsNullOrWhiteSpace(value))return;try{string p=Path.GetFullPath(value.Replace('/','\\')).TrimEnd('\\');if(p.Length<4||p.Any(Char.IsControl)||!Path.IsPathRooted(p))return;if(!roots.Contains(p,StringComparer.OrdinalIgnoreCase))roots.Add(p);}catch{}
 }
 public static List<string> SteamRoots(){
  var r=new List<string>();
  foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
   try{using(var b=RegistryKey.OpenBaseKey(hive,view))using(var k=b.OpenSubKey(@"Software\Valve\Steam",false)){if(k!=null){Add(r,k.GetValue("SteamPath") as string);Add(r,k.GetValue("InstallPath") as string);}}}catch{}
  }
  Add(r,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
  Add(r,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Steam"));return r;
 }
 public static List<string> Libraries(string steamRoot){
  var all=new List<string>();Add(all,steamRoot);
  string v=Path.Combine(steamRoot,@"steamapps\libraryfolders.vdf");if(!File.Exists(v))return all;
  var n=Vdf.FileNode(v).Get("libraryfolders");if(n==null||n.Children==null)return all;
  foreach(var kv in n.Children){uint index;if(!UInt32.TryParse(kv.Key,out index))continue;string path=kv.Value.Text??kv.Value.Value("path");Add(all,path);if(all.Count>=32)break;}
  return all;
 }
 public static SteamInstall Manifest(string library,string id,bool dedicated){
  if(!id.All(Char.IsDigit))throw new InvalidOperationException("Некорректный AppID.");
  string p=Safe.Sub(library,@"steamapps\appmanifest_"+id+".acf");if(!File.Exists(p))return null;
  var m=Vdf.FileNode(p).Get("AppState");if(m==null||m.Value("appid")!=id)return null;
  string name=m.Value("installdir");if(String.IsNullOrEmpty(name)||name=="."||name==".."||name.Contains("\\")||name.Contains("/")||name.Contains(":")||name.Any(Char.IsControl))return null;
  string path=Safe.Sub(Safe.Sub(library,@"steamapps\common"),name);
  if(!Directory.Exists(path))return null;Safe.GuardExisting(path);
  return new SteamInstall{AppId=id,Library=library,Path=path,Dedicated=dedicated,State=m.Value("StateFlags")??"unknown"};
 }
}
public sealed class FoundWorld {
 public string GameKey,World,Map,Type,Path,Confidence,Notes,ArchiveKind,ArchivePrefix;
 public DateTime TimestampUtc;
 public bool Importable;
 public MigrationCandidate Native;
 public List<ArchiveMap> ArchiveFiles;
 public override string ToString(){return World+(String.IsNullOrEmpty(Map)?"":" · "+Map)+" · "+Type;}
}
public sealed class ArchiveMap {public string Name,Relative;public long Length;}
public sealed class DiscoveryResult {
 public List<FoundWorld> Worlds=new List<FoundWorld>();
 public List<string> Issues=new List<string>();
 public List<SteamInstall> Installs=new List<SteamInstall>();
 public void Merge(DiscoveryResult r){Worlds.AddRange(r.Worlds);Issues.AddRange(r.Issues);Installs.AddRange(r.Installs);}
}
public sealed class DiscoveryScope {
 public List<string> SteamRoots=new List<string>(), LocalRoots=new List<string>(), RescueRoots=new List<string>(), NetworkRoots=new List<string>(), ManagedRoots=new List<string>();
 public static DiscoveryScope Current(string game){
  var s=new DiscoveryScope();s.SteamRoots=SteamCatalog.SteamRoots();
  string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
  if(game=="valheim")s.LocalRoots.Add(Path.Combine(user,@"AppData\LocalLow\IronGate\Valheim"));
  if(game=="7dtd")s.LocalRoots.Add(Path.Combine(roaming,"7DaysToDie"));
  LocalDiscovery.AddConfigured(s,game);
  if(game=="pz")s.LocalRoots.Add(Path.Combine(user,"Zomboid"));
  foreach(string opt in new[]{"options.xml","options-v0.2.xml","options-v0.3.xml","options-v0.4.xml","options-v0.5.xml","options-v0.7.xml"}){
   try{string p=Safe.Sub(Engine.AppDir,opt);if(File.Exists(p)){string root=Safe.Read<AppOptions>(p).Root;if(!String.IsNullOrWhiteSpace(root)&&!s.ManagedRoots.Contains(root,StringComparer.OrdinalIgnoreCase))s.ManagedRoots.Add(root);}}catch{}
  }
  return s;
 }
}
public sealed class BoundedFiles {
 readonly int max;int count;readonly DateTime until;
 public BoundedFiles(int limit=30000,int seconds=15){max=limit;until=DateTime.UtcNow.AddSeconds(seconds);}
 void Tick(){if(++count>max||DateTime.UtcNow>until)throw new IOException("Ограничение сканирования: слишком много записей или времени.");}
 public IEnumerable<string> Dirs(string p){if(!Directory.Exists(p))yield break;Safe.GuardExisting(p);foreach(string x in Directory.EnumerateDirectories(p)){Tick();FileAttributes a=File.GetAttributes(x);if((a&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0)yield return x;}}
 public IEnumerable<string> Files(string p){if(!Directory.Exists(p))yield break;Safe.GuardExisting(p);foreach(string x in Directory.EnumerateFiles(p)){Tick();FileAttributes a=File.GetAttributes(x);if((a&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0)yield return x;}}
 public IEnumerable<string> Deep(string p,int depth){foreach(string f in Files(p))yield return f;if(depth>0)foreach(string d in Dirs(p))foreach(string f in Deep(d,depth-1))yield return f;}
}
public static class Discovery {
 static readonly object jobsLock=new object();
 static readonly Dictionary<string,Task<DiscoveryResult>> jobs=new Dictionary<string,Task<DiscoveryResult>>(StringComparer.OrdinalIgnoreCase);
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static string Base(string p){return Path.GetFileName(p.TrimEnd('\\'));}
 static DateTime Time(string p){try{if(File.Exists(p))return File.GetLastWriteTimeUtc(p);return Directory.GetLastWriteTimeUtc(p);}catch{return DateTime.MinValue;}}
 static bool Exists(string root,string relative){return File.Exists(Safe.Sub(root,relative));}
 static MigrationCandidate Native(string game,string root,string world,string map,string native,string kind,string extra=null,bool imp=true){return new MigrationCandidate{GameKey=game,SourceRoot=root,World=world,Map=map,NativePath=native,Kind=kind,ExtraPath=extra,Importable=imp};}
 static void Add(DiscoveryResult r,MigrationCandidate c,string type,DateTime t,string confidence,string note){
  if(!Safe.WorldId(c.GameKey,c.World))return;
  if(c.GameKey=="valheim"&&c.World.IndexOf("_backup",StringComparison.OrdinalIgnoreCase)>=0){c.Importable=false;type+=" · резервное поколение";note+=" Восстановите выбранное поколение штатным Manage Saves; не подменяем внутреннее имя мира автоматически.";}
  r.Worlds.Add(new FoundWorld{GameKey=c.GameKey,World=c.World,Map=c.Map??"",Native=c,Type=type,TimestampUtc=t,Path=c.NativePath,Confidence=confidence,Notes=note??"",Importable=c.Importable});
 }
 static string[] PairStems(BoundedFiles b,string p){
  var fs=b.Files(p).ToList();var names=new HashSet<string>(fs.Select(Base),StringComparer.OrdinalIgnoreCase);
  return fs.Where(f=>Path.GetExtension(f).Equals(".db",StringComparison.OrdinalIgnoreCase)&&names.Contains(Path.GetFileNameWithoutExtension(f)+".fwl")||Path.GetExtension(f).Equals(".db2",StringComparison.OrdinalIgnoreCase)&&names.Contains(Path.GetFileNameWithoutExtension(f)+".fwl2")).Select(f=>Path.GetFileNameWithoutExtension(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 static void ValRoot(DiscoveryResult r,BoundedFiles b,string root,string type,bool direct=false){
  if(!Directory.Exists(root))return;
  var worlds=new List<string>();
  if(Same(Base(root),"worlds_local")||Same(Base(root),"worlds"))worlds.Add(root);else foreach(string n in new[]{"worlds_local","worlds"}){string p=Safe.Sub(root,n);if(Directory.Exists(p))worlds.Add(p);}
  foreach(string w in worlds){
   string owner=Path.GetDirectoryName(w);
   foreach(string s in PairStems(b,w))if(Safe.Slug(s)){
    string f=Safe.Sub(w,s+(Exists(w,s+".db2")?".db2":".db"));Add(r,Native("valheim",owner,s,"",w,"Нативные файлы мира",Base(w)),type,Time(f),"Пара мира найдена","Сохраняются связанные файлы мира; клиентские персонажи отдельно.");
   }
   foreach(string d in b.Dirs(w)){
    var stems=PairStems(b,d);if(stems.Length==0||!Safe.Slug(Base(d)))continue;
    int chunks=b.Files(d).Count(f=>Path.GetExtension(f).Equals(".chunk",StringComparison.OrdinalIgnoreCase));
    DateTime t=stems.Select(s=>Time(Safe.Sub(d,s+(Exists(d,s+".db2")?".db2":".db")))).Max();
    string generation=stems.Any(s=>s.StartsWith("_main.",StringComparison.OrdinalIgnoreCase))?" · "+String.Join(", ",stems):"";
    Add(r,Native("valheim",owner,Base(d),"",d,"Полный каталог мира",Base(w)),type,t,"Пара мира + "+chunks+" chunks","Полный нативный каталог"+generation+". Запуск не проверен.");
   }
  }
  if(worlds.Count==0&&direct){
   var stems=PairStems(b,root);
   if(stems.Length>0&&Safe.Slug(Base(root))){int chunks=b.Files(root).Count(f=>Path.GetExtension(f).Equals(".chunk",StringComparison.OrdinalIgnoreCase));DateTime t=stems.Select(s=>Time(Safe.Sub(root,s+(Exists(root,s+".db2")?".db2":".db")))).Max();
    Add(r,Native("valheim",root,Base(root),"",root,"Отдельный сохранённый каталог","worlds_local"),type,t,"Пара + "+chunks+" chunks","Сохраняется полный каталог "+String.Join(", ",stems)+". Размещение в worlds_local; версия игры должна совпадать.");
   }
  }
 }
 static void SevenRoot(DiscoveryResult r,BoundedFiles b,string root,string type){
  if(!Directory.Exists(root))return;string saves=Safe.Sub(root,"Saves");if(Same(Base(root),"Saves")){saves=root;root=Path.GetDirectoryName(root);}if(!Directory.Exists(saves))return;
  foreach(string map in b.Dirs(saves))foreach(string world in b.Dirs(map)){
   if(!SevenNative.ValidWorldId(Base(map))||!SevenNative.ValidWorldId(Base(world)))continue;
   string main=Safe.Sub(world,"main.ttw"),player=Safe.Sub(world,"Player"),region=Safe.Sub(world,"Region");
   if(!File.Exists(main)&&!Directory.Exists(region))continue;
   string gen=Safe.Sub(root,@"GeneratedWorlds\"+Base(map));bool generated=Directory.Exists(gen);
   string note=generated?"Обнаружен соответствующий GeneratedWorlds.":"GeneratedWorlds не найден: требуется та же штатная карта "+Base(map)+" в установленной версии сервера; нельзя регенерировать.";
   if(Directory.Exists(player))note+=" Найдены файлы Player.";
   Add(r,Native("7dtd",root,Base(world),Base(map),world,"Нативный мир",generated?gen:null),type,File.Exists(main)?Time(main):Time(world),File.Exists(main)?"main.ttw + структура мира":"Региональные файлы",note);
  }
 }
 static void PzRoot(DiscoveryResult r,BoundedFiles b,string root,string type){
  if(!Directory.Exists(root))return;string saves=Safe.Sub(root,@"Saves\Multiplayer");
  foreach(string w in b.Dirs(saves)){
   string n=Base(w);if(!Safe.Slug(n)||n.EndsWith("_player",StringComparison.OrdinalIgnoreCase))continue;
   bool server=Exists(root,@"Server\"+n+".ini"),db=Exists(root,@"db\"+n+".db");
   var c=Native("pz",root,n,"",w,"Host/Multiplayer",null,server&&db);
   Add(r,c,type,Time(Exists(w,"players.db")?Safe.Sub(w,"players.db"):w),server&&db?"Мир + INI + база":"Неполная связка","Для переноса нужны Server/"+n+".ini и db/"+n+".db, одинаковая версия/аккаунты. "+(server&&db?"Связка найдена.":"Недостающие файлы следует предоставить."));
  }
  string all=Safe.Sub(root,"Saves");
  foreach(string mode in b.Dirs(all).Where(x=>!Same(Base(x),"Multiplayer")))foreach(string w in b.Dirs(mode)){
   if(!Safe.Slug(Base(w))||!b.Files(w).Any())continue;
   Add(r,Native("pz",root,Base(w),"",w,"Одиночный мир",null,false),type,Time(w),"Только архив","Одиночный мир не преобразуется автоматически в Multiplayer.");
  }
 }
 static void AsaRoot(DiscoveryResult r,BoundedFiles b,string root,string type){
  if(!Directory.Exists(root))return;string saved=root;if(!Same(Base(root),"Saved")){string alt=Safe.Sub(root,@"ShooterGame\Saved");if(Directory.Exists(alt))saved=alt;}
  foreach(string k in new[]{"SavedArksLocal","SavedArks"}){
   string dir=Safe.Sub(saved,k);if(!Directory.Exists(dir))continue;
   var worlds=b.Deep(dir,1).Where(f=>Path.GetExtension(f).Equals(".ark",StringComparison.OrdinalIgnoreCase)&&new FileInfo(f).Length>0).ToList();
   var slots=AsaMigrationLayout.Slots(worlds.Select(f=>f.Substring(dir.Length+1)));
   foreach(string slot in slots){string map=AsaMigrationLayout.MapId(slot),m=Safe.Sub(dir,slot);
    bool supported=AsaMigrationLayout.Stock(map)&&AsaMigrationLayout.Unambiguous(slot,slots);
    Add(r,Native("asa",saved,map,map,dir,k,slot,supported),type,Time(m),supported?"Нативная карта ASA найдена":"Только архив: карта нестандартная или неоднозначна","Карта: "+map+". Связанный профиль выбирается по карте. Миры соседних карт не подменяют выбранный мир.");
   }
  }
 }
 static void NativeRoot(DiscoveryResult r,BoundedFiles b,string game,string path,string type,bool direct=false){
  if(!Directory.Exists(path))return;Safe.GuardExisting(path);
  if(game=="valheim")ValRoot(r,b,path,type,direct);
  else if(game=="7dtd")SevenRoot(r,b,path,type);
  else if(game=="pz")PzRoot(r,b,path,type);
  else if(game=="asa")AsaRoot(r,b,path,type);
 }
 public static DiscoveryResult ScanNative(string game,string root,string type,bool rescue=false){
  var r=new DiscoveryResult();var b=new BoundedFiles();try{
   NativeRoot(r,b,game,root,type,rescue);
   if(rescue&&Directory.Exists(root)){
    // Only named rescue roots, at most two directory levels; no whole-drive scan.
    foreach(string d in b.Dirs(root)){NativeRoot(r,b,game,d,type,true);foreach(string sub in b.Dirs(d)){if(game=="valheim")NativeRoot(r,b,game,sub,type,true);}}
    foreach(string zip in b.Deep(root,2).Where(x=>Path.GetExtension(x).Equals(".zip",StringComparison.OrdinalIgnoreCase)).Take(80))try{r.Worlds.AddRange(ArchiveDiscovery.Find(zip,game,type+" · ZIP"));}catch(Exception e){r.Issues.Add("ZIP "+Base(zip)+": "+e.Message);}
   }else if(type.StartsWith("Локальная",StringComparison.Ordinal)&&Directory.Exists(root)){
    foreach(string n in new[]{"backups","worlds_local","worlds"}){string f=Safe.Sub(root,n);foreach(string z in b.Files(f).Where(x=>Path.GetExtension(x).Equals(".zip",StringComparison.OrdinalIgnoreCase)).Take(30))try{r.Worlds.AddRange(ArchiveDiscovery.Find(z,game,type+" · ZIP"));}catch{}}
   }
  }catch(Exception e){r.Issues.Add(type+": "+e.Message);}return r;
 }
 static DiscoveryResult ScanManaged(string game,string root){
  var r=new DiscoveryResult();var b=new BoundedFiles();if(!Directory.Exists(root))return r;
  try{
   string marker=Safe.Sub(root,"rockmen-root.marker");if(!File.Exists(marker))return r;
   string mark=File.ReadAllText(marker);if(mark!="ROCKMEN-ROOT-V1"&&mark!="ROCKMEN-ROOT-V2"&&mark!="ROCKMEN-ROOT-V3"&&mark!="ROCKMEN-ROOT-V4"&&mark!="ROCKMEN-ROOT-V5")return r;
   foreach(string d in b.Dirs(Safe.Sub(root,"instances")).Take(200)){
    // Read only explicitly needed metadata, never decrypt passwords.
    string cfg=Safe.Sub(d,"instance.xml");if(!File.Exists(cfg))continue;var settings=Safe.Read<ServerSettings>(cfg);if(settings.GameKey!=game)continue;
    string data=game=="asa"?Safe.Sub(d,@"server\ShooterGame\Saved"):Safe.Sub(d,"data");
    NativeRoot(r,b,game,data,"Управляемый CoopHarbor v"+settings.Schema,true);
    foreach(string f in b.Files(Safe.Sub(d,"backups")).Where(x=>Path.GetExtension(x).Equals(".zip",StringComparison.OrdinalIgnoreCase)).Take(80))try{r.Worlds.AddRange(ArchiveDiscovery.Find(f,game,"CoopHarbor · резервная копия"));}catch(Exception e){r.Issues.Add("Не прочитан ZIP "+Base(f)+": "+e.Message);}
   }
  }catch(Exception e){r.Issues.Add("CoopHarbor: "+e.Message);}return r;
 }
 static DiscoveryResult ScanSteamLibrary(string library,string game){
  var r=new DiscoveryResult();var b=new BoundedFiles();
  try{
   var ids=SteamCatalog.IDs(game);
   for(int n=0;n<ids.Length;n++){
    var installed=SteamCatalog.Manifest(library,ids[n],n==1);if(installed==null)continue;r.Installs.Add(installed);
    string type="Steam · "+(installed.Dedicated?"выделенный сервер":"игра");
    if(game=="asa")AsaRoot(r,b,installed.Path,type);
    if(game=="valheim"){foreach(string sub in new[]{"saves","data"}){string p=Safe.Sub(installed.Path,sub);if(Directory.Exists(p))ValRoot(r,b,p,type);}}
    if(game=="7dtd"){
     foreach(string sub in new[]{"data","UserData"}){string p=Safe.Sub(installed.Path,sub);if(Directory.Exists(p))SevenRoot(r,b,p,type);}
     string cfg=Safe.Sub(installed.Path,"serverconfig.xml");if(installed.Dedicated&&File.Exists(cfg)){
      // Only explicit well-formed directory path in the vendor configuration.
      var d=SevenConfig.LoadXml(cfg);string p=SevenConfig.Property(d,"UserDataFolder");
      if(!String.IsNullOrWhiteSpace(p)&&Path.IsPathRooted(p)){string full=Path.GetFullPath(p);if(full.Length>Path.GetPathRoot(full).Length+3&&!full.Equals(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),StringComparison.OrdinalIgnoreCase))SevenRoot(r,b,full,type);}
     }
    }
    if(game=="pz"){foreach(string sub in new[]{"Zomboid","data"}){string p=Safe.Sub(installed.Path,sub);if(Directory.Exists(p))PzRoot(r,b,p,type);}}
   }
  }catch(Exception e){r.Issues.Add("Steam library "+library+": "+e.Message);}return r;
 }
 static DiscoveryResult ScanCloud(string steam,string game){
  var r=new DiscoveryResult();var b=new BoundedFiles(8000,7);var ids=SteamCatalog.IDs(game);
  try{
   foreach(string account in b.Dirs(Safe.Sub(steam,"userdata")).Where(x=>Base(x).All(Char.IsDigit)).Take(16)){
    foreach(string id in ids){
     string cache=Safe.Sub(account,id);if(!Directory.Exists(cache))continue;
     string remote=Safe.Sub(cache,"remote");var x=new DiscoveryResult();
     if(Directory.Exists(remote)){
      if(game=="valheim"){ValRoot(x,b,remote,"Steam Cloud cache");foreach(string stem in PairStems(b,remote))if(Safe.Slug(stem))Add(x,Native("valheim",remote,stem,"",remote,"Кэш Steam",null,false),"Steam Cloud cache",Time(Safe.Sub(remote,stem+(Exists(remote,stem+".db2")?".db2":".db"))),"Кэш файлов","Переместите в Local штатно.");foreach(string q in b.Dirs(remote).Take(20))ValRoot(x,b,q,"Steam Cloud cache");}
      if(game=="7dtd")SevenRoot(x,b,remote,"Steam Cloud cache");
      if(game=="pz")PzRoot(x,b,remote,"Steam Cloud cache");
      if(game=="asa")AsaRoot(x,b,remote,"Steam Cloud cache");
     }
     foreach(var w in x.Worlds){w.Importable=false;w.Confidence="Кэш, не нативный локальный мир";w.Notes="Сначала перенесите сохранение штатным меню игры в локальное хранилище; Steam remote/cache не изменяется.";}
     r.Merge(x);if(x.Worlds.Count==0&&File.Exists(Safe.Sub(cache,"remotecache.vdf")))r.Issues.Add("Обнаружен Steam Cloud metadata для AppID "+id+", но полноценный нативный мир не подтверждён локально.");
    }
   }
  }catch(Exception e){r.Issues.Add("Steam Cloud cache: "+e.Message);}return r;
 }
 static Task<DiscoveryResult> Job(string key,Func<DiscoveryResult> fn){
  lock(jobsLock){Task<DiscoveryResult> t;if(jobs.TryGetValue(key,out t)&&!t.IsCompleted)return t;
   t=Task.Run(()=>{try{return fn();}catch(Exception ex){var r=new DiscoveryResult();r.Issues.Add(ex.Message);return r;}});jobs[key]=t;return t;}
 }
 static async Task<DiscoveryResult> Limited(string key,Func<DiscoveryResult> fn,int ms){
  var task=Job(key,fn);if(await Task.WhenAny(task,Task.Delay(ms))==task)return await task;
  var r=new DiscoveryResult();r.Issues.Add(key+": не удалось получить данные за ограниченное время; источник пропущен. Обновите список позднее.");return r;
 }
 public static async Task<DiscoveryResult> Scan(string game,DiscoveryScope scope){
  Game.By(game);var jobsList=new List<Task<DiscoveryResult>>();
  foreach(string p in scope.LocalRoots.Distinct(StringComparer.OrdinalIgnoreCase).Take(16)){string q=p;jobsList.Add(Limited("Локальные "+game+" "+q,()=>ScanNative(game,q,"Локальная игра"),10000));}
  foreach(string p in scope.RescueRoots.Distinct(StringComparer.OrdinalIgnoreCase).Take(16)){string q=p;jobsList.Add(Limited("Спасённые "+game+" "+q,()=>ScanNative(game,q,"Спасённая копия",true),15000));}
  foreach(string p in scope.NetworkRoots.Take(4)){string q=p;jobsList.Add(Limited("Сетевой "+game+" "+q,()=>{if(!Directory.Exists(q)){var r=new DiscoveryResult();r.Issues.Add("Сетевой источник недоступен: "+q);return r;}return ScanNative(game,q,"NAS · спасённая копия",true);},7000));}
  foreach(string p in scope.ManagedRoots.Take(8)){string q=p;jobsList.Add(Limited("CoopHarbor "+game+" "+q,()=>ScanManaged(game,q),10000));}
  var libs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string p in scope.SteamRoots.Take(8)){
   string q=p;var libTask=Task.Run(()=>{try{return SteamCatalog.Libraries(q);}catch{return new List<string>{q};}});
   if(await Task.WhenAny(libTask,Task.Delay(3000))==libTask)foreach(string lib in await libTask)libs.Add(lib);
   jobsList.Add(Limited("Steam Cloud "+game+" "+q,()=>ScanCloud(q,game),8000));
  }
  foreach(string p in libs.Take(32)){string q=p;jobsList.Add(Limited("Steam "+game+" "+q,()=>ScanSteamLibrary(q,game),10000));}
  var result=new DiscoveryResult();foreach(var r in await Task.WhenAll(jobsList))result.Merge(r);
  result.Worlds=result.Worlds.GroupBy(w=>w.GameKey+"|"+w.World+"|"+w.Map+"|"+w.Path+"|"+(w.ArchivePrefix??""),StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderByDescending(w=>w.TimestampUtc).ThenBy(w=>w.World).ToList();
  result.Installs=result.Installs.GroupBy(x=>x.AppId+"|"+x.Path,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
  return result;
 }
}
}