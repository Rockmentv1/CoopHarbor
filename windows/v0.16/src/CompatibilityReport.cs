using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
namespace Rockmen {
public static class CompatibilityReport {
 public static int Run(){
  string path=Safe.Sub(Engine.AppDir,@"v0.16\tests\compatible-"+Guid.NewGuid().ToString("N").Substring(0,8)+".txt");
  var b=new StringBuilder("READ ONLY · v0.8 in-place compatibility · "+DateTime.UtcNow.ToString("o")+"\r\n");
  foreach(string opt in new[]{"options.xml","options-v0.2.xml","options-v0.3.xml","options-v0.4.xml","options-v0.5.xml"}){
   try{string p=Safe.Sub(Engine.AppDir,opt);if(!File.Exists(p))continue;string root=Safe.Read<AppOptions>(p).Root;var issues=new List<string>();var items=opt=="options-v0.5.xml"?Engine.List(root,issues):Engine.ListLegacy(root,issues);
    foreach(var i in items){
     var m=SteamReceipt.Check(i.Install,i.Settings.Game);bool direct=RuntimeBridge.CanStart(i),recover=RuntimeBridge.CanRecoverStart(i),control=RuntimeBridge.CanControl(i);
     b.AppendLine(i.Settings.Game.Name+" · "+i.Settings.World+" · schema "+i.Settings.Schema+" · "+i.Root);b.AppendLine("manifest="+m.Complete+"; directStart="+direct+"; recoverStart="+recover+"; activeControl="+control+"; "+RuntimeBridge.Why(i));
     if(recover){try{var proof=RecoveryExit.Inspect(i);b.AppendLine("Read-only saved exit proof: "+proof.Summary());b.AppendLine("When user confirms Start, this SAME root is selected; no transfer, no download.");}catch(Exception e){b.AppendLine("Recovery proof blocked: "+e.Message);}}
    }
    foreach(string issue in issues)b.AppendLine("Issue: "+issue);
   }catch(Exception e){b.AppendLine("Issue "+opt+": "+e.Message);}
  }
  Safe.TextWrite(path,b.ToString());return 0;
 }
}
}