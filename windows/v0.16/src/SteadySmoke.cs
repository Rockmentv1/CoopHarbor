using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
namespace Rockmen {
public static class SteadySmoke {
 static void Assert(bool b,string m){if(!b)throw new IOException(m);}
 static void Write(string p,string s){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,s,new UTF8Encoding(false));}
 public static int Run(){
  string output=Safe.Sub(Engine.AppDir,@"v0.16\tests\steady-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(output);string receipt=Safe.Sub(output,"result.txt");Exception error=null;
  try{
   string r=Safe.Sub(output,"fixture-valheim");Directory.CreateDirectory(r);
   foreach(string n in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(r,n));
   Safe.Write(Safe.Sub(r,"instance.xml"),new ServerSettings{Id="fixture-valheim",GameKey="valheim",Name="Steady fixture",World="DemoWorld",PasswordProtected=Safe.Encrypt("Player123"),AdminProtected=Safe.Encrypt(""),Port=2456,MaxPlayers=10});
   var i=new Instance(r);Write(i.Exe,"SYNTHETIC NEVER RUN");Safe.Write(i.OperationPath,new InstallState{Phase="Installed",Detail="synthetic fixture"});
   Write(Safe.Sub(i.Install,@"steamapps\appmanifest_896660.acf"),"\"AppState\" {\"appid\" \"896660\" \"StateFlags\" \"4\" \"buildid\" \"100\" \"SizeOnDisk\" \"1\" \"InstalledDepots\" {\"1001\" {\"manifest\" \"123\"}}}");
   Write(i.LogPath,String.Join("\r\n",Enumerable.Range(0,120).Select(n=>"Fixture line "+n+" · stable console"))+"\r\n");
   using(var window=new MainWindow(true))using(var t=new System.Windows.Forms.Timer{Interval=200}){
    window.ShowSmokeState(i,false,false);
    t.Tick+=(o,e)=>{
     t.Stop();try{
      var log=window.SmokeLogControl();
      var a=window.SteadySnapshot();for(int n=0;n<12;n++)window.SmokeRefresh();var b=window.SteadySnapshot();Assert(a.SequenceEqual(b),"unchanged ticks changed controls, log, list or theme: "+String.Join(",",a)+" -> "+String.Join(",",b));
      var probe=new FileTailCursor(i.LogPath);probe.Read();string prefix=log.Text;File.AppendAllText(i.LogPath,"paused-new-line\r\n",new UTF8Encoding(false));string tailResult=probe.Read();Assert(tailResult=="paused-new-line\r\n","direct file tail missing bytes: ["+tailResult.Replace("\r","<CR>").Replace("\n","<LF>")+"]");window.SmokeRefresh();Assert(log.Text==prefix,"default paused log unexpectedly changed");
      window.SmokeEnableLive();Assert(log.Text.StartsWith(prefix)&&log.Text.Contains("paused-new-line"),"incremental append after opt-in: old="+prefix.Length+" new="+log.TextLength+" has="+log.Text.Contains("paused-new-line")+" prefix="+log.Text.StartsWith(prefix)+" end="+log.Text.Substring(Math.Max(0,log.TextLength-350)));Assert(window.SteadySnapshot()[2]==a[2],"full RichTextBox replacement during live append");
      log.Select(5,9);log.ScrollToCaret();string selection=log.SelectedText;int selectionStart=log.SelectionStart;Point before=StableRichEdit.ScrollPoint(log);string saved=log.Text;
      File.AppendAllText(i.LogPath,"incremental-new-line\r\n",new UTF8Encoding(false));window.SmokeRefresh();Assert(log.Text.StartsWith(saved)&&log.Text.Contains("incremental-new-line"),"incremental log lost prior content");Assert(log.SelectionStart==selectionStart&&log.SelectedText==selection,"selection moved");Point after=StableRichEdit.ScrollPoint(log);Assert(before==after,"viewport moved: "+before+" -> "+after);
      Assert(window.SteadySnapshot()[2]==a[2],"full RichTextBox replacement on tick");
      var c=window.SteadySnapshot();for(int n=0;n<8;n++)window.SmokeRefresh();Assert(c.SequenceEqual(window.SteadySnapshot()),"unchanged ticks after append mutated UI");
      using(var bitmap=new Bitmap(window.Width,window.Height)){window.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(Safe.Sub(output,"steady-neutral.png"),System.Drawing.Imaging.ImageFormat.Png);}
      Safe.TextWrite(receipt,"PASS: 20 unchanged ticks with zero property/log/reset/list/theme changes; default paused log unchanged; opt-in incremental append preserved prefix, selection, scroll; no full RichTextBox replacement; no game processes.");
     }catch(Exception ex){error=ex;}finally{window.Close();}
    };
    window.Shown+=(o,e)=>t.Start();window.ShowDialog();
   }
   if(error!=null)throw error;
   if(!File.Exists(receipt))throw new IOException("No receipt");
   return 0;
  }catch(Exception ex){Safe.TextWrite(receipt,"FAIL: "+ex);return 1;}
 }
}
}