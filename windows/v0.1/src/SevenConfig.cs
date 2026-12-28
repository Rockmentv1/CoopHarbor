using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
namespace Rockmen {
public sealed class MapInfo {
 public string Id,Source,Size,Folder;
 public bool Generated,IsRwg;
 public override string ToString(){return Id+" · "+Size+" ("+Source+")";}
}
public sealed class SevenSetting {
 public string Name,Category,Value,Description,Default,Original,Label;
 public bool Locked,Boolean;
 public string[] Choices=new string[0];
 public bool Changed {get{return Value!=Original;}}
}
public sealed class SevenModel {
 public Instance Instance;public XDocument Stock,Document;public List<SevenSetting> Properties=new List<SevenSetting>();
 public List<MapInfo> Maps=new List<MapInfo>(); public List<int> RwgSizes=new List<int>();public string RwgEvidence;
 public List<SevenSandboxOption> Sandbox=new List<SevenSandboxOption>();
 public string Warning,Build,NativeKey,ProfileHash,PrivateHash,ReviewedCode;
 public bool HasSave,HasGenerated;
 public bool CodeNeedsReview(string code){var f=Properties.FirstOrDefault(x=>x.Name=="SandboxCode");return f!=null&&code!=f.Default&&code!=ReviewedCode&&!SevenNative.SameReview(Instance,NativeKey,code);}
}
public static class SevenConfig {
 public static XDocument LoadXml(string path) {
  Safe.GuardExisting(path);
  using(var r=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16*1024*1024}))return XDocument.Load(r,LoadOptions.PreserveWhitespace);
 }
 public static string Property(XDocument d,string name){
  var rows=d.Root.Elements("property").Where(x=>String.Equals((string)x.Attribute("name"),name,StringComparison.OrdinalIgnoreCase)).ToList();
  if(rows.Count>1)throw new InvalidOperationException("Повторяющийся параметр XML: "+name);
  return rows.Count==0?null:(string)rows[0].Attribute("value");
 }
 public static void Set(XDocument d,string n,string v,bool require=true){
  var p=d.Root.Elements("property").Where(x=>String.Equals((string)x.Attribute("name"),n,StringComparison.OrdinalIgnoreCase)).ToList();
  if(p.Count>1)throw new InvalidOperationException("Повторяющийся параметр XML: "+n);
  if(p.Count==0){if(require)throw new InvalidOperationException("Установленный шаблон не содержит параметр "+n);d.Root.Add(new XElement("property",new XAttribute("name",n),new XAttribute("value",v)));}
  else p[0].SetAttributeValue("value",v);
 }
 public static string HashOrMissing(string p){Safe.GuardExisting(p);return File.Exists(p)?Safe.Hash(p):"";}
 public static List<MapInfo> DiscoverMaps(Instance i){
  var result=new List<MapInfo>();int k=0;
  foreach(var t in new[]{new[]{Safe.Sub(i.Install,@"Data\Worlds"),"штатная карта"},new[]{Safe.Sub(i.Data,"GeneratedWorlds"),"сгенерированная карта"}}){
   if(!Directory.Exists(t[0])){k++;continue;}
   Safe.GuardExisting(t[0]);
   foreach(string dir in Directory.EnumerateDirectories(t[0])){
    Safe.GuardExisting(dir);string id=Path.GetFileName(dir);if(!SevenNative.ValidWorldId(id)||id.Equals("RWG",StringComparison.OrdinalIgnoreCase))continue;
    var metadata=Directory.EnumerateFiles(dir).FirstOrDefault(f=>Path.GetFileName(f).Equals("map_info.xml",StringComparison.OrdinalIgnoreCase));
    if(metadata==null)continue; // a folder alone is not proof of an installed map
    try{
     var d=LoadXml(metadata);if(d.Root==null||!d.Root.Name.LocalName.Equals("MapInfo",StringComparison.OrdinalIgnoreCase))continue;
     string raw=d.Descendants().Where(x=>String.Equals((string)x.Attribute("name"),"HeightMapSize",StringComparison.OrdinalIgnoreCase)).Select(x=>(string)x.Attribute("value")).FirstOrDefault();
     if(raw==null){var node=d.Descendants().FirstOrDefault(x=>x.Name.LocalName.Equals("HeightMapSize",StringComparison.OrdinalIgnoreCase));if(node!=null)raw=node.Value;}
     if(raw==null||!Regex.IsMatch(raw,@"^\s*\d{3,5}(?:\s*,\s*\d{3,5})?\s*$"))continue;
     int[] dims=raw.Split(',').Select(x=>Int32.Parse(x.Trim(),CultureInfo.InvariantCulture)).ToArray();
     if(dims.Any(n=>n<256||n>32768))continue;
     string size=dims[0]+" × "+dims[dims.Length==2?1:0];
     result.Add(new MapInfo{Id=id,Source=t[1],Folder=dir,Generated=k==1,Size=size});
    }catch(System.Xml.XmlException){/* unverified metadata stays hidden */}
   }k++;
  }
  return result.OrderBy(x=>x.Id,StringComparer.OrdinalIgnoreCase).ToList();
 }
 static string AdjacentComment(XElement node){
  XNode next=node.NextNode; // Inline official comment belongs to this property.
  if(next is XText&&!((XText)next).Value.Contains("\n"))next=next.NextNode;
  if(next is XComment)return ((XComment)next).Value.Trim();
  return "";
 }
 static List<int> Sizes(XDocument d,out string evidence){
  evidence="";var size=d.Root.Elements("property").FirstOrDefault(x=>String.Equals((string)x.Attribute("name"),"WorldGenSize",StringComparison.OrdinalIgnoreCase));
  if(size==null||Property(d,"WorldGenSeed")==null||Property(d,"GameWorld")==null)return new List<int>();
  evidence=AdjacentComment(size);string current=(string)size.Attribute("value");
  var alt=Regex.Matches(evidence??"",@"(?<!\d)(\d{4,5})(?!\d)").Cast<Match>().Select(m=>m.Value).Concat(new[]{current});
  int step=0;
  var stepMatch=Regex.Match(evidence??"",@"multiple\s+of\s+(\d{3,5})",RegexOptions.IgnoreCase);if(stepMatch.Success)Int32.TryParse(stepMatch.Groups[1].Value,out step);
  var list=new List<int>();foreach(var s in alt){int n;if(Int32.TryParse(s,out n)&&n>=1024&&n<=32768&&n%1024==0&&!list.Contains(n))list.Add(n);}
  // A divisibility constraint is not itself a supported map size; reject numbers below stated range.
  var range=Regex.Match(evidence??"",@"between\s+(\d{4,5})\s+and\s+(\d{4,5})",RegexOptions.IgnoreCase);
  if(range.Success){int lo=Int32.Parse(range.Groups[1].Value),hi=Int32.Parse(range.Groups[2].Value);list=list.Where(n=>n>=lo&&n<=hi&&(step==0||n%step==0)).ToList();}
  return list.OrderBy(x=>x).ToList();
 }
 public static bool Locked(string n){return SevenNative.IsLocked(n);}
 static bool HasSave(Instance i) {
  string saves=Safe.Sub(i.Data,"Saves");if(!Directory.Exists(saves))return false;
  return Directory.EnumerateDirectories(saves).Any(map=>Safe.Tree(map).Any());
 }
 static bool HasGenerated(Instance i){return Safe.Tree(Safe.Sub(i.Data,"GeneratedWorlds")).Any();}
 public static SevenModel Read(Instance i){
  if(i.Settings.GameKey!="7dtd"||!i.Installed)throw new InvalidOperationException("Настройки доступны после установки выделенного сервера 7 Days to Die: используется реальный serverconfig.xml вашей версии.");
  i.EnsureIdle();
  var m=new SevenModel{Instance=i,Build=SteamReceipt.Check(i.Install,i.Settings.Game).Build,ProfileHash=Safe.Hash(i.Config),PrivateHash=HashOrMissing(i.PrivateXml),HasSave=HasSave(i),HasGenerated=HasGenerated(i)};
  string stockPath=Safe.Sub(i.Install,"serverconfig.xml");m.Stock=LoadXml(stockPath);var defs=SevenNative.CheckDocument(m.Stock);
  m.NativeKey=SevenNative.NativeKey(i);m.Document=new XDocument(m.Stock);
  if(!String.IsNullOrEmpty(i.Settings.SevenTemplateHash)&&i.Settings.SevenTemplateHash!=Safe.Hash(stockPath))m.Warning="Шаблон версии изменился. Старые настройки не применяются без проверки; заново экспортируйте SandboxCode для текущей версии.";
  if(File.Exists(i.PrivateXml)){
   var prior=LoadXml(i.PrivateXml);var old=SevenNative.CheckDocument(prior);var dropped=new List<string>();
   foreach(var p in old){
    if(defs.ContainsKey(p.Key)){
     if(p.Key.Equals("AdminFileName",StringComparison.OrdinalIgnoreCase)&&p.Value!=defs[p.Key]){
      m.Warning=(m.Warning??"")+" Выбран нестандартный AdminFileName. Чтобы не выходить из каталога данных, после явного сохранения будет использоваться штатный путь. Старый XML архивируется; прежний список администраторов может потребовать отдельного импорта.";
     }else Set(m.Document,p.Key,p.Value);
    }else if(!p.Key.Equals("UserDataFolder",StringComparison.OrdinalIgnoreCase)&&!p.Key.Equals("SaveGameFolder",StringComparison.OrdinalIgnoreCase))dropped.Add(p.Key);
   }
   if(dropped.Count>0)m.Warning=(m.Warning??"")+" В новом шаблоне отсутствует "+dropped.Count+" прежних полей. Исходный XML будет сохранён целиком в истории; устаревшие поля не отправляются движку.";
   if(defs.ContainsKey("SandboxCode")&&!old.ContainsKey("SandboxCode"))m.Warning=(m.Warning??"")+" Старый XML не имеет SandboxCode. Перенос правил из прежней версии требует экспорта через меню игры.";
  }
  m.Maps=DiscoverMaps(i);string evidence;m.RwgSizes=Sizes(m.Stock,out evidence);m.RwgEvidence=evidence;
  if(m.RwgSizes.Count>0)m.Maps.Add(new MapInfo{Id="RWG",Source="новая случайная карта",Size="выберите размер",IsRwg=true});
  if(defs.ContainsKey("SandboxCode"))m.Sandbox=SevenNative.SandboxCatalogue(i);
  string heading="";
  foreach(var node in m.Document.Root.Nodes()){
   var c=node as XComment;
   if(c!=null){string s=c.Value.Trim();var previous=c.PreviousNode as XText;if(s.Length<65&&s.Length>3&&(previous==null||previous.Value.Contains("\n")))heading=s;continue;}
   var p=node as XElement;if(p==null||p.Name.LocalName!="property")continue;
   string key=(string)p.Attribute("name"),v=(string)p.Attribute("value"),d=defs[key];string[] choices=SevenNative.Choices(key,d);
   m.Properties.Add(new SevenSetting{Name=key,Value=v,Original=v,Default=d,Label=SevenNative.Label(key),Description=AdjacentComment(p),Category=SevenNative.Category(key,heading),Locked=Locked(key),Boolean=choices.SequenceEqual(new[]{"false","true"}),Choices=choices});
  }
  if(m.Properties.Any(x=>x.Name=="SandboxCode")&&m.CodeNeedsReview(Property(m.Document,"SandboxCode")))m.Warning=(m.Warning??"")+" Нестандартный SandboxCode не имеет проверки для этого Steam build.";
  if(Safe.Hash(i.Config)!=m.ProfileHash||HashOrMissing(i.PrivateXml)!=m.PrivateHash||SevenNative.NativeKey(i)!=m.NativeKey)throw new IOException("Файлы изменились при чтении; откройте настройки заново.");
  return m;
 }
 public static void ValidateMap(Instance i,ServerSettings settings,XDocument stock){
  if(settings.MapName=="RWG"){
   string ev;var sizes=Sizes(stock,out ev);int n;
   if(!Int32.TryParse(settings.WorldGenSize,NumberStyles.None,CultureInfo.InvariantCulture,out n)||!sizes.Contains(n)||String.IsNullOrWhiteSpace(settings.WorldGenSeed)||settings.WorldGenSeed.Length>100||settings.WorldGenSeed.Any(Char.IsControl))
    throw new InvalidOperationException("RWG: выберите поддерживаемый размер из текущего шаблона и задайте seed.");
  }else{
   if(DiscoverMaps(i).Count(x=>String.Equals(x.Id,settings.MapName,StringComparison.OrdinalIgnoreCase))!=1)throw new InvalidOperationException("Карта "+settings.MapName+" не подтверждена однозначно через текущий map_info.xml. Выберите установленную или импортированную карту.");
  }
 }
 public static string Changes(SevenModel m,MapInfo map,string seed,string size){
  int fields=m.Properties.Count(x=>!x.Locked&&x.Changed);
  string note="Настройки: "+fields+" изменённых полей; Steam build "+m.Build+".";
  if(map!=null&&(m.Instance.Settings.MapName!=map.Id||map.IsRwg&&(m.Instance.Settings.WorldGenSeed!=seed||m.Instance.Settings.WorldGenSize!=size)))note+="\nВыбранная карта: "+map.Id+" "+(map.IsRwg?size:map.Size)+".";
  if(m.HasSave&&fields>0)note+="\nПеред изменением будет создана и проверена резервная копия мира. При нехватке места операция остановится.";
  if(!String.IsNullOrWhiteSpace(m.Warning))note+="\n"+m.Warning;
  foreach(var f in m.Properties.Where(x=>x.Changed&&SevenNative.Destructive(x.Name,x.Value)))note+="\nВНИМАНИЕ: "+f.Label+" может сбросить чанки при следующем запуске.";
  return note;
 }
 public static int ImportValues(SevenModel m,string path) {
  var selected=SevenNative.CheckDocument(LoadXml(path));var copy=new Dictionary<SevenSetting,string>();
  foreach(var f in m.Properties.Where(x=>!x.Locked)){
   string v;if(!selected.TryGetValue(f.Name,out v))continue;
   SevenNative.ValidateValue(f.Name,f.Default,v,m.Instance.Settings.MaxPlayers);copy.Add(f,v);
  }
  foreach(var item in copy)item.Key.Value=item.Value;
  if(copy.Keys.Any(x=>x.Name=="SandboxCode"))m.ReviewedCode=null;
  return copy.Count;
 }
 static void CheckUnchanged(SevenModel m,Instance i){
  if(Safe.Hash(i.Config)!=m.ProfileHash||HashOrMissing(i.PrivateXml)!=m.PrivateHash||SevenNative.NativeKey(i)!=m.NativeKey)throw new IOException("Профиль, конфигурация или версия сервера изменились. Откройте настройки заново.");
 }
 public static void Save(SevenModel m,MapInfo map,string seed,string size){
  // Hold the same single-instance ownership lock as the host and reload profile before saving.
  using(var owner=RuntimeBridge.Acquire(m.Instance)){
   Instance i=new Instance(m.Instance.Root);i.EnsureIdle();if(!i.Installed)throw new InvalidOperationException("Установка сервера больше не подтверждена.");
   CheckUnchanged(m,i);
   if(map==null)throw new InvalidOperationException("Выберите проверенную карту.");
   bool rwg=map.IsRwg&&map.Id=="RWG";
   bool changedMap=i.Settings.MapName!=map.Id||rwg&&(i.Settings.WorldGenSeed!=seed||i.Settings.WorldGenSize!=size);
   if(changedMap&&(HasSave(i)||HasGenerated(i)&&i.Settings.MapName=="RWG"))throw new InvalidOperationException("У экземпляра есть сохранение или сгенерированный мир. Карта, seed и размер защищены; создайте новый экземпляр для генерации.");
   var s=i.Settings;s.MapName=map.Id;s.WorldGenSeed=rwg?seed:"";s.WorldGenSize=rwg?size:"";
   Safe.Validate(s);ValidateMap(i,s,m.Stock);
   var next=new XDocument(m.Document);
   foreach(var field in m.Properties){
    if(field.Locked)continue;
    SevenNative.ValidateValue(field.Name,field.Default,field.Value??"",s.MaxPlayers);
    if(field.Name=="SandboxCode"&&m.CodeNeedsReview(field.Value))throw new InvalidOperationException("Подтвердите новый SandboxCode, экспортированный из меню игры соответствующей версии, или выберите штатный код.");
    Set(next,field.Name,field.Value);
   }
   Set(next,"GameWorld",map.Id);Set(next,"GameName",s.World);
   if(rwg){Set(next,"WorldGenSeed",seed);Set(next,"WorldGenSize",size);}
   SevenNative.CheckDocument(next);
   // A changing gameplay rule can alter saves, so take a verified world backup first.
   if(HasSave(i)&&m.Properties.Any(f=>!f.Locked&&f.Changed))Backup.MakeUnderLease(i,x=>{});
   i.EnsureIdle();CheckUnchanged(m,i);
   string hist=Safe.Sub(i.Root,@"config-history\seven-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(hist);
   VerifiedFiles.Copy(i.Config,Safe.Sub(hist,"instance.xml"));
   if(File.Exists(i.PrivateXml))VerifiedFiles.Copy(i.PrivateXml,Safe.Sub(hist,"serverconfig.xml"));
   string review=SevenNative.ReceiptPath(i);if(File.Exists(review))VerifiedFiles.Copy(review,Safe.Sub(hist,"seven-native-version.xml"));
   i.EnsureIdle();CheckUnchanged(m,i);
   string tx=Safe.Sub(i.Root,"edit-transaction.xml");
   Safe.Write(tx,new EditTransaction{Pending=true,Kind="7DTD settings",Utc=DateTime.UtcNow});
   s.Schema=7;Safe.Validate(s);s.SevenTemplateHash=Safe.Hash(Safe.Sub(i.Install,"serverconfig.xml"));
   Safe.TextWrite(i.PrivateXml,next.ToString(SaveOptions.DisableFormatting));
   string code=Property(next,"SandboxCode");if(code!=null)SevenNative.WriteReview(i,m.NativeKey,code);
   Safe.Write(i.Config,s);
   SevenNative.CheckDocument(LoadXml(i.PrivateXml));if(SevenNative.NativeKey(i)!=m.NativeKey)throw new IOException("Установка изменилась в ходе сохранения; требуется контроль операции.");
   Safe.Write(tx,new EditTransaction{Pending=false,Kind="7DTD settings",Utc=DateTime.UtcNow});
  }
 }
}
}