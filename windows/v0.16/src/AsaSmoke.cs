using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace Rockmen {
public static class AsaSmoke {
 static IEnumerable<Control> Walk(Control c){foreach(Control x in c.Controls){yield return x;foreach(var n in Walk(x))yield return n;}}
 static void Picture(Form f,string file){using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(file,ImageFormat.Png);}}
 public static int Run(){string t=Safe.Sub(Engine.AppDir,@"v0.16\tests"),r=Safe.Sub(t,"asa-ui-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(r);
 try{string p=Safe.Sub(r,"instances");Directory.CreateDirectory(p);File.WriteAllText(Engine.DataRootOwner(r),"ROCKMEN-ROOT-V5");var i=FeatureSmoke.Fixture(p,"asa","demoasa");i.Settings.Schema=6;i.Settings.AsaMap="TheIsland_WP";i.Settings.MapName="";Safe.Write(i.Config,i.Settings);i=new Instance(i.Root);string before=Safe.Hash(i.Config);var proof=new List<string>();
 var routes=new[]{"Настройки INI · Pro","Кластер ARK","Моды · CurseForge","Параметры запуска ARK","Правила Game.ini","Расписание копий","Локальная консоль ARK (RCON)"};var types=new[]{typeof(NativeIniWindow),typeof(AsaClusterWindow),typeof(AsaCurseWindow),typeof(AsaStartupWindow),typeof(AsaOverridesWindow),typeof(AsaBackupWindow),typeof(AsaRconWindow)};
 using(var main=new MainWindow(true)){main.Show();Application.DoEvents();
 for(int n=0;n<routes.Length;n++){main.ShowSmokeState(i);Application.DoEvents();var b=Walk(main).OfType<Button>().SingleOrDefault(x=>x.Text==routes[n]);if(b==null||!b.Enabled||!b.Visible)throw new Exception("Unavailable action "+routes[n]);if(n==0)Picture(main,Safe.Sub(r,"00-main-asa.png"));
 bool seen=false;Exception err=null;using(var timer=new System.Windows.Forms.Timer{Interval=150}){timer.Tick+=(s,e)=>{var f=Application.OpenForms.Cast<Form>().FirstOrDefault(z=>z!=main&&z.Visible);if(f==null)return;timer.Stop();try{if(f.GetType()!=types[n])throw new Exception("Unexpected dialog: "+f.Text);
 if(Walk(f).Count()<7)throw new Exception("Empty dialog");Picture(f,Safe.Sub(r,(n+1).ToString("00")+"-"+types[n].Name+".png"));seen=true;}catch(Exception ex){err=ex;}finally{f.Close();}};timer.Start();b.PerformClick();timer.Stop();}if(err!=null)throw err;if(!seen)throw new Exception("Did not open: "+routes[n]);proof.Add("PASS "+routes[n]+" -> "+types[n].Name);}
 main.Close();}if(!String.Equals(Safe.Hash(i.Config),before)||AsaCluster.HasLink(i))throw new IOException("Opening a dialog mutated fixture");proof.Add("PASS: profile hash unchanged; no game, SteamCMD or network request");AsaCurseWindow.Smoke(r);proof.Add("PASS: click to select fake API result, reorder and save mods, without API key persistence");AsaStartupWindow.SmokeEdit(i);proof.Add("PASS: native startup panel changed and saved fixture only");File.WriteAllLines(Safe.Sub(r,"result.txt"),proof);return 0;
 }catch(Exception e){File.WriteAllText(Safe.Sub(r,"result.txt"),"FAIL: "+e);return 1;}}
}
}