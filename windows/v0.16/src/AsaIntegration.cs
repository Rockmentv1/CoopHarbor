using System;
using System.IO;
using System.Linq;
namespace Rockmen {
public static class AsaIntegration {
 public static void Tests(string sandbox){string home=Safe.Sub(sandbox,"pair-"+Guid.NewGuid().ToString("N").Substring(0,9)),instances=Safe.Sub(home,"instances");Directory.CreateDirectory(instances);File.WriteAllText(Engine.DataRootOwner(home),"ROCKMEN-ROOT-V5");
 var a=FeatureSmoke.Fixture(instances,"asa","testa");a.Settings.AsaMap="TheIsland_WP";a.Settings.ArkModIds="12345,45678";Safe.Write(a.Config,a.Settings);string orig=Safe.Hash(a.Config);
 AsaCluster.Create(a,"Две тестовые карты","TheIsland_WP");a=new Instance(a.Root);
 if(a.Settings.Schema!=6||!Directory.GetFiles(Safe.Sub(a.Root,"config-history"),"instance-before-schema6-*.xml").Any(x=>Safe.Hash(x)==orig))throw new Exception("old profile not safeguarded");
 var b=AsaCluster.AddMap(a,"ScorchedEarth_WP","Пустыня");
 Action<string,string> put=(p,v)=>{Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,v);};
 put(b.Exe,"SYNTHETIC NEVER RUN");string mf=@"steamapps\appmanifest_"+a.Settings.Game.AppId+".acf";put(Safe.Sub(b.Install,mf),File.ReadAllText(Safe.Sub(a.Install,mf)));Safe.Write(b.OperationPath,new InstallState{Phase="Installed"});
 string[] at=AsaPlan.Tokens(a),bt=AsaPlan.Tokens(b);string share=at.Single(x=>x.StartsWith("-ClusterDirOverride="));if(!bt.Contains(share)||!bt.Contains(at.Single(x=>x.StartsWith("-clusterid=")))||!bt.Contains("-mods=12345,45678")||at[0]!="TheIsland_WP"||bt[0]!="ScorchedEarth_WP"||b.Settings.Port==a.Settings.Port||a.GameDataRoot==b.GameDataRoot)throw new Exception("paired launch topology");
 var sa=Adapters.Prepare(a);var sb=Adapters.Prepare(b);if(sa.FileName!=a.Exe||sb.FileName!=b.Exe||sa.Arguments!=Safe.Args(at)||sb.Arguments!=Safe.Args(bt)||sa.Arguments.Contains(a.Settings.Admin))throw new Exception("adapter discarded plan/exposed admin password");
 var t=RuntimeBridge.PrepareCore(a,System.Reflection.Assembly.GetExecutingAssembly().Location,()=>{},true);var s=a.Run;RuntimeBridge.AcceptCore(a,s,t.Nonce,t.HostPath,true);if(String.IsNullOrEmpty(t.AsaArgsHash))throw new Exception("unpinned cluster args");
 string manifestB=Safe.Sub(b.Install,mf);put(manifestB,File.ReadAllText(manifestB).Replace("\"123\"","\"321\""));bool refused=false;try{RuntimeBridge.AcceptCore(a,s,t.Nonce,t.HostPath,true);}catch(InvalidOperationException){refused=true;}if(!refused)throw new Exception("second map build drift ignored");
 }
}
}