using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Serialization;
using System.Xml.Linq;
using System.Runtime.InteropServices;

namespace Rockmen {
public sealed class Game {
 public readonly string Key,Name,AppId,Exe,Info,Source,Join;
 public readonly int Port,PortCount,GiB; 
 public readonly bool HasAdmin;
 public Game(string key,string name,string id,string exe,int port,int count,int gib,bool admin,string info,string source,string join) {
  Key=key;Name=name;AppId=id;Exe=exe;Port=port;PortCount=count;GiB=gib;HasAdmin=admin;Info=info;Source=source;Join=join;
 }
 public override string ToString(){return Name;}
 public static readonly Game[] All={
  new Game("valheim","Valheim","896660",@"valheim_server.exe",2456,2,12,false,"UDP 2456–2457. Сервер скрыт из общего списка.","https://valheim.com/support/a-guide-to-dedicated-servers/","Valheim → Присоединиться → Добавить сервер; адрес ПК и порт игры. Без crossplay."),
  new Game("asa","ARK: Survival Ascended","2430930",@"ShooterGame\Binaries\Win64\ArkAscendedServer.exe",7777,2,30,true,"UDP: у каждой карты свой порт; можно объединять карты в кластер. Только личный хостинг; проверьте условия издателя.","https://store.steampowered.com/eula/2430930_eula_0","ARK: Survival Ascended → Join Game → Unofficial; Show Player Servers; найдите имя сервера."),
  new Game("7dtd","7 Days to Die","294420",@"7DaysToDieServer.exe",26900,4,30,false,"TCP порт игры, UDP порт игры и следующие три. Карта Navezgane, если есть в штатной установке.","https://support.7daystodie.com/hc/en-us/articles/48451426400916-Opening-Ports-in-Firewall","7 Days to Die → Join a Game → Connect to IP; адрес ПК и порт."),
  new Game("pz","Project Zomboid","380870",@"StartServer64.bat",16261,2,35,true,"UDP 16261 и 16262. Стабильная ветка Steam. Не переносите B41 в B42 без копии и проверки.","https://steamcommunity.com/sharedfiles/filedetails/?id=2682141370","Project Zomboid → Join → Add server; IP ПК и порт, укажите имя игрока.")
 };
 public static Game By(string key){Game g=All.FirstOrDefault(x=>x.Key==key);if(g==null)throw new InvalidOperationException("Неизвестный профиль игры.");return g;}
 public string PortInfo(int p) {if(Key=="valheim")return "UDP "+p+"–"+(p+1);if(Key=="asa")return "UDP "+p;if(Key=="7dtd")return "TCP "+p+"; UDP "+p+"–"+(p+3);return "UDP "+p+", "+(p+1);}
}

public sealed class ServerSettings {
 public int Schema=5;
 public string Id,GameKey,Name,World,PasswordProtected,AdminProtected;
 public string MapName="",AsaMap="";
 public string WorldGenSeed="",WorldGenSize="",SevenTemplateHash="",ArkModIds="",PzWorkshopItems="",PzModIds="";
 public bool SevenSteamOnly;
 public bool PzModsConfigured,ArkUseStore,ValheimApplyModifiers,ValheimNoBuildCost,ValheimPlayerEvents,ValheimPassiveMobs,ValheimNoMap;
 public bool AutoBackupAfterStop=true,ClientExportEnabled=false;
 public string IndependentBackupRoot="";
 public string ValheimPreset="normal",ValheimCombat="",ValheimDeath="",ValheimResources="",ValheimRaids="",ValheimPortals="";
 public int Port,MaxPlayers;
 [XmlIgnore] public Game Game {get{return Game.By(GameKey);}}
 [XmlIgnore] public string Password {get{return Safe.Decrypt(PasswordProtected);}}
 [XmlIgnore] public string Admin {get{return Safe.Decrypt(AdminProtected);}}
}
public sealed class LaunchState {
 public string Nonce,Phase,Detail;
 public int HostPid,GamePid,ExitCode;
 public long HostTicks,GameTicks;
 public DateTime UpdatedUtc;
}
public sealed class InstallState {
 public string Phase,Detail;
 public int SteamPid;
 public long SteamTicks;
 public DateTime UpdatedUtc;
}
public sealed class SteamBootstrapReceipt {public string Sha256;public DateTime VerifiedUtc;}
public sealed class AppOptions { public bool PostcardStyle=false; public string Root; public bool ShowGameImages=false; public bool LiveConsole=false; public bool QuietMode=false; public bool ReducedMotion=false; public bool AdvancedMode=false; public string AppearanceStyle,AppearanceTheme,AppearanceLayout; }
public sealed class StopRequest {public string Nonce;public DateTime Utc;}
public sealed class EditTransaction {public bool Pending;public string Kind;public DateTime Utc;}
public sealed class EntryHash {
 public string Path,Hash;
 public long Length;
}
public sealed class BackupIndex {
 public string GameKey,World,Name,CreatedUtc,MapName,ShutdownQuality,WorldEvidence;
 public int? RuntimeExitCode;
 public List<string> ModReferences=new List<string>();
 public List<EntryHash> Files=new List<EntryHash>();
}
public static class Safe {
 static readonly Regex SlugRx=new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9_-]{0,39}$",RegexOptions.CultureInvariant);
 static readonly Regex SegmentRx=new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,79}$",RegexOptions.CultureInvariant);
 static readonly Regex ReservedRx=new Regex(@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\..*)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex SecretRx=new Regex(@"^[A-Za-z0-9_-]{0,64}$",RegexOptions.CultureInvariant);
 public static bool WorldId(string game,string s){return game=="7dtd"?SevenNative.ValidWorldId(s):Slug(s);}
 public static bool Slug(string s){return s!=null&&SlugRx.IsMatch(s)&&!ReservedRx.IsMatch(s);}
 public static string DataRoot(string raw){
  if(String.IsNullOrWhiteSpace(raw)||!Regex.IsMatch(raw,@"^[A-Za-z]:\\[A-Za-z0-9._\\-]+$"))throw new InvalidOperationException("Выберите отдельную папку на локальном диске с латинскими буквами, цифрами, «-» и «_», без пробелов. Например D:\\RockmenServers.");
  string p=Path.GetFullPath(raw).TrimEnd('\\');
  if(p.Length>150||new DriveInfo(Path.GetPathRoot(p)).DriveType!=DriveType.Fixed)throw new InvalidOperationException("Нужен существующий локальный диск и короткий путь к игровым данным.");
  string top=p.Substring(3).Split('\\')[0];if(new[]{"Windows","Users","ProgramData","Program Files","Program Files (x86)","Recovery","System Volume Information","$Recycle.Bin"}.Contains(top,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Системная или пользовательская системная папка не подходит. Создайте отдельный рабочий каталог на диске.");
  foreach(string x in raw.Substring(3).TrimEnd('\\').Split('\\'))if(!SegmentRx.IsMatch(x)||x.EndsWith(".")||ReservedRx.IsMatch(x)||x=="."||x=="..")throw new InvalidOperationException("Недопустимый компонент пути.");
  GuardExisting(p);return p;
 }
 public static void Validate(ServerSettings s) {
  Game g=s.Game;
  if(s.Schema!=1&&s.Schema!=2&&s.Schema!=3&&s.Schema!=4&&s.Schema!=5&&!(s.Schema==6&&g.Key=="asa")&&!(s.Schema==7&&(g.Key=="pz"||g.Key=="7dtd")))throw new InvalidOperationException("Неизвестная версия экземпляра.");
  if(g.Key=="asa"&&!String.IsNullOrEmpty(s.AsaMap)&&!Regex.IsMatch(s.AsaMap,@"\A[A-Za-z][A-Za-z0-9_]{0,68}_WP\z"))throw new InvalidOperationException("Внутреннее имя карты ARK, например TheIsland_WP: латиница, цифры, подчёркивания и окончание _WP.");
  if(!Slug(s.Id)||!(g.Key=="7dtd"?SevenNative.ValidWorldId(s.World):Slug(s.World))||g.Key=="7dtd"&&!String.IsNullOrEmpty(s.MapName)&&!SevenNative.ValidWorldId(s.MapName))throw new InvalidOperationException("Мир и карта: 1–40 латинских букв, цифр, «-» или «_».");
  if(String.IsNullOrWhiteSpace(s.Name)||s.Name.Length>64||s.Name.Any(c=>Char.IsControl(c)||c=='"'||c=='='||c=='['||c==']'||c=='?'||c=='&'||c=='\\'))throw new InvalidOperationException("Имя: 1–64 символа без кавычек, =, [, ], ?, & и обратной черты.");
  // Passwords are deliberately restricted so no game config format interprets them as syntax.
  if(!SecretRx.IsMatch(s.Password)|| (g.Key=="valheim"&&(s.Password.Length<5||s.Name.IndexOf(s.Password,StringComparison.OrdinalIgnoreCase)>=0)))
   throw new InvalidOperationException("Пароль должен содержать латинские буквы, цифры, «-» или «_». Для Valheim минимум 5 символов; пароль не должен входить в имя сервера.");
  if(s.Password.Length<5)throw new InvalidOperationException("Укажите пароль минимум из 5 символов.");
  if(s.SevenSteamOnly&&(g.Key!="7dtd"||s.Password.Length<8||s.Password=="12345678"))throw new InvalidOperationException("Steam-only допускается только для 7DTD с отдельным паролем не менее 8 символов.");
  if(g.HasAdmin&&(!SecretRx.IsMatch(s.Admin)||s.Admin.Length<12||s.Admin==s.Password))throw new InvalidOperationException("Пароль администратора должен отличаться от игрового и иметь минимум 12 символов.");
  if(s.Port<1024||s.Port+g.PortCount-1>65535)throw new InvalidOperationException("Недопустимый номер порта.");
  if(s.MaxPlayers<1||s.MaxPlayers>100||g.Key=="valheim"&&s.MaxPlayers!=10)throw new InvalidOperationException("Недопустимое число игроков.");
 }
 public static string Encrypt(string s){return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s??""),null,DataProtectionScope.CurrentUser));}
 public static string Decrypt(string s){if(String.IsNullOrEmpty(s))return "";try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s),null,DataProtectionScope.CurrentUser));}catch{throw new InvalidOperationException("Пароль нельзя расшифровать под текущей учетной записью Windows.");}}
 public static string NewNonce(){byte[] b=new byte[24];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return Hex(b);}
 public static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 public static string Hash(Stream stream){using(var h=SHA256.Create())return Hex(h.ComputeHash(stream));}
 public static string Hash(string file){using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))return Hash(f);}
 public static string Sub(string root,string relative){
  if(String.IsNullOrEmpty(relative)||Path.IsPathRooted(relative)||relative.Contains(":"))throw new InvalidOperationException("Некорректный относительный путь.");
  foreach(string seg in relative.Replace('/','\\').TrimEnd('\\').Split('\\'))if(seg.Length==0||seg=="."||seg==".."||seg.EndsWith(".")||seg.EndsWith(" ")||ReservedRx.IsMatch(seg)||seg.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new InvalidOperationException("Недопустимый компонент пути.");
  string r=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  string combined=Path.Combine(r,relative);PathBudget(combined);string p=Path.GetFullPath(combined);
  if(!p.StartsWith(r,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Путь вне каталога экземпляра.");
  GuardExisting(p);return p;
 }
 public const int MaxSafePath=247;
 public static void PathBudget(string path){if(path==null||path.Length>MaxSafePath)throw new IOException("Слишком длинный путь для безопасной операции на Windows (более "+MaxSafePath+" символов). Выберите более короткую папку/имя. Исходные данные не изменяем.");}
 public static void PlanPath(string root,string relative){PathBudget(Path.Combine(root,relative.Replace('/','\\')));}
 public static void GuardExisting(string path){
  PathBudget(path);string p=Path.GetFullPath(path);PathBudget(p);
  while(p!=null){
   try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Ссылки и точки подключения в рабочем пути запрещены: "+p);}
   catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
   if(String.Equals(p.TrimEnd('\\'),Path.GetPathRoot(p).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))break;
   p=Path.GetDirectoryName(p.TrimEnd('\\'));
   if(String.IsNullOrEmpty(p))break; 
  }
 }
 public static T Read<T>(string p){
  GuardExisting(p);
  using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var xr=XmlReader.Create(f,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16*1024*1024}))
    return (T)new XmlSerializer(typeof(T)).Deserialize(xr);
 }
 public static void Write<T>(string p,T o){
  GuardExisting(p);string tmp=Path.Combine(Path.GetDirectoryName(p),".rmw-"+Guid.NewGuid().ToString("N").Substring(0,16)+".tmp");Safe.GuardExisting(tmp);
  bool created=false;try{
   using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){created=true;new XmlSerializer(typeof(T)).Serialize(fs,o);fs.Flush(true);}
   if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);created=false;
  }finally{if(created)try{GuardExisting(tmp);File.Delete(tmp);}catch{}}
 }
 public static void TextWrite(string p,string o){
  GuardExisting(p);string tmp=Path.Combine(Path.GetDirectoryName(p),".rmw-"+Guid.NewGuid().ToString("N").Substring(0,16)+".tmp");Safe.GuardExisting(tmp);
  bool created=false;try{
   using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){created=true;byte[] b=new UTF8Encoding(false).GetBytes(o);fs.Write(b,0,b.Length);fs.Flush(true);}
   if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);created=false;
  }finally{if(created)try{GuardExisting(tmp);File.Delete(tmp);}catch{}}
 }
 public static string Quote(string s){
  // Windows CommandLineToArgvW-compatible quoting, even with embedded quotes and trailing slash.
  if(s==null)s="";var b=new StringBuilder("\"");int n=0;
  foreach(char c in s){if(c=='\\'){n++;continue;}if(c=='"'){b.Append('\\',2*n+1).Append(c);n=0;continue;}b.Append('\\',n).Append(c);n=0;}
  b.Append('\\',2*n).Append('"');return b.ToString();
 }
 public static string Args(IEnumerable<string> a){return String.Join(" ",a.Select(Quote));}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool GetDiskFreeSpaceEx(string path,out ulong free,out ulong total,out ulong available);
 public static long Free(string p){try{return new DriveInfo(Path.GetPathRoot(p)).AvailableFreeSpace;}catch{ulong f,t,a;if(!GetDiskFreeSpaceEx(p,out f,out t,out a))throw new IOException("Не удалось определить свободное место назначения.");return (long)Math.Min(f,(ulong)Int64.MaxValue);}}
 public static void Space(string p,long min){long f=Free(p);if(f<min)throw new InvalidOperationException("Недостаточно места: "+Size(f)+" свободно, требуется минимум "+Size(min)+".");}
 public static string Size(long n){return Math.Round(n/1073741824d,2).ToString("0.##",CultureInfo.CurrentCulture)+" ГиБ";}
 public static bool Alive(int pid,long ticks){
  if(pid<=0||ticks<=0)return false;try{using(var p=Process.GetProcessById(pid))return !p.HasExited&&p.StartTime.ToUniversalTime().Ticks==ticks;}catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}catch(System.ComponentModel.Win32Exception){return true;}
 }
 public static bool PidMayExist(int pid){if(pid<=0)return true;try{using(var p=Process.GetProcessById(pid))return !p.HasExited;}catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}catch{return true;}}
 public static string Clean(string s,ServerSettings cfg) {
  if(s==null)return "";foreach(string secret in new[]{cfg.Password,cfg.Admin})if(!String.IsNullOrEmpty(secret))s=s.Replace(secret,"[скрыто]");return s;
 }
 public static IEnumerable<string> Tree(string root){
  if(!Directory.Exists(root))yield break;
  GuardExisting(root);
  foreach(string p in Directory.EnumerateFiles(root)){GuardExisting(p);yield return p;}
  foreach(string d in Directory.EnumerateDirectories(root)){GuardExisting(d);foreach(string p in Tree(d))yield return p;}
 }
}

public sealed class Instance {
 public readonly string Root,Config,Install,Data,Logs,Backups;public readonly ServerSettings Settings;
 public Instance(string root){
  Root=Path.GetFullPath(root);Config=Safe.Sub(Root,"instance.xml");Settings=Safe.Read<ServerSettings>(Config);Safe.Validate(Settings);
  if(!String.Equals(Path.GetFileName(Root),Settings.Id,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Имя папки экземпляра не совпадает с идентификатором.");
  Install=Safe.Sub(Root,"server");Data=Safe.Sub(Root,"data");Logs=Safe.Sub(Root,"logs");Backups=Safe.Sub(Root,"backups");
 }
 public string Exe {get{return Safe.Sub(Install,Settings.Game.Exe);}}
 public string RunPath {get{return Safe.Sub(Root,"run.xml");}}
 public string OperationPath {get{return Safe.Sub(Root,"operation.xml");}}
 public string StopPath {get{return Safe.Sub(Root,"stop.xml");}}
 public string LogPath {get{return Safe.Sub(Logs,"host.log");}}
 public string SteamLogPath {get{return Safe.Sub(Logs,"steamcmd.log");}}
 public string PrivateXml {get{return Safe.Sub(Data,"serverconfig.rockmen.xml");}}
 public LaunchState Run {get{return File.Exists(RunPath)?Safe.Read<LaunchState>(RunPath):null;}}
 public InstallState Operation {get{return File.Exists(OperationPath)?Safe.Read<InstallState>(OperationPath):null;}}
 public bool Legacy {get{return Settings.Schema<5;}}
 public void EnsureIdle(){
  SevenModeRuntime.EnsureNoPending(this);
  if(Legacy)throw new InvalidOperationException("Экземпляр предыдущей версии доступен только для чтения. Перенесите управление или мир явно.");
  var tx=Safe.Sub(Root,"edit-transaction.xml");
  if(File.Exists(tx)&&Safe.Read<EditTransaction>(tx).Pending)throw new InvalidOperationException("Предыдущая операция настройки/импорта не завершена. Данные не изменяются автоматически.");
  var r=Run;
  if(r!=null&&(r.Phase!="Stopped"&&r.Phase!="FailedBeforeStart"||Safe.Alive(r.HostPid,r.HostTicks)||Safe.Alive(r.GamePid,r.GameTicks)))throw new InvalidOperationException("Сервер работает или состояние запуска не подтверждено. Не изменяем данные. Проверьте консоль сервера.");
  var op=Operation;
  if(op!=null&&(op.Phase=="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks)))throw new InvalidOperationException("Установка или обновление не завершены подтверждённо. Не изменяем данные.");
 }
 public bool Installed {get{var op=Operation;return op!=null&&op.Phase=="Installed"&&SteamReceipt.Check(Install,Settings.Game).Complete;}}
 public override string ToString(){return Settings.Name+"   ·   "+Settings.Game.Name;}
 public string StateLabel(){
  try{
   var r=Run;var op=Operation;
   if(op!=null&&op.Phase=="Busy")return "Установка / проверка";
   if(r!=null&&r.Phase=="BackingUp")return "Проверка резервной копии после остановки";if(r!=null&&r.Phase=="FailedBeforeStart")return "Запуск не выполнен · откройте журнал";
   if(r!=null&&r.Phase!="Stopped"&&r.Phase!="FailedBeforeStart"){
     if(Safe.Alive(r.HostPid,r.HostTicks))return r.Phase=="Ready"?"Сервер сообщил о готовности":r.Phase=="Stopping"?"Остановка запрошена":r.Phase=="FailedActive"?"Ошибка запуска · процесс ещё работает":r.Phase=="StopTimedOut"?"Остановка не подтверждена · процесс ещё работает":r.Phase=="Launching"?"Запуск":"Процесс работает; готовность не подтверждена";
     return "Состояние не подтверждено";
   }
   if(op!=null&&op.Phase=="Failed"&&!SteamReceipt.Check(Install,Settings.Game).Complete)return "Требуется установка / повтор";
   if(op!=null&&op.Phase=="Failed"&&SteamReceipt.Check(Install,Settings.Game).Complete)return "Файлы установлены · требуется подтверждение";
   return Installed?"Установлен · остановлен":"Не установлен";
  }catch{return "Состояние не читается";}
 }
 public string GameDataRoot {get{return Settings.GameKey=="asa"?Safe.Sub(Install,@"ShooterGame\Saved"):Data;}}
 public string ImportHint(){
  switch(Settings.GameKey){
   case "valheim":return "Полная папка сохранений Valheim со всеми мирами/chunks и файлами доступа, а не один файл.";
   case "asa":return @"Вся папка ShooterGame\Saved с SavedArks и Config.";
   case "7dtd":return "Папка UserDataFolder с Saves и, если нужны, GeneratedWorlds. Имя мира и GameName должны совпасть.";
   default:return "Вся папка Zomboid (Server, db, Saves). Имя сервера должно совпасть с идентификатором конфигурации.";
  }
 }
}

public enum InstallMode { Install, Update, Repair }
public static class Engine{
 public static readonly string AppDir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
 public static string DefaultRoot {get{try{if(new DriveInfo("D").DriveType==DriveType.Fixed)return @"D:\RockmenServers";}catch{}return Path.Combine(Path.GetPathRoot(Environment.SystemDirectory),"RockmenServers");}}
 public static string DataRootOwner(string root){return Safe.Sub(root,"rockmen-root.marker");}
 public static void InitRoot(string p){
  string root=Safe.DataRoot(p);
  if(!Directory.Exists(root)&&root.Length>112)throw new InvalidOperationException("Для нового сервера укажите более короткий путь: служебные копии и сама игра создают глубокие каталоги.");
  if(Directory.Exists(root)&&!File.Exists(DataRootOwner(root)))throw new InvalidOperationException("Уже существующий каталог не принадлежит Rockmen. Укажите новую папку.");
  if(File.Exists(root))throw new InvalidOperationException("Путь занят файлом.");
  Directory.CreateDirectory(root);
  string marker=DataRootOwner(root);
  if(!File.Exists(marker))using(var f=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){byte[] b=Encoding.ASCII.GetBytes("ROCKMEN-ROOT-V5");f.Write(b,0,b.Length);f.Flush(true);}
  if(File.ReadAllText(marker)!="ROCKMEN-ROOT-V5")throw new InvalidOperationException("Неизвестный формат рабочего каталога Rockmen.");
  foreach(string d in new[]{"instances","tools"})Directory.CreateDirectory(Safe.Sub(root,d));
 }
 public static List<Instance> List(string root,List<string> issues){return ListMarked(root,issues,false);}
 public static List<Instance> ListLegacy(string root,List<string> issues){return ListMarked(root,issues,true);}
 static List<Instance> ListMarked(string root,List<string> issues,bool legacy){
  var result=new List<Instance>();
  if(String.IsNullOrWhiteSpace(root)||!Directory.Exists(root))return result;
  root=Safe.DataRoot(root);
  if(!File.Exists(DataRootOwner(root)))throw new InvalidOperationException("Неизвестный рабочий каталог.");
  string mark=File.ReadAllText(DataRootOwner(root));if(legacy?(mark!="ROCKMEN-ROOT-V1"&&mark!="ROCKMEN-ROOT-V2"&&mark!="ROCKMEN-ROOT-V3"&&mark!="ROCKMEN-ROOT-V4"):mark!="ROCKMEN-ROOT-V5")throw new InvalidOperationException("Неизвестный рабочий каталог. CoopHarbor его не изменяет.");
  string instances=Safe.Sub(root,"instances");if(!Directory.Exists(instances))return result;
  foreach(string d in Directory.EnumerateDirectories(instances)){
   try{var i=new Instance(d);if(i.Legacy!=legacy)throw new InvalidOperationException("Версия профиля не соответствует каталогу.");result.Add(i);}catch(Exception e){if(issues!=null)issues.Add(Path.GetFileName(d)+": "+e.Message);}
  }return result;
 }
 public static Instance Create(string root,ServerSettings s){
  if(s.Schema!=5&&!(s.Schema==6&&s.GameKey=="asa")&&!(s.Schema==7&&(s.GameKey=="pz"||s.GameKey=="7dtd")))throw new InvalidOperationException("Неизвестный формат нового профиля.");InitRoot(root);Safe.Validate(s);
  var issues=new List<string>();var all=List(root,issues);
  if(issues.Count>0)throw new InvalidOperationException("Сначала проверьте повреждённые записи экземпляров: "+String.Join("; ",issues));
  foreach(var i in all){
   if(s.Port<=i.Settings.Port+i.Settings.Game.PortCount-1&&i.Settings.Port<=s.Port+s.Game.PortCount-1)throw new InvalidOperationException("Порт пересекается с другим экземпляром. Выберите другой.");
  }
  string dir=Safe.Sub(Safe.Sub(root,"instances"),s.Id);
  if(Directory.Exists(dir)||File.Exists(dir))throw new InvalidOperationException("Каталог уже занят.");
  Directory.CreateDirectory(dir);
  foreach(string x in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(dir,x));
  Safe.Write(Safe.Sub(dir,"instance.xml"),s);return new Instance(dir);
 }
 public static void SaveOp(Instance i,InstallState s,string phase,string detail){
  s.Phase=phase;s.Detail=detail;s.UpdatedUtc=DateTime.UtcNow;Safe.Write(i.OperationPath,s);
 }
 public static string SteamExe(string root){return Safe.Sub(Safe.Sub(root,"tools"),@"steamcmd\steamcmd.exe");}
 public static string InstallSteam(string root,Action<string> log){
  string exe=SteamExe(root);
  if(File.Exists(exe)){VerifyValve(exe);return exe;}
  string tools=Safe.Sub(root,"tools");string dest=Safe.Sub(tools,"steamcmd");
  if(Directory.Exists(dest)||File.Exists(dest))throw new InvalidOperationException("Неполная папка SteamCMD. Не перезаписываем; проверьте tools\\steamcmd.");
  string stage=Safe.Sub(tools,"steamcmd-stage-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  string zip=Safe.Sub(stage,"steamcmd.zip");
  log("Скачивание SteamCMD с официального CDN Valve...");
  ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
  var req=(HttpWebRequest)WebRequest.Create("https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip");
  req.AllowAutoRedirect=false;req.Timeout=60000;req.ReadWriteTimeout=60000;
  using(var res=(HttpWebResponse)req.GetResponse()){
   if(res.StatusCode!=HttpStatusCode.OK)throw new InvalidOperationException("CDN Steam вернул "+res.StatusCode);
   using(var src=res.GetResponseStream())using(var dst=new FileStream(zip,FileMode.CreateNew,FileAccess.Write)){
    byte[] buf=new byte[65536];int n;long total=0;while((n=src.Read(buf,0,buf.Length))>0){total+=n;if(total>100*1024*1024)throw new InvalidOperationException("SteamCMD ZIP больше ожидаемого.");dst.Write(buf,0,n);}dst.Flush(true);
   }
  }
  string unpack=Safe.Sub(stage,"unpacked");Directory.CreateDirectory(unpack);
  using(var fs=File.OpenRead(zip))using(var arc=new ZipArchive(fs,ZipArchiveMode.Read)){
   long sum=0;
   foreach(var e in arc.Entries){
    string name=e.FullName.Replace('/','\\');
    if(name.StartsWith("\\")||name.Contains(":")||name.Split('\\').Any(n=>n==".."||n=="."))throw new InvalidOperationException("Недопустимый путь в архиве SteamCMD.");
    if((e.ExternalAttributes>>16&0xF000)==0xA000)throw new InvalidOperationException("Ссылка в SteamCMD ZIP.");
    string path=Safe.Sub(unpack,name);sum+=e.Length;if(sum>200*1024*1024)throw new InvalidOperationException("SteamCMD ZIP чрезмерно большой.");
    if(name.EndsWith("\\")){Directory.CreateDirectory(path);continue;}
    Directory.CreateDirectory(Path.GetDirectoryName(path));using(var es=e.Open())using(var outp=new FileStream(path,FileMode.CreateNew,FileAccess.Write))es.CopyTo(outp);
   }
  }
  string start=Safe.Sub(unpack,"steamcmd.exe");if(!File.Exists(start))throw new InvalidOperationException("В архиве отсутствует SteamCMD.");
  VerifyValve(start);
  Directory.Move(unpack,dest);try{File.Delete(zip);Directory.Delete(stage,false);}catch{/* Fresh exact temporary paths only; no prior installer files removed. */}log("SteamCMD проверен.");return exe;
 }
 public static void VerifyValve(string exe){
  // Windows WinVerifyTrust checks full Authenticode signature chain and contents.
  if(!Signature.Valid(exe))throw new InvalidOperationException("Не удалось подтвердить Authenticode SteamCMD. Автоматический запуск блокирован; проверьте сертификаты Windows и доступ к сети.");
  using(var cert=new System.Security.Cryptography.X509Certificates.X509Certificate2(System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(exe))){
   if(cert.Subject.IndexOf("Valve",StringComparison.OrdinalIgnoreCase)<0)throw new InvalidOperationException("Издатель SteamCMD не Valve.");
  }
 }
 public static string[] InstallArgs(Instance i,bool validate,bool refreshMetadata=false){
  var a=new List<string>{"+@ShutdownOnFailedCommand","1","+@NoPromptForPassword","1","+force_install_dir",i.Install,"+login","anonymous"};if(refreshMetadata)a.AddRange(new[]{"+app_info_update","1","+app_info_print",i.Settings.Game.AppId});a.AddRange(new[]{"+app_update",i.Settings.Game.AppId});
  if(validate)a.Add("validate");a.Add("+quit");return a.ToArray();
 }
 public static bool CanResume(Instance i){
  try{
   if(i.Legacy||SevenModeRuntime.HasPending(i))return false;var op=i.Operation;if(op==null||op.Phase!="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks))return false;
   var run=i.Run;if(run!=null&&(run.Phase!="Stopped"&&run.Phase!="FailedBeforeStart"||Safe.Alive(run.HostPid,run.HostTicks)||Safe.Alive(run.GamePid,run.GameTicks)))return false;
   var tx=Safe.Sub(i.Root,"edit-transaction.xml");if(File.Exists(tx)&&Safe.Read<EditTransaction>(tx).Pending)return false;
   return !SteamRunner.Active(SteamExe(Path.GetDirectoryName(Path.GetDirectoryName(i.Root))))&&!Adoption.ProcessMayUse(i.Install,i.Settings.Game);
  }catch{return false;}
 }
 public static string OwnerRoot(Instance i){var d=Directory.GetParent(i.Root);if(d==null||d.Parent==null||!d.Name.Equals("instances",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Не подтверждён каталог профиля.");var r=d.Parent.FullName;Safe.GuardExisting(r);if(!File.Exists(DataRootOwner(r))||File.ReadAllText(DataRootOwner(r))!="ROCKMEN-ROOT-V5")throw new InvalidOperationException("Установка разрешена только в управляемом каталоге Rockmen.");if(QaBoundary.IsQaRoot(r))QaBoundary.CheckProfile(i);return r;}
 public static void InstallGame(string root,Instance i,bool repair,Action<string> log,Action<SteamProgress> progress=null){InstallGame(root,i,repair?InstallMode.Repair:InstallMode.Install,log,progress);}
 public static void InstallGame(string root,Instance i,InstallMode mode,Action<string> log,Action<SteamProgress> progress=null){using(var ownership=RuntimeBridge.Acquire(i)){var current=new Instance(i.Root);string actual=OwnerRoot(current);if(!String.Equals(Path.GetFullPath(root).TrimEnd('\\'),actual,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Рабочий каталог не совпадает с выбранным сервером.");InstallGameCore(actual,current,mode,log,progress);}}
 const long InstallReserve=10L*1073741824L;
 static long InstallSpace(Instance i,SteamReceipt proof){checked{return InstallReserve+(proof.Complete?Math.Max(2L*1073741824L,proof.Size):i.Settings.Game.GiB*1073741824L);}}
 static void InstallGameCore(string root,Instance i,InstallMode mode,Action<string> log,Action<SteamProgress> progress){
  bool repair=mode==InstallMode.Repair;if(mode!=InstallMode.Install&&mode!=InstallMode.Update&&mode!=InstallMode.Repair)throw new ArgumentException("Неизвестный режим установки.");
  if(CanResume(i))SaveOp(i,new InstallState(),"Failed","Прежний SteamCMD больше не работает. Проверяем состояние перед продолжением.");
  i.EnsureIdle();
  var existing=SteamReceipt.Check(i.Install,i.Settings.Game);
  // A prior interrupted manager may have marked a complete installation as failed. Reconcile
  // only via the exact target manifest, not an old line or a global Steam library.
  if(mode==InstallMode.Install&&existing.Complete){
   if(!i.Installed)SaveOp(i,new InstallState(),"Installed","Восстановлен статус: "+existing.Detail);
   log("Установка уже подтверждена. Повторное скачивание не требуется.");if(progress!=null)progress(new SteamProgress{Kind="complete",Phase="Готово · повторная загрузка не нужна",Current=existing.Size,Total=existing.Size,Fraction=1,Raw=existing.Detail});return;
  }
  if(Adoption.ProcessMayUse(i.Install,i.Settings.Game))throw new InvalidOperationException("Возможно, этот игровой процесс уже работает. Установка и обновление отменены.");
  using(var steamOwnership=new FileStream(Safe.Sub(root,"steam-operation.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
  if(SteamRunner.Active(SteamExe(root)))throw new InvalidOperationException("SteamCMD уже выполняется. Дождитесь окончания.");
  Safe.Space(i.Install,InstallSpace(i,existing));
  if(Safe.Tree(i.GameDataRoot).Any())Backup.MakeUnderLease(i,log);
  Safe.Space(i.Install,InstallSpace(i,existing));
  var op=new InstallState();SaveOp(i,op,"Busy","SteamCMD · подготовка");
  string steam=null;
  try{
   steam=InstallSteam(root,log);
   if(SteamRunner.Active(steam))throw new InvalidOperationException("SteamCMD уже выполняется. Дождитесь окончания.");
   Action<SteamProgress> notify=progress??(x=>{});
   using(var writer=new StreamWriter(new FileStream(i.SteamLogPath,FileMode.Append,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false))){
    Action<string> line=(x)=>{writer.WriteLine(x);writer.Flush();log(x);};
    Action<Process> started=(p)=>{op.SteamPid=p.Id;op.SteamTicks=p.StartTime.ToUniversalTime().Ticks;SaveOp(i,op,"Busy","SteamCMD выполняется");};
    line("=== CoopHarbor v0.16 · "+DateTime.UtcNow.ToString("o")+" · AppID "+i.Settings.Game.AppId+" ===");
    // Run the bootstrap by itself first. A self-update often returns a nonzero parent
    // exit code while a new executable continues; do not treat that as a game error.
    bool ready=false;string bootReceipt=Safe.Sub(root,@"tools\steam-bootstrap-v07.xml");
    try{if(File.Exists(bootReceipt)){var boot=Safe.Read<SteamBootstrapReceipt>(bootReceipt);if(boot!=null&&DateTime.UtcNow-boot.VerifiedUtc>=TimeSpan.Zero&&DateTime.UtcNow-boot.VerifiedUtc<=TimeSpan.FromMinutes(10)&&boot.Sha256==Safe.Hash(steam)&&!SteamRunner.Active(steam)){VerifyValve(steam);ready=true;line("SteamCMD недавно подтвердил готовность; повторная предварительная загрузка пропущена.");}}}catch{/* fallback to normal signed bootstrap */}
    for(int n=1;!ready&&n<=3;n++){
     VerifyValve(steam);line("Подготовка SteamCMD · попытка "+n+"/3 · без загрузки игры");
     var a=SteamRunner.Run(steam,new[]{"+quit"},i.Settings.Game.AppId,true,started,line,notify);
     if(a.Timeout)DiagnosticReport.Record("install-failure","install.bootstrap",i.Settings.GameKey,null,a.ExitCode);if(a.Timeout)throw new InvalidOperationException("SteamCMD не закончил самообновление в отведённое время. Не запускаем второй процесс; дождитесь окончания и повторите.");
     if(a.Restart){line("Самообновление завершено; проверяем новую версию SteamCMD после перезапуска.");continue;}
     if(a.ExitCode==0&&!a.Fatal){ready=true;break;}
     DiagnosticReport.Record("install-failure","install.bootstrap",i.Settings.GameKey,null,a.ExitCode);throw new InvalidOperationException("SteamCMD не подготовлен (код "+a.ExitCode+"). "+(a.LastError??"Проверьте журнал SteamCMD.")+" Файлы сохранены.");
    }
    if(!ready)throw new InvalidOperationException("SteamCMD запросил более трёх перезапусков. Остановлено без удаления файлов.");
    var flow=new SteamInstallFlow(!existing.Complete);while(flow.Begin()){
     VerifyValve(steam);line("Установка AppID "+i.Settings.Game.AppId+" · попытка "+flow.Attempts+"/"+SteamInstallFlow.Limit+" · "+(repair?"явная проверка файлов":"обычное продолжение без validate")+(flow.RefreshMetadata?" · подтверждаем метаданные Steam":""));
     var a=SteamRunner.Run(steam,InstallArgs(i,repair,flow.RefreshMetadata),i.Settings.Game.AppId,false,started,line,notify);
     var proof=SteamReceipt.Check(i.Install,i.Settings.Game);
     if(a.Accepted(proof,flow.RefreshMetadata)){try{if(!SteamRunner.Active(steam)){VerifyValve(steam);Safe.Write(bootReceipt,new SteamBootstrapReceipt{Sha256=Safe.Hash(steam),VerifiedUtc=DateTime.UtcNow});}}catch{/* next operation will use the normal bootstrap */}SaveOp(i,op,"Installed","SteamCMD подтвердил AppID "+i.Settings.Game.AppId+" · "+proof.Detail);line("Установка подтверждена: "+proof.Detail);notify(new SteamProgress{Kind="complete",Phase="Установка завершена",Raw=proof.Detail,Fraction=1,Current=proof.Size,Total=proof.Size});return;}
     string recovery=flow.Recover(a);if(recovery=="configuration"){line("SteamCMD не получил конфигурацию именно AppID "+i.Settings.Game.AppId+". Один повтор: обновляем appinfo и запрашиваем его для этого AppID в том же сеансе, не удаляя кэш и файлы.");continue;}if(recovery=="restart"){line("SteamCMD перезапустился до начала app_update. Повторяем один раз с прежним каталогом, кэш не удаляем.");continue;}
     string why=a.Timeout?"SteamCMD или его дочерний процесс ещё не завершён.":flow.RefreshMetadata&&!a.MetadataSeen&&!a.Fatal?"Не получено полное подтверждение метаданных выбранного AppID; возможна ошибка соединения со Steam.":a.Fatal?(a.LastError??"Steam сообщил об ошибке."):"SteamCMD код "+a.ExitCode+"; "+(a.Success?"есть сообщение об успехе, но ":"нет свежего точного сообщения об успехе; ")+proof.Detail;
     DiagnosticReport.Record("install-failure","install.steamcmd",i.Settings.GameKey,null,a.ExitCode);throw new InvalidOperationException(why+" Не удаляем файлы. Смотрите steamcmd.log; обычная повторная установка использует существующие данные, validate только по отдельному запросу.");
    }
   }
  }catch(Exception e){DiagnosticReport.Record("install-failure","install.steamcmd",i.Settings.GameKey,e);SaveOp(i,op,steam!=null&&SteamRunner.Active(steam)||Safe.Alive(op.SteamPid,op.SteamTicks)?"Busy":"Failed",e.Message);throw;}
  }
 }
}


public static class Signature {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct FileInfoW { public uint cbStruct; public string pcwszFilePath; public IntPtr hFile; public IntPtr pgKnownSubject; }
 [StructLayout(LayoutKind.Sequential)]
 struct TrustData {
  public uint cbStruct;public IntPtr pPolicyCallbackData,pSIPClientData;public uint dwUIChoice,fdwRevocationChecks,dwUnionChoice;
  public IntPtr pFile;public uint dwStateAction;public IntPtr hWVTStateData,pwszURLReference;public uint dwProvFlags,dwUIContext;public IntPtr pSignatureSettings;
 }
 [DllImport("wintrust.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int WinVerifyTrust(IntPtr hwnd,[MarshalAs(UnmanagedType.LPStruct)] Guid action,ref TrustData data);
 public static bool Valid(string file){
  var fi=new FileInfoW{cbStruct=(uint)Marshal.SizeOf(typeof(FileInfoW)),pcwszFilePath=file};
  IntPtr p=Marshal.AllocHGlobal(Marshal.SizeOf(fi));Marshal.StructureToPtr(fi,p,false);
  try{
   var d=new TrustData{cbStruct=(uint)Marshal.SizeOf(typeof(TrustData)),dwUIChoice=2,fdwRevocationChecks=1,dwUnionChoice=1,pFile=p,dwStateAction=0,dwProvFlags=0x40};
   return WinVerifyTrust(new IntPtr(-1),new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"),ref d)==0;
  }finally{Marshal.DestroyStructure(p,typeof(FileInfoW));Marshal.FreeHGlobal(p);}
 }
}
}