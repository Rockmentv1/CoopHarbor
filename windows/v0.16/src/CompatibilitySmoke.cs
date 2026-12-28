using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Collections.Generic;
using System.Windows.Forms;
namespace Rockmen {
public static class CompatibilitySmoke {
 static void Write(string p,string s){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,s,new UTF8Encoding(false));}
 public static int Run(bool actual){
  string outdir=Safe.Sub(Engine.AppDir,@"v0.16\tests\"+(actual?"compat-preview-":"compat-ui-")+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(outdir);string result=Safe.Sub(outdir,"result.txt");Exception failure=null;
  try{
   Instance i;
   if(actual)throw new InvalidOperationException("Проверка допускает только синтетические данные.");
   {
    string owner=Safe.Sub(outdir,"fixture-root");Directory.CreateDirectory(owner);Write(Safe.Sub(owner,"rockmen-root.marker"),"ROCKMEN-ROOT-V4");string r=Safe.Sub(Safe.Sub(owner,"instances"),"old-demo");Directory.CreateDirectory(r);
    foreach(string folder in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(r,folder));
    Safe.Write(Safe.Sub(r,"instance.xml"),new ServerSettings{Schema=4,Id="old-demo",GameKey="valheim",Name="Старый тестовый сервер",World="DemoWorld",Port=2456,MaxPlayers=10,PasswordProtected=Safe.Encrypt("Player123"),AdminProtected=Safe.Encrypt("")});
    i=new Instance(r);Write(i.Exe,"SYNTHETIC NEVER RUN");Write(Safe.Sub(i.Install,@"steamapps\appmanifest_896660.acf"),"\"AppState\" {\"appid\" \"896660\" \"StateFlags\" \"4\" \"buildid\" \"100\" \"SizeOnDisk\" \"1\" \"InstalledDepots\" {\"1001\" {\"manifest\" \"123\"}}}");Safe.Write(i.OperationPath,new InstallState{Phase="Installed",Detail="synthetic fixture"});Safe.Write(i.RunPath,new LaunchState{Phase="Stopped",ExitCode=0});Write(Safe.Sub(i.Data,"world-fixture.txt"),"SYNTHETIC SAVE");
   }
   string rootBefore=i.Root,configBefore=Safe.Hash(i.Config),runBefore=File.Exists(i.RunPath)?Safe.Hash(i.RunPath):null;
   using(var window=new MainWindow(true))using(var timer=new System.Windows.Forms.Timer{Interval=300}){
    window.ShowSmokeState(i,false,actual);
    timer.Tick+=(o,e)=>{timer.Stop();try{
      string state=window.SmokeStartState();
      if(!state.StartsWith("True|True|",StringComparison.Ordinal)||!state.EndsWith("|"+rootBefore,StringComparison.OrdinalIgnoreCase))throw new IOException("Start visibility/enabled or same root check failed: "+state);
      if(actual&&RuntimeBridge.CanRecoverStart(i)&&!state.StartsWith("True|True|Проверить и запустить|",StringComparison.Ordinal))throw new IOException("Recovery launch button not shown");
      using(var b=new Bitmap(window.Width,window.Height)){window.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(Safe.Sub(outdir,actual?"legacy-readonly-preview.png":"legacy-start-fixture.png"),System.Drawing.Imaging.ImageFormat.Png);}
      Safe.TextWrite(result,"PASS: Start visible/enabled for installed legacy profile. Selected exact old root: "+rootBefore+"\r\n"+state+"\r\nButton not clicked; no launch/reconciliation.");
    }catch(Exception x){failure=x;}finally{window.Close();}};
    window.Shown+=(o,e)=>timer.Start();window.ShowDialog();
   }
   if(failure!=null)throw failure;if(!File.Exists(result))throw new IOException("No receipt");
   if(i.Root!=rootBefore||Safe.Hash(i.Config)!=configBefore||(File.Exists(i.RunPath)?Safe.Hash(i.RunPath):null)!=runBefore)throw new IOException("Original profile changed during preview.");
   return 0;
  }catch(Exception e){Safe.TextWrite(result,"FAIL: "+e);return 1;}
 }
}
}