using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
namespace Rockmen {
 internal static class FaultSmoke{
  static readonly List<string> report=new List<string>();
  static void Must(bool b,string m){if(!b)throw new IOException(m);report.Add("PASS "+m);}
  internal static int Run(){
   string r=Safe.Sub(Engine.AppDir,@"v0.16\tests\faults-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(r);
   try{
    long clock=0;int calls=0,other=0;var journal=new List<string>();var guard=new FaultBoundary(journal.Add,null,()=>clock);
    Must(!guard.Run("test.one",()=>{calls++;throw new IOException("SECRET-TEST-123");}),"failure captured");
    for(int n=0;n<40;n++)guard.Run("test.one",()=>calls++);
    Must(calls==1&&journal.Count==1&&!journal[0].Contains("SECRET"),"cooldown, bounded report, no exception contents");
    Must(guard.Run("test.two",()=>other++)&&other==1,"independent sector executes");
    clock=1000;Must(guard.Run("test.one",()=>calls++)&&calls==2&&guard.Failed.Length==0&&journal.Last().Contains("RECOVERED"),"recovery and retry");
    Must(!guard.Run("test.one",()=>{throw new IOException();},true),"explicit fault");guard.Retry();Must(guard.Run("test.one",()=>calls++),"manual retry overrides cooldown");
    var brokenJournal=new FaultBoundary(x=>{throw new IOException();});Must(!brokenJournal.Run("test.journal",()=>{throw new IOException();})&&brokenJournal.Run("test.other",()=>{}),"diagnostic sink failure isolated");
    string locked=Safe.Sub(r,"atomic.txt");File.WriteAllText(locked,"BEFORE");
    using(var f=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.Read)){bool failed=false;try{Safe.TextWrite(locked,"AFTER");}catch(IOException){failed=true;}Must(failed&&File.ReadAllText(locked)=="BEFORE"&&!Directory.GetFiles(r,".rmw-*.tmp").Any(),"locked atomic write preserves original and removes own temporary");}
    Safe.TextWrite(locked,"AFTER");Must(File.ReadAllText(locked)=="AFTER","atomic write recovers");
    var profile=FeatureSmoke.Fixture(r,"pz","fixture-pz");string original=Safe.Hash(profile.Config);
    using(var ui=new MainWindow(true)){
     ui.Show();Application.DoEvents();ui.ShowSmokeState(profile);ui.SmokeEnableLive();Application.DoEvents();
     var before=File.Exists(profile.LogPath)?File.ReadAllText(profile.LogPath):"";
     foreach(string sector in new[]{"ui.progress","backup.schedule","ui.storage","ui.navigation","ui.status","console.view"}){
      string tag="FAULT-SMOKE-"+sector;ui.SmokeFault(sector,true);File.AppendAllText(profile.LogPath,tag+"\n");ui.SmokeRefresh();Application.DoEvents();
      Must(ui.SmokeFaults().Contains(sector),"real refresh injection "+sector);
      if(sector!="console.view")Must(ui.SmokeLogControl().Text.Contains(tag),"console continues "+sector);
      ui.SmokeFault(sector,false);ui.SmokeFaultRetry();ui.SmokeRefresh();Application.DoEvents();
      Must(!ui.SmokeFaults().Contains(sector)&&ui.SmokeLogControl().Text.Contains(tag),"retry and console catch-up "+sector);
     }
     ui.SmokeFault("ui.theme",true);ui.SmokeStyle(true);Must(ui.SmokeFaults().Contains("ui.theme"),"theme failure");ui.SmokeFault("ui.theme",false);ui.SmokeFaultRetry();Must(!ui.SmokeFaults().Contains("ui.theme"),"theme retry");
     ui.SmokeFault("ui.help",true);ui.SmokeHome();Must(ui.SmokeFaults().Contains("ui.help"),"help failure cannot prevent home navigation");ui.SmokeFault("ui.help",false);ui.SmokeFaultRetry();Must(!ui.SmokeFaults().Contains("ui.help"),"help retry");
     Must(Safe.Hash(profile.Config)==original,"fixture config unchanged");
     using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Safe.Sub(r,"recovered-ui.png"),System.Drawing.Imaging.ImageFormat.Png);}
     ui.Close();
    }
    string log=Safe.Sub(Engine.AppDir,"smoke-ui-faults.log");Must(File.Exists(log)&&!File.ReadAllText(log).Contains("NEVER_LOG"),"redacted diagnostic journal");
    report.Add("PASS total="+report.Count+"; fixture only, no game/SteamCMD/network; actual host integration independently tested.");
    File.WriteAllLines(Safe.Sub(r,"result.txt"),report.ToArray());return 0;
   }catch(Exception e){report.Add("FAIL "+e);File.WriteAllLines(Safe.Sub(r,"result.txt"),report.ToArray());return 1;}
  }
 }
}
