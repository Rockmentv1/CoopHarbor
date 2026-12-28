using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
namespace Rockmen {
public static class ThemeNavigationSmoke {
 static void Assert(bool b,string m){if(!b)throw new IOException(m);}
 static double Channel(byte c){double n=c/255d;return n<=.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);}
 static double Lum(Color c){return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B);}
 static double Contrast(Color a,Color b){double x=Lum(a),y=Lum(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
 static string Signature(GamePalette p){return p.BG.ToArgb()+":"+p.Side.ToArgb()+":"+p.Card.ToArgb()+":"+p.Accent.ToArgb()+":"+p.Primary.ToArgb();}
 static void Capture(MainWindow f,string name){using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(name,System.Drawing.Imaging.ImageFormat.Png);}}
 static Instance Fixture(string root,Game g){
  string id="demo-"+g.Key,r=Safe.Sub(root,id);Directory.CreateDirectory(r);
  foreach(string n in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(r,n));
  Safe.Write(Safe.Sub(r,"instance.xml"),new ServerSettings{Id=id,GameKey=g.Key,Name="Демо · "+g.Name,World="DemoWorld",MapName=g.Key=="7dtd"?"DemoMap":"",Port=g.Port,MaxPlayers=g.Key=="valheim"?10:8,PasswordProtected=Safe.Encrypt("Player123"),AdminProtected=Safe.Encrypt(g.HasAdmin?"DemoAdmin123456":"")});
  return new Instance(r);
 }
 public static int Run(){
  string root=Safe.Sub(Engine.AppDir,@"v0.16\tests\themes-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
  var report=new StringBuilder();string receipt=Safe.Sub(root,"result.txt");Exception failure=null;
  try{
   var neutral=GamePalette.For(null);string neutralSig=Signature(neutral);
   Assert(!new AppOptions().QuietMode,"fresh preferences must enable explicit game theme");
   Safe.Write(Safe.Sub(root,"options-fixture.xml"),new AppOptions{QuietMode=true,ShowGameImages=false});Assert(Safe.Read<AppOptions>(Safe.Sub(root,"options-fixture.xml")).QuietMode,"persist quiet preference");
   var distinct=new HashSet<string>();
   foreach(string key in new[]{null,"valheim","7dtd","asa","pz"}){
    var p=GamePalette.For(key);var bases=new[]{p.BG,p.Side,p.Card};double ink=bases.Min(c=>Contrast(p.Ink,c)),muted=bases.Min(c=>Contrast(p.Muted,c)),accent=bases.Min(c=>Contrast(p.Accent,c)),primary=Contrast(Color.White,p.Primary);
    Assert(Math.Min(Math.Min(ink,muted),Math.Min(accent,primary))>=4.5,"contrast "+key);
    report.AppendLine((key??"neutral")+": minimum contrast Ink="+ink.ToString("0.00")+" Muted="+muted.ToString("0.00")+" Accent="+accent.ToString("0.00")+" Primary white="+primary.ToString("0.00"));
   }
   using(var window=new MainWindow(true))using(var timer=new System.Windows.Forms.Timer{Interval=300}){
    timer.Tick+=(o,e)=>{
     timer.Stop();try{
      Assert(window.SmokeThemeSignature()==neutralSig&&!window.SmokeImageLoaded(),"neutral on first launch");
      Capture(window,Safe.Sub(root,"00-neutral.png"));
      int n=0;
      foreach(var g in Game.All){
       window.SmokeSelectHeader(g.Key);
       Assert(window.SmokeImageLoaded()==ThemeArt.AssetAvailable(g.Key),"local image or neutral themed fallback at header selection "+g.Key);
       string actual=window.SmokeThemeSignature();Assert(actual==Signature(GamePalette.For(g.Key))&&distinct.Add(actual)&&actual!=neutralSig,"distinct game palette "+g.Key);
       var before=window.SteadySnapshot();for(int k=0;k<8;k++)window.SmokeRefresh();
       Assert(before.SequenceEqual(window.SteadySnapshot()),"unchanged timers altered theme/view "+g.Key);
       Capture(window,Safe.Sub(root,(++n).ToString("00")+"-header-"+g.Key+".png"));
       window.SmokeStyle(true);Assert(window.SmokeThemeSignature()==neutralSig,"paper palette "+g.Key);Capture(window,Safe.Sub(root,"card-"+g.Key+".png"));window.SmokeStyle(false);
       window.SmokeSeedChild(Fixture(root,g));
       Assert(window.SmokeThemeSignature()==actual&&window.SmokeImageLoaded()==ThemeArt.AssetAvailable(g.Key)&&window.SteadySnapshot()[4]==before[4]+2,"child selection must retain game theme "+g.Key);
       Capture(window,Safe.Sub(root,"child-"+g.Key+".png"));
       report.AppendLine("PASS "+g.Key+": actual header navigation, local JPEG or themed fallback, distinct palette, unchanged ticks, child retained theme");
      }
      window.SmokeQuiet(true);Assert(window.SmokeThemeSignature()==neutralSig&&!window.SmokeImageLoaded(),"quiet disables art and palette");
      Capture(window,Safe.Sub(root,"05-quiet.png"));
      window.SmokeSelectHeader("valheim");Assert(window.SmokeThemeSignature()==neutralSig&&!window.SmokeImageLoaded(),"quiet survives next game selection");
      var calm=window.SteadySnapshot();for(int k=0;k<8;k++)window.SmokeRefresh();Assert(calm.SequenceEqual(window.SteadySnapshot()),"quiet ticks no redraw");
      window.SmokeQuiet(false);Assert(window.SmokeImageLoaded()==ThemeArt.AssetAvailable("valheim")&&window.SmokeThemeSignature()==Signature(GamePalette.For("valheim")),"theme restored only on explicit switch");
      window.SmokeHome();Assert(window.SmokeThemeSignature()==neutralSig&&!window.SmokeImageLoaded(),"return to neutral");
      Capture(window,Safe.Sub(root,"06-return-neutral.png"));
      report.AppendLine("PASS: default neutral; all 4 real header paths and child paths; quiet persists through navigation; explicit return neutral; 40 unchanged ticks zero UI mutations.");
     }catch(Exception ex){failure=ex;}finally{window.Close();}
    };
    window.Shown+=(o,e)=>timer.Start();window.ShowDialog();
   }
   if(failure!=null)throw failure;
   Safe.TextWrite(receipt,report.ToString());return 0;
  }catch(Exception e){report.AppendLine("FAIL: "+e);Safe.TextWrite(receipt,report.ToString());return 1;}
 }
}
}
