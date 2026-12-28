using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
namespace Rockmen {
public static class ServerReport {
 public static int Run(){
  var report=new StringBuilder("CoopHarbor v0.8 · installation/adoption inspection only · "+DateTime.UtcNow.ToString("o")+"\r\n");
  foreach(string opt in new[]{"options.xml","options-v0.2.xml","options-v0.3.xml","options-v0.4.xml","options-v0.5.xml"}){
   try{
    string p=Safe.Sub(Engine.AppDir,opt);if(!File.Exists(p))continue;string root=Safe.Read<AppOptions>(p).Root;
    var issues=new List<string>();var items=opt=="options-v0.5.xml"?Engine.List(root,issues):Engine.ListLegacy(root,issues);
    foreach(var i in items){var proof=SteamReceipt.Check(i.Install,i.Settings.Game);report.AppendLine(i.Settings.Game.Name+" · "+i.Settings.World+" · schema "+i.Settings.Schema+" · "+i.Root);report.AppendLine("manifest complete="+proof.Complete+"; AppID="+proof.AppId+"; Build="+proof.Build+"; bytes="+proof.Size+"; network bytes from manifest="+proof.Download+"; staged="+proof.Staged);report.AppendLine(i.Legacy?Adoption.Status(i):i.StateLabel());}
    foreach(string issue in issues)report.AppendLine("Issue: "+issue);
   }catch(Exception e){report.AppendLine("Issue "+opt+": "+e.Message);}
  }
  foreach(var g in Game.All)try{foreach(var s in Adoption.FindExternal(g.Key,DiscoveryScope.Current(g.Key)))report.AppendLine("External: "+g.Name+" · "+s.Path+" · "+s.Status);}catch{}
  string path=Safe.Sub(Engine.AppDir,@"v0.16\tests\servers-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".txt");
  Safe.TextWrite(path,report.ToString());return 0;
 }
}
}