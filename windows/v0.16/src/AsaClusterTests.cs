using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
namespace Rockmen {
public static partial class AsaCluster {
 static void AssertFixture(bool ok,string name){if(!ok)throw Err("FAIL cluster: "+name);}
 static void RejectFixture(Action a,string name){try{a();}catch{return;}throw Err("FAIL cluster (unexpected acceptance): "+name);}
 static Instance FixtureProfile(string root,string id,string map,int port){
  var s=new ServerSettings{Schema=6,Id=id,Name="Карта "+id,World="WorldA",AsaMap=map,Port=port,GameKey="asa",PasswordProtected=Safe.Encrypt("123456"),AdminProtected=Safe.Encrypt("not-a-real-server-admin"),MaxPlayers=12,ArkModIds="123,456"};
  string d=Safe.Sub(Safe.Sub(root,"instances"),id);Directory.CreateDirectory(d);foreach(string n in new[]{"data","server","logs","backups"})Directory.CreateDirectory(Safe.Sub(d,n));Safe.Write(Safe.Sub(d,"instance.xml"),s);return new Instance(d);
 }
 public static string Tests(string sandboxRoot){
  string r=Safe.Sub(sandboxRoot,"cluster-fixture-"+Key().Substring(0,8));Directory.CreateDirectory(r);
  Directory.CreateDirectory(Safe.Sub(r,"instances"));File.WriteAllText(Engine.DataRootOwner(r),"ROCKMEN-ROOT-V5");
  var a=FixtureProfile(r,"mapa","TheIsland_WP",17009);
  AssertFixture(!HasLink(a)&&MapFor(a)=="TheIsland_WP"&&Tokens(a).Length==0,"standalone is untouched");
  string hash=Safe.Hash(a.Config);
  RejectFixture(()=>Create(a,"X","q?Password=x"),"inject via map");RejectFixture(()=>Create(a,"X","ScorchedEarth_WP"),"wrong configured map");
  Create(a,"Тестовый кластер","TheIsland_WP");AssertFixture(HasLink(a)&&Groups(a).Count==1&&Safe.Hash(a.Config)==hash,"create one immutable group / no edits to schema6 config");
  string[] at=Tokens(a);
  AssertFixture(at.Length==2&&at[0].StartsWith("-clusterid=")&&at[1].StartsWith("-ClusterDirOverride=")&&Directory.Exists(at[1].Substring(at[1].IndexOf('=')+1)),"actual shared directory + tokens");
  var b=AddMap(a,"ScorchedEarth_WP","Карта пустыни");
  AssertFixture(HasLink(b)&&Tokens(b).SequenceEqual(at)&&MapFor(b)=="ScorchedEarth_WP"&&b.Install!=a.Install&&b.GameDataRoot!=a.GameDataRoot,"same cluster, different maps and storage");
  AssertFixture(b.Settings.Port!=a.Settings.Port&&b.Settings.ArkModIds=="123,456"&&b.Settings.Password==a.Settings.Password&&b.Settings.Admin!=a.Settings.Admin&&!b.Installed&&b.Run==null,"new member topology/credentials/mod inheritance");
  int count=Profiles(r).Count;RejectFixture(()=>AddMap(a,"ScorchedEarth_WP","dup"),"duplicate");RejectFixture(()=>AddMap(a,"TheIsland_WP?foo","bad"),"map inject on add");AssertFixture(Profiles(r).Count==count,"failure leaves no visible profile");
  string bCfg=Safe.Sub(b.Install,@"ShooterGame\Saved\Config\WindowsServer\GameUserSettings.ini");Directory.CreateDirectory(Path.GetDirectoryName(bCfg));File.WriteAllText(bCfg,"[ServerSettings]\r\nPreventUploadDinos=True\r\n");AssertFixture(Status(a).Contains("PreventUploadDinos"),"transfer restriction visible");
  string group=Groups(a)[0].Id;var c=FixtureProfile(r,"mapc","TheCenter_WP",17019);
  Join(c,group,"TheCenter_WP");AssertFixture(Tokens(c).SequenceEqual(at)&&Members(r,group).Count==3,"join existing local cluster");
  b.Settings.ArkModIds="456,123";Safe.Write(b.Config,b.Settings);RejectFixture(()=>Tokens(a),"mod order");b.Settings.ArkModIds="123,456";Safe.Write(b.Config,b.Settings);
  var linkB=Link(b);string tmp=linkB.ManifestHash;linkB.ManifestHash=new string('a',64);Safe.Write(LinkPath(b),linkB);RejectFixture(()=>Tokens(b),"stale/mismatched owner hash");linkB.ManifestHash=tmp;Safe.Write(LinkPath(b),linkB);
  b.Settings.Port=a.Settings.Port;Safe.Write(b.Config,b.Settings);RejectFixture(()=>Tokens(a),"port collision");b.Settings.Port=17013;Safe.Write(b.Config,b.Settings);
  Safe.Write(a.RunPath,new LaunchState{Phase="Ready",Nonce="not-live"});RejectFixture(()=>AddMap(a,"Ragnarok_WP","x"),"unknown exit");Safe.Write(a.RunPath,new LaunchState{Phase="Stopped"});
  string exchange=at[1].Substring(at[1].IndexOf('=')+1);File.WriteAllText(Safe.Sub(exchange,"example-avatar.bin"),"SYNTHETIC TRANSFER ONLY");string outZip=BackupTransfers(a);AssertFixture(File.Exists(outZip)&&File.Exists(Path.Combine(Path.GetDirectoryName(outZip),"VERIFIED.txt")),"transfer ZIP read-back: exact content, same disk");
  using(var w=new AsaClusterWindow(a)){w.CreateControl();AssertFixture(w.Text.Contains("Кластер")&&w.Controls.Count>0,"real cluster form constructor");}
  return "PASS: standalone; map input; existing map; create; immutable manifest; local directory; per-map installs/worlds/ports; inherited mod order, join password and isolated admin; duplicate; blocked transfers; attaching third map; mismatched mods; tampered metadata; conflicting ports; non-idle gate; WinForms cluster dialog.";
 }
}
}