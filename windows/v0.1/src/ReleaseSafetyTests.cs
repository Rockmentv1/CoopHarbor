using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace Rockmen {
public static class ReleaseSafetyTests{
 static void Require(bool x,string tag){if(!x)throw new IOException(tag);}
 static void Reject(Action a){bool no=false;try{a();}catch{no=true;}Require(no,"expected failure wasn't seen");}
 public static string Run(string root){
  string baseDir=Safe.Sub(root,"path-"+Guid.NewGuid().ToString("N").Substring(0,8)),deep=baseDir;while(deep.Length<145)deep=Path.Combine(deep,new String('x',18));Directory.CreateDirectory(deep);
  bool oversized=false;try{Safe.PlanPath(deep,new String('z',180));}catch(IOException e){oversized=e.Message.Contains("Слишком длинный путь");}Require(oversized,"explicit preflight for unsupported path >305");
  string f=Safe.Sub(deep,"proof.xml");Safe.Write(f,new EditTransaction{Pending=true,Kind="long path"});Require(Safe.Read<EditTransaction>(f).Pending&&f.Length>=145,"near-boundary path read/write");
  Reject(()=>Safe.Sub(deep,@"..\escape"));Reject(()=>Safe.Sub(deep,@"CON"));Reject(()=>Safe.Sub(deep,@"\\?\C:\Windows"));
  var a=FeatureSmoke.Fixture(deep,"valheim","source");var b=FeatureSmoke.Fixture(deep,"valheim","target");
  string source=Safe.Sub(a.Data,@"worlds_local\demo.db");Directory.CreateDirectory(Path.GetDirectoryName(source));File.WriteAllText(source,"synthetic saved state");File.WriteAllText(Safe.Sub(a.Data,@"worlds_local\demo.fwl"),"synthetic meta");string zip=Backup.Make(a,x=>{});Backup.RestoreZip(b,zip,x=>{});
  Require(Safe.Hash(source)==Safe.Hash(Safe.Sub(b.Data,@"worlds_local\demo.db")),"deep backup/readback/restore");
  string owned=Safe.Sub(root,"inst-"+Guid.NewGuid().ToString("N").Substring(0,7)),profiles=Safe.Sub(owned,"instances");Directory.CreateDirectory(profiles);File.WriteAllText(Engine.DataRootOwner(owned),"ROCKMEN-ROOT-V5");
  var i=FeatureSmoke.Fixture(profiles,"valheim","complete");string oldOp=Safe.Hash(i.OperationPath);string cfg=Safe.Hash(i.Config);Directory.CreateDirectory(Safe.Sub(owned,"tools"));
  Engine.InstallGame(owned,i,InstallMode.Install,x=>{});Require(Safe.Hash(i.OperationPath)==oldOp&&Safe.Hash(i.Config)==cfg&&!Directory.Exists(Safe.Sub(owned,@"tools\steamcmd"))&&!Directory.EnumerateFiles(i.Backups).Any(),"idempotent complete install no bootstrap/backups or metadata mutation");
  string mf=Safe.Sub(i.Install,@"steamapps\appmanifest_896660.acf");string orig=File.ReadAllText(mf);File.WriteAllText(mf,orig.Replace("\"buildid\" \"123\"","\"buildid\" \"invalid\""));Require(!SteamReceipt.Check(i.Install,i.Settings.Game).Complete,"invalid build rejected");File.WriteAllText(mf,orig.Replace("\"buildid\" \"123\"","\"buildid\" \"123\" \"TargetBuildID\" \"invalid\""));Require(!SteamReceipt.Check(i.Install,i.Settings.Game).Complete,"malformed target rejected");File.WriteAllText(mf,orig);
  var ark=FeatureSmoke.Fixture(profiles,"asa","ark");var t=RuntimeBridge.PrepareCore(ark,System.Reflection.Assembly.GetExecutingAssembly().Location,()=>{},true);RuntimeBridge.AcceptCore(ark,ark.Run,t.Nonce,t.HostPath,true);string ini=NativeIni.PathFor(ark,"Game.ini");Directory.CreateDirectory(Path.GetDirectoryName(ini));File.WriteAllText(ini,"[Test]\r\nFuture=1");Reject(()=>RuntimeBridge.AcceptCore(ark,ark.Run,t.Nonce,t.HostPath,true));
  var pz=FeatureSmoke.Fixture(profiles,"pz","pzguard");PzFixtureVersion.Install41(pz.Install);string pin=Mods.PzIni(pz);Directory.CreateDirectory(Path.GetDirectoryName(pin));File.WriteAllText(pin,"WorkshopItems=1\r\nMods=A\r\nMap=Muldraugh, KY\r\nFuture=keep\r\n");string world=Safe.Sub(pz.Data,@"Saves\Multiplayer\DemoWorld\map.bin");Directory.CreateDirectory(Path.GetDirectoryName(world));File.WriteAllText(world,"synthetic old world");pz.Settings.PzModsConfigured=true;pz.Settings.PzWorkshopItems="2";pz.Settings.PzModIds="B";Safe.Write(pz.Config,pz.Settings);Reject(()=>PzWorkshopPlan.Prepare(pz,new Dictionary<string,string>()));string pzh=Safe.Hash(pz.Config),iniHash=Safe.Hash(pin);var modPlan=new PzModPlanRecord{Version="41.78.16",Workshop="2",Mods="B",Map="Muldraugh, KY"};
  Reject(()=>PzWorkshopPlan.Save(pz,new PzIniDoc(pin),modPlan));Require(Safe.Hash(pin)==iniHash&&Safe.Hash(pz.Config)==pzh&&!Directory.EnumerateFiles(pz.Backups).Any(),"existing PZ world mod edit requires explicit consent");
  PzWorkshopPlan.Save(pz,new PzIniDoc(pin),modPlan,true);var changed=new Instance(pz.Root);Require(changed.Settings.Schema==7&&File.ReadAllText(pin).Contains("Mods=B")&&File.ReadAllText(pin).Contains("Future=keep")&&Directory.GetFiles(pz.Backups,"*.zip").Any()&&Directory.GetFiles(Safe.Sub(pz.Root,"config-history")).Any(x=>Safe.Hash(x)==pzh),"PZ approved backup, upgrade and preservation");
  return "PASS: near-boundary isolated path write and full verified ZIP restore; >305-char path preflight explicit refusal, traversal/device still denied; complete install no-op, invalid BuildIDs rejected, native INI mutation invalidates launch ticket.";
 }
}
}