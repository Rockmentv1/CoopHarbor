using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Xml.Linq;
namespace Rockmen {
public sealed class SevenModeReceipt {
 public bool Pending;
 public string OriginalBase64,OriginalHash,ModifiedHash,RuntimeXmlHash,Nonce;
 public DateTime CreatedUtc;
}
internal static class SevenModeRuntime {
 const string Kind="7DTD Steam-only launch";
 const string RuntimeFile="serverconfig.steam-only-runtime.xml";
 internal const string Warning="Steam-only для закрытого сервера друзей: Easy Anti-Cheat и EOS crossplay будут отключены только на время запуска. Консоли не подключатся. Steam продолжает проверять игроков. Не публикуйте сервер и не открывайте порты. Клиентские файлы не меняются. При переходе между режимами проверьте персонажей; существующий мир сначала копируется.";
 static string Journal(Instance i){return Safe.Sub(i.Root,"seven-steam-mode.xml");}
 static string Tx(Instance i){return Safe.Sub(i.Root,"edit-transaction.xml");}
 static string Platform(Instance i){return Safe.Sub(i.Install,"platform.cfg");}
 static string RuntimeXml(Instance i){return Safe.Sub(i.Data,RuntimeFile);}
 static string Hash(byte[] bytes){using(var ms=new MemoryStream(bytes,false))return Safe.Hash(ms);}
 static byte[] ReadSmall(string file){Safe.GuardExisting(file);if(!File.Exists(file)||new FileInfo(file).Length>16384)throw new IOException("Неизвестный или отсутствующий platform.cfg. Режим не применяется.");return File.ReadAllBytes(file);}
 internal static byte[] Transform(byte[] original){
  if(original==null||original.Length==0||original.Length>16384||original.Any(x=>x>127||x==0))throw new IOException("Неподдерживаемый формат platform.cfg.");
  string text=Encoding.ASCII.GetString(original);
  foreach(string key in new[]{"platform","crossplatform","backendplatform","serverplatforms"})if(Regex.Matches(text,@"(?m)^[ \t]*"+key+@"[ \t]*=",RegexOptions.IgnoreCase).Count!=1)throw new IOException("Дублирование или отсутствие обязательного поля platform.cfg: "+key);
  if(!Regex.IsMatch(text,@"(?m)^platform=Steam\r?$")||!Regex.IsMatch(text,@"(?m)^backendplatform=Kraken\r?$")||!Regex.IsMatch(text,@"(?m)^crossplatform=EOS\r?$")||!Regex.IsMatch(text,@"(?m)^serverplatforms=Steam,XBL,PSN,LAN,?\r?$"))throw new IOException("platform.cfg отличается от проверенного штатного шаблона Steam/EOS. Не изменяем.");
  text=Regex.Replace(text,@"(?m)^crossplatform=EOS(?=\r?$)","crossplatform=NONE");
  text=Regex.Replace(text,@"(?m)^serverplatforms=Steam,XBL,PSN,LAN,?(?=\r?$)","serverplatforms=Steam,LAN");
  return Encoding.ASCII.GetBytes(text);
 }
 static void AtomicReplace(string path,byte[] content,string expected){
  Safe.GuardExisting(path);if(!File.Exists(path)||Safe.Hash(path)!=expected)throw new IOException("Файл изменился перед атомарной заменой: "+Path.GetFileName(path));
  string temp=Safe.Sub(Path.GetDirectoryName(path),".seven-"+Guid.NewGuid().ToString("N").Substring(0,12)+".tmp");bool created=false;
  try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){created=true;f.Write(content,0,content.Length);f.Flush(true);}if(Safe.Hash(path)!=expected)throw new IOException("Файл изменился во время подготовки.");File.Replace(temp,path,null);created=false;if(Safe.Hash(path)!=Hash(content))throw new IOException("Контрольная сумма заменённого файла не совпала.");}finally{if(created)try{Safe.GuardExisting(temp);File.Delete(temp);}catch{}}
 }
 internal static bool HasPending(Instance i){
  if(i==null||i.Settings.GameKey!="7dtd")return false;
  try{if(File.Exists(Journal(i))&&Safe.Read<SevenModeReceipt>(Journal(i)).Pending)return true;if(File.Exists(Tx(i))){var t=Safe.Read<EditTransaction>(Tx(i));return t.Pending&&t.Kind==Kind;}return false;}catch{return true;}
 }
 internal static void EnsureNoPending(Instance i){if(HasPending(i))throw new IOException("Незавершённое временное изменение 7DTD. Выберите «Восстановить режим подключения» после остановки сервера. Не переустанавливайте игру.");}
 internal static void CheckStandard(Instance i){
  if(i.Settings.GameKey!="7dtd"||i.Settings.SevenSteamOnly)return;
  string p=Platform(i);if(File.Exists(p)){byte[] bytes=ReadSmall(p);string text=Encoding.ASCII.GetString(bytes);if(!Regex.IsMatch(text,@"(?m)^crossplatform=EOS\r?$")||Regex.Matches(text,@"(?im)^[ \t]*crossplatform[ \t]*=").Count!=1)throw new IOException("Штатный режим требует исходного platform.cfg с EOS. Внешнее изменение не перезаписываем; восстановите штатный файл.");
  }
 }
 internal static void SetMode(Instance i,bool enabled){
  using(var owner=ProfileEditLease.Open(i)){
   var c=owner.Current;if(c.Settings.GameKey!="7dtd"||!c.Installed)throw new IOException("Сначала установите игру 7DTD.");
   EnsureNoPending(c);if(c.Settings.SevenSteamOnly==enabled)return;
   if(enabled){Transform(ReadSmall(Platform(c)));if(c.Settings.Password.Length<8||c.Settings.Password=="12345678")throw new IOException("Для Steam-only задайте отдельный пароль сервера не менее восьми символов.");}
   string saves=Safe.Sub(c.Data,"Saves");if(Directory.Exists(saves)&&Directory.EnumerateDirectories(saves).Any(m=>Safe.Tree(m).Any()))Backup.MakeUnderLease(c,x=>{});
   owner.Check();c.Settings.SevenSteamOnly=enabled;owner.CommitSettings();
  }
 }
 internal static string Begin(Instance i,string nonce){
  if(!i.Settings.SevenSteamOnly)return i.PrivateXml;
  if(i.Settings.GameKey!="7dtd"||!Regex.IsMatch(nonce??"",@"\A[a-f0-9]{48}\z"))throw new IOException("Некорректный запрос Steam-only.");
  Safe.Validate(i.Settings);EnsureNoPending(i);
  string platform=Platform(i),runtime=RuntimeXml(i);
  if(File.Exists(runtime)||Directory.Exists(runtime))throw new IOException("Остался временный XML; не перезаписываем неизвестный файл.");
  byte[] original=ReadSmall(platform),modified=Transform(original);
  XDocument d=SevenConfig.LoadXml(i.PrivateXml);SevenNative.CheckDocument(d);
  if(SevenConfig.Property(d,"ServerVisibility")!="0"||SevenConfig.Property(d,"ServerPassword")!=i.Settings.Password||SevenConfig.Property(d,"TelnetEnabled")!="false"||SevenConfig.Property(d,"WebDashboardEnabled")!="false"||SevenConfig.Property(d,"EACEnabled")!="true")throw new IOException("Ожидался штатный закрытый профиль 7DTD с EAC. Сторонние настройки не изменяем.");
  string sanctions=SevenConfig.Property(d,"IgnoreEOSSanctions");if(sanctions!=null&&sanctions!="false")throw new IOException("Небезопасный параметр санкций EOS. Режим не применяется.");
  SevenConfig.Set(d,"EACEnabled","false");SevenConfig.Set(d,"ServerAllowCrossplay","false");
  byte[] xml=new UTF8Encoding(false).GetBytes(d.ToString(SaveOptions.DisableFormatting));
  var rec=new SevenModeReceipt{Pending=true,OriginalBase64=Convert.ToBase64String(original),OriginalHash=Hash(original),ModifiedHash=Hash(modified),RuntimeXmlHash=Hash(xml),Nonce=nonce,CreatedUtc=DateTime.UtcNow};
  Safe.Write(Journal(i),rec);
  Safe.Write(Tx(i),new EditTransaction{Pending=true,Kind=Kind,Utc=DateTime.UtcNow});
  // FileMode.CreateNew prevents overwriting an outside edit. Receipt precedes every mutation.
  string tmp=Safe.Sub(i.Data,".seven-runtime-"+Guid.NewGuid().ToString("N").Substring(0,12)+".tmp");bool created=false;
  try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){created=true;f.Write(xml,0,xml.Length);f.Flush(true);}File.Move(tmp,runtime);created=false;}finally{if(created)try{Safe.GuardExisting(tmp);File.Delete(tmp);}catch{}}
  if(Safe.Hash(runtime)!=rec.RuntimeXmlHash)throw new IOException("Временная конфигурация не подтверждена.");
  AtomicReplace(platform,modified,rec.OriginalHash);
  return runtime;
 }
 internal static void Restore(Instance i){
  if(!HasPending(i))return;
  if(!File.Exists(Journal(i)))throw new IOException("Отсутствует журнал восстановления Steam-only. Не изменяем файлы.");
  var rec=Safe.Read<SevenModeReceipt>(Journal(i));
  byte[] original=Convert.FromBase64String(rec.OriginalBase64??"");if(Hash(original)!=rec.OriginalHash||Hash(Transform(original))!=rec.ModifiedHash)throw new IOException("Контрольные суммы журнала Steam-only не совпали.");
  string p=Platform(i),runtime=RuntimeXml(i);string actual=Safe.Hash(p);
  if(actual!=rec.OriginalHash&&actual!=rec.ModifiedHash)throw new IOException("platform.cfg изменён извне. Исходная копия сохранена в журнале; не перезаписываем.");
  if(File.Exists(runtime)&&Safe.Hash(runtime)!=rec.RuntimeXmlHash||Directory.Exists(runtime))throw new IOException("Временный XML изменён извне. Не удаляем.");
  if(File.Exists(Tx(i))){var t=Safe.Read<EditTransaction>(Tx(i));if(t.Pending&&t.Kind!=Kind)throw new IOException("Обнаружена другая незавершённая операция.");}
  if(actual==rec.ModifiedHash)AtomicReplace(p,original,rec.ModifiedHash);
  if(Safe.Hash(p)!=rec.OriginalHash)throw new IOException("Исходный platform.cfg не подтверждён.");
  if(File.Exists(runtime)){Safe.GuardExisting(runtime);if(Safe.Hash(runtime)!=rec.RuntimeXmlHash)throw new IOException("Временный XML изменился.");File.Delete(runtime);}
  Safe.Write(Tx(i),new EditTransaction{Pending=false,Kind=Kind,Utc=DateTime.UtcNow});
  rec.Pending=false;Safe.Write(Journal(i),rec);
 }
 internal static bool CanOffer(Instance i){
  if(HasPending(i))return true;
  try{if(i.Settings.GameKey!="7dtd"||!File.Exists(Journal(i)))return false;var rec=Safe.Read<SevenModeReceipt>(Journal(i));var run=i.Run;return run!=null&&run.Nonce==rec.Nonce&&run.Phase!="Stopped"&&run.Phase!="FailedBeforeStart"&&!Safe.Alive(run.HostPid,run.HostTicks)&&!Safe.Alive(run.GamePid,run.GameTicks);}catch{return false;}
 }
 internal static void Recover(Instance expected){
  using(var owner=RuntimeBridge.Acquire(expected)){
   var i=new Instance(expected.Root);RuntimeBridge.CheckOwner(i);if(!CanOffer(i))throw new IOException("Нет незавершённой операции Steam-only.");
   var run=i.Run;var op=i.Operation;
   if(run!=null&&(Safe.Alive(run.HostPid,run.HostTicks)||Safe.Alive(run.GamePid,run.GameTicks))||op!=null&&(op.Phase=="Busy"||Safe.Alive(op.SteamPid,op.SteamTicks))||Adoption.ProcessMayUse(i.Install,i.Settings.Game)||SteamRunner.Active(Engine.SteamExe(Engine.OwnerRoot(i))))throw new IOException("Процесс сервера / SteamCMD может быть активен. Восстановление запрещено.");
   Adapters.CheckPorts(i);
   if(run!=null){string old=Safe.Sub(i.Root,"seven-recovery-"+Guid.NewGuid().ToString("N").Substring(0,12)+".xml");VerifiedFiles.Copy(i.RunPath,old);}
   Restore(i);
   if(run!=null&&run.Phase!="Stopped"&&run.Phase!="FailedBeforeStart"){run.Phase="Stopped";run.ExitCode=-1;run.Detail="Штатный platform.cfg восстановлен. Предыдущее завершение и сохранение мира не подтверждены.";run.UpdatedUtc=DateTime.UtcNow;Safe.Write(i.RunPath,run);}
  }
 }
}
}
