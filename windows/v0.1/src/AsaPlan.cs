using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
namespace Rockmen {
public static class AsaPlan {
 public static string[] Tokens(Instance i){
  if(i==null||i.Settings.GameKey!="asa")throw new InvalidOperationException("Только ARK: Survival Ascended.");
  string modMap=AsaStartup.MapModId(i);string[] cluster=AsaCluster.Tokens(i),startup=AsaStartup.Tokens(i);
  if(!String.IsNullOrEmpty(modMap)&&cluster.Length!=0)throw new InvalidOperationException("Для карты-мода создайте отдельный профиль вне кластера. Сохранения не изменены.");
  var a=new List<string>();
  if(String.IsNullOrEmpty(modMap))a.Add(AsaCluster.MapFor(i));
  a.Add("-Port="+i.Settings.Port);a.Add("-WinLiveMaxPlayers="+i.Settings.MaxPlayers);a.Add("-log");
  string ids=String.Join(",",AsaCurse.Ids(i.Settings.ArkModIds));if(ids.Length!=0)a.Add("-mods="+ids);
  if(i.Settings.ArkUseStore)a.Add("-usestore");a.AddRange(cluster);a.AddRange(startup);
  if(a.Where(x=>x.StartsWith("-")).Select(x=>x.Split('=')[0]).GroupBy(x=>x,StringComparer.OrdinalIgnoreCase).Any(x=>x.Count()>1))throw new InvalidOperationException("Параметр запуска ASA задан более одного раза. Согласуйте настройки.");
  return a.ToArray();
 }
}
public static class AsaProfileGate{
 public static void Upgrade(Instance i){
  if(i==null||i.Settings.GameKey!="asa")throw new InvalidOperationException("Требуется профиль ARK.");
  if(i.Settings.Schema==6)return;
  if(i.Settings.Schema!=5)throw new InvalidOperationException("Нужен профиль схемы 5 или 6.");
  i.EnsureIdle();
  var p=Directory.GetParent(i.Root);if(p==null||p.Parent==null||!p.Name.Equals("instances",StringComparison.OrdinalIgnoreCase)||!File.Exists(Engine.DataRootOwner(p.Parent.FullName))||File.ReadAllText(Engine.DataRootOwner(p.Parent.FullName))!="ROCKMEN-ROOT-V5")throw new InvalidOperationException("Нельзя обновлять внешний профиль.");
  Safe.GuardExisting(i.Root);string h=Safe.Hash(i.Config);var old=Safe.Read<ServerSettings>(i.Config);if(old.Id!=i.Settings.Id||old.Schema!=5||old.GameKey!="asa")throw new InvalidOperationException("Профиль изменился.");
  string folder=Safe.Sub(i.Root,"config-history");Directory.CreateDirectory(folder);
  string backup=Safe.Sub(folder,"instance-before-schema6-"+Guid.NewGuid().ToString("N")+".xml");File.Copy(i.Config,backup,false);
  if(Safe.Hash(backup)!=h||Safe.Hash(i.Config)!=h)throw new IOException("Исходные настройки сменились; обновление отменено.");
  i.EnsureIdle();old.Schema=6;Safe.Validate(old);Safe.Write(i.Config,old);i.Settings.Schema=6;
 }
}
}