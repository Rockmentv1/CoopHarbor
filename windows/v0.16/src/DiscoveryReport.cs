using System;
using System.IO;
using System.Linq;
using System.Text;
namespace Rockmen {
public static class DiscoveryReport {
 public static int Run(){
  var report=new StringBuilder("CoopHarbor v0.8 · read-only automatic discovery\r\n");
  try{
   foreach(var game in Game.All){
    var r=Discovery.Scan(game.Key,DiscoveryScope.Current(game.Key)).GetAwaiter().GetResult();
    report.AppendLine(game.Name+" | "+r.Worlds.Count+" candidate(s) | "+r.Installs.Count+" install(s)");
    foreach(var i in r.Installs)report.AppendLine("STEAM\t"+i.AppId+"\t"+(i.Dedicated?"server":"client")+"\t"+i.State+"\t"+i.Path);
    foreach(var w in r.Worlds)report.AppendLine("WORLD\t"+w.World+"\t"+w.Map+"\t"+w.Type+"\t"+w.TimestampUtc.ToString("o")+"\t"+w.Confidence+"\t"+w.Importable+"\t"+w.Path);
    foreach(string issue in r.Issues)report.AppendLine("NOTICE\t"+issue);
   }
   report.AppendLine("Discovery only: no game or Steam process launched, no saves copied/mutated, no backup extraction.");
  }catch(Exception e){report.AppendLine("ERROR\t"+e.Message);}
  string path=Safe.Sub(Engine.AppDir,@"v0.16\tests\discovery-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".txt");
  Safe.TextWrite(path,report.ToString());return report.ToString().Contains("ERROR\t")?1:0;
 }
}
}