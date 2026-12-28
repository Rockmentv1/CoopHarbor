using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Diagnostics;
namespace Rockmen {
public sealed class AsaStartupProfile {
 public int Schema=1;
 public string Owner="",Platform="",Culture="",ThreadMode="",Event="",MultiHome="",MapMod="",Priority="",Cores="",SpawnMode="";
 public bool NoAI;
 public List<string> Flags=new List<string>();
}
public static class AsaStartup {
 internal sealed class Feature {
  internal string Key,Title,Group;internal Feature(string k,string title,string group){Key=k;Title=title;Group=group;}
 }
 // Names verified against installed manager's release history; engine effects vary by build.
 internal static readonly Feature[] Features={
  new Feature("servergamelog","Вести журнал событий сервера","Журналы"),
  new Feature("servergamelogincludetribelogs","Включать события племён в журнал","Журналы"),
  new Feature("NoWildBabies","Не создавать диких детёнышей","Существа"),
  new Feature("ForceAllowCaveFlyers","Разрешить полёты в пещерах","Существа"),
  new Feature("disabledinonetrangescaling","Не масштабировать радиус сетевой репликации существ","Существа"),
  new Feature("UnstasisDinoObstructionCheck","Проверять препятствия при выходе из стазиса","Существа"),
  new Feature("AlwaysTickDedicatedSkeletalMeshes","Постоянно обновлять скелетные модели на сервере","Существа"),
  new Feature("StasisKeepControllers","Сохранять контроллеры в стазисе","Существа"),
  new Feature("DoCustomCosmeticValidation","Проверять пользовательскую косметику","Косметика"),
  new Feature("exclusivejoin","Только участники игрового списка допуска","Доступ"),
  new Feature("DisableCustomCosmetics","Не загружать пользовательскую косметику","Косметика"),
  new Feature("disableCharacterTracker","Отключить трекер персонажей","Игровая механика"),
  new Feature("UseServerNetSpeedCheck","Проверять сетевую скорость","Сеть"),
  new Feature("NoSound","Запуск без аудио","Производительность"),
  new Feature("EnableIdlePlayerKick","Исключать неактивных игроков по порогу из INI","Игровая механика")};
 internal static readonly string[] Platforms={"","PC","ALL"}, Cultures={"","ru","en","de","fr","es","it","ja","ko","pl","pt-BR","tr","zh-Hans","zh-Hant"}, Threads={"","onethread","forceuseperfthreads","noperfthreads"}, Events={"","PrideColors","OlympicColors","HalloweenColors"}, Priorities={"","BelowNormal","Normal"}, SpawnModes={"","NoDinos","NoDinosExceptForcedSpawn","NoDinosExceptStreamingSpawn","NoDinosExceptManualSpawn","NoDinosExceptWaterSpawn"};
 const string FileName="asa-launch-v1.xml";
 internal static string PathFor(Instance i){return Safe.Sub(i.Root,FileName);}
 static void OnlyAsa(Instance i){if(i==null||i.Settings.GameKey!="asa")throw new InvalidOperationException("Параметры запуска доступны только для ARK: Survival Ascended.");}
 internal static string Fingerprint(Instance i){string p=PathFor(i);return File.Exists(p)?Safe.Hash(p):"";}
 internal static AsaStartupProfile Load(Instance i){
  OnlyAsa(i);string p=PathFor(i);if(!File.Exists(p))return new AsaStartupProfile{Owner=i.Settings.Id};
  if(new FileInfo(p).Length>32768)throw new InvalidDataException("Профиль запуска превышает допустимый размер.");
  var q=Safe.Read<AsaStartupProfile>(p);if(i.Settings.Schema!=6)throw new InvalidDataException("Дополнительные параметры ASA требуют профиль формата 0.6.");if(q.Owner!=i.Settings.Id)throw new InvalidDataException("Дополнительные параметры принадлежат другому экземпляру.");Validate(q);return q;
 }
 internal static void Validate(AsaStartupProfile p){
  if(p==null||p.Schema!=1||p.Flags==null||p.Flags.Count>Features.Length||p.Flags.Any(x=>!Features.Any(f=>f.Key==x))||p.Flags.Distinct(StringComparer.Ordinal).Count()!=p.Flags.Count)throw new InvalidDataException("Неизвестный или повторяющийся параметр запуска.");
  if(!Platforms.Contains(p.Platform)||!Cultures.Contains(p.Culture)||!Threads.Contains(p.ThreadMode)||!Events.Contains(p.Event)||!Priorities.Contains(p.Priority)||!SpawnModes.Contains(p.SpawnMode))throw new InvalidDataException("Неверное значение списка параметров запуска.");
  int n;if(p.MapMod==null||p.MapMod!=""&&(!Regex.IsMatch(p.MapMod,@"\A[1-9][0-9]{0,9}\z")||!Int32.TryParse(p.MapMod,NumberStyles.None,CultureInfo.InvariantCulture,out n)))throw new InvalidDataException("Карта: нужен положительный Project ID CurseForge, не ссылка и не File ID.");
  if(p.MultiHome==null||p.MultiHome!=""&&!LocalIPv4Format(p.MultiHome))throw new InvalidDataException("MultiHome: укажите локальный IPv4-адрес действующего интерфейса.");
  if(p.Flags.Contains("DoCustomCosmeticValidation")&&p.Flags.Contains("DisableCustomCosmetics"))throw new InvalidDataException("Проверка косметики несовместима с её полным отключением.");
  CoreMask(p.Cores);if(p.Flags.Contains("servergamelogincludetribelogs")&&!p.Flags.Contains("servergamelog"))throw new InvalidDataException("Для событий племён включите журнал сервера.");
 }
 internal static long CoreMask(string raw){
  long mask=0;int last=-1;if(raw==null||raw.Length>186)throw new InvalidDataException("Некорректный набор ядер CPU.");
  if(raw=="")return 0;
  foreach(string x in raw.Split(',')){int n;if(!Int32.TryParse(x,NumberStyles.None,CultureInfo.InvariantCulture,out n)||n>62||n<=last||x!=n.ToString(CultureInfo.InvariantCulture))throw new InvalidDataException("Набор ядер: уникальные номера 0–62 по возрастанию.");last=n;mask|=1L<<n;}
  return mask;
 }
 internal static long AvailableMask(){
  if(!Environment.Is64BitProcess||Environment.ProcessorCount>=64)return 0;
  try{using(var p=Process.GetCurrentProcess())return p.ProcessorAffinity.ToInt64()&Int64.MaxValue;}catch{return 0;}
 }
 static bool LocalIPv4Format(string raw){
  IPAddress ip;if(!IPAddress.TryParse(raw,out ip)||ip.AddressFamily!=AddressFamily.InterNetwork||ip.ToString()!=raw)return false;
  byte[] b=ip.GetAddressBytes();return b[0]==10||b[0]==127||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==192&&b[1]==168||b[0]==100&&b[1]>=64&&b[1]<=127;
 }
 internal static string[] BindChoices(){return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up)
  .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address.ToString()).Where(LocalIPv4Format).Distinct().OrderBy(x=>x).ToArray();}
 internal static string[] Build(AsaStartupProfile p){
  Validate(p);var tokens=new List<string>();if(p.MapMod!="")tokens.Add("-MapModID="+p.MapMod);if(p.Platform!="")tokens.Add("-ServerPlatform="+p.Platform);
  if(p.Culture!="")tokens.Add("-culture="+p.Culture);if(p.MultiHome!="")tokens.Add("-MultiHome="+p.MultiHome);
  if(p.SpawnMode!="")tokens.Add("-"+p.SpawnMode);if(p.NoAI)tokens.Add("-NoAI");
  if(p.ThreadMode!="")tokens.Add("-"+p.ThreadMode);if(p.Event!="")tokens.Add("-"+p.Event);
  tokens.AddRange(Features.Where(x=>p.Flags.Contains(x.Key)).Select(x=>"-"+x.Key));return tokens.ToArray();
 }
 public static bool StandaloneOnly(Instance i){var p=Load(i);return p.MapMod!=""||p.NoAI||p.SpawnMode!="";}
 public static string MapModId(Instance i){return Load(i).MapMod;}
 public static string[] Tokens(Instance i){var p=Load(i);CheckContext(i,p);return Build(p);}
 public static string Args(Instance i){string[] t=Tokens(i);return t.Length==0?"":" "+Safe.Args(t);}
 static void CheckContext(Instance i,AsaStartupProfile p){
  long cm=CoreMask(p.Cores);if(cm!=0 && (AvailableMask()&cm)!=cm)throw new InvalidOperationException("Состав доступных ядер изменился; обновите список CPU или вернитесь к умолчанию.");
  if(p.MultiHome!=""&&!BindChoices().Contains(p.MultiHome))throw new InvalidOperationException("Сохранённый локальный IP больше не принадлежит активному интерфейсу. Обновите MultiHome.");
  if((p.MapMod!=""||p.NoAI||p.SpawnMode!="")&&AsaCluster.HasLink(i))throw new InvalidOperationException("Карта по ID и экспериментальный спавн/ИИ доступны только для самостоятельного тестового экземпляра, не кластера.");
  if(p.MapMod!=""&&!Mods.NumericIds(i.Settings.ArkModIds,",").Split(',').Contains(p.MapMod))throw new InvalidOperationException("Сначала укажите ID карты в списке модов этой карты/профиля.");
 }
 static bool WorldExists(Instance i){
  string saved=i.GameDataRoot,config=Safe.Sub(saved,"Config")+"\\",logs=Safe.Sub(saved,"Logs")+"\\"; return Safe.Tree(saved).Any(f=>!f.StartsWith(config,StringComparison.OrdinalIgnoreCase)&&!f.StartsWith(logs,StringComparison.OrdinalIgnoreCase));
 }
 internal static void Save(Instance i,AsaStartupProfile p,string expected){
  OnlyAsa(i);i.EnsureIdle();Validate(p);
  using(RuntimeBridge.Acquire(i)){
   i=new Instance(i.Root);i.EnsureIdle();if(p.Owner!=i.Settings.Id||Fingerprint(i)!=expected)throw new IOException("Профиль обновился. Закройте окно и откройте его заново.");
   CheckContext(i,p);var old=Load(i);if((old.MapMod!=p.MapMod||old.NoAI!=p.NoAI||old.SpawnMode!=p.SpawnMode)&&(WorldExists(i)||File.Exists(i.RunPath)))throw new InvalidOperationException("У экземпляра уже есть мир или история запуска. Для другой карты или экспериментов с ИИ/спавном создайте новый экземпляр, не меняйте старый.");
   if(old.Priority==p.Priority&&old.Cores==p.Cores&&Build(old).SequenceEqual(Build(p)))return;
   AsaProfileGate.Upgrade(i);string path=PathFor(i);if(File.Exists(path)){string history=Safe.Sub(i.Root,"config-history");Directory.CreateDirectory(history);File.Copy(path,Safe.Sub(history,"asa-launch-"+Guid.NewGuid().ToString("N")+".xml"));}
   Safe.Write(path,p);
  }
 }
 public static string ApplyPriority(Instance i,Process child){
  if(i==null||i.Settings.GameKey!="asa"||child==null)return "";
  try{var cfg=Load(i);if(cfg.Priority==""&&cfg.Cores=="")return "";
   if(!String.Equals(Path.GetFullPath(child.StartInfo.FileName),Path.GetFullPath(i.Exe),StringComparison.OrdinalIgnoreCase))return "Приоритет не менялся: другой процесс.";
   if(cfg.Priority!="")child.PriorityClass=cfg.Priority=="BelowNormal"?ProcessPriorityClass.BelowNormal:ProcessPriorityClass.Normal;
   if(cfg.Cores!=""){long mask=CoreMask(cfg.Cores);if((child.ProcessorAffinity.ToInt64()&mask)!=mask)return "Назначение CPU пропущено: ОС не разрешила выбранный набор ядер.";child.ProcessorAffinity=new IntPtr(mask);}
   return "Процесс ASA: приоритет "+child.PriorityClass+(cfg.Cores!=""?", логические CPU: "+cfg.Cores:"");
  }catch(Exception e){return "Не удалось задать приоритет ASA; процесс продолжает работу. "+e.GetType().Name;}
 }
 static void Must(bool ok,string tag){if(!ok)throw new Exception("ASA startup: "+tag);}
 static bool Refused(Action a){try{a();return false;}catch(InvalidDataException){return true;}}
 public static void Tests(string sandboxRoot){
  var p=new AsaStartupProfile();Must(Build(p).Length==0,"defaults empty");p.SpawnMode="NoDinosExceptWaterSpawn";p.NoAI=true;Must(Build(p).SequenceEqual(new[]{"-NoDinosExceptWaterSpawn","-NoAI"}),"new sandbox only");p.SpawnMode="";p.NoAI=false;p.Flags.Add("servergamelog");p.Flags.Add("servergamelogincludetribelogs");p.Culture="ru";p.Platform="PC";p.Event="PrideColors";
  Must(Build(p).SequenceEqual(new[]{"-ServerPlatform=PC","-culture=ru","-PrideColors","-servergamelog","-servergamelogincludetribelogs"}),"ordered flags");
  p.MapMod="12345";Must(Build(p).First()=="-MapModID=12345","custom map");p.MapMod="13 -log";Must(Refused(()=>Build(p)),"map injection");p.MapMod="";
  p.Flags.Remove("servergamelog");Must(Refused(()=>Build(p)),"missing prerequisite");p.Flags.Clear();
  p.Flags.Add("NoBattlEye");Must(Refused(()=>Build(p)),"unknown flag refused");p.Flags.Clear();p.Priority="RealTime";Must(Refused(()=>Build(p)),"real time rejected");p.Priority="";
  p.MultiHome="8.8.8.8";Must(Refused(()=>Build(p)),"non-local bind blocked");p.MultiHome="192.168.10.2";Must(Build(p).Contains("-MultiHome=192.168.10.2"),"single IP");p.MultiHome="";
  Must(CoreMask("0,2,4")==21,"CPU mask");p.Cores="0,0";Must(Refused(()=>Build(p)),"duplicate core");p.Cores="";p.Flags.Add("NoSound");p.Flags.Add("NoSound");Must(Refused(()=>Build(p)),"duplicate");p.Flags.Clear();
  foreach(var x in Features){var q=new AsaStartupProfile();if(x.Key=="servergamelogincludetribelogs")q.Flags.Add("servergamelog");q.Flags.Add(x.Key);Must(Build(q).Contains("-"+x.Key),"mapped "+x.Key);}
 }
}
}