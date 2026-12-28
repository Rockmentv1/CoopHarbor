using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Rockmen {
 internal static class HelpSmoke {
  static int count;static List<string> report=new List<string>();
  static void Must(bool b,string label){if(!b)throw new IOException(label);count++;report.Add("PASS "+label);}
  static void Capture(Form f,string file){Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(file,System.Drawing.Imaging.ImageFormat.Png);}}
  static void Offscreen(Form f){f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-32000,-32000);f.ShowInTaskbar=false;}
  [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int x1,int y1,int x2,int y2);
  [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
  [DllImport("gdi32.dll")]static extern bool PtInRegion(IntPtr h,int x,int y);
  [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr window,IntPtr region);
  static void SpotlightTests(){
   Must(HelpSpotlight.ArrowShift(0,true)==10&&HelpSpotlight.ArrowShift(125,true)<10&&HelpSpotlight.ArrowShift(250,true)==0&&HelpSpotlight.ArrowShift(10000,true)==0,"one easing transition then static");
   Must(HelpSpotlight.ArrowShift(0,false)==0&&HelpSpotlight.ArrowShift(125,false)==0,"reduced motion always static");
   var canvas=new Rectangle(50,100,900,650);
   var a=HelpSpotlight.Relative(new Rectangle(130,160,100,40),canvas);
   var b=HelpSpotlight.Relative(new Rectangle(700,690,300,75),canvas);
   Must(a==new Rectangle(80,60,100,40),"screen coordinates map to owner client");
   Must(b==new Rectangle(650,590,250,60),"partially clipped guide hole");
   Must(HelpSpotlight.Relative(new Rectangle(0,0,20,20),canvas).IsEmpty,"invisible target fails open");
   using(var region=HelpSpotlight.MakeRegion(canvas.Size,a,b)){
    Must(!region.IsVisible(90,70)&&!region.IsVisible(700,610),"native region holes leave target and guide available");
    Must(region.IsVisible(20,20)&&region.IsVisible(250,220),"only non-highlighted owner area dimmed");
    Must(!region.IsVisible(910,20)&&!region.IsVisible(-1,20),"overlay never extends past client");
   }
   using(var hiddenOverlay=new Form{FormBorderStyle=FormBorderStyle.None,Size=canvas.Size,ShowInTaskbar=false}){
    Offscreen(hiddenOverlay);var handle=hiddenOverlay.Handle;
    hiddenOverlay.Region=HelpSpotlight.MakeRegion(canvas.Size,a,b);
    IntPtr native=CreateRectRgn(0,0,0,0);
    try{Must(native!=IntPtr.Zero&&GetWindowRgn(handle,native)>1,"Windows HWND has real hit-test region");
     Must(!PtInRegion(native,90,70)&&!PtInRegion(native,700,610)&&PtInRegion(native,20,20),"native HWND region excludes both actual click holes");}
    finally{if(native!=IntPtr.Zero)DeleteObject(native);}
   }
   using(var f=new Form{Size=new Size(500,400)})using(var unrelated=new Button()){
    Offscreen(f);var pane=new Panel{Location=new Point(30,40),Size=new Size(160,120)};
    var action=new Button{Location=new Point(110,40),Size=new Size(100,30),Text="Test action"};pane.Controls.Add(action);f.Controls.Add(pane);
    f.Show();Application.DoEvents();
    Rectangle exposed=HelpSpotlight.Exposed(action,f);
    Must(exposed.Width==50&&exposed.Height==30,"visible control clipped by scroll/parent boundary");
    Must(HelpSpotlight.Exposed(unrelated,f).IsEmpty,"foreign/unparented control excluded");
    pane.Visible=false;Must(HelpSpotlight.Exposed(action,f).IsEmpty,"hidden target fallback");
   }
  }
  static IEnumerable<Control> Descendants(Control c){foreach(Control child in c.Controls){yield return child;foreach(Control nested in Descendants(child))yield return nested;}}
  static Button VisibleButton(Control root,string name){return Descendants(root).OfType<Button>().SingleOrDefault(b=>b.Name==name&&b.Visible);}
  static void ClickNamed(Control root,string name){var b=VisibleButton(root,name);Must(b!=null&&b.Enabled,"actual enabled visible button "+name);b.PerformClick();Application.DoEvents();}
  static string ReadGuide(Form f,HelpGuide h,string context){
   var text=new List<string>();int guard=0;
   while(h.Mode=="guide"&&guard++<30){
    Must(h.Target!=null&&h.Target.Visible,"guide step has actual visible control "+context+" "+h.StepTitle);GeometryAt720(f,h,context+" "+h.StepTitle);text.Add(h.StepTitle+" "+h.StepBody);
    ClickNamed(h,"HelpNext");
   }
   Must(guard<30&&h.Mode=="closed","guide completed using actual next buttons "+context);
   return String.Join(" ",text);
  }
  static bool Has(string text,string fragment){return text.IndexOf(fragment,StringComparison.OrdinalIgnoreCase)>=0;}
  static void SelectedGameTests(string root){
   using(var f=new MainWindow(true)){
    f.Size=new Size(1280,720);f.Show();Application.DoEvents();var h=f.SmokeHelp;
    foreach(var key in new[]{"valheim","asa","7dtd","pz"}){
     string name=Game.By(key).Name;f.SmokeSelectHeader(key);Application.DoEvents();
     Must(h.Mode=="closed","select empty game has no unsolicited guide "+key);
     Must(VisibleButton(f,"GameHelp")!=null&&Has(VisibleButton(f,"GameHelp").Text+" "+VisibleButton(f,"GameHelp").AccessibleName,name),"game-tab help entry carries selected game "+key);
     ClickNamed(f,"GameHelp");Must(h.Mode=="guide"&&h.Target!=null&&h.Target.Name=="NewServer"&&Has(h.StepBody,name),"empty selected game starts on actual New Server target "+key);
     GeometryAt720(f,h,"empty selected "+key);
     string wizardText=null;Exception failure=null;bool entered=false;
     f.SmokeWizardOpened=w=>{try{
      entered=true;w.Size=new Size(760,720);Must(w.SmokeWizardGame==key,"real New Server click passes selected game to wizard "+key);
      var wh=w.SmokeHelp;Application.DoEvents();Must(wh.Mode=="guide"&&wh.Target!=null&&Has(wh.StepBody,name),"active contextual guide handoff into real wizard "+key);
      wizardText=ReadGuide(w,wh,"wizard handoff "+key);Must(Has(wizardText,name)&&Has(wizardText,"Создать сервер")&&Has(wizardText,"Пароль")&&Has(wizardText,"Порт"),"wizard describes actual game-specific controls "+key);
     }catch(Exception e){failure=e;}finally{w.Close();}};
     ClickNamed(f,"NewServer");f.SmokeWizardOpened=null;
     if(failure!=null)throw new IOException("wizard handoff "+key,failure);
     Must(entered&&wizardText!=null&&h.Mode=="closed","real wizard closed without data commit "+key);
     ClickNamed(f,"GameHelp");string empty=ReadGuide(f,h,"empty "+key);
     string combined=empty+" "+wizardText;
     Must(Has(combined,name)&&Has(combined,"созда")&&Has(combined,"настройк"),"selected game guide describes creation and settings "+key);
     Must(Has(combined,"прост")&&Has(combined,"расшир"),"selected game guide describes simple and advanced modes "+key);
     string unique=key=="valheim"?"Мир Valheim":key=="asa"?"кластер":key=="7dtd"?"GameName":"Host";Must(Has(combined,unique),"selected game guide covers unique native concept "+key+" "+unique);
    }
    foreach(var key in new[]{"valheim","asa","7dtd","pz"}){
     var x=FeatureSmoke.Fixture(root,key,"selected-help-"+key);string hash=Safe.Hash(x.Config);f.ShowSmokeState(x);f.SmokeAdvanced(false);Application.DoEvents();
     ClickNamed(f,"GameHelp");string basic=ReadGuide(f,h,"profile simple "+key);
     Must(Has(basic,Game.By(key).Name)&&Has(basic,"настройк")&&Has(basic,"подключ"),"existing profile simple guide game/settings/join "+key);
     var previousMode=VisibleButton(f,"ViewMode").Text;ClickNamed(f,"ViewMode");Must(VisibleButton(f,"ViewMode").Text!=previousMode,"actual mode toggle changes displayed state "+key);ClickNamed(f,"GameHelp");string pro=ReadGuide(f,h,"profile advanced "+key);
     Must(Has(pro,Game.By(key).Name)&&Has(pro,"настройк")&&Has(pro,"подключ"),"advanced profile guide game/settings/join "+key);
     Must(Has(basic+" "+pro,"прост")&&Has(basic+" "+pro,"расшир"),"profile guide explains both mode roles "+key);
     Must(Safe.Hash(x.Config)==hash,"view mode/guide did not mutate profile "+key);
    }
    f.Close();
   }
  }
  static void GeometryAt720(Form form,HelpGuide guide,string description){
   Application.DoEvents();
   var exposed=HelpSpotlight.Exposed(guide,form);
   Must(!exposed.IsEmpty,"720 guide visible "+description);
   foreach(var c in Descendants(guide).Where(c=>c.Visible&&c is Button)){
    var r=HelpSpotlight.Exposed(c,form);
    Must(r.Size==c.ClientSize,"720 navigation fully clickable "+description+" "+c.Text+" visible="+r.Size+" expected="+c.ClientSize);
   }
   foreach(var label in Descendants(guide).Where(c=>c.Visible&&c is Label)){
    var r=HelpSpotlight.Exposed(label,form);
    Must(r.Size==label.ClientSize&&label.GetPreferredSize(new Size(label.Width,0)).Height<=label.Height,"720 help text fully visible "+description+" "+label.Name+" "+r.Size);
   }
   if(guide.Target!=null){var target=HelpSpotlight.Exposed(guide.Target,form);
    if(target.IsEmpty){for(Control p=guide.Target;p!=null;p=p.Parent){var scroll=p as ScrollableControl;report.Add("GEOMETRY "+p.GetType().Name+" name="+p.Name+" screen="+p.RectangleToScreen(p.ClientRectangle)+" bounds="+p.Bounds+(scroll==null?"":" scroll="+scroll.AutoScroll+" pos="+scroll.AutoScrollPosition+" display="+scroll.DisplayRectangle));}}
    Must(!target.IsEmpty,"720 current target exposed "+description+" "+guide.Target.Name);
    var canvas=form.RectangleToScreen(form.ClientRectangle);var local=HelpSpotlight.Relative(target,canvas);
    using(var hole=HelpSpotlight.MakeRegion(canvas.Size,local,HelpSpotlight.Relative(exposed,canvas))){
     Must(!hole.IsVisible(local.Left+local.Width/2,local.Top+local.Height/2),"720 target center pass-through "+description);
    }
   }
  }
  static void ClockTests(){TimeSpan time=TimeSpan.Zero;var c=new HelpOfferClock(()=>time);
   Must(!c.Tick(true),"no timer without explicit attempt");c.Begin("valheim");Must(!c.Tick(true),"first active tick");time=TimeSpan.FromMinutes(19)+TimeSpan.FromSeconds(59);Must(!c.Tick(true),"19:59 no banner");time+=TimeSpan.FromSeconds(1);Must(c.Tick(true),"20:00 one invitation");time+=TimeSpan.FromHours(1);Must(!c.Tick(true),"same attempt no repeats after dismiss");c.Select("pz");Must(!c.Tick(true),"new game resets");time+=TimeSpan.FromMinutes(19);Must(!c.Tick(true),"new game 19 minutes no offer");Must(!c.Tick(false),"inactive resets");time+=TimeSpan.FromHours(1);Must(!c.Tick(true),"inactive time not counted");time+=TimeSpan.FromMinutes(20);Must(c.Tick(true),"20 consecutive active minutes");c.Begin("asa");c.Tick(true);c.Manual();time+=TimeSpan.FromHours(1);Must(!c.Tick(true),"manual suppresses automatic offer");c.End();time+=TimeSpan.FromHours(1);Must(!c.Tick(true),"closed or success ends attempt");
  }
  static void WizardTests(string root){
   TimeSpan time=TimeSpan.Zero;
   using(var f=new Wizard(null,"valheim",()=>time)){
    Offscreen(f);f.MinimumSize=Size.Empty;f.Size=new Size(760,720);f.Show();Application.DoEvents();var h=f.SmokeHelp;
    Must(h.Mode=="closed","wizard opens with no tour");f.SmokeHelpTick(true);time=TimeSpan.FromMinutes(19)+TimeSpan.FromSeconds(59);f.SmokeHelpTick(true);Must(h.Mode=="closed","wizard 19:59 no banner");time+=TimeSpan.FromSeconds(1);f.SmokeHelpTick(true);Must(h.Mode=="invite"&&h.StepTitle.Contains("помочь"),"wizard 20:00 shows nonmodal invite");Capture(f,Safe.Sub(root,"01-wizard-invite.png"));
    h.CloseGuide();time+=TimeSpan.FromHours(1);f.SmokeHelpTick(true);Must(h.Mode=="closed","wizard dismissal persistent for this attempt");
    foreach(var key in new[]{"valheim","asa","7dtd","pz"}){
     f.SmokeHelpSelect(key);Application.DoEvents();h.Start();Application.DoEvents();Must(h.Mode=="guide"&&h.Target!=null&&h.StepTitle.Contains("Выберите игру"),"manual guide begins "+key);
     Control first=h.Target;Color mark=first.BackColor;Must(first.AccessibleDescription.Contains("Выделено контекстной помощью"),"real highlighted field "+key);
     var old=h.StepTitle;for(int n=0;n<40;n++)f.SmokeHelpTick(true);Must(h.StepTitle==old&&h.Target==first&&first.BackColor==mark,"40 ticks stable no target mutation "+key);
     h.Next();Application.DoEvents();Must(h.Target!=null&&h.Target!=first&&first.BackColor==mark&&!((first.AccessibleDescription??"").Contains("Выделено контекстной помощью")),"next restores prior highlight "+key);h.Back();Must(h.Target==first,"back restores first step "+key);
     var seen=new List<string>();while(h.Mode=="guide"){GeometryAt720(f,h,key+" "+h.StepTitle);seen.Add(h.StepTitle+" "+h.StepBody);if(h.StepTitle.Contains("Карта")||h.StepTitle.Contains("Мир "+(key=="pz"?"Project":"Valheim")))Capture(f,Safe.Sub(root,"wizard-guide-"+key+".png"));h.Next();Application.DoEvents();}
     string t=String.Join(" ",seen);Must(t.Contains(Game.By(key).Name)&&t.Contains("Создать сервер")&&h.Target==null,"game-specific instructions + finish "+key);
    }
    h.Start();Must(f.SmokeHelpEscape()&&h.Mode=="closed"&&!f.IsDisposed,"ESC closes guide only, wizard remains");f.Close();
   }
   using(var f=new Wizard(null,"asa",()=>time)){Offscreen(f);f.Show();Application.DoEvents();f.SmokeHelpTick(true);time+=TimeSpan.FromMinutes(19);f.SmokeHelpTick(true);f.SmokeHelpSelect("pz");f.SmokeHelpTick(true);time+=TimeSpan.FromMinutes(1);f.SmokeHelpTick(true);Must(f.SmokeHelp.Mode=="closed","wizard real game change resets timer");f.SmokeHelpTick(false);time+=TimeSpan.FromHours(1);f.SmokeHelpTick(true);Must(f.SmokeHelp.Mode=="closed","wizard inactive interval excluded");f.Close();}
  }
  static void MainTests(string root){
   using(var f=new MainWindow(true)){f.MinimumSize=Size.Empty;f.Size=new Size(1280,720);f.Show();Application.DoEvents();var h=f.SmokeHelp;Must(h.Mode=="closed","main help closed at launch");for(int n=0;n<20;n++)f.SmokeRefresh();Must(h.Mode=="closed","main idle refresh never prompts");
    h.Start();Must(h.Target!=null&&h.Target.Text.Contains("Новый сервер"),"main manual highlights real New Server button");Capture(f,Safe.Sub(root,"02-main-help.png"));Must(f.SmokeHelpEscape()&&h.Mode=="closed","main ESC closes help");
    foreach(string k in new[]{"valheim","asa","7dtd","pz"}){
     var x=FeatureSmoke.Fixture(root,k,"help-"+k);var hash=Safe.Hash(x.Config);f.ShowSmokeState(x);f.SmokeAdvanced(false);Application.DoEvents();h.Start();Application.DoEvents();Must(h.Mode=="guide"&&h.StepBody.Length>0&&h.Target!=null,"real profile guide "+k);
     var seen=new List<string>();int guard=0;while(h.Mode=="guide"&&guard++<20){GeometryAt720(f,h,k+" "+h.StepTitle);seen.Add(h.StepTitle+" "+h.StepBody);if(h.StepTitle.Contains("Запуск"))Capture(f,Safe.Sub(root,"main-guide-"+k+".png"));h.Next();Application.DoEvents();}
     Must(seen.Any(a=>a.Contains(Game.By(k).Name))&&seen.Any(a=>a.Contains("Подключение"))&&Safe.Hash(x.Config)==hash,"profile guidance no config mutation "+k);
    }
    h.Start();f.SmokeSelectHeader("valheim");Must(h.Mode=="closed","main navigation closes stale guide");f.Close();
   }
  }
  internal static int Run(){string root=Safe.Sub(Engine.AppDir,@"v0.16\tests\help-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
   try{ClockTests();SpotlightTests();WizardTests(root);MainTests(root);SelectedGameTests(root);report.Add("PASS total="+count+"; no real server, profile, network or downloads");File.WriteAllLines(Safe.Sub(root,"result.txt"),report.ToArray());return 0;}
   catch(Exception e){report.Add("FAIL "+e);File.WriteAllLines(Safe.Sub(root,"result.txt"),report.ToArray());return 1;}
  }
 }
}
