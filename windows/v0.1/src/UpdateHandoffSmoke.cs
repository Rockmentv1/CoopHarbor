using System;
using System.IO;
using System.Text;
using System.Linq;
namespace Rockmen {
 internal static class UpdateHandoffSmoke {
  static readonly UTF8Encoding Utf8=new UTF8Encoding(false);
  static void Mark(string dir,string v){
   Directory.CreateDirectory(dir);string name="CoopHarbor-v"+v+".exe";byte[] bytes=Utf8.GetBytes("QA binary; not executable: "+v);File.WriteAllBytes(Path.Combine(dir,name),bytes);
   string marker="ROCKMEN-OFFLINE-INSTALL-V1\n"+v+"\n"+name+"\n"+UpdateFeed.Hash(bytes)+"\n"+new string('0',64)+"\n"+new string('1',64)+"\n"+new string('2',64)+"\n";File.WriteAllText(Path.Combine(dir,"rockmen-install.marker"),marker,Utf8);
  }
  internal static void Run(string temp,Action<bool,string> ok,Action<Action,string> reject){
   string dir=Path.Combine(temp,"handoff"),old=Path.Combine(dir,"older"),dest=Path.Combine(dir,"updated"),data=Path.Combine(dir,"nondefault-root");
   Mark(old,"0.1.1");Directory.CreateDirectory(Path.Combine(data,"instances","friends"));File.WriteAllText(Path.Combine(data,"rockmen-root.marker"),"ROCKMEN-ROOT-V5",Utf8);
   string world=Path.Combine(data,"instances","friends","world.fixture");File.WriteAllText(world,"300-hours-fixture",Utf8);
   string config=Path.Combine(old,"options-v0.1.1.xml");string xml="<AppOptions><Root>"+data+"</Root><AppearanceTheme>Dark</AppearanceTheme><AppearanceLayout>Focus</AppearanceLayout><QuietMode>true</QuietMode><LiveConsole>true</LiveConsole><ServerPassword>never-copy-this</ServerPassword></AppOptions>";
   File.WriteAllText(config,xml,Utf8);var plan=UpdateHandoff.Prepare(old,dest,"0.1.2");
   ok(plan.Root==data&&plan.Theme=="Dark"&&plan.Layout=="Focus","preview of custom root and safe appearance");
   ok(!Directory.Exists(dest),"preview is read-only");
   string arg=UpdateHandoff.UpgradeArguments(old,"0.1.1");ok(arg=="--upgrade-from \""+old+"\""&&!arg.Contains(data),"only old app path in arguments");
   reject(()=>UpdateHandoff.Prepare(old,old,"0.1.2"),"refuse in-place handoff");
   reject(()=>UpdateHandoff.Prepare(old,Path.Combine(data,"nested"),"0.1.2"),"never use game tree as install folder");
   reject(()=>UpdateHandoff.Prepare(old,dest,"0.0.8"),"no downgrade");
   Mark(dest,"0.1.2");
   File.WriteAllText(config,xml.Replace("<QuietMode>true","<QuietMode>false"),Utf8);
   reject(()=>UpdateHandoff.Commit(plan,dest),"options modified after consent");
   File.WriteAllText(config,xml,Utf8);UpdateHandoff.Commit(plan,dest);
   string newer=Path.Combine(dest,"options-v0.1.2.xml");var imported=Safe.Read<AppOptions>(newer);
   ok(imported.Root==data&&imported.AppearanceTheme=="Dark"&&imported.AppearanceLayout=="Focus"&&imported.QuietMode&&imported.LiveConsole,"new app reads old server pointer and preferences");
   ok(!File.ReadAllText(newer).Contains("never-copy-this")&&!File.ReadAllText(newer).Contains("ServerPassword"),"unrecognized fields not transferred");
   ok(File.ReadAllText(Path.Combine(imported.Root,"instances","friends","world.fixture"))=="300-hours-fixture","same unchanged world reachable by new app");
   ok(File.ReadAllText(config)==xml&&Directory.GetFiles(dest,"world.fixture",SearchOption.AllDirectories).Length==0,"old settings preserved; world not duplicated");
   var frozen=File.ReadAllBytes(newer);reject(()=>UpdateHandoff.Commit(plan,dest),"never overwrite target options");
   ok(frozen.SequenceEqual(File.ReadAllBytes(newer)),"target intact after collision");
   string other=Path.Combine(dir,"target-two");File.WriteAllText(config,"<!DOCTYPE x [<!ENTITY z SYSTEM 'file:///not-accessed'>]><AppOptions><Root>&z;</Root></AppOptions>",Utf8);
   reject(()=>UpdateHandoff.Prepare(old,other,"0.1.2"),"no document type or external entities");
   File.WriteAllText(config,xml.Replace("<QuietMode>true</QuietMode>","<QuietMode>true</QuietMode><QuietMode>false</QuietMode>"),Utf8);
   reject(()=>UpdateHandoff.Prepare(old,other,"0.1.2"),"reject duplicate allowed fields");
   File.WriteAllText(config,xml,Utf8);File.WriteAllText(Path.Combine(data,"rockmen-root.marker"),"foreign",Utf8);
   reject(()=>UpdateHandoff.Prepare(old,other,"0.1.2"),"reject unowned game root");
   File.WriteAllText(Path.Combine(data,"rockmen-root.marker"),"ROCKMEN-ROOT-V5",Utf8);File.WriteAllText(Path.Combine(old,"CoopHarbor-v0.1.1.exe"),"different",Utf8);
   reject(()=>UpdateHandoff.UpgradeArguments(old,"0.1.1"),"reject binary/marker mismatch");
  }
 }
}
