using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Text;
using System.Xml.Linq;
namespace Rockmen {
public static class SevenNativeTests {
 static int passed;
 static void Assert(bool b,string name){if(!b)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);passed++;}
 static bool Reject(Action a){try{a();return false;}catch(InvalidOperationException){return true;}catch(IOException){return true;}}
 static void Put(string p,string s){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,s,new UTF8Encoding(false));}
 const string Stock="<ServerSettings>\n<!-- Server representation -->\n<property name='ServerName' value='Stock'/>\n<property name='ServerPassword' value=''/>\n<property name='ServerReservedSlots' value='0'/>\n<property name='Region' value='Russia'/>\n<property name='TelnetEnabled' value='true'/>\n<property name='EACEnabled' value='true'/><property name='AdminFileName' value='serveradmin.xml'/>\n<!-- World -->\n<property name='GameWorld' value='DemoMap'/>\n<property name='GameName' value='DemoWorld'/>\n<property name='WorldGenSeed' value='OriginalSeed'/>\n<property name='WorldGenSize' value='6144'/> <!-- 6144, 8192, 10240. Officially supported sizes between 6144 and 10240 and must be a multiple of 2048. -->\n<property name='SandboxCode' value='AAAJABJACJADJARFBNC'/>\n<property name='MaxChunkAge' value='-1'/>\n<property name='BuildCreate' value='false'/>\n<property name='ServerMaxAllowedViewDistance' value='12'/>\n<property name='FutureField' value='37'/>\n</ServerSettings>";
 public static int Run(string root){
  passed=0;Directory.CreateDirectory(root);
  var i=FeatureSmoke.Fixture(root,"7dtd","seven-native");
  string conf=Safe.Sub(i.Install,"serverconfig.xml"),manifest=Safe.Sub(i.Install,@"steamapps\appmanifest_294420.acf");
  Put(conf,Stock);
  Put(Safe.Sub(i.Install,@"Data\Worlds\DemoMap\map_info.xml"),"<MapInfo><property name='HeightMapSize' value='8192, 8192'/></MapInfo>");
  Put(Safe.Sub(i.Install,@"Data\Worlds\Not_A_Real_Map\map_info.xml"),"<MapInfo><property name='HeightMapSize' value='invalid'/></MapInfo>");
  Put(Safe.Sub(i.Data,@"GeneratedWorlds\New Valley-1\map_info.xml"),"<MapInfo><property name='HeightMapSize' value='6144,6144'/></MapInfo>");
  Put(Safe.Sub(i.Install,@"Data\Config\sandbox_overrides.xml"),"<sandbox_overrides/>\n<!-- Sandbox Options -->\n<!-- RangedDamage -->\n<!-- HungerMultiplier -->\n<!-- BiomeEnemyDensity -->");
  Put(Safe.Sub(i.Install,@"Data\Config\Localization.csv"),"Key,english,russian\n"+"goRangedDamage,Ranged Damage,\"Урон, дальний бой\"\n"+"goHungerMultiplier,Hunger Multiplier,Голод\n"+"goBiomeDayEnemyDensity,Day Density,Дневная плотность");
  Assert(SevenNative.ValidWorldId("New Valley-1.0")&&!SevenNative.ValidWorldId("..")&&!SevenNative.ValidWorldId("bad\\map")&&!SevenNative.ValidWorldId("CON.txt")&&!SevenNative.ValidWorldId("name. "),"native safe world identifiers");
  var m=SevenConfig.Read(i);
  Assert(m.Maps.Any(x=>x.Id=="DemoMap"&&x.Size=="8192 × 8192")&&m.Maps.Any(x=>x.Id=="New Valley-1"&&x.Generated)&&!m.Maps.Any(x=>x.Id=="Not_A_Real_Map"),"installed and generated map metadata");
  Assert(m.RwgSizes.SequenceEqual(new[]{6144,8192,10240}),"RWG excludes divisor 2048");
  Assert(m.Properties.Count==16&&m.Properties.Any(x=>x.Name=="FutureField"&&!x.Locked),"all native template properties including future key");
  Assert(m.Properties.First(x=>x.Name=="ServerPassword").Locked&&m.Properties.First(x=>x.Name=="EACEnabled").Locked&&!m.Properties.First(x=>x.Name=="ServerReservedSlots").Locked,"managed safety fields are read-only");
  Assert(m.Sandbox.Count==4&&m.Sandbox.Any(x=>x.Name=="RangedDamage"&&x.Label=="Урон, дальний бой")&&m.Sandbox.Any(x=>x.Name=="BiomeDayEnemyDensity"),"native sandbox catalogue and runtime localization");
  Assert(SevenNative.Destructive("SaveDataLimit","0")&&!SevenNative.Destructive("MaxChunkAge","-1"),"destructive value notice");
  Assert(Reject(()=>SevenNative.ValidateValue("BuildCreate","false","yes",8))&&Reject(()=>SevenNative.ValidateValue("ServerReservedSlots","0","9",8))&&Reject(()=>SevenNative.ValidateValue("ServerMaxAllowedViewDistance","12","13",8))&&Reject(()=>SevenNative.ValidateValue("SandboxCode","AA","bad code",8)),"reject invalid boolean, slots, view range and code whitespace");
  Assert(Reject(()=>SevenNative.CheckDocument(XDocument.Parse("<ServerSettings><property name='X' value='1'/><property name='x' value='2'/></ServerSettings>"))),"duplicate property blocked");
  string originalProfile=Safe.Hash(i.Config);var map=m.Maps.First(x=>x.Id=="DemoMap");
  m.Properties.First(x=>x.Name=="SandboxCode").Value="CUSTOMCODE42";
  Assert(Reject(()=>SevenConfig.Save(m,map,"",""))&&!File.Exists(i.PrivateXml)&&Safe.Hash(i.Config)==originalProfile,"non-default code cannot apply without version review");
  m.ReviewedCode="CUSTOMCODE42";m.Properties.First(x=>x.Name=="FutureField").Value="48";
  SevenConfig.Save(m,map,"","");
  i=new Instance(i.Root);Assert(SevenConfig.Property(SevenConfig.LoadXml(i.PrivateXml),"FutureField")=="48"&&SevenConfig.Property(SevenConfig.LoadXml(i.PrivateXml),"SandboxCode")=="CUSTOMCODE42","native XML commit uses exact keys and custom export");
  var hist=Safe.Sub(i.Root,"config-history");
  Assert(Directory.GetDirectories(hist).Any(d=>Safe.Hash(Safe.Sub(d,"instance.xml"))==originalProfile),"prior profile SHA verified in history");
  SevenNative.VerifyStockAndPrivate(i,SevenConfig.LoadXml(conf),SevenConfig.LoadXml(i.PrivateXml));Assert(true,"version-bound native code accepted by launch guard");
  string oldManifest=File.ReadAllText(manifest);Put(manifest,oldManifest.Replace("\"buildid\" \"123\"","\"buildid\" \"124\""));
  Assert(Reject(()=>SevenNative.VerifyStockAndPrivate(i,SevenConfig.LoadXml(conf),SevenConfig.LoadXml(i.PrivateXml))),"same template but updated Steam build blocks stale custom code");
  Put(manifest,oldManifest);
  string modFile=Safe.Sub(i.Install,@"Mods\Demo\ModInfo.xml");
  Put(modFile,"<xml><Name value='ExampleMod'/><DisplayName value='Example Mod'/><Version value='1.2'/><SkipWithAntiCheat value='true'/></xml>");
  Assert(Reject(()=>SevenNative.VerifyStockAndPrivate(i,SevenConfig.LoadXml(conf),SevenConfig.LoadXml(i.PrivateXml))),"changed mod metadata invalidates code review");
  var mods=SevenNative.ListMods(i);Assert(mods.Count==1&&mods[0].Id=="ExampleMod"&&mods[0].Version=="1.2"&&mods[0].SkipWithAntiCheat==true&&!mods[0].Protected,"read native mod metadata without execution");
  Put(Safe.Sub(i.Data,@"Mods\OtherFolder\ModInfo.xml"),"<xml><Name value='ExampleMod'/><Version value='2'/></xml>");
  Assert(SevenNative.ListMods(i).Count(x=>x.Duplicate)==2,"duplicate native mod ID recognized across directories");
  m=SevenConfig.Read(i);m.ReviewedCode=m.Properties.First(x=>x.Name=="SandboxCode").Value;SevenConfig.Save(m,map,"","");
  i=new Instance(i.Root);var unsafeAdmin=SevenConfig.LoadXml(i.PrivateXml);SevenConfig.Set(unsafeAdmin,"AdminFileName","..\\outside.xml");Put(i.PrivateXml,unsafeAdmin.ToString(SaveOptions.DisableFormatting));
  Assert(Reject(()=>SevenNative.VerifyStockAndPrivate(i,SevenConfig.LoadXml(conf),unsafeAdmin)),"unsafe external AdminFileName rejected");
  m=SevenConfig.Read(i);Assert(m.Warning!=null&&m.Warning.Contains("AdminFileName")&&m.Properties.First(x=>x.Name=="AdminFileName").Value=="serveradmin.xml","safe admin path explicit review");
  SevenConfig.Save(m,map,"","");i=new Instance(i.Root);
  m=SevenConfig.Read(i);string configHash=Safe.Hash(i.Config);var privateDoc=SevenConfig.LoadXml(i.PrivateXml);SevenConfig.Set(privateDoc,"FutureField","49");Put(i.PrivateXml,privateDoc.ToString(SaveOptions.DisableFormatting));string privateHash=Safe.Hash(i.PrivateXml);
  Assert(Reject(()=>SevenConfig.Save(m,map,"",""))&&Safe.Hash(i.Config)==configHash&&Safe.Hash(i.PrivateXml)==privateHash,"stale editor fails without overwriting externally changed XML");
  m=SevenConfig.Read(i);var old=SevenConfig.LoadXml(i.PrivateXml);SevenConfig.Set(old,"OldUnrecognized","value",false);Put(i.PrivateXml,old.ToString(SaveOptions.DisableFormatting));string oldHash=Safe.Hash(i.PrivateXml);
  Assert(Reject(()=>SevenNative.VerifyStockAndPrivate(i,SevenConfig.LoadXml(conf),old)),"unknown old active field blocks direct startup until review");
  m=SevenConfig.Read(i);Assert(m.Warning!=null&&m.Warning.Contains("прежних"),"missing old option surfaced");
  SevenConfig.Save(m,map,"","");
  Assert(Directory.GetDirectories(hist).Any(d=>File.Exists(Safe.Sub(d,"serverconfig.xml"))&&Safe.Hash(Safe.Sub(d,"serverconfig.xml"))==oldHash)&&SevenConfig.Property(SevenConfig.LoadXml(i.PrivateXml),"OldUnrecognized")==null,"unknown old field archived losslessly, not sent to engine");
  i=new Instance(i.Root);m=SevenConfig.Read(i);
  using(var owner=RuntimeBridge.Acquire(i)){Assert(Reject(()=>SevenConfig.Save(m,map,"","")),"single host/editor mutual exclusion");}
  Put(Safe.Sub(i.Data,@"Saves\DemoMap\DemoWorld\main.ttw"),"synthetic");
  m=SevenConfig.Read(i);var rwg=m.Maps.First(x=>x.IsRwg);string current=Safe.Hash(i.Config);
  Assert(Reject(()=>SevenConfig.Save(m,rwg,"new seed","8192"))&&Safe.Hash(i.Config)==current,"existing world cannot regenerate");
  Console.WriteLine("SevenNative "+passed+" passed. Synthetic fixtures only.");
  return passed;
 }
 static IEnumerable<Control> ControlsDeep(Control c){yield return c;foreach(Control ch in c.Controls)foreach(var x in ControlsDeep(ch))yield return x;}
 static void Capture(Form f,string file,Action check){
  f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-32000,-32000);f.ShowInTaskbar=false;Exception error=null;
  using(f)using(var timer=new System.Windows.Forms.Timer{Interval=1200}){
   timer.Tick+=(o,e)=>{timer.Stop();try{check();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(file,ImageFormat.Png);}}catch(Exception ex){error=ex;}finally{f.Close();}};
   f.Shown+=(o,e)=>timer.Start();f.ShowDialog();
  }
  if(error!=null)throw error;
 }
 static void Ui(string root){
  var i=new Instance(Safe.Sub(root,"seven-native"));
  var map=new SevenMapWindow(i);Capture(map,Safe.Sub(root,"seven-map-ui.png"),()=>{Assert(ControlsDeep(map).OfType<ComboBox>().Count()>=2,"map and RWG size UI construct");});
  var model=SevenConfig.Read(i);var pro=new SevenProWindow(model);
  Capture(pro,Safe.Sub(root,"seven-pro-ui.png"),()=>{
   var grids=ControlsDeep(pro).OfType<DataGridView>().ToList();
   Assert(grids.Sum(g=>g.Rows.Count)==model.Properties.Count-1+model.Sandbox.Count,"UI covers all native XML and sandbox descriptor rows");
   var search=ControlsDeep(pro).OfType<TextBox>().First(t=>t.AccessibleName=="Поиск по параметрам 7 Days to Die");
   search.Text="Region";Assert(grids.Sum(g=>g.Rows.Cast<DataGridViewRow>().Count(r=>r.Visible))==1,"dynamic search filters across all tabs");
   search.Text="";
  });
 }
 [STAThread] public static int Main(string[] args){
  try{if(args.Length<1||args.Length>2)throw new ArgumentException("Supply an isolated test directory [--ui]");if(args.Length==2){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);}Run(args[0]);if(args.Length==2&&args[1]=="--ui")Ui(args[0]);return 0;}catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
 }
}
}