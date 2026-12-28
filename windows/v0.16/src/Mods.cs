using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
namespace Rockmen {
public static class Mods {
 public static string NumericIds(string text,string delimiter){
  var ids=new List<string>();
  foreach(string raw in (text??"").Split(new[]{',',';','\r','\n',' ','\t'},StringSplitOptions.RemoveEmptyEntries)){
   string v=raw.Trim();ulong n;
   if(!Regex.IsMatch(v,@"^[0-9]{1,20}$")||!UInt64.TryParse(v,NumberStyles.None,CultureInfo.InvariantCulture,out n)||n==0)throw new InvalidOperationException("Некорректный числовой ID мода: "+v);
   string x=n.ToString(CultureInfo.InvariantCulture);if(!ids.Contains(x))ids.Add(x);
   if(ids.Count>500)throw new InvalidOperationException("Слишком много ID модов.");
  }return String.Join(delimiter,ids);
 }
 public static string PzIds(string text){
  var ids=new List<string>();foreach(string raw in (text??"").Split(new[]{';','\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string v=raw.Trim();if(!Regex.IsMatch(v,@"^[A-Za-z0-9_. -]{1,100}$"))throw new InvalidOperationException("Некорректный внутренний ID Project Zomboid: "+v);
   if(!ids.Contains(v))ids.Add(v);
  }return String.Join(";",ids);
 }
 public static string IniValue(string path,string key){
  if(!File.Exists(path))return "";Safe.GuardExisting(path);
  var lines=File.ReadAllLines(path).Where(l=>{int e=l.IndexOf('=');return e>0&&l.Substring(0,e).Trim().Equals(key,StringComparison.OrdinalIgnoreCase);}).ToList();
  if(lines.Count>1)throw new InvalidOperationException("Повторяющийся параметр "+key+" в INI.");
  return lines.Count==0?"":lines[0].Substring(lines[0].IndexOf('=')+1).Trim();
 }
 public static void SaveArk(Instance i,string ids){
  if(i.Settings.GameKey!="asa")throw new InvalidOperationException("Не ARK ASA.");string normalized=String.Join(",",AsaCurse.Ids(ids));
  using(var edit=ProfileEditLease.Open(i)){edit.Current.Settings.ArkModIds=normalized;edit.CommitSettings();}
 }
 public static string PzIni(Instance i){return Safe.Sub(i.Data,@"Server\"+i.Settings.World+".ini");}
 public static string CurrentPzWorkshop(Instance i){return i.Settings.PzModsConfigured?i.Settings.PzWorkshopItems:IniValue(PzIni(i),"WorkshopItems");}
 public static string CurrentPzMods(Instance i){return i.Settings.PzModsConfigured?i.Settings.PzModIds:IniValue(PzIni(i),"Mods");}
 public static void SavePz(Instance i,string workshop,string ids){
  if(i.Settings.GameKey!="pz")throw new InvalidOperationException("Не Project Zomboid.");
  string w=NumericIds(workshop,";"),m=PzIds(ids);
  if(w.Length>0&&m.Length==0)throw new InvalidOperationException("Нужны внутренние Mod ID из mod.info; номер Workshop их не заменяет.");
  using(var edit=ProfileEditLease.Open(i)){edit.Current.Settings.PzWorkshopItems=w;edit.Current.Settings.PzModIds=m;edit.Current.Settings.PzModsConfigured=true;edit.CommitSettings();}
 }
 public static Tuple<string,string> ReadPzModInfo(string file){
  Safe.GuardExisting(file);if(!Path.GetFileName(file).Equals("mod.info",StringComparison.OrdinalIgnoreCase)||new FileInfo(file).Length>1024*1024)throw new InvalidOperationException("Выберите mod.info конкретного мода.");
  var lines=File.ReadAllLines(file);string id=lines.FirstOrDefault(l=>l.TrimStart().StartsWith("id=",StringComparison.OrdinalIgnoreCase));
  if(id==null)throw new InvalidOperationException("В mod.info нет id.");
  string mod=PzIds(id.Substring(id.IndexOf('=')+1));if(mod.Contains(";")||mod=="")throw new InvalidOperationException("Не найден однозначный ID мода.");
  string require=lines.FirstOrDefault(l=>l.TrimStart().StartsWith("require=",StringComparison.OrdinalIgnoreCase))??"";
  return Tuple.Create(mod,require);
 }
 public static string SevenModName(string source){
  Safe.GuardExisting(source);var metadata=Directory.EnumerateFiles(source).FirstOrDefault(f=>Path.GetFileName(f).Equals("ModInfo.xml",StringComparison.OrdinalIgnoreCase));
  if(metadata==null)throw new InvalidOperationException("В корне выбранного мода отсутствует ModInfo.xml. Выберите папку одного мода, а не каталог всех модов.");
  var d=SevenConfig.LoadXml(metadata);
  var n=d.Descendants().FirstOrDefault(x=>x.Name.LocalName.Equals("Name",StringComparison.OrdinalIgnoreCase));
  string id=n==null?null:((string)n.Attribute("value")??n.Value);
  if(String.IsNullOrWhiteSpace(id)||!Regex.IsMatch(id,@"^[A-Za-z0-9][A-Za-z0-9_.-]{0,79}$"))throw new InvalidOperationException("В ModInfo.xml нет безопасного идентификатора Name.");
  if(id.Equals("0_TFP_Harmony",StringComparison.OrdinalIgnoreCase)||id.StartsWith("TFP_",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Штатные моды TFP не заменяются.");
  return id;
 }
 public static bool ValheimLoaderPresent(Instance i){
  return Directory.Exists(Safe.Sub(i.Install,@"BepInEx\plugins"))&&File.Exists(Safe.Sub(i.Install,"winhttp.dll"))&&(File.Exists(Safe.Sub(i.Install,@"BepInEx\core\BepInEx.dll"))||File.Exists(Safe.Sub(i.Install,@"BepInEx\core\BepInEx.Core.dll")));
 }
 public static string LocalModDestination(Instance i,string source){
  i.EnsureIdle();if(!i.Installed)throw new InvalidOperationException("Сначала установите сервер.");
  source=Path.GetFullPath(source).TrimEnd('\\');Safe.GuardExisting(source);
  if(source.StartsWith(i.Root+"\\",StringComparison.OrdinalIgnoreCase)||i.Root.StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase)||source.Equals(i.Root,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Нельзя импортировать мод из текущего экземпляра или содержащую его папку.");
  if(i.Settings.GameKey=="7dtd"){string id=SevenModName(source);var existing=SevenNative.ListMods(i);if(existing.Any(m=>String.Equals(m.Id,id,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Мод с таким внутренним ID уже установлен (возможно, под другим именем папки). Не перезаписываем.");if(existing.Any(m=>!String.IsNullOrEmpty(m.Error)))throw new InvalidOperationException("В существующих модах есть неподтверждённые метаданные. Проверьте список, прежде чем добавлять новые.");return Safe.Sub(Safe.Sub(i.Install,"Mods"),id);}
  if(i.Settings.GameKey=="valheim"){
   if(!ValheimLoaderPresent(i))throw new InvalidOperationException("Совместимый сторонний BepInEx не установлен. Iron Gate не поддерживает моды официально. CoopHarbor не устанавливает загрузчик автоматически.");
   if(!Safe.Tree(source).Any(f=>Path.GetExtension(f).Equals(".dll",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("В папке конкретного плагина нет DLL.");
   return Safe.Sub(Safe.Sub(i.Install,@"BepInEx\plugins"),Path.GetFileName(source));
  }
  throw new InvalidOperationException("Для этой игры настройка модов выполняется по ID, не копированием произвольных файлов.");
 }
 public static string ImportLocal(Instance i,string source,Action<string> log){
  using(var edit=ProfileEditLease.Open(i)){return ImportLocalCore(edit.Current,source,log,edit.Check);}
 }
 static string ImportLocalCore(Instance i,string source,Action<string> log,Action gate){
  string dest=LocalModDestination(i,source);
  if(Directory.Exists(dest)||File.Exists(dest))throw new InvalidOperationException("Мод с таким именем уже есть. Существующий мод не перезаписывается.");
  // One local mod folder per import; no script or DLL is executed. Preflight every path before writes.
  string stage=Safe.Sub(i.Root,"mod-stage-"+Guid.NewGuid().ToString("N").Substring(0,16));
  var files=Safe.Tree(Path.GetFullPath(source)).ToList();if(files.Count==0)throw new InvalidOperationException("В моде нет файлов.");
  long bytes=0;foreach(string f in files){checked{bytes+=new FileInfo(f).Length;}string rel=f.Substring(Path.GetFullPath(source).TrimEnd('\\').Length+1);Safe.PlanPath(stage,rel);Safe.PlanPath(dest,rel);}Safe.Space(i.Root,bytes+64*1024*1024L);
  if(Safe.Tree(i.GameDataRoot).Any())Backup.MakeUnderLease(i,log);Directory.CreateDirectory(stage);
  foreach(string f in files){
   string rel=f.Substring(Path.GetFullPath(source).TrimEnd('\\').Length+1);
   VerifiedFiles.Copy(f,Safe.Sub(stage,rel));
  }
  gate();if(i.Settings.GameKey=="7dtd"&&SevenNative.ListMods(i).Any(m=>String.Equals(m.Id,Path.GetFileName(dest),StringComparison.OrdinalIgnoreCase)||!String.IsNullOrEmpty(m.Error)))throw new InvalidOperationException("Во время копирования появился конфликт модов; исходный мир не изменён.");if(Directory.Exists(dest)||File.Exists(dest))throw new InvalidOperationException("Имя мода стало занято во время копирования.");
  Directory.CreateDirectory(Path.GetDirectoryName(dest));Directory.Move(stage,dest);
  log("Скопировано и проверено "+files.Count+" файлов мода. Код не исполнялся. Совместимость с версией сервера и клиентами не проверена.");
  return dest;
 }
}
}