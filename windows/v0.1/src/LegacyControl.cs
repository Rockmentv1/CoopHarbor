using System;
using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;
namespace Rockmen {
public static class LegacyControl {
 const string V04Hash="2c0cf68530a89d65fd5204a133cb87382ecce1affac5629c795e1a1ce22986ee";
 internal static bool Compatible(int schema,string game,string marker,string nonce,string phase,bool hostMatches,bool gameMatches,bool hostHashMatches){
  return schema==4&&game=="valheim"&&marker=="ROCKMEN-ROOT-V4"&&!String.IsNullOrEmpty(nonce)&&Regex.IsMatch(nonce,@"^[a-f0-9]{48}$",RegexOptions.CultureInvariant)&&(phase=="Running"||phase=="Ready")&&hostMatches&&gameMatches&&hostHashMatches;
 }
 static bool ExactProcess(int pid,long ticks,string path){
  if(pid<=0||ticks<=0)return false;try{using(var p=Process.GetProcessById(pid)){return !p.HasExited&&p.StartTime.ToUniversalTime().Ticks==ticks&&String.Equals(Path.GetFullPath(p.MainModule.FileName),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase);}}catch{return false;}
 }
 static LaunchState Verify(Instance i){
  if(i==null||i.Settings.Schema!=4||i.Settings.GameKey!="valheim")throw new InvalidOperationException("Только подтверждённый Valheim v0.4 поддерживает запрос штатной остановки из v0.5.");
  string root=Safe.DataRoot(Path.GetDirectoryName(Path.GetDirectoryName(i.Root))),marker=Engine.DataRootOwner(root);
  if(!File.Exists(marker))throw new InvalidOperationException("Нет маркера старой версии.");
  string host=Safe.Sub(Engine.AppDir,"Rockmen-v0.4.exe");var s=i.Run;
  if(s==null||!File.Exists(host)||!Compatible(i.Settings.Schema,i.Settings.GameKey,File.ReadAllText(marker),s.Nonce,s.Phase,ExactProcess(s.HostPid,s.HostTicks,host),ExactProcess(s.GamePid,s.GameTicks,i.Exe),String.Equals(Safe.Hash(host),V04Hash,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Точная совместимость текущих процессов/состояния не подтверждена; запрос не отправлен.");
  return s;
 }
 public static bool CanStop(Instance i){try{Verify(i);return true;}catch{return false;}}
 public static void Request(Instance i){
  var s=Verify(i);var check=i.Run;
  if(check==null||s.Nonce!=check.Nonce||s.HostPid!=check.HostPid||s.HostTicks!=check.HostTicks||s.GamePid!=check.GamePid||s.GameTicks!=check.GameTicks||s.Phase!=check.Phase)throw new IOException("Состояние сервера изменилось. Запрос не отправлен.");
  Safe.Write(i.StopPath,new StopRequest{Nonce=s.Nonce,Utc=DateTime.UtcNow});
 }
}
}