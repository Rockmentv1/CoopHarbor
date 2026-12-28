using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace Rockmen {
 internal static class DiagnosticSmoke {
  static int count;static List<string> results=new List<string>();
  static void Must(bool x,string label){if(!x)throw new IOException(label);count++;results.Add("PASS "+label);}
  static IEnumerable<Control> Walk(Control c){foreach(Control ch in c.Controls){yield return ch;foreach(Control nested in Walk(ch))yield return nested;}}
  static T Find<T>(Control c,string name) where T:Control{return Walk(c).OfType<T>().Single(x=>x.Name==name);}
  static void Offscreen(Form f){f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-32000,-32000);f.ShowInTaskbar=false;}
  internal static int Run(){
   string root=Safe.Sub(Engine.AppDir,@"v0.16\tests\diagnostics-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
   try{
    string privateValue="SteamToken=FAKE-SENSITIVE world=MySecretWorld player=MySecretPlayer 10.77.66.55 C:\\Users\\PRIVATE_NAME\\secret Password=12345678";
    var exception=new IOException(privateValue,new Exception(privateValue));string safe=DiagnosticReport.Make("fault",privateValue,privateValue,exception);
    Must(!safe.Contains("FAKE")&&!safe.Contains("PRIVATE_NAME")&&!safe.Contains("10.77")&&!safe.Contains("12345678")&&!safe.Contains("MySecret"),"allow-list does not ingest message, inner exception, paths, IP, password, world/player or tokens");
    Must(DiagnosticReport.NativeSector("EOS NoLoginTicket "+privateValue)=="host.native-eos-ticket"&&DiagnosticReport.NativeSector("WorldDictionaryException "+privateValue)=="host.native-pz-dictionary"&&DiagnosticReport.NativeSector("Fluid not found "+privateValue)=="host.native-pz-fluid","native error classifier uses fixed tokens, not raw game text");
    Must(DiagnosticReport.Validate(safe)==safe&&safe.Contains("\tunknown\tnone\tio\t"),"unknown dynamic fields collapse to fixed categories");
    Must(DiagnosticReport.Validate(safe.Replace("\tunknown\t","\t"+privateValue+"\t"))==null,"tampered row containing private content rejected");
    string dir=Safe.Sub(root,"local");var sink=new DiagnosticSink(dir);string host=DiagnosticReport.Make("exit","host.exit","asa",null,3010);
    Must(sink.WriteNow(host)&&sink.WriteNow(DiagnosticReport.Make("install-failure","install.steamcmd","7dtd",new TimeoutException(privateValue),1)),"host and install structured records");
    Must(sink.Preview().Contains("\texit\thost.exit\tasa\tnone\t-\t3010")&&sink.Preview().Contains("\tinstall-failure\tinstall.steamcmd\t7dtd\ttimeout"),"fixed event, game, HRESULT and exit code retained");
    string live=Safe.Sub(dir,"events.tsv");File.AppendAllText(live,privateValue+"\n");
    string preview=sink.Preview();Must(!preview.Contains("FAKE")&&!preview.Contains("PRIVATE_NAME"),"malformed on-disk lines filtered from preview");
    string text=Safe.Sub(root,"report.txt"),zip=Safe.Sub(root,"report.zip");DiagnosticSink.Export(text,preview+privateValue+"\r\n",false);DiagnosticSink.Export(zip,preview+privateValue+"\r\n",true);
    Must(!File.ReadAllText(text).Contains("FAKE"),"TXT export revalidates snapshot, even after tampering");
    using(var a=ZipFile.OpenRead(zip)){Must(a.Entries.Count==1&&a.Entries[0].FullName=="coopharbor-diagnostics.txt","ZIP contains only redacted text, never raw logs");using(var sr=new StreamReader(a.Entries[0].Open()))Must(sr.ReadToEnd()==File.ReadAllText(text),"TXT and ZIP content identical");}
    bool refused=false;try{DiagnosticSink.Export(text,preview,false);}catch(IOException){refused=true;}Must(refused,"export refuses overwrite of existing file");
    int n=(DiagnosticSink.Limit-32)/(Encoding.UTF8.GetByteCount(host)+2);File.WriteAllText(live,String.Concat(Enumerable.Repeat(host+"\r\n",n)),new UTF8Encoding(false));
    while(new FileInfo(live).Length+Encoding.UTF8.GetByteCount(host)+2<=DiagnosticSink.Limit)File.AppendAllText(live,host+"\r\n",new UTF8Encoding(false));
    Must(sink.WriteNow(host)&&File.Exists(Safe.Sub(dir,"events.previous.tsv"))&&new FileInfo(live).Length<=DiagnosticSink.Limit,"rotation bounded to current/previous");
    Must(sink.Preview().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries).Length<=259,"report preview capped to 256 records");
    string marker=Safe.Sub(dir,"unrelated.txt");File.WriteAllText(marker,"PRESERVE");Must(sink.Clear()&&File.Exists(marker)&&File.ReadAllText(marker)=="PRESERVE","clear removes only report files");
    string badDir=Safe.Sub(root,"not-directory");File.WriteAllText(badDir,"do not modify");var broken=new DiagnosticSink(badDir);
    Must(!broken.WriteNow(host)&&broken.Preview().Contains("unavailable")&&File.ReadAllText(badDir)=="do not modify","unwritable sink fails safely");
    var guard=new FaultBoundary(_=>{throw new IOException(privateValue);},gameKey:()=>"valheim");Must(!guard.Run("ui.help",()=>{throw exception;},true)&&guard.Run("ui.mode",()=>{},true),"reporting and journal failure do not stop independent sector");
    Must(System.Threading.SpinWait.SpinUntil(()=>DiagnosticReport.Preview().Contains("\tfault\tui.help\tvalheim\tio\t"),3000),"actual boundary asynchronously records safe game-specific failure");
    DiagnosticReport.FlushCritical("fault","ui.callback","pz",exception);Must(DiagnosticReport.Preview().Contains("\tfault\tui.callback\tpz\tio\t")&&!DiagnosticReport.Preview().Contains("FAKE"),"real central reporter records redacted event");
    using(var f=new DiagnosticWindow()){
     Offscreen(f);f.Show();Application.DoEvents();var consent=Find<CheckBox>(f,"DiagnosticConsent");
     var tx=Find<Button>(f,"DiagnosticExportText");var zp=Find<Button>(f,"DiagnosticExportZip");var issue=Find<Button>(f,"DiagnosticIssue");
     Must(!tx.Enabled&&!zp.Enabled&&!issue.Enabled,"no export/issue action before explicit review consent");
     Must(Find<RichTextBox>(f,"DiagnosticPreview").ReadOnly&&!Find<RichTextBox>(f,"DiagnosticPreview").Text.Contains("FAKE"),"real dialog preview read-only and redacted");
     consent.Checked=true;Must(tx.Enabled&&zp.Enabled&&issue.Enabled,"user consent enables export and issue navigation only");
     Find<Button>(f,"DiagnosticRefresh").PerformClick();Must(!consent.Checked&&!issue.Enabled,"refresh invalidates prior consent");f.Close();
    }
    using(var settings=new AppearanceDialog(new AppearanceSettings("Harbor","Light","List"))){
     Offscreen(settings);settings.Show();Application.DoEvents();Must(Find<Button>(settings,"OpenDiagnostics").Visible&&Find<Button>(settings,"OpenUpdates").Visible,"diagnostics and updater actual settings buttons");
     bool opened=false;Exception err=null;using(var timer=new System.Windows.Forms.Timer{Interval=80}){
      timer.Tick+=(s,e)=>{var f=Application.OpenForms.OfType<DiagnosticWindow>().FirstOrDefault();if(f!=null){timer.Stop();try{opened=Find<RichTextBox>(f,"DiagnosticPreview").ReadOnly;}catch(Exception ex){err=ex;}finally{f.Close();}}};timer.Start();Find<Button>(settings,"OpenDiagnostics").PerformClick();timer.Stop();
     }
     if(err!=null)throw err;Must(opened,"actual settings button opens diagnostic center");settings.Close();
    }
    results.Add("PASS total="+count+"; isolated Windows fixtures; no server/game/SteamCMD/network; no external send");
    File.WriteAllLines(Safe.Sub(root,"result.txt"),results.ToArray());return 0;
   }catch(Exception e){results.Add("FAIL "+e.GetType().Name+" "+e.Message);File.WriteAllLines(Safe.Sub(root,"result.txt"),results.ToArray());return 1;}
  }
 }
}
