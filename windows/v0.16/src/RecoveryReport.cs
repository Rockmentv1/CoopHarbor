using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
namespace Rockmen {
public static class RecoveryReport {
 public static int Run(){
  string path=Safe.Sub(Engine.AppDir,@"v0.16\tests\recovery-report-"+Guid.NewGuid().ToString("N").Substring(0,8)+".txt");
  var b=new StringBuilder("READ ONLY · "+DateTime.UtcNow.ToString("o")+"\r\n");int ok=0;
  try{
   string p=Safe.Sub(Engine.AppDir,"options-v0.4.xml");var opts=Safe.Read<AppOptions>(p);var issues=new List<string>();
   foreach(var i in Engine.ListLegacy(opts.Root,issues)){if(i.Settings.GameKey!="valheim"||i.Settings.Schema!=4)continue;try{var proof=RecoveryExit.Inspect(i);b.AppendLine(i.Settings.World+" · "+proof.Summary());ok++;}catch(Exception e){b.AppendLine(i.Settings.World+" · блокировано: "+e.Message);}}
   b.AppendLine("Proved candidates: "+ok+"; no runtime record or data written.");
  }catch(Exception e){b.AppendLine("Unable to read: "+e.Message);}
  Safe.TextWrite(path,b.ToString());return ok>0?0:1;
 }
}
}