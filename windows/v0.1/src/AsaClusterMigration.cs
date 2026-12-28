using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace Rockmen {
internal static class AsaMigrationLayout{
 public static bool Stock(string map){return AsaCluster.StockMaps.Contains(map,StringComparer.OrdinalIgnoreCase);}
 static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 public static string MapId(string relative){
  var p=(relative??"").Replace('\\','/').Split('/');if(p.Length!=1&&p.Length!=2)return null;string name=p.Last();if(!Eq(Path.GetExtension(name),".ark"))return null;
  string map=Path.GetFileNameWithoutExtension(name);if(!Regex.IsMatch(map,@"\A[A-Za-z][A-Za-z0-9_]{0,35}_WP\z",RegexOptions.IgnoreCase))return null;
  return p.Length==1||Eq(p[0],map)?map:null;
 }
 public static string[] Slots(IEnumerable<string> relative){return relative.Select(x=>x.Replace('\\','/')).Where(x=>MapId(x)!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}
 public static bool Unambiguous(string slot,string[] slots){
  if(slots.Count(x=>Eq(MapId(x),MapId(slot)))!=1)return false;
  return slot.Contains("/")||slots.Length==1;
 }
 public static string Target(string rel,string slot,string[] all){
  rel=rel.Replace('\\','/');string map=MapId(slot);if(map==null)return null;string lead=map+"/";
  bool flat=!rel.Contains("/"),nested=slot.Contains("/"),inMap=rel.StartsWith(lead,StringComparison.OrdinalIgnoreCase);
  if(!flat&&!inMap)return null;
  if(flat&&MapId(rel)!=null&&!Eq(slot,rel))return null;
  bool client=Path.GetFileName(rel).StartsWith("LocalPlayer.arkprofile",StringComparison.OrdinalIgnoreCase);
  if(client)return "associated/ark-local-identities/"+rel;
  if(flat&&nested&&all.Length>1)return "associated/ark-shared-unassigned/"+rel;
  if(flat&&!nested&&all.Length>1&&!Eq(slot,rel))return "associated/ark-shared-unassigned/"+rel;
  return "data/SavedArks/"+rel;
 }
 public static string ConfirmManifest(string declared,IEnumerable<string> paths){
  const string prefix="data/SavedArks/";var maps=Slots(paths.Where(p=>p!=null&&p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).Select(p=>p.Substring(prefix.Length)));
  if(maps.Length!=1||!Stock(MapId(maps[0])))throw new InvalidOperationException("Для этого архива не подтверждена ровно одна поддерживаемая карта ASA. Нужен изолированный комплект одной карты.");
  string actual=MapId(maps[0]);if(declared!=null&&declared.Length>0&&!Eq(declared,actual))throw new InvalidOperationException("Указанная в архиве карта ASA не совпадает с файлом .ark.");
  return actual;
 }
 public static void CheckDestination(Instance i,string map){if(!Stock(map)||!Eq(AsaCluster.MapFor(i),map))throw new InvalidOperationException("Карта ASA в источнике ("+(map??"?")+") не соответствует карте целевого профиля ("+AsaCluster.MapFor(i)+"). Выберите или создайте пустой профиль именно для этой карты. Файлы не изменены.");}
}
}