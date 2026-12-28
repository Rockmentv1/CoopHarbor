using System;
using System.IO;
namespace Rockmen {
internal static class ProfileSchemaGate{
 // Caller holds the common editor/host lease. An explicitly saved v0.7-native
 // plan cannot be interpreted differently by older executables.
 internal static void UpgradeNative(ProfileEditLease lease){
  var i=lease.Current;if(i.Settings.Schema==7)return;
  if(i.Settings.Schema!=5||i.Settings.GameKey!="pz"&&i.Settings.GameKey!="7dtd")throw new InvalidOperationException("Профессиональные настройки требуют современный управляемый профиль.");
  Engine.OwnerRoot(i);lease.Check();string history=Safe.Sub(i.Root,"config-history");Directory.CreateDirectory(history);
  string backup=Safe.Sub(history,"before-native-v07-"+Guid.NewGuid().ToString("N").Substring(0,12)+".xml");
  var verified=VerifiedFiles.Copy(i.Config,backup);if(verified.Hash!=Safe.Hash(i.Config))throw new IOException("Исходный профиль изменился; обновление отменено.");
  i.Settings.Schema=7;lease.CommitSettings();
 }
}
}