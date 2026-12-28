using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace Rockmen {
public static class AsaSaveIdentity {
 public static string BackupId(Instance i){if(i.Settings.GameKey!="asa")return i.Settings.MapName;try{return Target(i);}catch{return "";}} // Never lose a rescue archive merely because an old profile is ambiguous.
 static string Target(Instance i){string mod=AsaStartup.MapModId(i);return String.IsNullOrEmpty(mod)?AsaCluster.MapFor(i):"mod:"+mod;}
 static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static string[] Names(IEnumerable<string> names){var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var name in names){var a=name.Replace('\\','/').Split('/');if(a.Length!=2&&a.Length!=3||!Eq(a[0],"SavedArks")||!a.Last().EndsWith(".ark",StringComparison.OrdinalIgnoreCase))continue;string n=Path.GetFileNameWithoutExtension(a.Last());if(Regex.IsMatch(n,@"\A[A-Za-z][A-Za-z0-9_]{0,68}_WP\z")&&(a.Length==2||Eq(a[1],n)))result.Add(n);}return result.ToArray();}
 static void Confirm(string wanted,string ix,IEnumerable<string> names){var maps=Names(names);bool known=!String.IsNullOrEmpty(ix)&&(Regex.IsMatch(ix,@"\A[A-Za-z][A-Za-z0-9_]{0,68}_WP\z")||Regex.IsMatch(ix,@"\Amod:[0-9]+\z"));
 if(wanted.StartsWith("mod:")){if(!Eq(ix,wanted))throw new IOException("Для карты-мода нужен архив с тем же Project ID карты.");return;}
 if(known&&(!Eq(ix,wanted)||maps.Length>0&&!maps.Any(x=>Eq(x,wanted)))||!known&&(maps.Length!=1||!Eq(maps[0],wanted)))throw new IOException("Сохранение не соответствует выбранной карте или определить карту однозначно нельзя. Для отдельных карт используйте «Перенос мира». Данные не изменены.");}
 public static void CheckZip(Instance i,BackupIndex ix){if(i.Settings.GameKey=="asa")Confirm(Target(i),ix.MapName,ix.Files.Select(x=>x.Path.Substring(5)));}
 public static void CheckFolder(Instance i,string root,IEnumerable<string> paths){if(i.Settings.GameKey=="asa")Confirm(Target(i),null,paths.Select(x=>x.Substring(root.TrimEnd('\\').Length+1)));}
 public static void Tests(){Confirm("TheCenter_WP","",new[]{"SavedArks/TheCenter_WP/TheCenter_WP.ark"});Confirm("TheCenter_WP","TheCenter_WP",new[]{"Config/WindowsServer/Game.ini"});foreach(Action a in new Action[]{()=>Confirm("TheIsland_WP","",new[]{"SavedArks/TheCenter_WP.ark"}),()=>Confirm("TheCenter_WP","Navezgane",new[]{"SavedArks/TheCenter_WP.ark","SavedArks/TheIsland_WP.ark"}),()=>Confirm("mod:123","mod:99",new string[0])}){bool b=false;try{a();}catch(IOException){b=true;}if(!b)throw new Exception("Mismatched map accepted");}}
}
}