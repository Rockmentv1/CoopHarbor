using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace Rockmen {
 public static class AppearanceSmoke {
  static void Require(bool good,string message){if(!good)throw new IOException(message);}
  static byte[] Utf(string s){return new UTF8Encoding(false).GetBytes(s);}
  static double Channel(byte c){double n=c/255d;return n<=.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);}
  static double Lum(Color c){return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B);}
  static double Contrast(Color a,Color b){double x=Lum(a),y=Lum(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
  static void Capture(Form f,string path){Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(path,ImageFormat.Png);}}
  public static int Run(){VisualLibrary.NeutralSmoke=true;
   string root=Safe.Sub(Engine.AppDir,@"v0.1\tests\appearance-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
   var report=new StringBuilder();string receipt=Safe.Sub(root,"result.txt");
   try{
    Require(VisualLibrary.Read("asa","hero")==null&&VisualLibrary.Read("valheim","icon")==null,"public preview neutral art");report.AppendLine("Public-safe neutral artwork only; no Steam or third-party assets loaded.");
    Require(AppearanceSettings.Defaults(false).Theme=="Light"&&AppearanceSettings.Defaults(false).Layout=="List","fresh Light/List default");
    string raw="Theme=Dark\nLayout=Focus";var parse=AppearanceSettings.Parse(Utf(raw));Require(parse!=null&&parse.Theme=="Dark"&&parse.Layout=="Focus","installer parse");
    Require(AppearanceSettings.Parse(Utf(raw.Replace("\n","\r\n")+"\r\n"))!=null,"CRLF support");
    foreach(string malformed in new[]{raw+"\nExtra=x",raw+"\n\n","Style=Studio\n"+raw,raw.Replace("Dark","dark"),raw.Replace("Focus",".."),raw.Replace("\nLayout","\n Layout"),"Layout=Focus\nTheme=Dark"})Require(AppearanceSettings.Parse(Utf(malformed))==null,"reject malformed appearance");
    Require(AppearanceSettings.Parse(new byte[]{0xC0,0xF5})==null&&AppearanceSettings.Parse(new byte[161])==null,"reject invalid UTF/size");
    Safe.TextWrite(Safe.Sub(root,"appearance-v013.txt"),"Style=Studio\nTheme=Dark\nLayout=Tiles");
    var opts=new AppOptions{Root="synthetic",QuietMode=true,LiveConsole=true,PostcardStyle=true,ReducedMotion=true};
    var chosen=AppearanceSettings.Choose(opts,root,true,false);Require(chosen.Style=="Harbor"&&chosen.Theme=="Light"&&chosen.Layout=="List","first public release ignores legacy internal installer preferences");
    Safe.TextWrite(Safe.Sub(root,AppearanceSettings.FileName),raw);
    Require(AppearanceSettings.Choose(opts,root,true,false).Layout=="Focus","new installer wins old installer");
    opts.AppearanceStyle="Studio";opts.AppearanceTheme="Light";opts.AppearanceLayout="List";
    chosen=AppearanceSettings.Choose(opts,root,true,false);Require(chosen.Style=="Harbor"&&chosen.Theme=="Light","saved choice takes precedence; old style removed");
    chosen.Apply(opts);Require(opts.AppearanceStyle==null,"migration clears style");
    Require(AppearanceSettings.Choose(opts,root,true,true).Theme=="Light"&&AppearanceSettings.Choose(opts,root,true,true).Layout=="List","QA and smoke ignore installer and saved");
    Safe.Write(Safe.Sub(root,"options.xml"),opts);var loaded=Safe.Read<AppOptions>(Safe.Sub(root,"options.xml"));
    Require(loaded.AppearanceStyle==null&&loaded.AppearanceTheme=="Light"&&loaded.AppearanceLayout=="List"&&loaded.QuietMode&&loaded.ReducedMotion&&loaded.LiveConsole&&loaded.PostcardStyle&&loaded.Root=="synthetic","old options preserved, appearance round trip");
    foreach(string theme in AppearanceSettings.Themes)foreach(string k in new[]{null,"valheim","asa","7dtd","pz"}){
     var p=GamePalette.Build("Harbor",theme,k);double minimum=new[]{p.BG,p.Side,p.Card}.Min(c=>Math.Min(Contrast(p.Ink,c),Math.Min(Contrast(p.Muted,c),Contrast(p.Accent,c))));
     minimum=Math.Min(minimum,Contrast(Color.White,p.Primary));Require(minimum>=4.5,theme+"/"+k+" contrast "+minimum.ToString("0.00"));report.AppendLine(theme+"/"+(k??"neutral")+": "+minimum.ToString("0.00")+":1");
    }
    using(var w=new MainWindow(true)){
     w.Size=new Size(1280,720);w.Show();Application.DoEvents();Require(w.SmokeToolbarOrder(),"settings top right, theme at left");
     w.SmokeToggleTheme();Require(GamePalette.Dark,"real theme button toggles dark");w.SmokeToggleTheme();Require(!GamePalette.Dark,"real theme button restores light");w.SmokeHome();w.SmokeAppearance("Harbor","Light","List");Capture(w,Safe.Sub(root,"home-Light-List.png"));
     foreach(var g in Game.All){
      var i=FeatureSmoke.Fixture(root,g.Key,"appearance-"+g.Key);i.Settings.Name="Демо · "+g.Name;string h=Safe.Hash(i.Config);
      foreach(string theme in AppearanceSettings.Themes){
       w.SmokeHome();w.SmokeAppearance("Harbor",theme,"Tiles");Application.DoEvents();Require(w.SmokeTilesVisible()&&w.SmokeNavigationGroups()==4,"real home tiles");
       w.SmokeTile(g.Key);Require(w.SmokeSelectedGame()==g.Key,"tile clicks navigate actual game");
       w.ShowSmokeState(i,false,true);w.SmokeAdvanced(false);Application.DoEvents();Require(w.SmokeSelectedId()==i.Settings.Id&&w.SmokeCompactTilesVisible()&&w.SmokeNavigationGroups()==1,"selected game tiles persist");
       Capture(w,Safe.Sub(root,g.Key+"-"+theme+"-Tiles.png"));
       w.SmokeAppearance("Harbor",theme,"Focus");Application.DoEvents();Require(w.SmokeSelectedId()==i.Settings.Id&&!w.SmokeCompactTilesVisible()&&w.SmokeNavigationGroups()==1,"focus preserves chosen profile and filters game rail");
       Capture(w,Safe.Sub(root,g.Key+"-"+theme+"-Focus.png"));
       var before=w.SteadySnapshot();for(int n=0;n<3;n++)w.SmokeRefresh();Require(before.SequenceEqual(w.SteadySnapshot()),"stable ticks with applied appearance");
       w.SmokeAppearance("Harbor",theme,"List");Require(w.SmokeSelectedId()==i.Settings.Id&&w.SmokeNavigationGroups()==4,"list switch preserves selected profile");
       Capture(w,Safe.Sub(root,g.Key+"-"+theme+"-List.png"));
      }
      Require(Safe.Hash(i.Config)==h,"appearance never mutates profile");
     }
     using(var d=new AppearanceDialog(new AppearanceSettings("Harbor","Dark","Focus"))){d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-32000,-32000);d.ShowInTaskbar=false;d.Show(w);Capture(d,Safe.Sub(root,"settings-dialog.png"));d.Close();}
     w.Close();
    }
    Safe.TextWrite(Safe.Sub(root,"app-sha256.txt"),Safe.Hash(Application.ExecutablePath).ToUpperInvariant()+"\n");
    report.AppendLine("PASS: strict UTF-8 installer file, isolated first release preferences, settings and theme button, saved preferences, 10 contrast checks, 24 actual game layout views, tile navigation, stable ticks, focus/list retention, no game launched or real server touched. Synthetic TEST-NET address only.");
    Safe.TextWrite(receipt,report.ToString());return 0;
   }catch(Exception e){report.AppendLine("FAIL: "+e);Safe.TextWrite(receipt,report.ToString());return 1;}
  }
 }
}
