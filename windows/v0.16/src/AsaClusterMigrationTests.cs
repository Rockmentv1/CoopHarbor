using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
namespace Rockmen {
public static partial class AsaCluster {
 static void SetTest(string root,string relative,string contents){string p=Safe.Sub(root,relative);Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,contents);}
 public static string MigrationTests(string sandboxRoot){
  string r=Safe.Sub(sandboxRoot,"asa-migration-"+Key().Substring(0,8));Directory.CreateDirectory(r);
  string source=Safe.Sub(r,"source");string saves=Safe.Sub(source,"SavedArksLocal");
  foreach(string m in new[]{"TheIsland_WP","ScorchedEarth_WP"}){SetTest(saves,m+"/"+m+".ark",m+" synthetic");SetTest(saves,m+"/same.arkprofile","synthetic "+m);SetTest(saves,m+"/LocalPlayer.arkprofile","local synthetic");}
  SetTest(saves,"common.arktribe","ambiguous");SetTest(source,"Config/Windows/Game.ini","[test]\r\nunknown=1");
  var candidates=Migration.Discover("asa",source);AssertFixture(candidates.Count==2&&candidates.All(c=>c.Importable),"two selective map candidates");
  var disc=new DiscoveryScope();disc.LocalRoots.Add(source);var found=System.Threading.Tasks.Task.Run(()=>Discovery.Scan("asa",disc)).GetAwaiter().GetResult().Worlds;
  AssertFixture(found.Any(x=>x.Map=="TheIsland_WP"&&x.Importable)&&found.Any(x=>x.Map=="ScorchedEarth_WP"&&x.Importable),"bounded discovery non-Island");
  var c0=candidates.Single(c=>c.Map=="ScorchedEarth_WP");var plan=Migration.Plan(c0,true,false);
  AssertFixture(plan.Files.Any(f=>f.Relative=="data/SavedArks/ScorchedEarth_WP/ScorchedEarth_WP.ark")&&!plan.Files.Any(f=>f.Relative.IndexOf("TheIsland_WP",StringComparison.OrdinalIgnoreCase)>=0)&&plan.Files.Any(f=>f.Relative.StartsWith("associated/ark-shared-unassigned/"))&&plan.Files.Any(f=>f.Relative.StartsWith("associated/ark-local-identities/")),"exact native slot, foreign/ambiguous client data never active");
  string owner=Safe.Sub(r,"owned");Directory.CreateDirectory(Safe.Sub(owner,"instances"));File.WriteAllText(Engine.DataRootOwner(owner),"ROCKMEN-ROOT-V5");
  var wrong=FixtureProfile(owner,"wrong","TheIsland_WP",26401);string before=Safe.Hash(wrong.Config);
  RejectFixture(()=>Migration.Apply(wrong,plan,x=>{},false),"wrong native map refused before writes");
  AssertFixture(Safe.Hash(wrong.Config)==before&&!Directory.Exists(wrong.GameDataRoot)&&!Directory.GetDirectories(wrong.Root,"migration-stage*").Any(),"no wrong-target writes");
  var right=FixtureProfile(owner,"right","ScorchedEarth_WP",26403);Migration.Apply(right,plan,x=>{},false);AssertFixture(File.Exists(Safe.Sub(right.GameDataRoot,@"SavedArks\ScorchedEarth_WP\ScorchedEarth_WP.ark"))&&!Directory.Exists(Safe.Sub(right.GameDataRoot,@"SavedArks\TheIsland_WP"))&&MapFor(new Instance(right.Root))=="ScorchedEarth_WP","slot imported into exact non-Island profile");
  string az=Safe.Sub(r,"archives");Directory.CreateDirectory(az);string zip=Safe.Sub(az,"both-worlds.zip");using(var fz=new FileStream(zip,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var z=new ZipArchive(fz,ZipArchiveMode.Create,false)){foreach(string fp in Directory.GetFiles(source,"*",SearchOption.AllDirectories)){var e=z.CreateEntry(fp.Substring(source.Length+1).Replace('\\','/'));using(var fi=File.OpenRead(fp))using(var eo=e.Open())fi.CopyTo(eo);}}var inZip=ArchiveDiscovery.Find(zip,"asa","test");
  AssertFixture(inZip.Count==2&&inZip.All(x=>x.Importable),"native ZIP two maps");
  var selected=inZip.Single(x=>x.Map=="ScorchedEarth_WP");AssertFixture(!selected.ArchiveFiles.Any(x=>x.Relative.Contains("TheIsland_WP")),"ZIP map separation");
  RejectFixture(()=>Migration.ImportFoundArchive(wrong,selected,false,x=>{}),"wrong native ZIP");
  var rightZip=FixtureProfile(owner,"rightzip","ScorchedEarth_WP",26405);Migration.ImportFoundArchive(rightZip,selected,false,x=>{});AssertFixture(File.Exists(Safe.Sub(rightZip.GameDataRoot,@"SavedArks\ScorchedEarth_WP\same.arkprofile")),"ZIP nonIsland exact identity");
  string portable=Safe.Sub(az,"single-portable.zip");Migration.Export(plan,portable,x=>{},false);RejectFixture(()=>Migration.ImportPackage(wrong,portable,x=>{}),"wrong portable target");
  var flat=Safe.Sub(r,"flat");SetTest(flat,"SavedArks/TheIsland_WP.ark","one");SetTest(flat,"SavedArks/ScorchedEarth_WP.ark","two");SetTest(flat,"SavedArks/id.arkprofile","ambiguous");AssertFixture(Migration.Discover("asa",flat).All(x=>!x.Importable),"ambiguous flat disallowed");
  return "PASS: two-map live+bounded discovery; directory, native ZIP and portable wrong-target rejection; exact map/players/tribes; non-Island activation; no sibling leakage; shared/LocalPlayer sidecars; ambiguous flat layout fails closed.";
 }
}
}