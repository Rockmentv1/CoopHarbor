using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace Rockmen {
public static class SimpleUxSmoke {
 static IEnumerable<Control> Walk(Control c){foreach(Control x in c.Controls){yield return x;foreach(var n in Walk(x))yield return n;}}
 static Button Find(Form f,string t){return Walk(f).OfType<Button>().Single(x=>x.Text==t);}
 static Button Named(Form f,string t){return f.Controls.Find(t,true).OfType<Button>().Single();}
 static void Must(bool x,string tag){if(!x)throw new IOException(tag);}
 static void Capture(Form f,string path){using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(path,ImageFormat.Png);}}
 public static int Run(){string root=Safe.Sub(Engine.AppDir,@"v0.16\tests\simple-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
 try{
 var i=FeatureSmoke.Fixture(root,"asa","demo");string h=Safe.Hash(i.Config);using(var f=new MainWindow(true)){f.Show();f.ShowSmokeState(i);f.SmokeAdvanced(false);Application.DoEvents();
 Must(Find(f,"Запустить").Visible&&Find(f,"Запустить").Enabled&&Find(f,"Настройки мира").Visible,"primary actions visible");
 Must(!Find(f,"Кластер ARK").Visible&&!Find(f,"Моды · CurseForge").Visible&&!Find(f,"Параметры запуска ARK").Visible&&!Find(f,"Правила Game.ini").Visible,"advanced actions collapsed");Must(Walk(f).OfType<Label>().Any(l=>l.Text.StartsWith("Шаг 2:")),"next step");
 var cp=Named(f,"CopyPlayerPassword");Must(cp.Visible&&cp.Enabled&&cp.Font.Bold,"password copy visible and prominent");string copied=null;f.SmokePasswordCopied=p=>copied=p;cp.PerformClick();Must(copied==i.Settings.Password&&copied!=i.Settings.Admin,"only actual player password reaches injected clipboard sink");
 Must(!Walk(f).Any(c=>c.Text.Contains(i.Settings.Admin)||c.Text.Contains(i.Settings.Password)),"no password plaintext shown");
 var captured=false;f.SmokeBasicOpened=w=>{captured=w.Controls.Find("BasicEditPassword",true).Length==1&&w.Controls.Find("BasicAdvanced",true).Length==1;Capture(w,Safe.Sub(root,"basic-settings.png"));w.Close();};Find(f,"Настройки мира").PerformClick();Must(captured,"actual simple settings button opens basic dialog");
 Capture(f,Safe.Sub(root,"01-first-view.png"));
 Named(f,"ViewMode").PerformClick();Application.DoEvents();Must(Find(f,"Параметры запуска ARK").Visible&&Find(f,"Правила Game.ini").Visible&&Find(f,"Кластер ARK").Visible&&Find(f,"Настройки INI · Pro").Visible,"advanced mode reveals actual detailed functions");Capture(f,Safe.Sub(root,"02-advanced.png"));Named(f,"ViewMode").PerformClick();Application.DoEvents();Must(!Find(f,"Правила Game.ini").Visible&&Find(f,"Запустить").Visible&&Find(f,"Настройки мира").Visible,"easy return");
 var pz=FeatureSmoke.Fixture(root,"pz","pz-public");var ini=Mods.PzIni(pz);Directory.CreateDirectory(Path.GetDirectoryName(ini));File.WriteAllText(ini,"Public=true\r\nPassword=fixture\r\n");Must(!PlayerPasswordAccess.MayOffer(pz)&&PlayerPasswordAccess.Read(pz)==null,"public PZ denied");
 f.ShowSmokeState(pz);f.SmokeAdvanced(false);Application.DoEvents();Must(!Named(f,"CopyPlayerPassword").Enabled,"public profile password control disabled");File.WriteAllText(ini,"Public=false\r\nPassword=fixture\r\n");Must(PlayerPasswordAccess.MayOffer(pz),"private PZ allowed");File.WriteAllText(ini,"Public=false\r\nPublic=true\r\n");Must(!PlayerPasswordAccess.MayOffer(pz),"ambiguous public setting denied");
 var seven=FeatureSmoke.Fixture(root,"7dtd","seven-public");File.WriteAllText(seven.PrivateXml,"<ServerSettings><property name=\"ServerVisibility\" value=\"1\"/></ServerSettings>");Must(!PlayerPasswordAccess.MayOffer(seven),"public 7DTD denied");File.WriteAllText(seven.PrivateXml,"<ServerSettings><property name=\"ServerVisibility\" value=\"0\"/></ServerSettings>");Must(PlayerPasswordAccess.MayOffer(seven),"private 7DTD allowed");
 var latest=FeatureSmoke.Fixture(root,"valheim","latest");latest.Settings.PasswordProtected=Safe.Encrypt("PlayerNew777");Safe.Write(latest.Config,latest.Settings);var stale=new Instance(latest.Root);latest.Settings.PasswordProtected=Safe.Encrypt("PlayerFresh777");Safe.Write(latest.Config,latest.Settings);Must(PlayerPasswordAccess.Read(stale)=="PlayerFresh777","click rereads current encrypted profile");
 var legacy=FeatureSmoke.Fixture(root,"valheim","legacy");legacy.Settings.Schema=4;Safe.Write(legacy.Config,legacy.Settings);Must(!PlayerPasswordAccess.MayOffer(new Instance(legacy.Root)),"legacy ownership unknown denied");
 var other=new ServerSettings{Schema=5,Id="newdemo",GameKey="valheim",Name="Новый тест",World="NewWorld",Port=29456,MaxPlayers=10,PasswordProtected=Safe.Encrypt("Player123")};string d=Safe.Sub(root,"newdemo");foreach(string x in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(d,x));Safe.Write(Safe.Sub(d,"instance.xml"),other);var blank=new Instance(d);f.ShowSmokeState(blank);f.SmokeAdvanced(false);Application.DoEvents();Must(Find(f,"Скачать и установить").Visible&&Find(f,"Скачать и установить").Enabled&&Walk(f).OfType<Label>().Any(l=>l.Text.StartsWith("Шаг 1:")),"new server step");Capture(f,Safe.Sub(root,"03-new-world.png"));f.SmokeHome();Application.DoEvents();Must(!Named(f,"CopyPlayerPassword").Enabled,"no profile password unavailable");f.Close();}
 Must(Safe.Hash(i.Config)==h,"real UI navigation changes no profile");File.WriteAllText(Safe.Sub(root,"result.txt"),"PASS: basic/advanced actual toolbar and dialog, password button synthetic clipboard sink, current encrypted profile only, no admin/visible secret, public and unknown profiles denied, no real clipboard or servers touched.");return 0;
 }catch(Exception e){File.WriteAllText(Safe.Sub(root,"result.txt"),"FAIL: "+e);return 1;}}
}
}
