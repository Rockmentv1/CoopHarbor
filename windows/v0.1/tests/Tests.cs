using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
namespace Rockmen {
public static class Tests {
 static int pass,fail;static string fixture,report;
 static void Assert(bool a,string message){if(!a)throw new Exception(message);}
 static void Reject(Action a){try{a();}catch{return;}throw new Exception("Expected rejection not observed");}
 static void Test(string name,Action a){try{a();pass++;Line("PASS "+name);}catch(Exception e){fail++;Line("FAIL "+name+": "+e.ToString());}}
 static void Line(string s){Console.WriteLine(s);File.AppendAllText(report,s+"\r\n",Encoding.UTF8);}
 static Instance New(string key,string id,string map="Navezgane"){
  string root=Path.Combine(fixture,id);Directory.CreateDirectory(root);
  foreach(string n in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Path.Combine(root,n));
  var g=Game.By(key);var s=new ServerSettings{Id=id,GameKey=key,Name="Тестовый сервер "+id,World="Testing",MapName=map,PasswordProtected=Safe.Encrypt("Player123"),AdminProtected=Safe.Encrypt(g.HasAdmin?"Admin12345678":""),Port=g.Port,MaxPlayers=key=="valheim"?10:8};
  Safe.Write(Path.Combine(root,"instance.xml"),s);return new Instance(root);
 }
 static string Manifest(Instance i){return Path.Combine(i.Install,@"steamapps\appmanifest_"+i.Settings.Game.AppId+".acf");}
 static void WriteManifest(Instance i,string flag="4",string id=null,string done="100"){
  Set(Manifest(i),"\"AppState\" { \"appid\" \""+(id??i.Settings.Game.AppId)+"\" \"StateFlags\" \""+flag+"\" \"buildid\" \"12345\" \"TargetBuildID\" \"12345\" \"SizeOnDisk\" \"100\" \"BytesToDownload\" \"100\" \"BytesDownloaded\" \""+done+"\" \"BytesToStage\" \"100\" \"BytesStaged\" \"100\" \"InstalledDepots\" { \"1001\" { \"manifest\" \"123\" } } }");
 }
 static void MarkInstalled(Instance i){Directory.CreateDirectory(Path.GetDirectoryName(i.Exe));File.WriteAllText(i.Exe,"SYNTHETIC FILE, NEVER EXECUTE");WriteManifest(i);Safe.Write(i.OperationPath,new InstallState{Phase="Installed",Detail="synthetic test"});}
 static void Set(string file,string text){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,text,new UTF8Encoding(false));}
 static string SevenPlatformFixture="platform=Steam\r\ncrossplatform=EOS\r\nbackendplatform=Kraken\r\nserverplatforms=Steam,XBL,PSN,LAN,\r\n";
 static Instance ModeFixture(string id,bool enabled=true){
  var i=New("7dtd",id);MarkInstalled(i);i.Settings.SevenSteamOnly=enabled;Safe.Write(i.Config,i.Settings);i=new Instance(i.Root);
  Set(Safe.Sub(i.Install,"platform.cfg"),SevenPlatformFixture);
  string xml="<ServerSettings><property name=\"ServerVisibility\" value=\"0\"/><property name=\"ServerPassword\" value=\""+i.Settings.Password+"\"/><property name=\"TelnetEnabled\" value=\"false\"/><property name=\"WebDashboardEnabled\" value=\"false\"/><property name=\"EACEnabled\" value=\"true\"/><property name=\"ServerAllowCrossplay\" value=\"false\"/><property name=\"IgnoreEOSSanctions\" value=\"false\"/></ServerSettings>";
  Set(i.PrivateXml,xml);return i;
 }
 static void SevenModeTests(){
  Test("7DTD standard mode is default; no journal, edits or auto fallback",()=>{var i=ModeFixture("sevendefault",false);string p=Safe.Sub(i.Install,"platform.cfg"),h=Safe.Hash(p);Assert(!i.Settings.SevenSteamOnly&&SevenModeRuntime.Begin(i,Safe.NewNonce())==i.PrivateXml&&!SevenModeRuntime.HasPending(i)&&Safe.Hash(p)==h,"default no mutation");SevenModeRuntime.CheckStandard(i);});
  Test("7DTD explicit Steam-only requires adequate private password and own game",()=>{var i=ModeFixture("sevenweak");i.Settings.PasswordProtected=Safe.Encrypt("123456");Reject(()=>Safe.Validate(i.Settings));i.Settings.PasswordProtected=Safe.Encrypt("12345678");Reject(()=>Safe.Validate(i.Settings));var j=New("pz","sevenwrong");j.Settings.SevenSteamOnly=true;Reject(()=>Safe.Validate(j.Settings));});
  Test("7DTD stock platform change is precise; reject duplicate, malformed and already external Steam-only",()=>{byte[] original=Encoding.ASCII.GetBytes(SevenPlatformFixture);string modified=Encoding.ASCII.GetString(SevenModeRuntime.Transform(original));Assert(modified==SevenPlatformFixture.Replace("crossplatform=EOS","crossplatform=NONE").Replace("serverplatforms=Steam,XBL,PSN,LAN,","serverplatforms=Steam,LAN"),"only two lines");Reject(()=>SevenModeRuntime.Transform(Encoding.ASCII.GetBytes(SevenPlatformFixture+"crossplatform=EOS\r\n")));Reject(()=>SevenModeRuntime.Transform(Encoding.ASCII.GetBytes(SevenPlatformFixture.Replace("backendplatform=Kraken","backendplatform=Unknown"))));Reject(()=>SevenModeRuntime.Transform(Encoding.ASCII.GetBytes(modified)));});
  Test("7DTD temporary runtime config is private; baseline XML unchanged, rollback exact and idempotent",()=>{var i=ModeFixture("sevenmode");string p=Safe.Sub(i.Install,"platform.cfg"),original=Safe.Hash(p),priv=Safe.Hash(i.PrivateXml),run=SevenModeRuntime.Begin(i,Safe.NewNonce());Assert(run!=i.PrivateXml&&File.Exists(run)&&SevenModeRuntime.HasPending(i)&&Safe.Hash(i.PrivateXml)==priv&&Safe.Hash(p)!=original,"transient state");var x=SevenConfig.LoadXml(run);Assert(SevenConfig.Property(x,"EACEnabled")=="false"&&SevenConfig.Property(x,"ServerAllowCrossplay")=="false"&&SevenConfig.Property(x,"ServerVisibility")=="0"&&SevenConfig.Property(x,"ServerPassword")==i.Settings.Password&&SevenConfig.Property(x,"TelnetEnabled")=="false"&&SevenConfig.Property(x,"WebDashboardEnabled")=="false","private runtime");SevenModeRuntime.Restore(i);SevenModeRuntime.Restore(i);Assert(Safe.Hash(p)==original&&Safe.Hash(i.PrivateXml)==priv&&!File.Exists(run)&&!SevenModeRuntime.HasPending(i),"byte exact restoration");});
  Test("7DTD transient launch blocks installer, profile edits and second launch",()=>{var i=ModeFixture("sevenbusy");SevenModeRuntime.Begin(i,Safe.NewNonce());Reject(()=>i.EnsureIdle());Reject(()=>RuntimeBridge.IdleCore(i));Reject(()=>SevenModeRuntime.Begin(i,Safe.NewNonce()));SevenModeRuntime.Restore(i);i.EnsureIdle();});
  Test("7DTD unexpected external platform mutation is never overwritten",()=>{var i=ModeFixture("sevenforeign");string p=Safe.Sub(i.Install,"platform.cfg"),original=Safe.Hash(p);SevenModeRuntime.Begin(i,Safe.NewNonce());byte[] expected=File.ReadAllBytes(p);Set(p,"foreign change");string h=Safe.Hash(p);Reject(()=>SevenModeRuntime.Restore(i));Assert(SevenModeRuntime.HasPending(i)&&Safe.Hash(p)==h,"fail closed");File.WriteAllBytes(p,expected);SevenModeRuntime.Restore(i);Assert(Safe.Hash(p)==original,"rollback after known bytes");});
  Test("7DTD unexpected runtime XML is never erased and recovery remains pending",()=>{var i=ModeFixture("sevenxmlforeign");string p=Safe.Sub(i.Install,"platform.cfg"),run=SevenModeRuntime.Begin(i,Safe.NewNonce());byte[] expected=File.ReadAllBytes(run);Set(run,"foreign xml");string h=Safe.Hash(run),ph=Safe.Hash(p);Reject(()=>SevenModeRuntime.Restore(i));Assert(Safe.Hash(run)==h&&Safe.Hash(p)==ph&&SevenModeRuntime.HasPending(i),"no unknown write/delete");File.WriteAllBytes(run,expected);SevenModeRuntime.Restore(i);Assert(!File.Exists(run),"restored");});
  Test("7DTD failed preflight refuses malformed platform, public visibility or missing EAC with no mutation",()=>{var i=ModeFixture("sevenbad");string p=Safe.Sub(i.Install,"platform.cfg");Set(p,"malformed");string h=Safe.Hash(p);Reject(()=>SevenModeRuntime.Begin(i,Safe.NewNonce()));Assert(Safe.Hash(p)==h&&!SevenModeRuntime.HasPending(i),"malformed untouched");Set(p,SevenPlatformFixture);Set(i.PrivateXml,File.ReadAllText(i.PrivateXml).Replace("name=\"ServerVisibility\" value=\"0\"","name=\"ServerVisibility\" value=\"2\""));Reject(()=>SevenModeRuntime.Begin(i,Safe.NewNonce()));Assert(!SevenModeRuntime.HasPending(i),"public refused");});
  Test("7DTD interrupted transaction even after platform restoration remains recoverable until journal closed",()=>{var i=ModeFixture("sevencrash");string p=Safe.Sub(i.Install,"platform.cfg"),nonce=Safe.NewNonce();byte[] before=File.ReadAllBytes(p);Safe.Write(i.RunPath,new LaunchState{Nonce=nonce,Phase="Uncertain",UpdatedUtc=DateTime.UtcNow});string run=SevenModeRuntime.Begin(i,nonce);File.WriteAllBytes(p,before);File.Delete(run);Assert(SevenModeRuntime.HasPending(i)&&SevenModeRuntime.CanOffer(i),"pending after partial restore");SevenModeRuntime.Restore(i);Assert(!SevenModeRuntime.HasPending(i)&&SevenModeRuntime.CanOffer(i),"stale run recoverable after restored");});
  Test("7DTD platform changes invalidate runtime ticket pin including standard mode",()=>{var i=ModeFixture("sevenpin",false);string h=NativeLaunchPin.Hash(i);Set(Safe.Sub(i.Install,"platform.cfg"),SevenPlatformFixture.Replace("crossplatform=EOS","crossplatform=NONE"));Assert(NativeLaunchPin.Hash(i)!=h,"platform pin");Reject(()=>SevenModeRuntime.CheckStandard(i));});
  Test("7DTD actual native tail CRLF retains full signal across incremental read",()=>{var i=ModeFixture("seventail");string log=Safe.Sub(i.Logs,"native-fixture.log");Set(log,"2026-12-26T22:54:52 45.106 INF StartGame done\r\n");var tail=new FileTailCursor(log,65536);int b=0;foreach(string line in tail.Read(65536,true).Split('\n'))GameReadyEvidence.RecordSignal(ref b,GameReadyEvidence.SignalBits("7dtd",52400,line));Assert(b==1,"first complete signal");File.AppendAllText(log,"2026-12-26T22:54:55 48.375 INF [Steamworks.NET] GameServer.LogOn successful, SteamID=fixture, public IP=redacted\r\n",new UTF8Encoding(false));foreach(string line in tail.Read(65536,true).Split('\n'))GameReadyEvidence.RecordSignal(ref b,GameReadyEvidence.SignalBits("7dtd",52400,line));Assert(GameReadyEvidence.ConfirmedSignals("7dtd",b),"incremental native tail CRLF");});
  Test("7DTD exact native readiness requires StartGame, Steam LogOn and owned port",()=>{string stamp="2026-12-26T22:54:52 45.106 INF ";int bits=GameReadyEvidence.SignalBits("7dtd",52400,stamp+"StartGame done\r");Assert(bits==1&&!GameReadyEvidence.ConfirmedSignals("7dtd",bits),"not ready on game alone");GameReadyEvidence.RecordSignal(ref bits,GameReadyEvidence.SignalBits("7dtd",52400,stamp+"[Steamworks.NET] GameServer.LogOn successful, SteamID=example, public IP=redacted"));Assert(GameReadyEvidence.ConfirmedSignals("7dtd",bits)&&GameReadyEvidence.Phase("7dtd",bits,false,false,null)=="Running"&&GameReadyEvidence.Phase("7dtd",bits,true,false,null)=="Ready","two evidence bits plus port");Assert(GameReadyEvidence.SignalBits("7dtd",52400,"StartGame done")==0&&GameReadyEvidence.SignalBits("7dtd",52400,stamp+"[Steamworks.NET] GameServer.Init successful")==0,"no fake readiness");});
  Test("7DTD actual shutdown event recognition is exact, no fake or partial save proof",()=>{string stamp="2026-12-26T23:07:59 831.788 INF ";int bits=GameReadyEvidence.SevenShutdownBits(stamp+"Shutdown game from Terminal Window");bits|=GameReadyEvidence.SevenShutdownBits(stamp+"SaveAndCleanupWorld");Assert(bits==3,"partial");bits|=GameReadyEvidence.SevenShutdownBits(stamp+"OnApplicationQuit\r");Assert(bits==7&&GameReadyEvidence.SevenShutdownBits("OnApplicationQuit")==0,"exact native proof");Assert(SevenNativeStop.IsTerminalTitle("QA7dtd - Port 52400 - Running - 7 Days to Die Dedicated Server Console")&&!SevenNativeStop.IsTerminalTitle("7 Days to Die")&&SevenNativeStop.IsConfirmButton("Yes","Mono.WinForms.0.40")&&!SevenNativeStop.IsConfirmButton("Yes","OtherClass"),"native terminal identity");});
 }
 static void V2(){
  Test("v0.2 legacy instance is read-only",()=>{var i=New("valheim","legacy");i.Settings.Schema=1;Safe.Write(i.Config,i.Settings);var v=new Instance(i.Root);Assert(v.Legacy,"legacy");Reject(()=>v.EnsureIdle());});
  Test("Valheim modifier defaults preserve world and reset/preset ordering",()=>{var i=New("valheim","vflags");Assert(ValheimModifiers.Args(i.Settings).Length==0,"default flags");i.Settings.ValheimApplyModifiers=true;i.Settings.ValheimPreset="hardcore";i.Settings.ValheimCombat="veryhard";i.Settings.ValheimNoBuildCost=true;i.Settings.ValheimNoMap=true;var a=ValheimModifiers.Args(i.Settings);Assert(a[0]=="-resetmodifiers"&&a[1]=="-preset"&&a[2]=="hardcore"&&a.Contains("combat")&&a.Contains("veryhard")&&a.Contains("nobuildcost")&&a.Contains("nomap")&&!a.Contains("fire"),"modifier flags");i.Settings.ValheimCombat="invented";Reject(()=>ValheimModifiers.Args(i.Settings));});
  Test("Valheim complete chunked migration with client sidecar",()=>{
   string src=Path.Combine(fixture,"native-val");Set(Path.Combine(src,@"worlds_local\DeepWorld\DeepWorld.db2"),"db2");Set(Path.Combine(src,@"worlds_local\DeepWorld\DeepWorld.fwl2"),"fwl2");Set(Path.Combine(src,@"worlds_local\DeepWorld\chunks\001.bin"),"chunk");Set(Path.Combine(src,@"worlds_local\DeepWorld\gen.ok"),"ok");Set(Path.Combine(src,@"characters_local\Hero.fch"),"hero");Set(Path.Combine(src,"adminlist.txt"),"synthetic");
   var c=Migration.Discover("valheim",src).Single();var plan=Migration.Plan(c,true,false);Assert(plan.Files.Count==6,"plan files");
   var i=New("valheim","vtarget");i.Settings.ValheimApplyModifiers=true;Safe.Write(i.Config,i.Settings);
   Migration.Apply(i,plan,x=>{},false);var re=new Instance(i.Root);Assert(re.Settings.World=="DeepWorld"&&!re.Settings.ValheimApplyModifiers,"world and preserve keys");
   Assert(File.ReadAllText(Path.Combine(i.Data,@"worlds_local\DeepWorld\chunks\001.bin"))=="chunk","chunk");Assert(!Directory.Exists(Path.Combine(i.Data,"characters_local"))&&Directory.GetFiles(i.Root,"Hero.fch",SearchOption.AllDirectories).Length==1,"client sidecar");
   Reject(()=>Migration.Apply(i,plan,x=>{},false));
  });
  Test("ARK ASA local world, tribe and profiles migrated without identity guessing",()=>{
   string src=Path.Combine(fixture,"native-asa");Set(Path.Combine(src,@"SavedArksLocal\TheIsland_WP\TheIsland_WP.ark"),"ark");Set(Path.Combine(src,@"SavedArksLocal\TheIsland_WP\LocalPlayer.arkprofile"),"local");Set(Path.Combine(src,@"SavedArksLocal\TheIsland_WP\knownid.arkprofile"),"known");Set(Path.Combine(src,@"SavedArksLocal\TheIsland_WP\10.arktribe"),"tribe");Set(Path.Combine(src,@"Config\Windows\GameUserSettings.ini"),"[ServerSettings]\r\nXPMultiplier=2");Set(Path.Combine(src,@"Config\Windows\Game.ini"),"gamecfg");
   var plan=Migration.Plan(Migration.Discover("asa",src).Single(),false,true);var i=New("asa","atarget");Migration.Apply(i,plan,x=>{},false);var j=new Instance(i.Root);Assert(j.Settings.ArkUseStore,"store flag");
   Assert(File.Exists(Path.Combine(j.GameDataRoot,@"SavedArks\TheIsland_WP\knownid.arkprofile"))&&!File.Exists(Path.Combine(j.GameDataRoot,@"SavedArks\TheIsland_WP\LocalPlayer.arkprofile"))&&Directory.GetFiles(i.Root,"LocalPlayer.arkprofile",SearchOption.AllDirectories).Length==1,"identity sidecar");Assert(File.Exists(Path.Combine(j.GameDataRoot,@"Config\WindowsServer\Game.ini")),"config");
   MarkInstalled(j);Assert(Adapters.Prepare(j).Arguments.Contains("-usestore"),"store CLI");
  });
  Test("7DTD world migration includes exact map, generated map, player and region",()=>{
   string src=Path.Combine(fixture,"native-seven");Set(Path.Combine(src,@"Saves\Pregen08k02\nat\Region\r.0.0.7rg"),"region");Set(Path.Combine(src,@"Saves\Pregen08k02\nat\Player\EOS_x.ttp"),"player");Set(Path.Combine(src,@"GeneratedWorlds\Pregen08k02\map_info.xml"),"<MapInfo><property name='HeightMapSize' value='8192,8192'/></MapInfo>");Set(Path.Combine(src,@"GeneratedWorlds\Pregen08k02\terrain.raw"),"terrain");
   var c=Migration.Discover("7dtd",Path.Combine(src,@"Saves\Pregen08k02\nat")).Single();var plan=Migration.Plan(c,false,false);var i=New("7dtd","starget","Navezgane");Migration.Apply(i,plan,x=>{},false);
   var j=new Instance(i.Root);Assert(j.Settings.World=="nat"&&j.Settings.MapName=="Pregen08k02","native name/map");Assert(File.ReadAllText(Path.Combine(j.Data,@"GeneratedWorlds\Pregen08k02\terrain.raw"))=="terrain"&&File.Exists(Path.Combine(j.Data,@"Saves\Pregen08k02\nat\Player\EOS_x.ttp")),"generated map + identity");
  });
  Test("PZ Host world migration preserves matching config, player DB and exact account names",()=>{
   string src=Path.Combine(fixture,"native-pz");Set(Path.Combine(src,@"Saves\Multiplayer\Coop\players.db"),"players");Set(Path.Combine(src,@"Saves\Multiplayer\Coop\vehicles.db"),"vehicles");Set(Path.Combine(src,@"Server\Coop.ini"),"WorkshopItems=123\r\nMods=ModA\r\nMap=Muldraugh");Set(Path.Combine(src,@"Server\Coop_SandboxVars.lua"),"sandbox");Set(Path.Combine(src,@"Server\Other.ini"),"unrelated");Set(Path.Combine(src,@"db\Coop.db"),"accounts");Set(Path.Combine(src,@"Saves\Multiplayer\Coop_player\client.dat"),"client");
   var plan=Migration.Plan(Migration.Discover("pz",src).Single(),true,false);var i=New("pz","ptarget");Migration.Apply(i,plan,x=>{},false);var j=new Instance(i.Root);
   Assert(j.Settings.World=="Coop"&&!j.Settings.PzModsConfigured,"world");
   Assert(File.Exists(Path.Combine(j.Data,@"Saves\Multiplayer\Coop\players.db"))&&File.Exists(Path.Combine(j.Data,@"db\Coop.db"))&&!File.Exists(Path.Combine(j.Data,@"Server\Other.ini")),"DB and scoped config");
   Assert(Mods.CurrentPzWorkshop(j)=="123"&&Mods.CurrentPzMods(j)=="ModA"&&Directory.GetFiles(j.Root,"client.dat",SearchOption.AllDirectories).Length==1,"mods + client");
  });
  Test("portable migration ZIP SHA verified, tamper flagged, no live overwrite",()=>{
   string src=Path.Combine(fixture,"native-export");Set(Path.Combine(src,@"worlds_local\ExportWorld.db"),"db");Set(Path.Combine(src,@"worlds_local\ExportWorld.fwl"),"meta");
   var plan=Migration.Plan(Migration.Discover("valheim",src).Single(),false,false);
   string dir=Path.Combine(fixture,"exports");Directory.CreateDirectory(dir);string zip=Path.Combine(dir,"portable.zip");Migration.Export(plan,zip,x=>{},false);var ix=Migration.VerifyPackage(zip,x=>{});Assert(ix.Files.Count==2,"manifest");
   var i=New("valheim","ziptarget");Migration.ImportPackage(i,zip,x=>{});Assert(File.Exists(Path.Combine(i.Data,@"worlds_local\ExportWorld.db")),"restore");
   Reject(()=>Migration.ImportPackage(i,zip,x=>{}));
   using(var fs=File.Open(zip,FileMode.Open,FileAccess.ReadWrite))using(var z=new ZipArchive(fs,ZipArchiveMode.Update)){using(var es=z.GetEntry("data/worlds_local/ExportWorld.db").Open()){es.Position=0;es.WriteByte(0);}}
   Reject(()=>Migration.VerifyPackage(zip,null));
  });
  Test("PZ singleplayer backup is not automatic multiplayer conversion",()=>{
   string root=Path.Combine(fixture,"native-pz-sp");string src=Path.Combine(root,@"Saves\Sandbox\Solo");Set(Path.Combine(src,"map.bin"),"singleplayer");
   var c=Migration.Discover("pz",src).Single();Assert(!c.Importable,"manual only");var p=Migration.Plan(c,false,false);var i=New("pz","solo-target");Reject(()=>Migration.Apply(i,p,x=>{},false));
  });
  Test("running or uncertain source instance blocks migration",()=>{
   var old=New("valheim","live-source");Safe.Write(old.RunPath,new LaunchState{Phase="Launching",Nonce="fixture"});Set(Path.Combine(old.Data,@"worlds_local\World.db"),"x");Set(Path.Combine(old.Data,@"worlds_local\World.fwl"),"y");
   var c=Migration.Discover("valheim",old.Data).Single();Reject(()=>Migration.CheckSourceStopped(c));
  });
  Test("ASA mods numeric validation and exact CurseForge args",()=>{var i=New("asa","amods");MarkInstalled(i);Mods.SaveArk(i,"123, 456;123");Assert(i.Settings.ArkModIds=="123,456","dedup");Reject(()=>Mods.SaveArk(i,"123;evil"));Assert(Adapters.Prepare(i).Arguments.Contains("-mods=123,456")&&!Adapters.Prepare(i).Arguments.Contains("-dev"),"CLI");});
  Test("PZ Workshop and mod ID values, installed config preserved",()=>{var i=New("pz","pmods");MarkInstalled(i);PzFixtureVersion.Install41(i.Install);Set(i.Exe,"\".\\jre64\\bin\\java.exe\" -cp %PZ_CLASSPATH% zombie.network.GameServer\r\nPAUSE\r\n");Set(Mods.PzIni(i),"Map=Muldraugh\r\nOtherSetting=Keep\r\n");Mods.SavePz(i,"111;222","ModA;ModB");var p=Adapters.Prepare(i);string ini=File.ReadAllText(Mods.PzIni(i));Assert(ini.Contains("WorkshopItems=111;222")&&ini.Contains("Mods=ModA;ModB")&&ini.Contains("Map=Muldraugh")&&ini.Contains("OtherSetting=Keep"),"mods and preserve");Reject(()=>Mods.SavePz(i,"111",""));});
  Test("7DTD local mod metadata and no overwrite",()=>{var i=New("7dtd","smods");MarkInstalled(i);string src=Path.Combine(fixture,"local-mod");Set(Path.Combine(src,"ModInfo.xml"),"<xml><Name value='TestMod'/><Version value='1'/></xml>");Set(Path.Combine(src,@"Config\items.xml"),"<configs/>");string d=Mods.ImportLocal(i,src,x=>{});Assert(File.Exists(Path.Combine(d,@"Config\items.xml"))&&d.EndsWith("TestMod"),"mod copy");Reject(()=>Mods.ImportLocal(i,src,x=>{}));});
  Test("Valheim local plugin verifies loader, preserves original and rejects repeat",()=>{var i=New("valheim","vmods");MarkInstalled(i);string src=Path.Combine(fixture,"plugin");Set(Path.Combine(src,"myplugin.dll"),"synthetic text only");Reject(()=>Mods.ImportLocal(i,src,x=>{}));Set(Path.Combine(i.Install,"winhttp.dll"),"synthetic");Set(Path.Combine(i.Install,@"BepInEx\core\BepInEx.dll"),"synthetic");Directory.CreateDirectory(Path.Combine(i.Install,@"BepInEx\plugins"));string dest=Mods.ImportLocal(i,src,x=>{});Assert(File.Exists(Path.Combine(dest,"myplugin.dll")),"copied");Reject(()=>Mods.ImportLocal(i,src,x=>{}));});
  Test("7DTD actual map_info discovery and RWG template-only sizes",()=>{
   var i=New("7dtd","settings7","");MarkInstalled(i);
   Set(Path.Combine(i.Install,@"Data\Worlds\TestMap\map_info.xml"),"<MapInfo><property name='HeightMapSize' value='10240,10240'/></MapInfo>");Directory.CreateDirectory(Path.Combine(i.Install,@"Data\Worlds\FakeMap"));
   string stock="<ServerSettings><!-- World Settings --><property name='GameWorld' value='TestMap'/><property name='GameName' value='Testing'/><property name='WorldGenSeed' value='Seed'/><property name='WorldGenSize' value='8192'/> <!-- allowed 6144, 8192, 10240 --><property name='SandboxCode' value='DEFAULT'/><property name='FutureOption' value='keep'/></ServerSettings>";Set(Path.Combine(i.Install,"serverconfig.xml"),stock);
   var m=SevenConfig.Read(i);Assert(m.Maps.Any(x=>x.Id=="TestMap"&&x.Size=="10240 × 10240")&&!m.Maps.Any(x=>x.Id=="FakeMap")&&m.RwgSizes.SequenceEqual(new[]{6144,8192,10240}),"metadata and sizes");
   m.Properties.Single(x=>x.Name=="SandboxCode").Value="EXPORTEDCODE";m.ReviewedCode="EXPORTEDCODE";m.Properties.Single(x=>x.Name=="FutureOption").Value="keep";
   var rwg=m.Maps.Single(x=>x.IsRwg);SevenConfig.Save(m,rwg,"SeedX","8192");var j=new Instance(i.Root);
   Assert(j.Settings.MapName=="RWG"&&j.Settings.WorldGenSize=="8192"&&SevenConfig.Property(SevenConfig.LoadXml(j.PrivateXml),"SandboxCode")=="EXPORTEDCODE","saved");
   Assert(File.ReadAllText(Path.Combine(j.Install,"serverconfig.xml"))==stock&&SevenConfig.Property(SevenConfig.LoadXml(j.PrivateXml),"FutureOption")=="keep","stock preserved");
   j.Settings.WorldGenSize="9999";Reject(()=>SevenConfig.ValidateMap(j,j.Settings,SevenConfig.LoadXml(Path.Combine(j.Install,"serverconfig.xml"))));
  });
  Test("ASA native INI editor preserves repeated/unknown entries and writes verified fields",()=>{
   var i=New("asa","advanced");string path=NativeIni.PathFor(i,"GameUserSettings.ini");Set(path,"[ServerSettings]\r\nXPMultiplier=1\r\nCustomFuture=keep\r\nRCONEnabled=False\r\n[Mod]\r\nRepeat=1\r\nRepeat=2\r\n");var fields=NativeIni.Read(i);fields.Single(f=>f.Key=="XPMultiplier").Value="2.5";fields.Single(f=>f.Key=="TamingSpeedMultiplier").Value="3";NativeIni.Save(i,fields);
   string text=File.ReadAllText(path);Assert(text.Contains("XPMultiplier=2.5")&&text.Contains("TamingSpeedMultiplier=3")&&text.Contains("CustomFuture=keep")&&text.Contains("Repeat=1")&&text.Contains("Repeat=2")&&text.Contains("RCONEnabled=False"),"INI preservation");
   Assert(fields.Where(f=>f.Key=="Repeat").All(f=>f.Locked),"duplicates locked");
  });
 }
 static void V3(){
  Test("VDF parser escapes, quoted braces, comments, malformed and duplicates",()=>{
   string raw="\"libraryfolders\" { // comment\n \"0\" { \"path\" \"D:\\\\Steam Lib\" \"note\" \"quoted \\\"text\\\"\" \"brace\" \"{\" } }";
   var n=Vdf.Parse(raw).Get("libraryfolders").Get("0");Assert(n.Value("path")==@"D:\Steam Lib"&&n.Value("note")=="quoted \"text\""&&n.Value("brace")=="{","quoted data");
   Reject(()=>Vdf.Parse("\"a\" { \"b\" \"c\""));Reject(()=>Vdf.Parse("\"a\" \"b\" \"a\" \"c\""));Reject(()=>Vdf.Parse("\"a\""));
  });
  Test("Steam multi-library manifests exact AppID and safe paths",()=>{
   string steam=Path.Combine(fixture,"steam-main"),lib=Path.Combine(fixture,"Steam Library Extra");string escaped=lib.Replace("\\","\\\\");
   Set(Path.Combine(steam,@"steamapps\libraryfolders.vdf"),"\"libraryfolders\" { \"0\" { \"path\" \""+steam.Replace("\\","\\\\")+"\" } \"1\" { \"path\" \""+escaped+"\" } }");
   var paths=SteamCatalog.Libraries(steam);Assert(paths.Count==2&&paths.Contains(lib,StringComparer.OrdinalIgnoreCase),"libraries");
   Directory.CreateDirectory(Path.Combine(lib,@"steamapps\common\7 Days To Die"));Set(Path.Combine(lib,@"steamapps\appmanifest_251570.acf"),"\"AppState\" {\"appid\" \"251570\" \"installdir\" \"7 Days To Die\" \"StateFlags\" \"4\"}");
   var hit=SteamCatalog.Manifest(lib,"251570",false);Assert(hit!=null&&hit.Path.EndsWith("7 Days To Die"),"exact client manifest");
   Set(Path.Combine(lib,@"steamapps\appmanifest_294420.acf"),"\"AppState\" {\"appid\" \"251570\" \"installdir\" \"7 Days To Die\"}");Assert(SteamCatalog.Manifest(lib,"294420",true)==null,"not matching ID");
   Set(Path.Combine(lib,@"steamapps\appmanifest_896660.acf"),"\"AppState\" {\"appid\" \"896660\" \"installdir\" \"..\\\\wrong\"}");Assert(SteamCatalog.Manifest(lib,"896660",true)==null,"traversal reject");
  });
  Test("Steam game/client/server ID mapping",()=>{Assert(String.Join(",",SteamCatalog.IDs("valheim"))=="892970,896660"&&String.Join(",",SteamCatalog.IDs("asa"))=="2399830,2430930"&&String.Join(",",SteamCatalog.IDs("7dtd"))=="251570,294420"&&String.Join(",",SteamCatalog.IDs("pz"))=="108600,380870","IDs");});
  Test("automatic Valheim rescue discovery real chunk layout and older backup status",()=>{
   string root=Path.Combine(fixture,"rescue-synthetic");string w=Path.Combine(root,"sampleworld");Set(Path.Combine(w,"_main.461.db2"),"db");Set(Path.Combine(w,"_main.461.fwl2"),"fwl");Set(Path.Combine(w,"_main.461.chunks"),"chunk-index");Set(Path.Combine(w,"_main.461.ok"),"ok");Set(Path.Combine(w,"00.chunk"),"chunk");
   string old=Path.Combine(root,"sampleworld_backup_auto-20260101");Set(Path.Combine(old,"_main.10.db2"),"db");Set(Path.Combine(old,"_main.10.fwl2"),"fwl");
   var scope=new DiscoveryScope();scope.RescueRoots.Add(root);var r=Discovery.Scan("valheim",scope).GetAwaiter().GetResult();
   var hit=r.Worlds.Single(x=>x.World=="sampleworld");Assert(hit.Importable&&hit.Confidence.Contains("1 chunks")&&hit.Path==w,"rescue discovery");Assert(r.Worlds.Single(x=>x.World.StartsWith("sampleworld_backup")).Importable==false,"backup name conservative");
  });
  Test("automatic 7DTD Pregen native discovery without regeneration",()=>{
   string root=Path.Combine(fixture,"findseven");Set(Path.Combine(root,@"Saves\Pregen08k02\nat\main.ttw"),"world");Set(Path.Combine(root,@"Saves\Pregen08k02\nat\Player\EOS_x.ttp"),"player");
   var scope=new DiscoveryScope();scope.RescueRoots.Add(root);var r=Discovery.Scan("7dtd",scope).GetAwaiter().GetResult();var hit=r.Worlds.Single();Assert(hit.World=="nat"&&hit.Map=="Pregen08k02"&&hit.Notes.Contains("GeneratedWorlds"),"target map and missing dependency");
  });
  Test("automatic ASA and PZ native discovery",()=>{
   string asa=Path.Combine(fixture,"findasa");Set(Path.Combine(asa,@"SavedArksLocal\TheIsland_WP\TheIsland_WP.ark"),"ark");
   var sa=new DiscoveryScope();sa.LocalRoots.Add(asa);Assert(Discovery.Scan("asa",sa).GetAwaiter().GetResult().Worlds.Single().World=="TheIsland_WP","ASA");
   string pz=Path.Combine(fixture,"findpz");Set(Path.Combine(pz,@"Saves\Multiplayer\Host\players.db"),"players");Set(Path.Combine(pz,@"Server\Host.ini"),"cfg");Set(Path.Combine(pz,@"db\Host.db"),"db");
   var sp=new DiscoveryScope();sp.LocalRoots.Add(pz);Assert(Discovery.Scan("pz",sp).GetAwaiter().GetResult().Worlds.Single().Importable,"PZ");
  });
  Test("known game ZIP discovery and native selective extraction",()=>{
   string dir=Path.Combine(fixture,"nativezip");Directory.CreateDirectory(dir);string zip=Path.Combine(dir,"before-NPS.zip");
   using(var fs=File.Create(zip))using(var z=new ZipArchive(fs,ZipArchiveMode.Create)){foreach(var name in new[]{"saves/worlds_local/sampleworld/_main.461.db2","saves/worlds_local/sampleworld/_main.461.fwl2","saves/worlds_local/sampleworld/0.chunk","saves/worlds_local/other/unrelated.txt","saves/characters_local/hero.fch"})using(var w=new StreamWriter(z.CreateEntry(name).Open()))w.Write(name);}
   var hit=ArchiveDiscovery.Find(zip,"valheim","fixture").Single();Assert(hit.World=="sampleworld"&&hit.ArchiveFiles.Count==4,"selective archive");
   var i=New("valheim","zip-native");Migration.ImportFoundArchive(i,hit,false,x=>{});Assert(File.Exists(Path.Combine(i.Data,@"worlds_local\sampleworld\0.chunk"))&&!Directory.Exists(Path.Combine(i.Data,@"worlds_local\other")),"selected world only");
   string bad=Path.Combine(dir,"bad.zip");using(var fs=File.Create(bad))using(var z=new ZipArchive(fs,ZipArchiveMode.Create)){using(var w=new StreamWriter(z.CreateEntry("../evil").Open()))w.Write("x");}Reject(()=>ArchiveDiscovery.Find(bad,"valheim","fixture"));
   string unrelated=Path.Combine(dir,"random.zip");using(var fs=File.Create(unrelated))using(var z=new ZipArchive(fs,ZipArchiveMode.Create)){using(var w=new StreamWriter(z.CreateEntry("hello.txt").Open()))w.Write("x");}Assert(ArchiveDiscovery.Find(unrelated,"valheim","fixture").Count==0,"not a save");
  });
  Test("Rockmen hash backup discovered and imported by selected world metadata",()=>{
   var a=New("valheim","old-backup-source");Set(Path.Combine(a.Data,@"worlds_local\Testing.db"),"world");string zip=Backup.Make(a,x=>{});
   var w=ArchiveDiscovery.Find(zip,"valheim","backup").Single();Assert(w.ArchiveKind=="backup","manifest");var target=New("valheim","old-backup-target");Migration.ImportFoundArchive(target,w,false,x=>{});Assert(File.Exists(Path.Combine(target.Data,@"worlds_local\Testing.db")),"copy");
  });
  Test("observed stop auto backup local + independently selected copy, preserve generations",()=>{
   var i=New("valheim","protect");Set(Path.Combine(i.Data,@"worlds_local\Testing.db"),"world");Set(Path.Combine(i.Data,@"worlds_local\Testing.fwl"),"meta");
   string mirror=Path.Combine(fixture,"mirror-fixture");Directory.CreateDirectory(mirror);i.Settings.IndependentBackupRoot=mirror;Safe.Write(i.Config,i.Settings);
   var me=Process.GetCurrentProcess();var s=new LaunchState{Nonce="fixture",Phase="BackingUp",HostPid=me.Id,HostTicks=me.StartTime.ToUniversalTime().Ticks,ExitCode=0};Safe.Write(i.RunPath,s);
   PostStop.AfterExit(i,s,true,x=>{});var r=PostStop.Receipt(i);Assert(File.Exists(r.LastLocalPath)&&File.Exists(r.LastIndependentPath)&&r.LastLocalHash==r.LastIndependentHash&&r.SameVolume,"two verified files but same physical volume warning");
   Assert(Backup.Verify(r.LastLocalPath,null).ShutdownQuality=="graceful-requested","quality");string old=r.LastLocalPath;
   s.ExitCode=1;Safe.Write(i.RunPath,s);PostStop.AfterExit(i,s,false,x=>{});var next=PostStop.Receipt(i);
   Assert(File.Exists(old)&&next.LastLocalPath!=old&&Backup.Verify(next.LastLocalPath,null).ShutdownQuality=="unverified-exit","new unverified generation never overwrites prior");
  });
  Test("missing independent destination leaves verified local backup and failure",()=>{
   var i=New("valheim","protect-fallback");Set(Path.Combine(i.Data,"world.dat"),"save");i.Settings.IndependentBackupRoot=Path.Combine(fixture,"missing-nas");Safe.Write(i.Config,i.Settings);var me=Process.GetCurrentProcess();var s=new LaunchState{Nonce="fixture",Phase="BackingUp",HostPid=me.Id,HostTicks=me.StartTime.ToUniversalTime().Ticks,ExitCode=0};Safe.Write(i.RunPath,s);
   PostStop.AfterExit(i,s,true,x=>{});var r=PostStop.Receipt(i);Assert(File.Exists(r.LastLocalPath)&&String.IsNullOrEmpty(r.LastIndependentPath)&&r.IndependentStatus.Contains("Не подтверждено"),"local fallback");Assert(!Directory.Exists(i.Settings.IndependentBackupRoot),"no remote folder created implicitly");
  });
  Test("Valheim client native export only empty exact folder, never replace same world",()=>{
   var i=New("valheim","clientexport");Set(Path.Combine(i.Data,@"worlds_local\Testing\_main.1.db2"),"world");Set(Path.Combine(i.Data,@"worlds_local\Testing\_main.1.fwl2"),"meta");Set(Path.Combine(i.Data,@"worlds_local\Testing\one.chunk"),"chunk");
   string client=Path.Combine(fixture,@"fake-client\worlds_local");Directory.CreateDirectory(client);
   ClientWorldExport.CopyValheim(i,client,false,x=>{});string f=Path.Combine(client,@"Testing\one.chunk");Assert(File.ReadAllText(f)=="chunk","copy");Reject(()=>ClientWorldExport.CopyValheim(i,client,false,x=>{}));Assert(File.ReadAllText(f)=="chunk","original untouched");
  });
 }
 [STAThread] static void V4(){
  Test("exact manifest confirms complete installation, rejects wrong AppID, incomplete, missing executable",()=>{
   var i=New("valheim","v4-proof");MarkInstalled(i);Assert(SteamReceipt.Check(i.Install,i.Settings.Game).Complete&&i.Installed,"proof");
   WriteManifest(i,"6");Assert(!SteamReceipt.Check(i.Install,i.Settings.Game).Complete,"update required");
   WriteManifest(i,"4","892970");Assert(!SteamReceipt.Check(i.Install,i.Settings.Game).Complete,"client app");
   WriteManifest(i,"4",null,"99");Assert(!SteamReceipt.Check(i.Install,i.Settings.Game).Complete,"unfinished bytes");
   WriteManifest(i);File.Delete(i.Exe);Assert(!SteamReceipt.Check(i.Install,i.Settings.Game).Complete,"missing executable");
  });
  Test("Steam update phases, truthful byte counts and phase-specific rolling rate",()=>{
   var m=new SteamMeter();var t=new DateTime(2026,1,1);
   var p=m.Feed("[ 93%] Downloading update (43,472 of 43,472 KB)...",t);Assert(p.Kind=="boot-download"&&p.Current==43472L*1024&&p.Fraction==1&&p.Rate<0,"bootstrap");
   p=m.Feed("[----] Extracting package...",t.AddSeconds(1));Assert(p.Kind=="boot-install"&&p.Fraction<0,"extract distinct");
   m.Feed(" Update state (0x61) downloading, progress: 10.00 (100 / 1000)",t.AddSeconds(2));
   m.Feed(" Update state (0x61) downloading, progress: 20.00 (200 / 1000)",t.AddSeconds(3));
   p=m.Feed(" Update state (0x61) downloading, progress: 30.00 (300 / 1000)",t.AddSeconds(4));Assert(p.Current==300&&p.Total==1000&&p.Rate==100&&p.Eta==7,"rolling");
   p=m.Feed(" Update state (0x81) verifying update, progress: 5.80 (58 / 1000)",t.AddSeconds(5));Assert(p.Rate<0&&p.Eta<0&&p.Kind=="app:verifying update","reset phase");
   p=m.Feed(" Update state (0x0) unknown, progress: 0.00 (0 / 0)",t.AddSeconds(6));Assert(p.Fraction<0&&p.Eta<0,"unknown");
  });
  Test("Steam retry rules distinguish restart before app, real error, exact success",()=>{
   var i=New("valheim","v4-attempt");MarkInstalled(i);var proof=SteamReceipt.Check(i.Install,i.Settings.Game);
   var a=new SteamAttempt("896660");a.ExitCode=7;a.Observe("[----] Update complete, launching...");Assert(a.CanRelaunch&&!a.Accepted(proof),"bootstrap only");
   a.Observe("Success! App '896660' fully installed.");Assert(a.Accepted(proof)&&!a.CanRelaunch,"parent restarted, exact success and manifest");
   a.Observe("ERROR! App '896660' state is 0x202");Assert(!a.Accepted(proof)&&!a.CanRelaunch,"error dominates");
   var b=new SteamAttempt("896660");b.Observe("Success! App '892970' fully installed.");Assert(!b.Accepted(proof),"wrong app");
   var c=new SteamAttempt("896660");c.ExitCode=0;Assert(!c.Accepted(proof),"stale proof without new success");
  });
  Test("Steam meter normalizes updater Russian mojibake and does not fabricate phase progress",()=>{
   var m=new SteamMeter();var t=DateTime.UtcNow;var bad=Encoding.GetEncoding(1251).GetString(Encoding.UTF8.GetBytes("[ 50%] Загрузка обновления (1 из 2 КБ)..."));
   var p=m.Feed(bad,t);Assert(p!=null&&p.Kind=="boot-download"&&p.Current==1024&&p.Total==2048,"decode");
   Assert(m.Feed("some unrelated raw line",t)==null,"no fabricated progress");
  });
  Test("verified old profile same-volume transfer preserves bytes, installed status and original settings",()=>{
   var old=New("valheim","v4-legacy");old.Settings.Schema=3;Safe.Write(old.Config,old.Settings);MarkInstalled(old);Safe.Write(old.OperationPath,new InstallState{Phase="Failed",Detail="old self-updater false failure"});
   Set(Path.Combine(old.Data,"world.bin"),"original save");string cfg=Safe.Hash(old.Config),exe=Safe.Hash(old.Exe),data=Safe.Hash(Path.Combine(old.Data,"world.bin"));
   string z=Path.Combine(old.Backups,"preserve-fixture.zip");Set(z,"synthetic verified backup");Safe.Write(PostStop.ReceiptPath(old),new ProtectionReceipt{LastLocalPath=z,LastLocalHash=Safe.Hash(z),LocalStatus="verified"});
   string dest=Path.Combine(fixture,"v4-target");Directory.CreateDirectory(dest);
   var next=Adoption.Transfer(new Instance(old.Root),dest,x=>{},true);
   Assert(!Directory.Exists(old.Root)&&next.Settings.Schema==5&&next.Installed&&Safe.Hash(next.Exe)==exe&&Safe.Hash(Path.Combine(next.Data,"world.bin"))==data,"move");
   var orig=Directory.GetFiles(next.Root,"instance-original.xml",SearchOption.AllDirectories).Single();Assert(Safe.Hash(orig)==cfg,"config preserved");var protect=PostStop.Receipt(next);Assert(protect.LastLocalPath==Path.Combine(next.Backups,"preserve-fixture.zip")&&Safe.Hash(protect.LastLocalPath)==protect.LastLocalHash,"protection receipt rebased and verified");
  });
  Test("legacy transfer rejects busy profile, destination conflict and stale absolute references",()=>{
   var o=New("valheim","v4-busy");o.Settings.Schema=3;Safe.Write(o.Config,o.Settings);Safe.Write(o.RunPath,new LaunchState{Phase="Running"});string d=Path.Combine(fixture,"v4-reject");Directory.CreateDirectory(d);
   Reject(()=>Adoption.Transfer(new Instance(o.Root),d,x=>{},true));Assert(Directory.Exists(o.Root),"busy source kept");
   var a=New("asa","v4-path");a.Settings.Schema=3;Safe.Write(a.Config,a.Settings);Set(Path.Combine(a.Install,@"ShooterGame\Saved\Config\WindowsServer\Game.ini"),"Path="+a.Root);
   Reject(()=>Adoption.Transfer(new Instance(a.Root),d,x=>{},true));Assert(Directory.Exists(a.Root),"path source kept");
   var b=New("valheim","v4-conflict");b.Settings.Schema=3;Safe.Write(b.Config,b.Settings);Directory.CreateDirectory(Path.Combine(d,b.Settings.Id));Reject(()=>Adoption.Transfer(new Instance(b.Root),d,x=>{},true));Assert(Directory.Exists(b.Root),"conflict source kept");
  });
  Test("mock SteamCMD self-relaunch: await child and drain exact terminal result",()=>{
   string mock=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"mock\steamcmd.exe");Assert(File.Exists(mock),"synthetic mock executable");
   var i=New("valheim","v4-mock");MarkInstalled(i);var lines=new List<string>();var progress=new List<SteamProgress>();
   var a=SteamRunner.Run(mock,new[]{"--parent"},"896660",true,p=>{},s=>lines.Add(s),p=>progress.Add(p));
   Assert(a.ExitCode==7&&a.Restart&&!a.Timeout&&!SteamRunner.Active(mock),"child completion: exit="+a.ExitCode+"; restart="+a.Restart+"; success="+a.Success+"; timeout="+a.Timeout+"; lines="+String.Join("|",lines));
   Assert(progress.Any(x=>x.Kind=="boot-download"),"bootstrap raw");
   if(!a.Success){
    Assert(a.CanRelaunch,"parent had no game confirmation; bounded retry required");
    var second=SteamRunner.Run(mock,new[]{"--app"},"896660",false,p=>{},s=>lines.Add(s),p=>progress.Add(p));
    Assert(second.Accepted(SteamReceipt.Check(i.Install,i.Settings.Game)),"fresh exact terminal response");
   }else Assert(a.Accepted(SteamReceipt.Check(i.Install,i.Settings.Game)),"inherited child output");
   Assert(progress.Any(x=>x.Kind=="app:downloading")&&lines.Any(x=>x.Contains("fully installed")),"raw app progress");
  });
 }
 static void V5(){
  Test("legacy v0.4 graceful-stop pin rejects mismatched identity and state (no live request)",()=>{
   string nonce=new string('a',48);Assert(LegacyControl.Compatible(4,"valheim","ROCKMEN-ROOT-V4",nonce,"Ready",true,true,true),"matching descriptor");
   Assert(!LegacyControl.Compatible(3,"valheim","ROCKMEN-ROOT-V3",nonce,"Ready",true,true,true),"old protocol");
   Assert(!LegacyControl.Compatible(4,"valheim","ROCKMEN-ROOT-V4",nonce,"Stopping",true,true,true),"stopping");
   Assert(!LegacyControl.Compatible(4,"valheim","ROCKMEN-ROOT-V4",nonce,"Ready",true,false,true),"game identity");
   Assert(!LegacyControl.Compatible(4,"valheim","ROCKMEN-ROOT-V4",nonce,"Ready",true,true,false),"old executable integrity");Assert(!LegacyControl.Compatible(4,"valheim","ROCKMEN-ROOT-V4","bad","Ready",true,true,true),"nonce");
  });
  Test("incremental tail exact bytes, partial lines and multi-byte UTF8 split",()=>{
   string p=Path.Combine(fixture,"tail.txt");Set(p,"first\r\n");var tail=new FileTailCursor(p);Assert(tail.Read()=="first\r\n","initial");Assert(tail.Read()=="","unchanged");
   byte[] u=Encoding.UTF8.GetBytes("Журнал\r\n");using(var f=new FileStream(p,FileMode.Append)){f.Write(u,0,1);}Assert(tail.Read()=="","half UTF8");
   using(var f=new FileStream(p,FileMode.Append)){f.Write(u,1,u.Length-2);}Assert(tail.Read()=="","partial newline");
   using(var f=new FileStream(p,FileMode.Append)){f.Write(u,u.Length-1,1);}Assert(tail.Read()=="Журнал\r\n","valid complete UTF8");
   Assert(tail.Read()=="","no duplicates");
  });
  Test("incremental tail handles rotation and same-path truncate/regrow",()=>{
   string p=Path.Combine(fixture,"rotate.txt");Set(p,"old\r\n");var tail=new FileTailCursor(p);Assert(tail.Read()=="old\r\n","old");
   File.Move(p,p+".previous");Set(p,"newer\r\n");string a=tail.Read();Assert(a.Contains("Журнал обновлён")&&a.EndsWith("newer\r\n"),"rotated");
   Set(p,"replaced and larger\r\n");string b=tail.Read();Assert(b.Contains("Журнал обновлён")&&b.EndsWith("replaced and larger\r\n"),"same identity rewritten");
   Assert(tail.Read()=="","no repeat");
  });
  Test("bounded log queue batches without per-message UI invoke",()=>{var b=new StableLogBatch();for(int n=0;n<2000;n++)b.Offer("line "+n+"\r\n");string a=b.Pull();Assert(a.Contains("Пропущено устаревших сообщений")&&a.Length<60000,"bounded queue");b.Reset();Assert(b.Pull()=="","reset");});
  Test("Valheim admin exact ID preserved list and idempotent grant/revoke",()=>{
   string x="Steam_76561198000000001",y="Steam_76561198000000002";byte[] bytes=Encoding.UTF8.GetBytes("# comment\r\n"+x+"\r\n"+y+"\n");
   byte[] grant=AdminTools.ChangeValheimBytes(bytes,x,true);Assert(grant.SequenceEqual(bytes),"idempotent");
   string revoked=Encoding.UTF8.GetString(AdminTools.ChangeValheimBytes(bytes,x,false));Assert(revoked=="# comment\r\n"+y+"\n","only exact ID removed");
   Reject(()=>AdminTools.ValheimId("Steam_1;quit"));Reject(()=>AdminTools.ValheimId("Steam_123"));Assert(AdminTools.ValheimId(x)==x,"exact");
  });
  Test("7DTD admin XML preserves other users and rejects unknown/special inputs",()=>{
   string a="0123456789abcdef0123456789abcdef",b="1123456789abcdef0123456789abcdef";
   byte[] before=Encoding.UTF8.GetBytes("<adminTools><admins><user platform='EOS' userid='"+a+"' permission_level='1' name='Other'/></admins><permissions><permission cmd='test' permission_level='5'/></permissions></adminTools>");
   byte[] after=AdminTools.ChangeSevenBytes(before,"EOS",b,"Test",true);var doc=XDocument.Parse(Encoding.UTF8.GetString(after));
   Assert(doc.Root.Element("admins").Elements().Count()==2&&doc.Root.Element("permissions").Elements().Count()==1,"preserve");
   var revoked=XDocument.Parse(Encoding.UTF8.GetString(AdminTools.ChangeSevenBytes(after,"EOS",b,"Test",false)));Assert(revoked.Root.Element("admins").Elements().Count()==1,"revoke only exact");
   Reject(()=>AdminTools.ChangeSevenBytes(before,"Steam","76561198000000001","Test",true));Reject(()=>AdminTools.ChangeSevenBytes(before,"EOS","bad","Test",true));
   Assert(AdminTools.PzCommand("Test",false)=="help setaccesslevel"&&AdminTools.PzCommand("Test",true)=="setaccesslevel \"Test\" admin","manual PZ version gate");Reject(()=>AdminTools.SevenCommand("x\";quit",true));
  });
  Test("Valheim admin file actual fixture backup and stopped-only grant/revoke",()=>{
   var i=New("valheim","admin-fixture");string path=AdminTools.ValheimPath(i),a="Steam_76561198000000001",b="Steam_76561198000000002";
   Set(path,b+"\r\n");string h=Safe.Hash(path);AdminTools.ChangeValheim(i,a,true);Assert(File.ReadAllText(path).Contains(a)&&File.ReadAllText(path).Contains(b),"grant fixture");Assert(Directory.GetFiles(i.Backups,"admin-*.bak").Any(x=>Safe.Hash(x)==h),"verified exact backup");
   AdminTools.ChangeValheim(i,a,false);Assert(File.ReadAllText(path)==b+"\r\n","revoke preserved other");
   Safe.Write(i.RunPath,new LaunchState{Phase="Running"});Reject(()=>AdminTools.ChangeValheim(i,a,true));Assert(File.ReadAllText(path)==b+"\r\n","active state no write");
  });
 }
 static string FakeShutdown(DateTime local,int generation){
  string t=local.ToString("MM/dd/yyyy HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+": ";
  return String.Join("\r\n",new[]{"Game - OnApplicationQuit","Shutting down","ZNet Shutdown","World save (1/5) Cloud & Backup checks done [1ms] => Save number "+generation,"World save (2/5) Chunks writing done [741ms]","World save (3/5) DB2 writing done [52ms]","World save (4/5) FWL writing done [32ms]","World save (5/5) done. Total time [885ms]"}.Select(x=>t+x));
 }
 static Instance RuntimeFixture(int schema,string game,string suffix){
  string owner=Path.Combine(fixture,"compat-root-"+suffix),id="server-"+suffix,root=Path.Combine(owner,"instances",id);
  Directory.CreateDirectory(root);
  Set(Path.Combine(owner,"rockmen-root.marker"),"ROCKMEN-ROOT-V"+schema);
  foreach(string n in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Path.Combine(root,n));
  var g=Game.By(game);Safe.Write(Path.Combine(root,"instance.xml"),new ServerSettings{Schema=schema,Id=id,GameKey=game,Name="Compatible fixture "+suffix,World="Testing",MapName=game=="7dtd"?"Navezgane":"",Port=g.Port,MaxPlayers=game=="valheim"?10:8,PasswordProtected=Safe.Encrypt("Player123"),AdminProtected=Safe.Encrypt(g.HasAdmin?"Admin12345678":"")});
  var i=new Instance(root);MarkInstalled(i);return i;
 }
 static void V53(){
  Test("Production host identity gate uses the executing EXE, not an old release filename",()=>{
   var i=RuntimeFixture(5,"valheim","production-host-name");string host=System.Windows.Forms.Application.ExecutablePath;string wrong=Path.Combine(fixture,"CoopHarbor-v0.12.1.exe");Set(wrong,"NEVER EXECUTE");
   Reject(()=>RuntimeBridge.PrepareCore(i,wrong,()=>{},false));
   var t=RuntimeBridge.PrepareCore(i,host,()=>{},false);Assert(t.HostPath==host&&t.HostHash==Safe.Hash(host)&&i.Run.Phase=="Launching","production gate accepted exact running EXE");
   Assert(RuntimeBridge.Plan(i,t).FileName==host,"same host planned");
  });
  Test("schemas v0.1–v0.5 launch plan stays in exact installed root, no transfer, preserves profiles",()=>{
   string host=Path.Combine(fixture,"mock-host-v053.exe");Set(host,"NEVER EXECUTE");
   for(int schema=1;schema<=5;schema++){
    var i=RuntimeFixture(schema,"valheim","schema"+schema);string cfg=Safe.Hash(i.Config),manifest=Safe.Hash(Manifest(i)),exe=Safe.Hash(i.Exe),world=Path.Combine(i.Data,"world-fixture");Set(world,"save data");string save=Safe.Hash(world);
    Action gate=()=>{RuntimeBridge.CheckOwner(i,true);RuntimeBridge.IdleCore(i);};
    RuntimeTicket ticket;using(var lease=RuntimeBridge.Acquire(i)){Reject(()=>{using(var second=RuntimeBridge.Acquire(i)){};});ticket=RuntimeBridge.PrepareCore(i,host,gate,true);}
    var plan=RuntimeBridge.Plan(i,ticket);Assert(plan.FileName==host&&plan.WorkingDirectory==i.Root&&plan.Arguments.Contains(i.Config)&&plan.Arguments.Contains(ticket.Nonce),"exact launch folder/same config");
    Assert(i.Run.Phase=="Launching"&&i.Settings.Schema==schema&&Safe.Hash(i.Config)==cfg&&Safe.Hash(i.Exe)==exe&&Safe.Hash(Manifest(i))==manifest&&Safe.Hash(world)==save,"no move/download/overwrite");
    Assert(RuntimeBridge.AcceptCore(i,i.Run,ticket.Nonce,host,true).Schema==schema,"same-schema host ticket");
    Reject(()=>RuntimeBridge.IdleCore(i)); // old manager observes Launching and cannot duplicate.
    Reject(()=>RuntimeBridge.AcceptCore(i,i.Run,new string('d',48),host,true));
   }
  });
  Test("legacy complete manifest with erroneous Failed status is reconciled without download; originals retained",()=>{
   var i=RuntimeFixture(4,"valheim","manifest");string host=Path.Combine(fixture,"mock-runtime-host.exe");Set(host,"NEVER EXECUTE");
   Safe.Write(i.OperationPath,new InstallState{Phase="Failed",Detail="old manager false negative"});string original=Safe.Hash(i.OperationPath);Assert(!i.Installed,"old false negative");
   var t=RuntimeBridge.PrepareCore(i,host,()=>RuntimeBridge.IdleCore(i),true);Assert(i.Installed&&i.Operation.Detail.Contains("без загрузки"),"manifest reassessed");
   Assert(Directory.GetFiles(i.Root,"operation-original.xml",SearchOption.AllDirectories).Any(x=>Safe.Hash(x)==original),"original saved");
   WriteManifest(i,"6");Reject(()=>RuntimeBridge.AcceptCore(i,i.Run,t.Nonce,host,true));Assert(i.Run.Phase=="Launching","no fake launch");
  });
  Test("compatibility gates reject wrong marker, incomplete install and uncertain/active runtime",()=>{
   var i=RuntimeFixture(4,"valheim","reject");string owner=Path.GetDirectoryName(Path.GetDirectoryName(i.Root));Set(Path.Combine(owner,"rockmen-root.marker"),"ROCKMEN-ROOT-V3");Reject(()=>RuntimeBridge.CheckOwner(i,true));Set(Path.Combine(owner,"rockmen-root.marker"),"ROCKMEN-ROOT-V4");
   WriteManifest(i,"6");Reject(()=>RuntimeBridge.CheckOwner(i,true));WriteManifest(i);
   Safe.Write(i.RunPath,new LaunchState{Phase="Ready",Nonce=new String('a',48)});Reject(()=>RuntimeBridge.IdleCore(i));
   Safe.Write(i.RunPath,new LaunchState{Phase="Stopped"});Safe.Write(i.OperationPath,new InstallState{Phase="Busy"});Reject(()=>RuntimeBridge.IdleCore(i));
  });
  Test("v0.5.3 verifies host, game executable, manifest and config hashes between plan and host accept",()=>{
   var i=RuntimeFixture(3,"valheim","tamper");string host=Path.Combine(fixture,"mock-tamper-host.exe");Set(host,"NEVER EXECUTE");
   var t=RuntimeBridge.PrepareCore(i,host,()=>RuntimeBridge.IdleCore(i),true);
   Assert(RuntimeBridge.AcceptCore(i,i.Run,t.Nonce,host,true)!=null,"verified ticket");
   string original=File.ReadAllText(i.Exe);Set(i.Exe,"tampered");Reject(()=>RuntimeBridge.AcceptCore(i,i.Run,t.Nonce,host,true));Set(i.Exe,original);
   string c=File.ReadAllText(i.Config);Set(i.Config,c+"\n");Reject(()=>RuntimeBridge.AcceptCore(i,i.Run,t.Nonce,host,true));Assert(i.Run.Phase=="Launching","no real start");
  });
 }
 static void V51(){
  Test("Valheim exit proof: ordered full save after launch; reject missing stages, old time, new load",()=>{
   DateTime local=DateTime.Now.AddSeconds(-5);string log=FakeShutdown(local,462);var p=RecoveryExit.ParseShutdown(log,DateTime.UtcNow.AddMinutes(-1),DateTime.UtcNow);Assert(p.Generation==462,"generation");
   Reject(()=>RecoveryExit.ParseShutdown(log.Replace("World save (4/5)","missing"),DateTime.UtcNow.AddMinutes(-1),DateTime.UtcNow));Reject(()=>RecoveryExit.ParseShutdown(log,DateTime.UtcNow,DateTime.UtcNow));Reject(()=>RecoveryExit.ParseShutdown(log+"\r\nZNet.LoadWorld",DateTime.UtcNow.AddMinutes(-1),DateTime.UtcNow));
  });
  Test("Recovery v0.5.1 exact world/standalone ZIP and original state backup (synthetic only)",()=>{
   var i=RuntimeFixture(4,"valheim","recovery-fixture");Safe.Write(i.RunPath,new LaunchState{Phase="Ready",Nonce=new String('a',48),HostPid=123,GamePid=456,HostTicks=DateTime.UtcNow.AddMinutes(-2).Ticks,GameTicks=DateTime.UtcNow.AddMinutes(-2).Ticks});
   DateTime d=DateTime.Now.AddSeconds(-8);var proof=RecoveryExit.ParseShutdown(FakeShutdown(d,462),DateTime.UtcNow.AddMinutes(-2),DateTime.UtcNow);
   string world=Path.Combine(i.Data,@"worlds_local\Testing");Directory.CreateDirectory(world);
   byte[] idx=new byte[32];BitConverter.GetBytes((ushort)42).CopyTo(idx,0);BitConverter.GetBytes(2).CopyTo(idx,6);
   idx[10]=0x1c;idx[11]=0x1e;idx[12]=1;BitConverter.GetBytes((uint)11).CopyTo(idx,13);
   idx[21]=0x1e;idx[22]=0x20;idx[23]=1;BitConverter.GetBytes((uint)95).CopyTo(idx,24);
   File.WriteAllBytes(Path.Combine(world,"_main.462.chunks"),idx);File.WriteAllBytes(Path.Combine(world,"_main.462.ok"),BitConverter.GetBytes((uint)42));
   Set(Path.Combine(world,"_main.462.db2"),"db fixture");Set(Path.Combine(world,"_main.462.fwl2"),"fwl fixture");Set(Path.Combine(world,"1e_1c__1_11.chunk"),"chunk A");Set(Path.Combine(world,"20_1e__1_95.chunk"),"chunk B");
   foreach(string f in Directory.GetFiles(world))File.SetLastWriteTimeUtc(f,proof.SaveUtc);
   RecoveryExit.World(proof,world);Assert(proof.Files.Count==6,"two indexed chunks and 4 main files");
   string dstd=Path.Combine(fixture,"recovery-zip");Directory.CreateDirectory(dstd);string a=Path.Combine(dstd,"Testing-gen462.zip");
   using(var fs=File.Create(a))using(var z=new ZipArchive(fs,ZipArchiveMode.Create)){foreach(var f in proof.Files){var e=z.CreateEntry("Testing/"+f.Path);using(var es=e.Open())using(var src=File.OpenRead(Path.Combine(world,f.Path)))src.CopyTo(es);}var meta=z.CreateEntry("SHA256SUMS.txt");using(var w=new StreamWriter(meta.Open(),new UTF8Encoding(false)))foreach(var f in proof.Files)w.WriteLine(f.Hash+" *Testing/"+f.Path);}
   Set(Path.Combine(dstd,"VERIFIED.txt"),"Archive SHA256: "+Safe.Hash(a));Assert(RecoveryExit.VerifyStandalone(proof,a,"Testing"),"readback standalone");
   proof.RunHash=Safe.Hash(i.RunPath);var before=proof.RunHash;var same=proof.Files.Select(f=>f.Hash).ToArray();
   RecoveryExit.Commit(i,proof,()=>proof,()=>i.Run);
   Assert(i.Run.Phase=="Stopped"&&i.Run.ExitCode==-1&&i.Run.Detail.Contains("код выхода хоста неизвестен"),"honest state");
   var orig=Directory.GetFiles(i.Root,"run-original.xml",SearchOption.AllDirectories).Single();Assert(Safe.Hash(orig)==before,"old state readback");
   Assert(proof.Files.Select(f=>Safe.Hash(Path.Combine(world,f.Path))).SequenceEqual(same)&&Safe.Hash(a)==proof.ArchiveHash,"world/archive untouched");
   string host=Path.Combine(fixture,"recovered-host-fixture.exe");Set(host,"NEVER EXECUTE");string originalRoot=i.Root;string cfgHash=Safe.Hash(i.Config);
   var ticket=RuntimeBridge.PrepareCore(i,host,()=>RuntimeBridge.IdleCore(i),true);var plan=RuntimeBridge.Plan(i,ticket);Assert(plan.WorkingDirectory==originalRoot&&Safe.Hash(i.Config)==cfgHash&&i.Settings.Schema==4&&i.Run.Phase=="Launching","recover then launch plan same old path/schema");Assert(RuntimeBridge.AcceptCore(i,i.Run,ticket.Nonce,host,true)!=null,"recovered ticket accepted");
   File.Delete(Path.Combine(world,"1e_1c__1_11.chunk"));Reject(()=>RecoveryExit.World(new SavedExitProof{Generation=462,SaveUtc=proof.SaveUtc},world));
  });
 }
 static void V8(){
 var i=New("valheim","desk08");string x=Path.Combine(i.Data,"worlds_local");Set(Path.Combine(x,"Testing.db"),"one");Set(Path.Combine(x,"Testing.fwl"),"meta");Set(Path.Combine(i.Data,"people","secret-player-name"),"never-share-auth");string a=Backup.Make(i,t=>{});var ct=System.Threading.CancellationToken.None;int last=-1;var first=CopyDesk.Inspect(a,ct,p=>{Assert(p>=last,"monotonic progress");last=p;});
 Set(Path.Combine(x,"Testing.db"),"two");Set(Path.Combine(i.Data,"new.txt"),"addition");var b=Backup.Make(i,t=>{});var second=CopyDesk.Inspect(b,ct,null);
 Test("v0.8 timeline hides incomplete copies",()=>{Set(Path.Combine(i.Backups,"ignore.zip.partial"),"incomplete");Assert(CopyDesk.History(i.Backups).Length==2,"history");});
 Test("v0.8 verify externally copied ZIP with no profile writes",()=>{string outZip=Path.Combine(fixture,"external.zip");File.Copy(a,outZip);var external=CopyDesk.Inspect(outZip,ct,null);Assert(external.Index.Files.Count==3&&last==100,"all verified");});
 Test("v0.8 case-insensitive member search from path",()=>Assert(CopyDesk.Search(first," TESTING.D ").Count()==1,"file search"));
 Test("v0.8 per-directory byte totals",()=>Assert(CopyDesk.SpaceReport(first).Contains("7 Б   worlds_local  (2)"),"group totals"));
 Test("v0.8 content diff detects equal-size edits",()=>{string v=CopyDesk.Diff(first,second);Assert(v.Contains("Добавлено: 1")&&v.Contains("изменено: 1")&&v.Contains("без изменений: 2"),"diff counts");string reverse=CopyDesk.Diff(second,first);Assert(reverse.Contains("удалено: 1"),"removed");});
 Test("v0.8 comparison rejects different world",()=>{string old=second.Index.World;try{second.Index.World="Other";Reject(()=>CopyDesk.Diff(first,second));}finally{second.Index.World=old;}});
 Test("v0.8 independent export new leaf, never overwrites",()=>{var f=CopyDesk.Search(first,"Testing.db").Single();string dir=Path.Combine(fixture,"exports");string p=CopyDesk.Extract(first,f,dir,ct),q=CopyDesk.Extract(first,f,dir,ct);Assert(p!=q&&File.ReadAllText(p)=="one"&&Safe.Hash(p)==Safe.Hash(q)&&File.ReadAllText(Path.Combine(x,"Testing.db"))=="two","selected content");});
 Test("v0.8 restore dry run refuses occupied target",()=>{string before=Safe.Hash(Path.Combine(x,"Testing.db"));Assert(CopyDesk.Plan(first,i).Contains("занята")&&before==Safe.Hash(Path.Combine(x,"Testing.db")),"no write");});
 Test("v0.8 allowlist-only support summary",()=>{string s=CopyDesk.Summary(first);Assert(!s.Contains("Testing")&&!s.Contains("secret-player")&&!s.Contains("never-share")&&!s.Contains(i.Root)&&s.Contains("Запуск игры"),"redaction");});
 Test("v0.8 full ZIP cross-device fingerprint",()=>Assert(CopyDesk.Fingerprint(a,ct,null)==Safe.Hash(a),"independent SHA"));
 Test("v0.8 cancel before hashing",()=>{var cs=new System.Threading.CancellationTokenSource();cs.Cancel();Reject(()=>CopyDesk.Inspect(a,cs.Token,null));});
 Test("v0.8 malformed / incomplete / doubled ZIP",()=>{string p=Path.Combine(fixture,"broken.zip");Set(p,"short");Reject(()=>CopyDesk.Inspect(p,ct,null));string dup=Path.Combine(fixture,"duplicate.zip");File.Copy(a,dup);using(var z=ZipFile.Open(dup,ZipArchiveMode.Update)){z.CreateEntry(first.Index.Files[0].Path.ToUpperInvariant());}Reject(()=>CopyDesk.Inspect(dup,ct,null));});
 Test("v0.8 tamper and stale extraction rejected",()=>{string p=Path.Combine(fixture,"tamper.zip");File.Copy(a,p);var iv=CopyDesk.Inspect(p,ct,null);var m=CopyDesk.Search(iv,"Testing.db").Single();using(var z=ZipFile.Open(p,ZipArchiveMode.Update))using(var es=z.GetEntry(m.Path).Open()){es.WriteByte(0);}Reject(()=>CopyDesk.Inspect(p,ct,null));Reject(()=>CopyDesk.Extract(iv,m,Path.Combine(fixture,"failed"),ct));Assert(Directory.GetFiles(Path.Combine(fixture,"failed"),"*",SearchOption.AllDirectories).Length==0,"no incomplete file");});
 Test("v0.8 member containment and capped expansion",()=>{foreach(var p in new[]{"data/../secret","data/CON.txt","data/foo:stream","data/back\\slash","data/NUL","data/x./f","data//part","root/a"})Assert(!CopyDesk.SafeName(p),p);using(var ms=new MemoryStream(new byte[64]))Reject(()=>CopyDesk.Hash(ms,4,ct,null,null));});
 Test("v0.8 backup desk WinForms controls on fixture",()=>{using(var form=new CopyDeskWindow(i)){form.CreateControl();form.LoadSnapshot(first);form.search.Text=".db";Assert(form.entries.Items.Count==1&&form.recent.Items.Count==2,"working list/filter");form.ActionAt(0);Assert(form.notes.Text.Contains("worlds_local"),"space action");}});
 }

 static SteamAttempt SteamError(string line){var a=new SteamAttempt("294420");a.ExitCode=8;a.Observe(line);return a;}
 static void Metadata(SteamAttempt a,string app="294420"){foreach(var l in new[]{"AppID : "+app+", change number : 42431250/42431250, last change : Sat Dec 26 22:20:37 2026 ","\""+app+"\"","{","\"common\"","{","\"name\" \"7 Days to Die Dedicated Server\"","\"note\" \"Success! App '294420' fully installed.\"","}","}"})a.Observe(l);}
 static void V12(){
  const string exact="ERROR! Failed to install app '294420' (Missing configuration)";
  Test("v0.12: cold SteamCMD refreshes exact AppID in the same session for all four games",()=>{
   foreach(var g in Game.All){var i=New(g.Key,"fresh-"+g.Key);var f=new SteamInstallFlow(true);Assert(f.Begin()&&f.RefreshMetadata,"fresh plan");var args=Engine.InstallArgs(i,false,f.RefreshMetadata);int login=Array.IndexOf(args,"+login"),refresh=Array.IndexOf(args,"+app_info_update"),meta=Array.IndexOf(args,"+app_info_print"),update=Array.IndexOf(args,"+app_update");Assert(Array.IndexOf(args,"+force_install_dir")<login&&login<refresh&&refresh<meta&&meta<update&&args[meta+1]==g.AppId&&args[update+1]==g.AppId&&args[refresh+1]=="1"&&!args.Contains("validate")&&args.Last()=="+quit","same-session exact order and no validate");Assert(args.Contains(i.Install),"same install directory");}
  });
  Test("v0.12: warm update normally does not request metadata; explicit repair unchanged",()=>{var i=New("7dtd","warm");var f=new SteamInstallFlow(false);Assert(f.Begin()&&!f.RefreshMetadata,"warm");var args=Engine.InstallArgs(i,false,f.RefreshMetadata);Assert(!args.Contains("+app_info_print")&&!args.Contains("+app_info_update")&&!args.Contains("validate"),"regular update");Assert(Engine.InstallArgs(i,true,true).Contains("validate"),"explicit repair");});
  Test("v0.12: exact missing configuration triggers one bounded retry with metadata",()=>{var f=new SteamInstallFlow(false);Assert(f.Begin()&&!f.RefreshMetadata,"first");var a=SteamError(exact);Assert(a.CanRecoverConfiguration&&a.Fatal&&a.AppActivity&&!a.CanRelaunch,"classifies");Assert(f.Recover(a)=="configuration"&&f.RefreshMetadata&&f.Begin(),"next");Assert(f.Recover(SteamError(exact))==null,"no third configuration retry");});
  Test("v0.12: missing config wrong AppID or extra fatal never retries",()=>{foreach(var line in new[]{"ERROR! Failed to install app '380870' (Missing configuration)","ERROR! Failed to install app '294420' (No subscription)","ERROR! Failed to install app '294420' (Missing configuration) extra","ERROR! not enough disk space","ERROR! failed to log in","ERROR! Invalid platform","ERROR! disk write failure"}){var f=new SteamInstallFlow(true);f.Begin();Assert(f.Recover(SteamError(line))==null,line);}var a=SteamError(exact);a.Observe("  ERROR! unknown additional fatal");Assert(!a.CanRecoverConfiguration,"other fatal dominates even with whitespace");});
  Test("v0.12: actual transfer or timeout or contradictory success prevents configuration retry",()=>{var a=SteamError(exact);a.Observe("Update state (0x61) downloading, progress: 10.00 (100 / 1000)");Assert(!a.CanRecoverConfiguration,"cannot retry transfer");a=SteamError(exact);a.Timeout=true;Assert(!a.CanRecoverConfiguration,"timeout");a=SteamError(exact);a.Observe("Success! App '294420' fully installed.");Assert(!a.CanRecoverConfiguration,"contradiction");});
  Test("v0.12: bootstrap relaunch and exact configuration each have only one independent permit",()=>{var r=new SteamAttempt("294420");r.Observe("[----] Update complete, launching...");r.ExitCode=7;var f=new SteamInstallFlow(true);Assert(f.Begin()&&f.Recover(r)=="restart"&&f.Begin()&&f.Recover(SteamError(exact))=="configuration"&&f.Begin()&&f.Attempts==3&&f.Recover(r)==null&&!f.Begin(),"at most three");var g=new SteamInstallFlow(false);g.Begin();Assert(g.Recover(r)=="restart"&&g.Begin()&&g.Recover(r)==null,"no repeated restart");});
  Test("v0.12: exact complete VDF metadata is independent of receipt/success",()=>{var i=New("7dtd","meta-proof");MarkInstalled(i);var proof=SteamReceipt.Check(i.Install,i.Settings.Game);var a=new SteamAttempt("294420");Metadata(a);Assert(a.MetadataSeen&&!a.Success&&!a.Fatal&&!a.AppActivity&&!a.Accepted(proof,true),"metadata only not installed");a.Observe("Success! App '294420' fully installed.");Assert(a.Accepted(proof,true),"fresh proof");proof.AppId="380870";Assert(!a.Accepted(proof,true),"wrong receipt");});
  Test("v0.12: metadata missing/wrong/incomplete/zero and exit zero are insufficient",()=>{var i=New("7dtd","bad-meta");MarkInstalled(i);var proof=SteamReceipt.Check(i.Install,i.Settings.Game);var a=new SteamAttempt("294420");a.Observe("Success! App '294420' fully installed.");Assert(!a.Accepted(proof,true),"no metadata");a=new SteamAttempt("294420");Metadata(a,"380870");a.Observe("Success! App '294420' fully installed.");Assert(!a.Accepted(proof,true),"wrong metadata");a=new SteamAttempt("294420");foreach(var l in new[]{"AppID : 294420, change number : 0/0","\"294420\"","{","}","Success! App '294420' fully installed."})a.Observe(l);Assert(!a.Accepted(proof,true),"zero change");a=new SteamAttempt("294420");foreach(var l in new[]{"AppID : 294420, change number : 4243/4243","\"294420\"","{","\"common\"","{","Success! App '294420' fully installed."})a.Observe(l);Assert(!a.Accepted(proof,true),"partial blob");a=new SteamAttempt("294420");foreach(var l in new[]{"AppID : 294420, change number : 12/12","\"294420\"","{","}","Success! App '294420' fully installed."})a.Observe(l);Assert(!a.Accepted(proof,true),"empty blob");});
  Test("v0.12: metadata body cannot fake success, progress, or trigger fatal from quoted content",()=>{var a=new SteamAttempt("294420");a.Observe("AppID : 294420, change number : 12/12");a.Observe("\"294420\"");a.Observe("{");a.Observe("\"x\" \"ERROR! Failed to install app '294420' (Missing configuration)\"");Assert(a.MetadataBodyLine&&!a.Fatal&&!a.Success,"inside blob");a.Observe("\"x\" \"Update state (0x61) downloading, progress: 10.00 (1 / 10)\"");Assert(!a.AppActivity,"no progress");a.Observe("}");Assert(a.MetadataSeen&&a.MetadataBodyLine,"closed");a.Observe(exact);Assert(!a.MetadataBodyLine&&a.CanRecoverConfiguration,"real error");});
  Test("v0.12: valid metadata plus stale or error receipt cannot mark Installed",()=>{var i=New("7dtd","stale-meta");MarkInstalled(i);var p=SteamReceipt.Check(i.Install,i.Settings.Game);var a=new SteamAttempt("294420");Metadata(a);Assert(!a.Accepted(p,true),"stale proof");a.Observe("Success! App '380870' fully installed.");Assert(!a.Accepted(p,true),"wrong app success");a.Observe("Success! App '294420' fully installed.");a.Observe("ERROR! not enough disk space");Assert(!a.Accepted(p,true),"fatal after success");a=new SteamAttempt("294420");Metadata(a);a.Observe("Success! App '294420' fully installed.");File.Delete(i.Exe);Assert(!a.Accepted(SteamReceipt.Check(i.Install,i.Settings.Game),true),"missing exe");});
 }
 public static int Main(string[] args){
  string baseDir=AppDomain.CurrentDomain.BaseDirectory;fixture=Path.Combine(baseDir,"fixture-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(fixture);report=Path.Combine(fixture,"tests.txt");File.WriteAllText(report,"Rockmen isolated fixtures only; mock SteamCMD subprocess only; no real SteamCMD or game process started.\r\n",Encoding.UTF8);V4();V5();V51();V53();
  Test("four exact dedicated Steam AppIDs",()=>{Assert(String.Join(",",Game.All.Select(g=>g.AppId))=="896660,2430930,294420,380870","IDs");});
  Test("safe data root and rejects unsafe drive/paths",()=>{Assert(Safe.DataRoot(@"D:\RockmenServers")==@"D:\RockmenServers","root");Reject(()=>Safe.DataRoot(@"C:\Users\someone"));Reject(()=>Safe.DataRoot(@"D:\x\..\y"));Reject(()=>Safe.DataRoot(@"D:\x&calc"));Reject(()=>Safe.DataRoot(@"D:\CON"));});
  Test("instance path rejects rooted traversal and reserved device",()=>{Reject(()=>Safe.Sub(fixture,@"..\outside"));Reject(()=>Safe.Sub(fixture,@"data\CON"));Reject(()=>Safe.Sub(fixture,@"data\file:stream"));Assert(Safe.Sub(fixture,@"data\world.txt").StartsWith(fixture),"sub");});
  Test("DPAPI roundtrip and atomic XML writes",()=>{var i=New("valheim","crypt");Assert(i.Settings.Password=="Player123","dpapi");Assert(!File.ReadAllText(i.Config).Contains("Player123"),"plaintext secret");Safe.Write(i.OperationPath,new InstallState{Phase="Failed"});Safe.Write(i.OperationPath,new InstallState{Phase="Installed"});Assert(i.Operation.Phase=="Installed","replace");});
  Test("reject short password, invalid world and command separator",()=>{var i=New("valheim","bad");i.Settings.PasswordProtected=Safe.Encrypt("abcd");Reject(()=>Safe.Validate(i.Settings));i.Settings.PasswordProtected=Safe.Encrypt("Good123");i.Settings.World="x&cmd";Reject(()=>Safe.Validate(i.Settings));});
  Test("SteamCMD force_install before anonymous and no default validate",()=>{var i=New("asa","steam");var a=Engine.InstallArgs(i,false);Assert(Array.IndexOf(a,"+force_install_dir")<Array.IndexOf(a,"+login"),"order");Assert(a.Contains("2430930")&&!a.Contains("validate")&&a.Last()=="+quit","install");Assert(Engine.InstallArgs(i,true).Contains("validate"),"repair");});
  Test("Windows argument quoting",()=>{Assert(Safe.Quote("x y")=="\"x y\"","space");Assert(Safe.Quote("x\\")=="\"x\\\\\"","trailing backslash");Assert(Safe.Quote("x\"y")=="\"x\\\"y\"","quote");});
  Test("Valheim adapter isolates saves, private flag and SteamAppId",()=>{var i=New("valheim","val");MarkInstalled(i);var s=Adapters.Prepare(i);Assert(s.FileName==i.Exe&&s.Arguments.Contains("-savedir")&&s.Arguments.Contains(i.Data)&&s.Arguments.Contains("\"-public\" \"0\"")&&s.EnvironmentVariables["SteamAppId"]=="892970","launch");});
  Test("ASA adapter uses correct exe, config, TheIsland_WP and no RCON",()=>{var i=New("asa","ark");MarkInstalled(i);string cfg=Path.Combine(i.Install,@"ShooterGame\Saved\Config\WindowsServer\GameUserSettings.ini");Set(cfg,"[ServerSettings]\r\nXPMultiplier=2\r\nRCONEnabled=True\r\nServerPassword=Old\r\n[Other]\r\nKeep=Yes\r\n");var s=Adapters.Prepare(i);string c=File.ReadAllText(cfg);Assert(s.FileName.EndsWith("ArkAscendedServer.exe")&&s.Arguments.Contains("TheIsland_WP")&&s.Arguments.Contains("-WinLiveMaxPlayers=8"),"args");Assert(c.Contains("XPMultiplier=2")&&c.Contains("Keep=Yes")&&c.Contains("RCONEnabled=False")&&!c.Contains("RCONEnabled=True"),"config");
  });
  Test("7DTD adapter preserves stock SandboxCode and isolates data",()=>{var i=New("7dtd","seven","Pregen08k02");MarkInstalled(i);Directory.CreateDirectory(Path.Combine(i.Install,@"Data\Worlds\Pregen08k02"));Set(Path.Combine(i.Install,@"Data\Worlds\Pregen08k02\map_info.xml"),"<MapInfo><property name='HeightMapSize' value='8192,8192'/></MapInfo>");string stock=Path.Combine(i.Install,"serverconfig.xml");string xml="<ServerSettings><property name='SandboxCode' value='CURRENT'/><property name='TelnetEnabled' value='true'/><property name='SaveGameFolder' value='C:\\OLD'/></ServerSettings>";Set(stock,xml);var s=Adapters.Prepare(i);var d=XDocument.Load(i.PrivateXml);Func<string,string> val=k=>(string)d.Root.Elements("property").Single(x=>(string)x.Attribute("name")==k).Attribute("value");Assert(val("SandboxCode")=="CURRENT"&&val("GameWorld")=="Pregen08k02"&&val("TelnetEnabled")=="false"&&val("UserDataFolder")==i.Data&&val("SaveGameFolder")==Path.Combine(i.Data,"Saves"),"xml");Assert(File.ReadAllText(stock)==xml&&s.Arguments.Contains("-configfile")&&s.EnvironmentVariables["SteamAppId"]=="251570","stock preserved");});
  Test("PZ follows installed BAT, disables UPnP and preserves original",()=>{var i=New("pz","zomboid");MarkInstalled(i);string bat="@cd /d \"%~dp0\"\r\n\".\\jre64\\bin\\java.exe\" -cp %PZ_CLASSPATH% zombie.network.GameServer -statistic 0\r\nPAUSE\r\n";Set(i.Exe,bat);var s=Adapters.Prepare(i);string generated=File.ReadAllText(Path.Combine(i.Install,"rockmen-start.bat"));string ini=File.ReadAllText(Path.Combine(i.Data,@"Server\Testing.ini"));Assert(s.FileName.EndsWith("cmd.exe")&&s.Arguments.Contains("rockmen-start.bat")&&generated.Contains("-servername "+Safe.Quote("Testing"))&&generated.Contains("-cachedir="+i.Data)&&!generated.Contains("Player123"),"batch");Assert(ini.Contains("UPnP=false")&&ini.Contains("Public=false")&&File.ReadAllText(i.Exe)==bat,"ini and stock");});
  Test("PZ changed stock BAT rejected",()=>{var i=New("pz","zbad");MarkInstalled(i);Set(i.Exe,"echo unexpected");Reject(()=>Adapters.Prepare(i));});
  Test("backup full hash, verify and restore without replacing source",()=>{var i=New("valheim","backupsrc");string src=Path.Combine(i.Data,@"worlds_local\Testing.db");Set(src,"synthetic save");Set(Path.Combine(i.Data,@"worlds_local\Testing.fwl"),"synthetic meta");string p=Backup.Make(i,x=>{});var ix=Backup.Verify(p,x=>{});Assert(ix.Files.Count==2,"entry count");var j=New("valheim","backupdst");Backup.RestoreZip(j,p,x=>{});Assert(Safe.Hash(Path.Combine(j.Data,@"worlds_local\Testing.db"))==Safe.Hash(src),"restored hash");Reject(()=>Backup.RestoreZip(j,p,x=>{}));});
  Test("tampered archive detected by full SHA-256",()=>{var i=New("valheim","tamper");Set(Path.Combine(i.Data,"x.dat"),"original");string p=Backup.Make(i,x=>{});using(var fs=File.Open(p,FileMode.Open,FileAccess.ReadWrite))using(var z=new ZipArchive(fs,ZipArchiveMode.Update)){var e=z.GetEntry("data/x.dat");using(var es=e.Open()){byte[] b=Encoding.UTF8.GetBytes("tampered");es.Position=0;es.Write(b,0,b.Length);es.SetLength(b.Length);}}Reject(()=>Backup.Verify(p,x=>{}));});
  Test("raw import verifies and refuses overwrite",()=>{var i=New("valheim","importdst");string src=Path.Combine(fixture,"raw");Set(Path.Combine(src,@"worlds_local\Testing.db"),"data");Backup.ImportFolder(i,src,x=>{});Assert(Safe.Hash(Path.Combine(i.Data,@"worlds_local\Testing.db"))==Safe.Hash(Path.Combine(src,@"worlds_local\Testing.db")),"copy");Reject(()=>Backup.ImportFolder(i,src,x=>{}));});
  Test("7DTD wrong world import rejected",()=>{var i=New("7dtd","wrong7");string src=Path.Combine(fixture,"wrong7source");Set(Path.Combine(src,@"Saves\Pregen08k02\other\world.dat"),"x");Reject(()=>Backup.ImportFolder(i,src,x=>{}));});
  Test("stop/update/import lock fails closed in unknown runtime state",()=>{var i=New("valheim","locktest");Safe.Write(i.RunPath,new LaunchState{Nonce="x",Phase="Launching"});Reject(()=>i.EnsureIdle());Safe.Write(i.RunPath,new LaunchState{Nonce="x",Phase="Stopped"});Safe.Write(i.OperationPath,new InstallState{Phase="Busy"});Reject(()=>i.EnsureIdle());});
  Test("manual stop fallback ARK, native terminal 7DTD, and standard game stop modes",()=>{Assert(!Adapters.AutomaticStop("asa")&&Adapters.AutomaticStop("7dtd")&&Adapters.AutomaticStop("valheim")&&Adapters.AutomaticStop("pz"),"stop modes");});
  SevenModeTests();
  V2();V3();V8();Test("v0.7: local-only RCON protocol and native ack",()=>Line(AsaLocalRcon.Tests()));Test("v0.7: native readiness + loopback owner proof",()=>Line(GameReadyEvidence.Tests()));Test("v0.7: novice safe filename suggestions",()=>{Assert(WorldNameDraft.FromDisplay("Мой мир","asa")=="moy-mir"&&WorldNameDraft.FromDisplay("CON","valheim").StartsWith("World-"),"safe internal slug");Assert(WorldNameDraft.Error("valheim","","World","123456","",false,@"D:\RockmenServers")!="","invalid title blocked");});Test("v0.7: deep path, no-op install and native pin",()=>Line(ReleaseSafetyTests.Run(fixture)));Test("v0.7: PZ native version / config / Workshop collection",()=>Line(PzTests.Run(fixture)));Test("v0.7: shared edit and runtime lease",()=>ConcurrentEditTests.Run(fixture));Test("v0.7: group preflight and safe stop guide",()=>Line(AsaCluster.BatchTests(fixture)));Test("v0.7: install second ASA map from verified clean local install",()=>Line(AsaInstallReuse.Tests(fixture)));Test("v0.7: opt-in schedule and archive limits",()=>AsaBackupSchedule.Tests(fixture));Test("v0.7: scoped ASA launch INI update preserves unrelated bytes",()=>AsaHostIni.Tests(fixture));Test("v0.7: real launcher prepares two map sessions with pinned cluster, mods and version safety",()=>AsaIntegration.Tests(fixture));Test("v0.7: stock map selective discovery / native and ZIP migration",()=>Line(AsaCluster.MigrationTests(fixture)));Test("v0.7: ARK catalog / encoding / duplicates / unknown keys",()=>Line(AsaCatalogTests.Run(fixture)));Test("v0.7: CrossARK map profiles / transfers / paths / snapshots",()=>Line(AsaCluster.Tests(fixture)));Test("v0.7: CurseForge API shape, IDs, order, local persistence",()=>AsaCurse.Tests(fixture));Test("v0.7: verified startup and process selection",()=>AsaStartup.Tests(fixture));Test("v0.7: ASA restored ZIP and native folder map identity",()=>AsaSaveIdentity.Tests());Test("v0.7: guided Game.ini rules",()=>AsaOverrides.Tests());
  Test("v0.7: 7DTD native professional settings",()=>Assert(SevenNativeTests.Run(fixture)>=25,"7DTD tests"));Test("only fixtures created under application tests",()=>{Assert(fixture.StartsWith(baseDir,StringComparison.OrdinalIgnoreCase),"fixture root");});
  V12();Line("TOTAL "+pass+" PASS, "+fail+" FAIL");Console.WriteLine("REPORT "+report);return fail==0?0:1;
 }
}
}