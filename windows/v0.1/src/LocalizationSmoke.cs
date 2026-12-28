using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace Rockmen {
 internal static class LocalizationSmoke {
  static int checks;
  static void Require(bool good,string message){checks++;if(!good)throw new IOException(message);}
  static IEnumerable<Control> Walk(Control c){foreach(Control x in c.Controls){yield return x;foreach(var n in Walk(x))yield return n;}}
  static void Prepare(Form f){f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-32000,-32000);f.ShowInTaskbar=false;f.Show();Application.DoEvents();}
  static void Capture(Form f,string path){using(var img=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(img,new Rectangle(0,0,img.Width,img.Height));img.Save(path,ImageFormat.Png);}}
  internal static int Run() {
   string root=Safe.Sub(Engine.AppDir,@"v0.1\tests\localization-"+Guid.NewGuid().ToString("N").Substring(0,8));
   Directory.CreateDirectory(root);
   string marker=Path.Combine(root,"world.keep");File.WriteAllText(marker,"preserve");
   VisualLibrary.NeutralSmoke=true;
   var report=new StringBuilder();string receipt=Safe.Sub(root,"result.txt");
   try {
    Require(L.InvalidRows==0,"Malformed translation resource row");
    Require(L.Count>=100,"Insufficient translation resource entries");
    var i=FeatureSmoke.Fixture(root,"asa","locale-fixture");
    i.Settings.Name="Моды";Safe.Write(i.Config,i.Settings);i=new Instance(i.Root);string hash=Safe.Hash(i.Config);
    foreach(string lang in L.Codes) {
     L.Use(lang);
     Require(L.T("Выберите язык")!="","language chooser text");
     if(lang!="ru")Require(L.T("Выберите язык")!="Выберите язык","chooser untranslated "+lang);
     L.Save(root,lang,true);Require(L.Read(root)==lang,"language preference roundtrip "+lang);
     Require(!L.Save(root,L.Codes[(Array.IndexOf(L.Codes,lang)+1)%L.Codes.Length],false)&&L.Read(root)==lang,"repair overwrote preference "+lang);
     using(var select=new LanguageDialog(lang)){Require(select.SelectedCode==lang,"language chooser selected wrong value "+lang);Prepare(select);Capture(select,Safe.Sub(root,lang+"-language.png"));select.Close();}
     using(var f=new MainWindow(true)) {
      Prepare(f);Require(f.Controls.Find("NewServer",true).Single().Text==L.T("+  Новый сервер"),"main new server caption "+lang);
      Require(f.RightToLeftLayout==(lang=="ar"),"rtl main form "+lang);
      f.ShowSmokeState(i,false,true);f.SmokeAdvanced(false);Application.DoEvents();
      Require(f.Controls.Find("ProfileHeader",true).Single().Text=="Моды","user world name translated "+lang);
      var cp=f.Controls.Find("CopyPlayerPassword",true).OfType<Button>().Single();Require(cp.Text==L.T("Скопировать пароль"),"copy password caption "+lang);
      string copied=null;f.SmokePasswordCopied=p=>copied=p;cp.PerformClick();Require(copied==i.Settings.Password,"copied password changed "+lang);
      Capture(f,Safe.Sub(root,lang+"-main.png"));
      f.Close();
     }
     using(var wizard=new Wizard(null,"valheim",()=>TimeSpan.Zero)){
      Prepare(wizard);
      Require(Walk(wizard).OfType<Button>().Any(b=>b.Text==L.T("Создать сервер")),"wizard button "+lang);
      Require(Walk(wizard).OfType<TextBox>().Any(b=>b.Text=="MyWorld"),"wizard profile text altered "+lang);
      if(lang=="ar")Require(Walk(wizard).OfType<TextBox>().All(b=>b.RightToLeft!=RightToLeft.Yes),"rtl editable text "+lang);
      Capture(wizard,Safe.Sub(root,lang+"-wizard.png"));wizard.Close();
     }
     using(var d=new AppearanceDialog(new AppearanceSettings("Harbor","Light","List"))){
      Prepare(d);Require(d.LanguageChoice==lang,"settings selected code "+lang);
      Capture(d,Safe.Sub(root,lang+"-settings.png"));d.Close();
     }
     Require(Safe.Hash(i.Config)==hash,"profile was changed "+lang);
     report.AppendLine("PASS "+lang+" : chooser, main window, wizard, settings, preference and clipboard sink.");
    }
    File.WriteAllText(Path.Combine(root,L.FileName),"invalid-user-preference");
    Require(L.Read(root)==null,"invalid pref accepted");
    bool preserved=false;try{L.Save(root,"en",true);}catch(IOException){preserved=true;}
    Require(preserved&&File.ReadAllText(Path.Combine(root,L.FileName))=="invalid-user-preference","invalid preference was changed");
    Require(File.ReadAllText(marker)=="preserve","unrelated data changed");
    report.AppendLine("PASS "+checks+" checks; "+L.Count+" localized keys. Raw logs and native config keys unchanged; no games installed or launched.");
    File.WriteAllText(receipt,report.ToString());return 0;
   } catch(Exception e){report.AppendLine("FAIL "+checks+": "+e);File.WriteAllText(receipt,report.ToString());return 1;}
   finally{L.Use("ru");}
  }
 }
}
