using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
namespace Rockmen {
public static class PzTests {
 public static string Run(string sandboxRoot){
  string root=Safe.Sub(sandboxRoot,"pz-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);var results=new List<string>();Action<bool,string> chk=(ok,n)=>{if(!ok)throw new IOException("PZ TEST FAIL: "+n);results.Add("PASS "+n);};Action<Action,string> rejects=(a,n)=>{bool no=false;try{a();}catch{no=true;}chk(no,n);};
  var v=PzVersion.Parse("42.23.0");chk(v.Major==42&&v.Minor==23,"version parse");rejects(()=>PzVersion.Parse("40.1"),"unsupported version refused");
  chk(PzServerCatalog.Fields.Count==145&&PzServerCatalog.Fields["PVP"]=="bool"&&PzServerCatalog.Fields["MaxPlayers"]=="int","145 reference INI fields");
  chk(PzWorkshop.LinkId("https://steamcommunity.com/sharedfiles/filedetails/?id=12345678")=="12345678","official link parse");rejects(()=>PzWorkshop.LinkId("https://steamcommunity.com.example.invalid/sharedfiles/filedetails/?id=123"),"off-domain refusal");
  chk(PzWorkshopPlan.NativeMods("a;B",v.ToString())=="\\a;\\B"&&PzWorkshopPlan.NativeMods("a;B","41.78.16")=="a;B","native B42 and B41 encoding");rejects(()=>PzWorkshopPlan.NativeMods("bad id","42.23.0"),"B42.23 space restriction");rejects(()=>PzWorkshopPlan.NativeMods("a\\\\b","42.23.0"),"path injection");
  string cache=Safe.Sub(root,"cache");Directory.CreateDirectory(cache);
  Action<string,string,string> meta=(relative,id,extra)=>{string f=Safe.Sub(cache,relative+@"\mod.info");Directory.CreateDirectory(Path.GetDirectoryName(f));System.IO.File.WriteAllText(f,"id="+id+"\nname="+id+"\n"+extra);};
  meta(@"1000\mods\A","LegacyA","");meta(@"1000\mods\A\42","A","require=\\Base\nloadAfter=Base");meta(@"1000\mods\A\42.24","FutureA","");meta(@"1001\mods\Base\42.1","Base","versionMin=42.1");meta(@"1002\mods\Old","Old","");meta(@"1003\mods\Map\42","MapMod","");
  string map=Safe.Sub(cache,@"1003\mods\Map\common\media\maps\Example Town\map.info");Directory.CreateDirectory(Path.GetDirectoryName(map));System.IO.File.WriteAllText(map,"title=Example");var issues=new List<string>();var pool=PzWorkshop.Scan(new[]{cache},v,issues);
  chk(pool.Count==3&&pool.Any(x=>x.Id=="A")&&!pool.Any(x=>x.Id=="LegacyA"||x.Id=="FutureA"||x.Id=="Old"),"version-specific metadata; no B41/future fallback");chk(pool.Single(x=>x.Id=="MapMod").Maps.Contains("Example Town"),"map metadata common");
  var selected=PzWorkshop.Resolve(new[]{"A","MapMod"},pool);chk(selected.Mods.Any(x=>x.Id=="Base")&&selected.Mods.FindIndex(x=>x.Id=="Base")<selected.Mods.FindIndex(x=>x.Id=="A"),"dependency transitively added before consumer");
  rejects(()=>PzWorkshop.Resolve(new[]{"A"},pool.Where(x=>x.Id!="Base")),"missing dependency refused");
  var ma=new PzMod{Id="A"};var mb=new PzMod{Id="B"};ma.Requires.Add("B");mb.After.Add("A");rejects(()=>PzWorkshop.Resolve(new[]{"A"},new[]{ma,mb}),"cycle refused");
  var plan=PzWorkshopPlan.Plan("42.23.0",selected,"Example Town;Muldraugh, KY");chk(plan.Workshop.Split(';').Length==3&&plan.Mods.StartsWith("\\")&&plan.Map=="Example Town;Muldraugh, KY","workshop IDs separated from internal IDs; map order");
  string fIni=Safe.Sub(root,"server.ini");var bom=new byte[]{239,187,191};string input="# comment\r\nPVP=false\nUnknownModKey=keep\r\nWorkshopItems=1\r\nMap=Muldraugh, KY";System.IO.File.WriteAllBytes(fIni,bom.Concat(Encoding.UTF8.GetBytes(input)).ToArray());var d=new PzIniDoc(fIni);string next=d.Patch(new Dictionary<string,string>{{"PVP","true"}});d.File.Save(next,Safe.Sub(root,"history"));chk(System.IO.File.ReadAllBytes(fIni).SequenceEqual(bom.Concat(Encoding.UTF8.GetBytes(input.Replace("PVP=false","PVP=true")))),"INI byte preservation BOM comments unknown mixed EOL and no final newline");chk(Directory.GetFiles(Safe.Sub(root,"history")).Length==1,"original file backup");
  rejects(()=>d.File.Save(input.Replace("PVP=false","PVP=changed"),Safe.Sub(root,"history")),"stale edits rejected");
  string dup=Safe.Sub(root,"dupe.ini");System.IO.File.WriteAllText(dup,"Mods=x\nmods=y");rejects(()=>new PzIniDoc(dup).Patch(new Dictionary<string,string>{{"Mods","x"}}),"duplicate owned field refused");
  string lua="SandboxVars = {\n Version = 6,\n -- keep\n Zombies = 4, ZombieConfig={PopulationMultiplier=0.65},\n ModThing = \"a;b\"\n}\n";
  var l=new PzLuaDoc(lua);string lo=l.Patch(new Dictionary<string,string>{{"Zombies","5"}},l.Cells);chk(lo==lua.Replace("Zombies = 4","Zombies = 5"),"Sandbox scalar patch preserves comments/unknown nested data");
  rejects(()=>new PzLuaDoc("SandboxVars={Zombies=os.execute('x')}"),"never executes computed Lua");rejects(()=>new PzLuaDoc("SandboxVars={A=1,A=2}"),"duplicate Lua refused");rejects(()=>l.Patch(new Dictionary<string,string>{{"Version","5"}},l.Cells),"version conversion refused");
  var pre=new PzLuaDoc("return { Version=6, Zombies=4 }");chk(new PzLuaDoc(pre.ToNative()).Cells.Count==2,"installed preset to native assignment");
  string cj="{\"response\":{\"collectiondetails\":[{\"publishedfileid\":\"5\",\"result\":1,\"children\":[{\"publishedfileid\":\"12\",\"sortorder\":4,\"filetype\":0},{\"publishedfileid\":\"11\",\"sortorder\":1,\"filetype\":0}]}]}}";chk(PzWorkshop.ParseCollection(cj,"5").Select(x=>x.Id).SequenceEqual(new[]{"11","12"}),"collection order");
  string detail="{\"response\":{\"publishedfiledetails\":[{\"publishedfileid\":\"11\",\"result\":1,\"consumer_app_id\":108600,\"visibility\":0,\"banned\":0,\"title\":\"Test\",\"tags\":[{\"tag\":\"Build 42\"}]},{\"publishedfileid\":\"12\",\"result\":9}]}}";var d2=PzWorkshop.ParseDetails(detail,new List<string>{"11","12"});chk(d2[0].Available&&d2[0].B42Tag&&!d2[1].Available,"public metadata verification and unavailable item preview");
  chk(PzConfig.Secret("DiscordToken")&&PzConfig.Owned("MaxPlayers")&&PzConfig.Owned("AntiCheatSpeed")&&!PzConfig.Owned("PVP"),"secret and host ownership locks");
  string report=String.Join(Environment.NewLine,results)+Environment.NewLine+"PZ: "+results.Count+"/"+results.Count+" PASS; synthetic files only; no SteamCMD or game process launched.";System.IO.File.WriteAllText(Safe.Sub(root,"result.txt"),report);return report;
 }
}
}
