using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Security.Cryptography;
using System.Xml.Linq;
namespace Rockmen {
public sealed class SevenSandboxOption {
 public string Name,Label,Category,Source;
}
public sealed class SevenModInfo {
 public string Id,Name,Version,GameVersion,Folder,Error;
 public bool Protected,Duplicate;
 public bool? SkipWithAntiCheat;
 public override string ToString(){
  if(!String.IsNullOrEmpty(Error))return Path.GetFileName(Folder)+" · "+Error;
  return Name+" ("+Id+") · "+(String.IsNullOrEmpty(Version)?"версия не указана":Version)+(Protected?" · встроенный TFP":"")+(Duplicate?" · повторный ID":"")+(SkipWithAntiCheat==true?" · пропуск при EAC":SkipWithAntiCheat==null?" · EAC неизвестен":"")+(String.IsNullOrEmpty(GameVersion)?" · версия игры не подтверждена":" · версия по данным автора: "+GameVersion);
 }
}
public sealed class SevenVersionReceipt {
 public string Build,NativeKey,CodeHash;
 public DateTime ReviewedUtc;
}
public static class SevenNative {
 // Native option names/choices are derived from the stock template, not a fictional SandboxCode codec.
 static readonly Dictionary<string,string> Labels=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
  {"ServerName","Название сервера"},{"ServerDescription","Описание сервера"},{"ServerWebsiteURL","Сайт сервера"},{"ServerPassword","Пароль входа"},{"ServerLoginConfirmationText","Правила при входе"},{"Region","Регион"},{"Language","Язык"},{"ServerPort","Порт"},{"ServerVisibility","Видимость сервера"},{"ServerDisabledNetworkProtocols","Отключённые сетевые протоколы"},{"ServerMaxWorldTransferSpeedKiBs","Передача карты, КиБ/с"},{"ServerMaxPlayerCount","Количество игроков"},{"ServerReservedSlots","Зарезервированные места"},{"ServerReservedSlotsPermission","Право входа в резервные места"},{"ServerAdminSlots","Дополнительные места администраторов"},{"ServerAdminSlotsPermission","Право входа администратора"},
  {"WebDashboardEnabled","Веб-панель"},{"WebDashboardPort","Порт веб-панели"},{"WebDashboardUrl","Адрес веб-панели"},{"EnableMapRendering","Отрисовка карты"},{"TelnetEnabled","Telnet"},{"TelnetPort","Порт Telnet"},{"TelnetPassword","Пароль Telnet"},{"TelnetFailedLoginLimit","Число неудачных попыток"},{"TelnetFailedLoginsBlocktime","Блокировка Telnet, секунд"},{"TerminalWindowEnabled","Терминал сервера"},{"AdminFileName","Файл администраторов"},{"UserDataFolder","Папка пользовательских данных"},{"SaveGameFolder","Папка сохранений"},{"ServerAllowCrossplay","Кроссплатформенная игра"},{"EACEnabled","Easy Anti-Cheat"},{"IgnoreEOSSanctions","Игнорирование санкций EOS"},{"HideCommandExecutionLog","Видимость журнала команд"},{"MaxUncoveredMapChunksPerPlayer","Открытая игроком область карты"},{"PersistentPlayerProfiles","Постоянные профили персонажей"},{"MaxChunkAge","Сброс старых чанков, дней"},{"SaveDataLimit","Лимит сохранения, МБ"},
  {"GameWorld","Карта мира"},{"WorldGenSeed","Зерно генератора мира"},{"WorldGenSize","Размер генерируемого мира"},{"GameName","Имя сохранения"},{"GameMode","Режим игры"},{"PlayerSafeZoneLevel","Уровень защитной зоны новичка"},{"PlayerSafeZoneHours","Продолжительность защитной зоны"},{"BuildCreate","Творческий режим"},{"BedrollDeadZoneSize","Радиус защитной зоны спальника"},{"BedrollExpiryTime","Срок спальника, дней"},{"AllowSpawnNearFriend","Появление рядом с другом"},{"CameraRestrictionMode","Режим камеры"},{"MaxSpawnedZombies","Лимит зомби"},{"MaxSpawnedAnimals","Лимит животных"},{"ServerMaxAllowedViewDistance","Макс. дальность обзора"},{"MaxQueuedMeshLayers","Очередь слоёв мешей"},{"PartySharedKillRange","Радиус общего опыта группы"},{"PlayerKillingMode","Урон между игроками"},{"LandClaimCount","Число приватов"},{"LandClaimSize","Размер привата"},{"LandClaimDeadZone","Расстояние между приватами"},{"LandClaimExpiryTime","Срок привата, дней"},{"LandClaimDecayMode","Режим истечения привата"},{"LandClaimOnlineDurabilityModifier","Прочность привата онлайн"},{"LandClaimOfflineDurabilityModifier","Прочность привата офлайн"},{"LandClaimOfflineDelay","Задержка защиты офлайн, минут"},
  {"DynamicMeshEnabled","Динамические меши"},{"DynamicMeshLandClaimOnly","Меши только в привате"},{"DynamicMeshLandClaimBuffer","Радиус динамических мешей"},{"DynamicMeshMaxItemCache","Параллельная обработка мешей"},{"TwitchServerPermission","Разрешение Twitch"},{"TwitchBloodMoonAllowed","Twitch во время кровавой луны"},{"SandboxCode","Код правил мира"}
 };
 static readonly HashSet<string> Managed=new HashSet<string>(new[]{"ServerName","ServerPassword","ServerPort","ServerVisibility","ServerMaxPlayerCount","GameWorld","GameName","WorldGenSeed","WorldGenSize","GameMode","UserDataFolder","SaveGameFolder","AdminFileName","ServerDisabledNetworkProtocols","ServerAllowCrossplay","EACEnabled","IgnoreEOSSanctions","HideCommandExecutionLog","TerminalWindowEnabled"},StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> LaunchAdded=new HashSet<string>(new[]{"UserDataFolder","SaveGameFolder"},StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string,string[]> Enums=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase) {
  {"Region",new[]{"NorthAmericaEast","NorthAmericaWest","CentralAmerica","SouthAmerica","Europe","Russia","Asia","MiddleEast","Africa","Oceania"}},
  {"CameraRestrictionMode",new[]{"0","1","2"}},{"AllowSpawnNearFriend",new[]{"0","1","2"}},{"PlayerKillingMode",new[]{"0","1","2","3"}},{"LandClaimDecayMode",new[]{"0","1","2"}}
 };
 static readonly Dictionary<string,int[]> Ranges=new Dictionary<string,int[]>(StringComparer.OrdinalIgnoreCase) {
  {"ServerMaxWorldTransferSpeedKiBs",new[]{1,1300}},{"ServerReservedSlots",new[]{0,Int32.MaxValue}},{"ServerAdminSlots",new[]{0,Int32.MaxValue}},{"ServerMaxAllowedViewDistance",new[]{6,12}},
  {"MaxSpawnedZombies",new[]{0,Int32.MaxValue}},{"MaxSpawnedAnimals",new[]{0,Int32.MaxValue}},{"MaxQueuedMeshLayers",new[]{1,Int32.MaxValue}},{"MaxUncoveredMapChunksPerPlayer",new[]{1,Int32.MaxValue}},
  {"PlayerSafeZoneLevel",new[]{0,Int32.MaxValue}},{"PlayerSafeZoneHours",new[]{0,Int32.MaxValue}},{"BedrollDeadZoneSize",new[]{0,Int32.MaxValue}},{"BedrollExpiryTime",new[]{0,Int32.MaxValue}},
  {"PartySharedKillRange",new[]{0,Int32.MaxValue}},{"LandClaimCount",new[]{0,Int32.MaxValue}},{"LandClaimSize",new[]{1,Int32.MaxValue}},{"LandClaimDeadZone",new[]{0,Int32.MaxValue}},{"LandClaimExpiryTime",new[]{0,Int32.MaxValue}},{"LandClaimOfflineDelay",new[]{0,Int32.MaxValue}},{"DynamicMeshLandClaimBuffer",new[]{0,Int32.MaxValue}},{"DynamicMeshMaxItemCache",new[]{1,Int32.MaxValue}},
  {"ServerReservedSlotsPermission",new[]{0,1000}},{"ServerAdminSlotsPermission",new[]{0,1000}},{"TwitchServerPermission",new[]{0,1000}}
 };
 public static bool ValidWorldId(string s) {
  return !String.IsNullOrEmpty(s)&&s.Length<=80&&Regex.IsMatch(s,@"\A[A-Za-z0-9_][A-Za-z0-9_. -]*\z")&&!s.EndsWith(".")&&!s.EndsWith(" ")&&!Regex.IsMatch(s,@"\A(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\..*)?\z",RegexOptions.IgnoreCase);
 }
 public static string Label(string name){string v;return Labels.TryGetValue(name,out v)?v:name;}
 public static bool Secret(string n){return Regex.IsMatch(n,@"password|token|apikey|secret",RegexOptions.IgnoreCase);}
 public static bool IsLocked(string n) {
  if(Managed.Contains(n))return true;
  if(n.Equals("ServerAdminSlots",StringComparison.OrdinalIgnoreCase)||n.Equals("ServerAdminSlotsPermission",StringComparison.OrdinalIgnoreCase))return false;
  return Secret(n)||Regex.IsMatch(n,@"folder|directory|filepath|path|filename|admin|telnet|webdashboard|port|protocol|upnp|steamnetwork|rcon|ipaddress",RegexOptions.IgnoreCase);
 }
 public static string Category(string name,string heading) {
  if(name.Equals("SandboxCode",StringComparison.OrdinalIgnoreCase))return "Код правил";
  if(heading.Length>0){
   var h=heading.ToLowerInvariant();
   if(h.Contains("representation")||h.Contains("network")||h.Contains("slots")||h.Contains("interfaces")||h.Contains("locations")||h.Contains("technical"))return "Сервер";
   if(h.Contains("world")||h.Contains("difficulty")||h.Contains("game rules"))return "Мир";
   if(h.Contains("performance"))return "Производительность";
   if(h.Contains("multiplayer")||h.Contains("land claim"))return "Мультиплеер";
  }
  if(name.IndexOf("LandClaim",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("PlayerKilling",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("PartyShared",StringComparison.OrdinalIgnoreCase)>=0)return "Мультиплеер";
  if(name.IndexOf("DynamicMesh",StringComparison.OrdinalIgnoreCase)>=0)return "Производительность";
  return "Прочее";
 }
 public static string[] Choices(string name,string stock) {
  string[] a;if(Enums.TryGetValue(name,out a))return a;
  if(String.Equals(stock,"true",StringComparison.OrdinalIgnoreCase)||String.Equals(stock,"false",StringComparison.OrdinalIgnoreCase))return new[]{"false","true"};
  return new string[0];
 }
 public static string ChoiceLabel(string name,string value){
  if(value=="true")return "Включено";if(value=="false")return "Выключено";
  string[] labels=null;
  switch(name){
   case "Region":labels=new[]{"Восток Северной Америки","Запад Северной Америки","Центральная Америка","Южная Америка","Европа","Россия","Азия","Ближний Восток","Африка","Океания"};break;
   case "CameraRestrictionMode":labels=new[]{"Свободный выбор","Только от первого лица","Только от третьего лица"};break;
   case "AllowSpawnNearFriend":labels=new[]{"Выключено","Всегда","Только у друзей в лесном биоме"};break;
   case "PlayerKillingMode":labels=new[]{"Запрещено","Только союзники","Только незнакомые игроки","Все"};break;
   case "LandClaimDecayMode":labels=new[]{"Медленно, линейно","Быстро, экспоненциально","Без ослабления до истечения"};break;
  }
  string[] values;if(labels!=null&&Enums.TryGetValue(name,out values)){int idx=Array.IndexOf(values,value);if(idx>=0&&idx<labels.Length)return labels[idx];}
  return value;
 }
 public static string Constraint(string name,string stock) {
  if(IsLocked(name))return "Служебное поле. Управляется CoopHarbor или сохранено без изменений.";
  string[] a=Choices(name,stock);if(a.Length>0)return "Допустимые значения: "+String.Join("; ",a.Select(v=>v+" — "+ChoiceLabel(name,v)));
  int[] r;if(Ranges.TryGetValue(name,out r))return "Диапазон: "+r[0]+"–"+(r[1]==Int32.MaxValue?"целое число":r[1].ToString());
  if(name=="MaxChunkAge"||name=="SaveDataLimit")return "Внимание: неотрицательное значение может привести к сбросу чанков. -1 = нет ограничения.";
  if(name=="SandboxCode")return "Вставьте код, экспортированный из меню той же версии. Код не расшифровывается Rockmen.";
  return "Формат значения из штатного шаблона; проверка движком при запуске.";
 }
 public static bool Destructive(string name,string val) {
  int n;return (name=="MaxChunkAge"||name=="SaveDataLimit")&&Int32.TryParse(val,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)&&n>=0;
 }
 public static void ValidateValue(string name,string stock,string value,int maxPlayers) {
  if(value==null||value.Length>(name=="SandboxCode"?65536:4096)||value.Any(Char.IsControl))throw new InvalidOperationException("Некорректное значение "+name+".");
  if(name=="SandboxCode") {
   if(!Regex.IsMatch(value,@"\A[A-Za-z0-9+/_=-]{1,65536}\z"))throw new InvalidOperationException("SandboxCode: вставьте код без пробелов или переносов строк из меню игры.");
   return;
  }
  string[] a=Choices(name,stock);if(a.Length>0&&!a.Contains(value,StringComparer.Ordinal))throw new InvalidOperationException(name+": "+Constraint(name,stock));
  int[] r;int n;decimal d;
  if(Ranges.TryGetValue(name,out r)) {
   if(!Int32.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<r[0]||n>r[1])throw new InvalidOperationException(name+": "+Constraint(name,stock));
   if(name=="ServerReservedSlots"&&n>maxPlayers)throw new InvalidOperationException("Зарезервированных мест не может быть больше общего числа игроков.");
  }
  if(name=="MaxChunkAge"||name=="SaveDataLimit"){
   if(!Int32.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out n))throw new InvalidOperationException(name+": требуется целое число.");
  } else if(a.Length==0&&!Ranges.ContainsKey(name)&&Decimal.TryParse(stock,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out d)){
   decimal actual;if(!Decimal.TryParse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out actual))throw new InvalidOperationException(name+": числовое значение, десятичная точка.");
   if(!stock.Contains(".")&&actual!=Decimal.Truncate(actual))throw new InvalidOperationException(name+": требуется целое число.");
  }
  if(name=="ServerWebsiteURL"&&value.Length>0){Uri uri;if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||(uri.Scheme!="https"&&uri.Scheme!="http"))throw new InvalidOperationException("Сайт сервера: допустим только HTTP(S).");}
 }
 public static Dictionary<string,string> CheckDocument(XDocument d) {
  if(d==null||d.Root==null||d.Root.Name!="ServerSettings")throw new InvalidOperationException("Неизвестный формат serverconfig.xml.");
  var a=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var p in d.Root.Elements()) {
   if(p.Name!="property")throw new InvalidOperationException("Неподдерживаемый элемент в serverconfig.xml: "+p.Name.LocalName);
   string n=(string)p.Attribute("name"),v=(string)p.Attribute("value");
   if(n==null||!Regex.IsMatch(n,@"\A[A-Za-z][A-Za-z0-9_]{0,100}\z")||v==null||a.ContainsKey(n))throw new InvalidOperationException("Отсутствующее или повторное поле в serverconfig.xml: "+n);
   a.Add(n,v);
  }return a;
 }
 static string NativeOptionsPath(Instance i){return Safe.Sub(i.Install,@"Data\Config\sandbox_overrides.xml");}
 static string TextHash(string value){using(var h=SHA256.Create())return Safe.Hex(h.ComputeHash(Encoding.UTF8.GetBytes(value??"")));}
 public static string ReceiptPath(Instance i){return Safe.Sub(i.Root,"seven-native-version.xml");}
 public static string NativeKey(Instance i) {
  string p=NativeOptionsPath(i),build=SteamReceipt.Check(i.Install,i.Settings.Game).Build;
  var key=new StringBuilder((build??"")+"|"+Safe.Hash(Safe.Sub(i.Install,"serverconfig.xml"))+"|"+(File.Exists(p)?Safe.Hash(p):"missing"));
  foreach(string rel in new[]{@"7DaysToDieServer_Data\Managed\Assembly-CSharp.dll",@"7DaysToDie_Data\Managed\Assembly-CSharp.dll"}){
   string file=Safe.Sub(i.Install,rel);if(File.Exists(file))key.Append("|").Append(rel).Append("=").Append(Safe.Hash(file));
  }
  // Mod packages can lock Sandbox options. Version review includes native metadata, not executable mod code.
  foreach(string mods in new[]{Safe.Sub(i.Install,"Mods"),Safe.Sub(i.Data,"Mods")}){
   if(!Directory.Exists(mods))continue;var dirs=Directory.EnumerateDirectories(mods).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).Take(1001).ToList();
   if(dirs.Count>1000)throw new IOException("Слишком много каталогов Mods для проверки совместимости.");
   foreach(string dir in dirs){Safe.GuardExisting(dir);
    foreach(string rel in new[]{"ModInfo.xml",@"Config\sandbox_overrides.xml"}){
     string file=Safe.Sub(dir,rel);if(!File.Exists(file))continue;if(new FileInfo(file).Length>4*1024*1024)throw new IOException("Неизвестный формат метаданных модификации.");
     key.Append("|").Append(mods).Append("|").Append(Path.GetFileName(dir)).Append("|").Append(rel).Append("=").Append(Safe.Hash(file));
    }
   }
  }
  return TextHash(key.ToString());
 }
 public static bool SameReview(Instance i,string key,string code) {
  try{string p=ReceiptPath(i);if(!File.Exists(p))return false;var r=Safe.Read<SevenVersionReceipt>(p);return r.NativeKey==key&&r.CodeHash==TextHash(code);}
  catch{return false;}
 }
 public static void WriteReview(Instance i,string key,string code) {
  Safe.Write(ReceiptPath(i),new SevenVersionReceipt{Build=SteamReceipt.Check(i.Install,i.Settings.Game).Build,NativeKey=key,CodeHash=TextHash(code),ReviewedUtc=DateTime.UtcNow});
 }
 public static void VerifyStockAndPrivate(Instance i,XDocument stock,XDocument active) {
  var a=CheckDocument(stock);var b=CheckDocument(active);
  foreach(var kv in b) {
   string def;if(!a.TryGetValue(kv.Key,out def)) {
    if(!LaunchAdded.Contains(kv.Key))throw new InvalidOperationException("Старое или неизвестное поле 7DTD: "+kv.Key+". Откройте настройки мира для сверки с текущим шаблоном.");
    continue;
   }
   if(kv.Key.Equals("AdminFileName",StringComparison.OrdinalIgnoreCase)&&(!String.Equals(kv.Value,"serveradmin.xml",StringComparison.OrdinalIgnoreCase)||!String.Equals(def,"serveradmin.xml",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Пользовательский AdminFileName требует проверки. В настройках мира можно сохранить штатный путь и отдельно импортировать прежний список администраторов.");
   if(!IsLocked(kv.Key)&&kv.Value!=def)ValidateValue(kv.Key,def,kv.Value,i.Settings.MaxPlayers);
  }
  string defaultCode,code;
  if(a.TryGetValue("SandboxCode",out defaultCode)){
   if(!b.TryGetValue("SandboxCode",out code))throw new InvalidOperationException("Текущая версия использует SandboxCode. Откройте настройку мира и импортируйте код из соответствующей версии игры.");
   ValidateValue("SandboxCode",defaultCode,code,i.Settings.MaxPlayers);
   if(code!=defaultCode&&!SameReview(i,NativeKey(i),code))throw new InvalidOperationException("SandboxCode не проверен для текущего Steam build. Повторно экспортируйте код в игре этой версии и подтвердите его в профессиональном режиме. Старый код сохранён.");
  }
 }
 public static string SandboxCategory(string key) {
  string n=key.ToLowerInvariant();
  if(Regex.IsMatch(n,@"silly|vehicle|electrical"))return "Прочее";
  if(Regex.IsMatch(n,@"quest|challenge|starter"))return "Задачи";
  if(Regex.IsMatch(n,@"trader|vending"))return "Торговцы";
  if(Regex.IsMatch(n,@"loot|crop|seed|harvest|mining|stacksize"))return "Ресурсы";
  if(Regex.IsMatch(n,@"craft|smelt|repair|maxdegradation|dewcollector|apiary|chickencoop|chickenstress|workstationcraft|magazine|scrapping"))return "Изготовление";
  if(Regex.IsMatch(n,@"biomeprogression|biomegs|biomels|poitier|globalgs|globalls|globalts|temperature|storm|heatmap|daynight|daylight|airdrop|bloodmoon|allowmap|allowcompass|allowscreen|showlocation|showdaytime|workstationsinthewild|maxtech"))return "Мир";
  if(Regex.IsMatch(n,@"enemy|entity|zombie|feral|aismell|animal|blockdamageai|biomedensity"))return "Существа";
  return "Игрок";
 }
 // Parse the game's own version-specific list of option identifiers without loading its executable.
 public static List<SevenSandboxOption> SandboxCatalogue(Instance i) {
  string p=NativeOptionsPath(i);var list=new List<SevenSandboxOption>();if(!File.Exists(p))return list;
  Safe.GuardExisting(p);if(new FileInfo(p).Length>1024*1024)throw new InvalidOperationException("Неизвестный размер sandbox_overrides.xml.");
  bool started=false;foreach(string line in File.ReadLines(p)){
   if(line.IndexOf("Sandbox Options",StringComparison.OrdinalIgnoreCase)>=0&&line.IndexOf("<!--",StringComparison.Ordinal)>=0){started=true;continue;}
   if(!started)continue;
   var m=Regex.Match(line,@"^\s*<!--\s*([A-Za-z][A-Za-z0-9_]{0,80})\s*-->\s*$");if(!m.Success)continue;
   string n=m.Groups[1].Value;if(!list.Any(x=>x.Name==n))list.Add(new SevenSandboxOption{Name=n,Label=n,Category=SandboxCategory(n),Source="Штатный sandbox_overrides.xml"});
  }
  string csv=Safe.Sub(i.Install,@"Data\Config\Localization.csv");if(!File.Exists(csv)||list.Count==0)return list;
  if(new FileInfo(csv).Length>64*1024*1024)return list;
  var wanted=list.ToDictionary(x=>"go"+x.Name,x=>x,StringComparer.OrdinalIgnoreCase);
  var extra=new HashSet<string>(new[]{"ChickenCoopTime","ChickenCoopOutput","ChickenCoopInput","InfectionChance","HungerMultiplier","ThirstMultiplier","StackSizeMultiplier","BiomeDayAnimalDensity","BiomeDayAnimalRespawn","BiomeDayEnemyDensity","BiomeDayZombieRespawn","BiomeNightAnimalDensity","BiomeNightAnimalRespawn","BiomeNightEnemyDensity","BiomeNightZombieRespawn"},StringComparer.OrdinalIgnoreCase);
  // CSV fields may be quoted; parse just the needed rows, never copy the localization resource.
  using(var r=new StreamReader(csv,Encoding.UTF8,true)){
   string header=r.ReadLine();if(header==null)return list;var h=Csv(header);int ru=h.FindIndex(x=>x.Equals("russian",StringComparison.OrdinalIgnoreCase));
   if(ru<0)return list;string line;while((line=r.ReadLine())!=null&&(wanted.Count>0||extra.Count>0)){
    int comma=line.IndexOf(',');if(comma<1)continue;string prefix=line.Substring(0,comma).Trim('"');SevenSandboxOption f;
    if(!wanted.TryGetValue(prefix,out f)){
     if(!prefix.StartsWith("go",StringComparison.Ordinal)||!extra.Contains(prefix.Substring(2)))continue;
     string id=prefix.Substring(2);extra.Remove(id);
     if(list.Any(x=>String.Equals(x.Name,id,StringComparison.OrdinalIgnoreCase)))continue;
     f=new SevenSandboxOption{Name=id,Label=id,Category=SandboxCategory(id),Source="Локализация этой версии · новые параметры 3.1+"};list.Add(f);
    }
    var cells=Csv(line);if(cells.Count>ru&&!String.IsNullOrWhiteSpace(cells[ru]))f.Label=cells[ru];
    wanted.Remove(prefix);
   }
  }
  if(list.Any(x=>x.Name=="BiomeDayEnemyDensity"))foreach(var old in list.Where(x=>x.Name=="BiomeEnemyDensity"||x.Name=="BiomeZombieRespawn"||x.Name=="BiomeAnimalRespawn"))old.Source="Старое название в файле справки; правила разделены на день/ночь";
  return list;
 }
 internal static List<string> Csv(string line) {
  var result=new List<string>();var b=new StringBuilder();bool q=false;
  for(int n=0;n<line.Length;n++){char c=line[n];if(c=='"'){if(q&&n+1<line.Length&&line[n+1]=='"'){b.Append('"');n++;}else q=!q;}else if(c==','&&!q){result.Add(b.ToString());b.Clear();}else b.Append(c);}
  result.Add(b.ToString());return result;
 }
 static string Field(XDocument d,string name){
  var rows=d.Descendants().Where(x=>x.Name.LocalName.Equals(name,StringComparison.OrdinalIgnoreCase)).ToList();
  if(rows.Count>1)throw new IOException("Повторное поле ModInfo.xml: "+name);
  if(rows.Count==0)return "";string v=(string)rows[0].Attribute("value")??rows[0].Value;
  if(v.Length>500||v.Any(Char.IsControl))throw new IOException("Неподдерживаемое поле ModInfo.xml: "+name);
  return v;
 }
 public static SevenModInfo ReadModInfo(string file){
  Safe.GuardExisting(file);if(!Path.GetFileName(file).Equals("ModInfo.xml",StringComparison.OrdinalIgnoreCase)||new FileInfo(file).Length>1024*1024)throw new IOException("Выберите корректный ModInfo.xml.");
  var d=SevenConfig.LoadXml(file);string id=Field(d,"Name"),folder=Path.GetDirectoryName(Path.GetFullPath(file));
  if(!Regex.IsMatch(id,@"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,79}\z"))throw new IOException("В ModInfo.xml нет безопасного Name.");
  string name=Field(d,"DisplayName"),ver=Field(d,"Version"),game=Field(d,"GameVersion");bool flag;
  return new SevenModInfo{Id=id,Name=String.IsNullOrEmpty(name)?id:name,Version=ver,GameVersion=game,Folder=folder,Protected=id.StartsWith("TFP_",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(folder).Equals("0_TFP_Harmony",StringComparison.OrdinalIgnoreCase),SkipWithAntiCheat=Boolean.TryParse(Field(d,"SkipWithAntiCheat"),out flag)?(bool?)flag:null};
 }
 public static List<SevenModInfo> ListMods(Instance i){
  var list=new List<SevenModInfo>();foreach(string root in new[]{Safe.Sub(i.Install,"Mods"),Safe.Sub(i.Data,"Mods")}){
   if(!Directory.Exists(root))continue;var dirs=Directory.EnumerateDirectories(root).Take(1001).ToList();if(dirs.Count>1000)throw new IOException("Слишком много каталогов Mods.");
   foreach(string dir in dirs){Safe.GuardExisting(dir);
    try{string file=Safe.Sub(dir,"ModInfo.xml");if(File.Exists(file))list.Add(ReadModInfo(file));else list.Add(new SevenModInfo{Folder=dir,Error="ModInfo.xml не найден"});}
    catch(Exception e){list.Add(new SevenModInfo{Folder=dir,Error="Метаданные не подтверждены: "+e.Message});}
   }
  }
  foreach(var g in list.Where(x=>!String.IsNullOrEmpty(x.Id)).GroupBy(x=>x.Id,StringComparer.OrdinalIgnoreCase))if(g.Count()>1)foreach(var x in g)x.Duplicate=true;
  return list;
 }
 public const string ModCatalog="https://www.nexusmods.com/7daystodie/mods/";
 public const string ModSupportNote="Моды находятся в папке Mods; выберите папку с ModInfo.xml. Сверяйте версию мода, клиента и сервера; XML/DLL-моды могут быть несовместимы друг с другом. CoopHarbor не отключает EAC и не заменяет штатные TFP/Harmony. Проверяйте новые моды на отдельной копии мира.";
}
}