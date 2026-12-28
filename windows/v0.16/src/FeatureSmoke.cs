using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;
namespace Rockmen {
public static class FeatureSmoke {
 static void Set(string p,string s){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,s,new UTF8Encoding(false));}
 internal static Instance Fixture(string root,string game,string id){
  string r=Safe.Sub(root,id);Directory.CreateDirectory(r);
  foreach(string n in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(r,n));
  var g=Game.By(game);var s=new ServerSettings{Id=id,GameKey=game,Name="Демо-сервер",World="DemoWorld",MapName="DemoMap",PasswordProtected=Safe.Encrypt("123456"),AdminProtected=Safe.Encrypt(g.HasAdmin?"DemoAdmin123456":""),Port=g.Port,MaxPlayers=game=="valheim"?10:8};
  Safe.Write(Safe.Sub(r,"instance.xml"),s);var i=new Instance(r);
  Set(i.Exe,"SYNTHETIC, NOT EXECUTABLE");Set(Safe.Sub(i.Install,@"steamapps\appmanifest_"+g.AppId+".acf"),"\"AppState\" { \"appid\" \""+g.AppId+"\" \"StateFlags\" \"4\" \"buildid\" \"123\" \"SizeOnDisk\" \"1\" \"InstalledDepots\" { \"1001\" { \"manifest\" \"123\" } } }");Safe.Write(i.OperationPath,new InstallState{Phase="Installed",Detail="synthetic UI fixture"});return i;
 }
 static void Capture(Form f,string file){
  f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-32000,-32000);f.ShowInTaskbar=false;
  Exception error=null;
  using(f)using(var timer=new System.Windows.Forms.Timer{Interval=750}){
   timer.Tick+=(o,e)=>{timer.Stop();try{using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(file,ImageFormat.Png);}}catch(Exception ex){error=ex;}finally{f.Close();}};
   f.Shown+=(o,e)=>timer.Start();f.ShowDialog();
  }
  if(error!=null)throw error;
 }
 public static int Run(){
  string tests=Safe.Sub(Engine.AppDir,@"v0.16\tests");string name="feature-"+Guid.NewGuid().ToString("N").Substring(0,8),root=Safe.Sub(tests,name);
  Directory.CreateDirectory(root);
  try{
   var v=Fixture(root,"valheim","val");Capture(new ValheimWindow(v),Safe.Sub(root,"valheim-modifiers.png"));
   var seven=Fixture(root,"7dtd","seven");Set(Safe.Sub(seven.Install,@"Data\Worlds\DemoMap\map_info.xml"),"<MapInfo><property name='HeightMapSize' value='8192,8192'/></MapInfo>");
   Set(Safe.Sub(seven.Install,"serverconfig.xml"),"<ServerSettings><!-- World Settings --><property name='GameWorld' value='DemoMap'/><property name='GameName' value='DemoWorld'/><property name='WorldGenSeed' value='DemoSeed'/><property name='WorldGenSize' value='8192'/> <!-- allowed 6144, 8192, 10240 --><property name='SandboxCode' value='DEMO-CODE'/><property name='ServerPort' value='26900'/><property name='ExampleNonSecret' value='true'/></ServerSettings>");
   Capture(new SevenMapWindow(seven),Safe.Sub(root,"7dtd-world.png"));Capture(new SevenProWindow(SevenConfig.Read(seven)),Safe.Sub(root,"7dtd-professional.png"));
   var asa=Fixture(root,"asa","asa");Set(NativeIni.PathFor(asa,"GameUserSettings.ini"),"[ServerSettings]\r\nXPMultiplier=1\r\nCustomFutureSetting=demo\r\nRCONEnabled=False\r\n");
   Capture(new NativeIniWindow(asa),Safe.Sub(root,"asa-professional.png"));Capture(new ModsWindow(asa),Safe.Sub(root,"asa-mods.png"));string demoSource=Safe.Sub(root,"demo-source");Set(Safe.Sub(demoSource,@"Saves\DemoMap\DemoWorld\main.ttw"),"synthetic native save");Set(Safe.Sub(demoSource,@"Saves\DemoMap\DemoWorld\Player\demo.ttp"),"synthetic identity");var migration=new MigrationWindow(seven,true);migration.ShowSmokeResult(Discovery.ScanNative("7dtd",demoSource,"Демо · автоматический источник",true));Capture(migration,Safe.Sub(root,"migration.png"));Capture(new ProtectionWindow(seven),Safe.Sub(root,"protection.png"));
   var pz=Fixture(root,"pz","pz");foreach(var inst in new[]{v,seven,asa,pz}){var window=new MainWindow(true);window.ShowSmokeState(inst,inst.Settings.GameKey=="valheim");Capture(window,Safe.Sub(root,"theme-"+inst.Settings.GameKey+".png"));}
   Theme.Select(null,null);
   Set(seven.PrivateXml,"<ServerSettings><property name=\"UserDataFolder\" value=\""+System.Security.SecurityElement.Escape(seven.Data)+"\"/><property name=\"SaveGameFolder\" value=\""+System.Security.SecurityElement.Escape(Safe.Sub(seven.Data,"Saves"))+"\"/><property name=\"AdminFileName\" value=\"serveradmin.xml\"/></ServerSettings>");Set(Safe.Sub(seven.Data,@"Saves\serveradmin.xml"),"<adminTools><admins/><permissions/></adminTools>");
   foreach(var inst in new[]{v,seven,asa,pz}){Capture(new AdminWindow(inst),Safe.Sub(root,"admin-"+inst.Settings.GameKey+".png"));using(var art=new ThemeArt{ImageEnabled=true,GameKey=inst.Settings.GameKey}){if(art.ImageLoaded!=ThemeArt.AssetAvailable(inst.Settings.GameKey))throw new IOException("Local artwork/fallback mismatch: "+inst.Settings.GameKey);}}
   Safe.TextWrite(Safe.Sub(root,"result.txt"),"PASS: 15 real Windows feature/theme/admin windows shown and captured using only synthetic files; no SteamCMD, game servers, real worlds or original profile accessed.");return 0;
  }catch(Exception e){Safe.TextWrite(Safe.Sub(root,"result.txt"),"FAIL: "+e);return 1;}
 }
}
}