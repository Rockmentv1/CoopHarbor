using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
namespace Rockmen {
internal static class NativeLaunchPin{
 static string[] Paths(Instance i){
  if(i.Settings.GameKey=="asa")return new[]{NativeIni.PathFor(i,"GameUserSettings.ini"),NativeIni.PathFor(i,"Game.ini")};
  if(i.Settings.GameKey=="7dtd")return new[]{i.PrivateXml,Safe.Sub(i.Install,"serverconfig.xml"),Safe.Sub(i.Install,"platform.cfg")};
  if(i.Settings.GameKey=="pz"){string world=i.Settings.World;return new[]{Mods.PzIni(i),Safe.Sub(i.Data,@"Server\"+world+"_SandboxVars.lua"),Safe.Sub(i.Data,@"Server\"+world+"_spawnregions.lua"),Safe.Sub(i.Data,@"Server\"+world+"_spawnpoints.lua"),Safe.Sub(i.Root,"pz-workshop-plan.xml")};}
  return new string[0];
 }
 internal static string Hash(Instance i){var b=new StringBuilder();foreach(var p in Paths(i)){Safe.GuardExisting(p);b.Append(Path.GetFileName(p)).Append(':');if(Directory.Exists(p))throw new IOException("Ожидался файл настроек, найдена папка.");if(File.Exists(p)){if(new FileInfo(p).Length>32*1024*1024L)throw new IOException("Файл настроек слишком большой для безопасной проверки.");b.Append(Safe.Hash(p));}b.Append('\n');}using(var s=new MemoryStream(Encoding.UTF8.GetBytes(b.ToString())))return Safe.Hash(s);}
}
}