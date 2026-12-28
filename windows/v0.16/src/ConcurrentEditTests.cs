using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace Rockmen {
public static class ConcurrentEditTests {
 static void Need(bool b,string n){if(!b)throw new Exception("Concurrent edit regression: "+n);}
 static void Reject(Action a,string n){try{a();}catch(IOException){return;}catch(InvalidOperationException){return;}catch(FormatException){return;}throw new Exception("Concurrent edit regression accepted "+n);}
 static Instance New(string home,string id,string game){string d=Safe.Sub(home,id);Directory.CreateDirectory(d);foreach(string n in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(d,n));var g=Game.By(game);var s=new ServerSettings{Schema=game=="asa"?6:5,Id=id,GameKey=game,Name="Synthetic QA "+id,World="TestWorld",AsaMap=game=="asa"?"TheIsland_WP":"",Port=game=="asa"?38271:38371,MaxPlayers=game=="valheim"?10:2,PasswordProtected=Safe.Encrypt("123456"),AdminProtected=Safe.Encrypt(g.HasAdmin?"independent-qa-admin":"")};Safe.Write(Safe.Sub(d,"instance.xml"),s);return new Instance(d);}
 static List<IniOption> IniEdit(Instance i){var o=NativeIni.Read(i);o.Single(x=>x.Key=="XPMultiplier").Value="2";return o;}
 public static string Run(string sandboxRoot){
  string home=Safe.Sub(sandboxRoot,"edit-"+Guid.NewGuid().ToString("N").Substring(0,6));Directory.CreateDirectory(home);var a=New(home,"asaone","asa");var pz=New(home,"pzmod","pz");var opts=IniEdit(a);string original=Safe.Hash(a.Config);
  using(RuntimeBridge.Acquire(a)){
   Reject(()=>NativeIni.Save(a,opts),"native INI under runtime lease");
   Reject(()=>Mods.SaveArk(a,"12345"),"ASA mods under runtime lease");
   Reject(()=>PostStop.SaveOptions(a,false,"",false),"backup settings under runtime lease");
   Reject(()=>PostStop.RetryMirror(a,x=>{}),"mirror under runtime lease");
   Reject(()=>Mods.ImportLocal(a,home,x=>{}),"local mod under runtime lease");
  }
  using(RuntimeBridge.Acquire(pz))Reject(()=>Mods.SavePz(pz,"12345","TestMod"),"PZ mods under runtime lease");
  Need(Safe.Hash(a.Config)==original&&!File.Exists(NativeIni.PathFor(a,AsaCatalog.Gus)),"held lease leaves no config/INI changes");
  Reject(()=>Mods.SaveArk(a,"18446744073709551615"),"oversized ASA project ID");
  var stale=new Instance(a.Root);var changed=new Instance(a.Root);changed.Settings.MaxPlayers=3;Safe.Write(changed.Config,changed.Settings);string foreign=Safe.Hash(changed.Config);
  Reject(()=>Mods.SaveArk(stale,"111"),"stale settings");Reject(()=>NativeIni.Save(stale,opts),"stale profile in INI editor");Reject(()=>PostStop.SaveOptions(stale,false,"",false),"stale backup options");Need(Safe.Hash(changed.Config)==foreign,"newer profile preserved");
  a=new Instance(a.Root);Mods.SaveArk(a,"12,34");Need(a.Settings.ArkModIds=="12,34"&&new Instance(a.Root).Settings.ArkModIds=="12,34","fresh mods persist + caller updated");
  var current=IniEdit(a);string path=NativeIni.PathFor(a,AsaCatalog.Gus);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"[ServerSettings]\r\nXPMultiplier=7\r\nUnknownKeep=yes\r\n");string before=Safe.Hash(path);Reject(()=>NativeIni.Save(a,current),"INI externally changed after read");Need(Safe.Hash(path)==before,"foreign native edit preserved");
  current=NativeIni.Read(a);current.Single(x=>x.Key=="XPMultiplier").Value="3";NativeIni.Save(a,current);Need(File.ReadAllText(path).Contains("XPMultiplier=3")&&File.ReadAllText(path).Contains("UnknownKeep=yes"),"fresh native save preserves unknown line");
  pz=new Instance(pz.Root);Mods.SavePz(pz,"12;34","TestMod;OtherMod");Need(new Instance(pz.Root).Settings.PzModIds=="TestMod;OtherMod"&&pz.Settings.PzWorkshopItems=="12;34","fresh PZ mods");
  PostStop.SaveOptions(a,false,"",false);Need(!new Instance(a.Root).Settings.AutoBackupAfterStop&&!a.Settings.AutoBackupAfterStop,"fresh backup options + caller updated");
  var local=FeatureSmoke.Fixture(home,"7dtd","localmod");File.WriteAllText(Safe.Sub(local.Data,"fixture-world.txt"),"Synthetic world bytes");string mod=Safe.Sub(home,"modsource");Directory.CreateDirectory(mod);File.WriteAllText(Safe.Sub(mod,"ModInfo.xml"),"<xml><Name value='IndependentFixture'/><Version value='1'/></xml>");Directory.CreateDirectory(Safe.Sub(mod,"Config"));File.WriteAllText(Safe.Sub(mod,@"Config\items.xml"),"<configs/>");string imported=Mods.ImportLocal(local,mod,x=>{});Need(File.Exists(Safe.Sub(imported,@"Config\items.xml"))&&Directory.GetFiles(local.Backups,"*.zip").Length==1,"leased local mod import with prior backup does not reacquire");
  return "PASS developer regression: 6 lease-held rejections; stale ASA/native/backup edits rejected; foreign INI retained; fresh ASA/PZ/backup/native edits save; local mod import creates verified pre-copy backup. Fixtures only; no games/UI/network.";
 }
}
}