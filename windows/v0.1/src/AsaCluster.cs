using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Windows.Forms;
namespace Rockmen {
public sealed class AsaClusterLink { public int Version; public string Group,Member,Map,ManifestHash; }
public sealed class AsaClusterInfo { public int Version; public string Id,Name; public override string ToString(){return Name+"   ·   "+Id.Substring(0,8);} }
public static partial class AsaCluster {
 public static readonly string[] MapChoices={"TheIsland_WP","ScorchedEarth_WP","TheCenter_WP","Aberration_WP","Extinction_WP","Ragnarok_WP"};
 public static string[] StockMaps {get{return (string[])MapChoices.Clone();}}
 internal static string DisplayMap(string m){int n=Array.FindIndex(MapChoices,x=>Eq(x,m));return n<0?m:new[]{"Остров · The Island","Выжженная земля · Scorched Earth","Центр · The Center","Аберрация · Aberration","Вымирание · Extinction","Рагнарёк · Ragnarok"}[n];}
 public static bool HasLink(Instance i){return Link(i)!=null;}
 internal static string ExactGroupId(Instance i){var l=Link(i);if(l==null)throw Err("Сначала создайте кластер именно этой карты.");return l.Group;}
 const string linkName="asa-cluster-v1.xml", manifest="cluster-info.xml", share="transfer",hub="asa-clusters";
 static string Key(){return Guid.NewGuid().ToString("N");}
 static Exception Err(string text){return new InvalidOperationException(text);}
 static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool IdGood(string s){return s!=null&&Regex.IsMatch(s,@"\A[a-f0-9]{32}\z");}
 static string CleanMap(string s){if(s==null||!Regex.IsMatch(s,@"\A[A-Za-z][A-Za-z0-9_]{0,68}_WP\z",RegexOptions.CultureInvariant))throw Err("Введите точный идентификатор карты ASA, например TheIsland_WP (латиница, цифры и подчёркивания).");return s;}
 static string Name(string s){s=(s??"").Trim();if(s.Length==0||s.Length>60||s.Any(c=>Char.IsControl(c)))throw Err("Название кластера должно содержать от 1 до 60 печатных символов.");return s;}
 static string Owner(Instance i){
  if(i.Settings.GameKey!="asa"||i.Legacy)throw Err("Управление кластерами доступно для профилей ARK: Survival Ascended схемы 5.");
  DirectoryInfo p=Directory.GetParent(i.Root);if(p==null||!Eq(p.Name,"instances")||p.Parent==null)throw Err("Профиль вне папки instances.");
  string r=p.Parent.FullName;Safe.GuardExisting(r);if(File.ReadAllText(Engine.DataRootOwner(r))!="ROCKMEN-ROOT-V5"||!Eq(i.Root,Safe.Sub(p.FullName,i.Settings.Id)))throw Err("Маркер владельца профиля не подтверждён.");
  return r;
 }
 static string Hub(string root){return Safe.Sub(root,hub);}
 static string Base(string root,string group){if(!IdGood(group))throw Err("Некорректный ID кластера.");return Safe.Sub(Hub(root),group);}
 static string LinkPath(Instance i){return Safe.Sub(i.Root,linkName);}
 static AsaClusterLink Link(Instance i){
  string p=LinkPath(i);if(!File.Exists(p)){if(Directory.Exists(p))throw Err("Вместо связки кластера обнаружена папка.");return null;}
  string root=Owner(i);var l=Safe.Read<AsaClusterLink>(p);if(l==null||l.Version!=1||l.Member!=i.Settings.Id||!IdGood(l.Group)||!Regex.IsMatch(l.ManifestHash??"",@"\A[a-f0-9]{64}\z"))throw Err("Повреждена связка кластера. Не запускаем с чужим или пустым хранилищем.");
  CleanMap(l.Map);string path=Safe.Sub(Base(root,l.Group),manifest);
  if(!File.Exists(path)||Safe.Hash(path)!=l.ManifestHash)throw Err("Потерян или изменён манифест кластера. Восстановите его, а не создавайте пустой кластер.");
  var info=Safe.Read<AsaClusterInfo>(path);if(info.Version!=1||info.Id!=l.Group)throw Err("ID в манифесте не совпадает с профилем.");Name(info.Name);
  string shared=Safe.Sub(Base(root,l.Group),share);if(!Directory.Exists(shared))throw Err("Общая папка переноса недоступна: "+shared);
  return l;
 }
 static List<Instance> Profiles(string root){
  string dir=Safe.Sub(root,"instances");var result=new List<Instance>();
  foreach(string p in Directory.EnumerateDirectories(dir)){Safe.GuardExisting(p);if(!File.Exists(Safe.Sub(p,"instance.xml")))throw Err("Незавершённый профиль в instances: "+Path.GetFileName(p));result.Add(new Instance(p));}
  return result;
 }
 static IEnumerable<string> SaveMaps(Instance i){
  string root=Safe.Sub(i.GameDataRoot,"SavedArks");if(!Directory.Exists(root))yield break;
  foreach(string p in Directory.EnumerateFiles(root,"*.ark",SearchOption.TopDirectoryOnly)){Safe.GuardExisting(p);string m=Path.GetFileNameWithoutExtension(p);if(Regex.IsMatch(m,@"\A[A-Za-z][A-Za-z0-9_]{0,68}_WP\z"))yield return m;}
  foreach(string p in Directory.EnumerateDirectories(root)){Safe.GuardExisting(p);string m=Path.GetFileName(p);if(Regex.IsMatch(m,@"\A[A-Za-z][A-Za-z0-9_]{0,68}_WP\z")&&File.Exists(Safe.Sub(p,m+".ark")))yield return m;}
 }
 public static string MapFor(Instance i){
  if(i.Settings.GameKey!="asa")throw Err("Это не ASA.");
  var l=Link(i);if(l!=null)return CleanMap(l.Map);
  if(!String.IsNullOrEmpty(i.Settings.AsaMap))return CleanMap(i.Settings.AsaMap);

  var maps=SaveMaps(i).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  if(maps.Count==1)return maps[0];if(maps.Count>1){string m=maps.FirstOrDefault(x=>Eq(x,i.Settings.World));if(m!=null)return m;throw Err("В профиле несколько сохранённых карт. Выберите нужную существующую карту в окне «Кластер ASA».");}
  return "TheIsland_WP";
 }
 static void CheckMapForLink(Instance i,string map){CleanMap(map);if(AsaStartup.StandaloneOnly(i))throw Err("Сначала отключите карту по Mod ID или автономную песочницу NoAI/NoDinos. Для кластера нужны совместимые игровые условия.");if(!String.IsNullOrEmpty(i.Settings.AsaMap)&&!Eq(map,i.Settings.AsaMap))throw Err("Карта отличается от выбранной при создании профиля.");var maps=SaveMaps(i).Distinct(StringComparer.OrdinalIgnoreCase).ToList();if(maps.Count!=0&&!maps.Any(x=>Eq(x,map)))throw Err("Для существующего профиля выберите одну из сохранённых карт: "+String.Join(", ",maps));}
 static List<Instance> Members(string root,string id){var result=new List<Instance>();foreach(var i in Profiles(root)){if(i.Settings.GameKey!="asa"||!File.Exists(LinkPath(i)))continue;var l=Link(i);if(l.Group==id)result.Add(i);}return result;}
 internal static List<AsaClusterInfo> Groups(Instance i){
  string root=Owner(i);var ids=Profiles(root).Where(p=>p.Settings.GameKey=="asa"&&File.Exists(LinkPath(p))).Select(p=>Link(p).Group).Distinct().ToList();
  return ids.Select(id=>Safe.Read<AsaClusterInfo>(Safe.Sub(Base(root,id),manifest))).OrderBy(x=>x.Name).ToList();
 }
 static bool Overlap(int a,int ac,int b,int bc){return a<=b+bc-1&&b<=a+ac-1;}
 static int Count(Instance i){return i.Settings.GameKey=="asa"?2:i.Settings.Game.PortCount;}
 static void CheckPorts(Instance i,List<Instance> all){
  if(i.Settings.Port<1024||i.Settings.Port+1>65535)throw Err("Неверный игровой порт ASA.");
  foreach(var other in all.Where(x=>!Eq(x.Root,i.Root)))if(Overlap(i.Settings.Port,2,other.Settings.Port,Count(other)))throw Err("Порты карты пересекаются с профилем «"+other.Settings.Name+"».");}
 static int FreePort(List<Instance> all,int from){var network=IPGlobalProperties.GetIPGlobalProperties();var taken=new HashSet<int>(network.GetActiveUdpListeners().Select(x=>x.Port).Concat(network.GetActiveTcpListeners().Select(x=>x.Port)));for(int n=Math.Max(1024,from);n<=65534;n+=2)if(!taken.Contains(n)&&!taken.Contains(n+1)&&all.All(x=>!Overlap(n,2,x.Settings.Port,Count(x))))return n;throw Err("Свободная пара портов не найдена.");}
 static string ModsOf(Instance i){return String.Join(",",AsaCurse.Ids(i.Settings.ArkModIds));}
 static void Compatible(Instance a,Instance b){
  if(ModsOf(a)!=ModsOf(b))throw Err("Разный набор или порядок модов у карт «"+a.Settings.Name+"» и «"+b.Settings.Name+"». Согласуйте его в мод-менеджере.");
  if(a.Settings.ArkUseStore!=b.Settings.ArkUseStore)throw Err("Режим хранения профилей игроков (-usestore) на картах отличается.");
  var x=SteamReceipt.Check(a.Install,a.Settings.Game);var y=SteamReceipt.Check(b.Install,b.Settings.Game);if(x.Complete&&y.Complete&&x.Build!=y.Build)throw Err("Установлены разные сборки ASA. Обновите карты до одинаковой версии.");
 }
 static void ValidateMember(Instance i){var l=Link(i);if(l==null)return;string root=Owner(i);var all=Profiles(root);var members=Members(root,l.Group);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var m in members){if(!seen.Add(Link(m).Map))throw Err("В этом кластере есть два профиля одной карты.");CheckPorts(m,all);CheckMapForLink(m,Link(m).Map);if(m.Settings.Id!=i.Settings.Id)Compatible(i,m);}
 }
 public static string[] Tokens(Instance i){var l=Link(i);if(l==null)return new string[0];ValidateMember(i);return new[]{"-clusterid="+l.Group,"-ClusterDirOverride="+Safe.Sub(Base(Owner(i),l.Group),share)};}
 public static string Args(Instance i){return Safe.Args(Tokens(i));}
 static FileStream Lock(string root){
  string h=Hub(root);Directory.CreateDirectory(h);string p=Safe.Sub(h,".edit.lock");
  try{return new FileStream(p,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}catch(IOException){throw Err("Другой экземпляр CoopHarbor уже изменяет состав кластера.");}
 }
 static void Idle(Instance i){i.EnsureIdle();if(Adoption.ProcessMayUse(i.Install,i.Settings.Game))throw Err("Процесс ASA всё ещё использует эту установку либо его путь не удалось проверить.");}
 static AsaClusterLink NewLink(Instance i,string id,string map,string hash){return new AsaClusterLink{Version=1,Group=id,Member=i.Settings.Id,Map=CleanMap(map),ManifestHash=hash};}
 internal static void Create(Instance i,string label,string map){
  label=Name(label);string root=Owner(i);using(Lock(root))using(RuntimeBridge.Acquire(i)){
   i=new Instance(i.Root);Idle(i);if(Link(i)!=null)throw Err("Профиль уже в кластере.");CheckMapForLink(i,map);CheckPorts(i,Profiles(root));
   string id=Key(),dest=Base(root,id),stage=Safe.Sub(Hub(root),".new-"+Key());Directory.CreateDirectory(stage);Directory.CreateDirectory(Safe.Sub(stage,share));
   var info=new AsaClusterInfo{Version=1,Name=label,Id=id};string mf=Safe.Sub(stage,manifest);Safe.Write(mf,info);string sha=Safe.Hash(mf);Directory.Move(stage,dest);
   AsaProfileGate.Upgrade(i); Safe.Write(LinkPath(i),NewLink(i,id,map,sha));
  }
 }
 internal static void Join(Instance i,string id,string map){
  string root=Owner(i);using(Lock(root))using(RuntimeBridge.Acquire(i)){
   i=new Instance(i.Root);Idle(i);if(Link(i)!=null)throw Err("Профиль уже в кластере.");CheckMapForLink(i,map);var members=Members(root,id);if(members.Count==0)throw Err("Нельзя привязать профиль к пустому или чужому кластеру.");
   CheckPorts(i,Profiles(root));foreach(var m in members){var l=Link(m);if(Eq(l.Map,map))throw Err("Карта уже входит в этот кластер.");Compatible(i,m);}
   string path=Safe.Sub(Base(root,id),manifest);AsaProfileGate.Upgrade(i);Safe.Write(LinkPath(i),NewLink(i,id,map,Safe.Hash(path)));
  }
 }
 internal static Instance AddMap(Instance parent,string map,string server){
  CleanMap(map);string root=Owner(parent);using(Lock(root))using(RuntimeBridge.Acquire(parent)){
   parent=new Instance(parent.Root);Idle(parent);var l=Link(parent);if(l==null)throw Err("Сначала создайте или выберите кластер.");ValidateMember(parent);
   var members=Members(root,l.Group);if(members.Any(m=>Eq(Link(m).Map,map)))throw Err("Эта карта уже входит в кластер.");
   var all=Profiles(root);int port=FreePort(all,parent.Settings.Port+2);string id=(QaBoundary.IsQaRoot(root)?"qa-asa-":"asa-")+Key().Substring(0,16);
   var s=new ServerSettings{Schema=6,Id=id,GameKey="asa",Name=server.Trim(),AsaMap=map,World=map,Port=port,PasswordProtected=parent.Settings.PasswordProtected,AdminProtected=Safe.Encrypt(Safe.NewNonce().Substring(0,24)),MaxPlayers=parent.Settings.MaxPlayers,ArkModIds=ModsOf(parent),ArkUseStore=parent.Settings.ArkUseStore,AutoBackupAfterStop=true};
   Safe.Validate(s);string stage=Safe.Sub(Hub(root),"pending-"+Key());Directory.CreateDirectory(stage);
   foreach(string dir in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(stage,dir));
   Safe.Write(Safe.Sub(stage,"instance.xml"),s);Safe.Write(Safe.Sub(stage,linkName),new AsaClusterLink{Version=1,Group=l.Group,Member=id,Map=map,ManifestHash=l.ManifestHash});
   string dest=Safe.Sub(Safe.Sub(root,"instances"),id);Directory.Move(stage,dest);return new Instance(dest);
  }
 }
 static readonly string[] Policies={"noTributeDownloads","PreventUploadSurvivors","PreventDownloadSurvivors","PreventUploadItems","PreventDownloadItems","PreventUploadDinos","PreventDownloadDinos"};
 static string TransferRules(Instance i){
  string path=Safe.Sub(i.Install,@"ShooterGame\Saved\Config\WindowsServer\GameUserSettings.ini");if(!File.Exists(path))return "INI пока не создан.";
  var flags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);string section="";if(new FileInfo(path).Length>8*1024*1024)return "INI слишком большой для проверки правил.";
  foreach(var line in File.ReadLines(path)){string t=line.Trim();if(t.StartsWith("[")&&t.EndsWith("]")){section=t.Substring(1,t.Length-2);continue;}if(!Eq(section,"ServerSettings"))continue;int j=t.IndexOf('=');if(j<=0)continue;string k=t.Substring(0,j).Trim();if(!Policies.Contains(k,StringComparer.OrdinalIgnoreCase))continue;string v=t.Substring(j+1).Trim();if(flags.ContainsKey(k))flags[k]="неоднозначный дубликат";else flags[k]=v=="1"||Eq(v,"true")?"включено":v=="0"||Eq(v,"false")?"нет":"проверить значение";}
  var blocked=flags.Where(k=>k.Value!="нет").Select(k=>k.Key+" ("+k.Value+")").ToArray();return blocked.Length==0?"Явных запретов на перенос в ServerSettings не найдено.":"Ограничения переноса: "+String.Join(", ",blocked);
 }
 public static string Status(Instance i){
  var l=Link(i);if(l==null)return "Сейчас это отдельный сервер. Выберите его карту, создайте кластер или присоедините сервер к уже созданному. Сохранение не перемещается.";
  string root=Owner(i);var info=Safe.Read<AsaClusterInfo>(Safe.Sub(Base(root,l.Group),manifest));var members=Members(root,l.Group);var b=new StringBuilder();
  b.AppendLine("Кластер: "+info.Name).AppendLine("Общая папка переноса: "+Safe.Sub(Base(root,l.Group),share)).AppendLine();
  foreach(var m in members){b.AppendLine(DisplayMap(Link(m).Map)+"  ·  "+m.Settings.Name+"  ·  UDP "+m.Settings.Port+"  ·  "+m.StateLabel());b.AppendLine("  "+TransferRules(m));}
  try{ValidateMember(i);b.AppendLine();if(members.Count<2)b.AppendLine("Кластер создан, переход пока невозможен: добавьте вторую карту.");else if(members.Any(m=>!SteamReceipt.Check(m.Install,m.Settings.Game).Complete))b.AppendLine("Профили карт созданы. Установите и запустите обе карты, прежде чем переносить персонажа.");else b.AppendLine("Настройки согласованы. Обе карты должны быть запущены; переход в игре ещё не проверен.");}catch(Exception e){b.AppendLine().AppendLine("Настройки требуют внимания: "+e.Message);}
  return b.ToString();
 }
}
}