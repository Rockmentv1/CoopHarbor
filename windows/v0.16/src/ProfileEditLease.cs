using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;
namespace Rockmen {
// Serializes cooperative profile edits with launch/stop/install ownership.
// Host configuration preparation already holds the runtime lease and must not call this helper.
internal sealed class ProfileEditLease:IDisposable {
 readonly Instance original; readonly FileStream lease; readonly string hash;
 internal readonly Instance Current;
 static string Snapshot(ServerSettings settings){using(var ms=new MemoryStream()){new XmlSerializer(typeof(ServerSettings)).Serialize(ms,settings);ms.Position=0;return Safe.Hash(ms);}}
 internal static ProfileEditLease Open(Instance expected){return new ProfileEditLease(expected);}
 ProfileEditLease(Instance expected){
  if(expected==null)throw new ArgumentNullException("expected");original=expected;
  lease=RuntimeBridge.Acquire(expected);
  try{Current=new Instance(expected.Root);Current.EnsureIdle();if(Adoption.ProcessMayUse(Current.Install,Current.Settings.Game))throw new IOException("Сервер может работать вне CoopHarbor; настройки не изменены.");
   if(Snapshot(expected.Settings)!=Snapshot(Current.Settings))throw new IOException("Профиль изменён другим окном. Закройте настройки и откройте их заново; чужие изменения сохранены.");
   hash=Safe.Hash(Current.Config);
  }catch{lease.Dispose();throw;}
 }
 internal void Check(){Current.EnsureIdle();if(Adoption.ProcessMayUse(Current.Install,Current.Settings.Game))throw new IOException("Сервер может работать вне CoopHarbor; настройка отменена.");CheckConfig();}
 internal void CheckConfig(){if(Safe.Hash(Current.Config)!=hash)throw new IOException("Профиль изменился во время редактирования. Изменения не записаны.");}
 internal void CommitSettings(){Check();Safe.Validate(Current.Settings);Safe.Write(Current.Config,Current.Settings);
  foreach(var f in typeof(ServerSettings).GetFields(BindingFlags.Instance|BindingFlags.Public))f.SetValue(original.Settings,f.GetValue(Current.Settings));
 }
 public void Dispose(){lease.Dispose();}
}
}