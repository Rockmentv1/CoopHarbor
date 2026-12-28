using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
namespace Rockmen {
internal static class GameReadyEvidence {
 [DllImport("iphlpapi.dll",SetLastError=true)]static extern uint GetExtendedUdpTable(IntPtr table,ref int length,bool order,int family,int type,uint reserved);
 internal static Dictionary<int,HashSet<int>> UdpOwners(){int size=0;uint rc=GetExtendedUdpTable(IntPtr.Zero,ref size,false,2,1,0);if(rc!=122&&rc!=0||size<4||size>16*1024*1024)throw new IOException("Windows не подтвердил владельцев UDP-портов.");IntPtr p=Marshal.AllocHGlobal(size);try{
  if(GetExtendedUdpTable(p,ref size,false,2,1,0)!=0)throw new IOException("Таблица UDP недоступна.");int count=Marshal.ReadInt32(p,0);if(count<0||count>(size-4)/12)throw new IOException("Некорректная таблица UDP.");
  var result=new Dictionary<int,HashSet<int>>();for(int n=0;n<count;n++){int row=4+n*12,k=Marshal.ReadInt32(p,row+4),pid=Marshal.ReadInt32(p,row+8),port=((k&255)<<8)|((k>>8)&255);HashSet<int> owners;if(!result.TryGetValue(port,out owners))result.Add(port,owners=new HashSet<int>());owners.Add(pid);}return result;
 }finally{Marshal.FreeHGlobal(p);}}
 internal static string NativeFailure(string key,string line){if(String.IsNullOrEmpty(line))return null;if(key=="7dtd"&&line.IndexOf("NoLoginTicket",StringComparison.OrdinalIgnoreCase)>=0&&(line.IndexOf("ERR",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("Error starting dedicated server",StringComparison.OrdinalIgnoreCase)>=0))return "7DTD: Epic Online Services не подтвердил вход выделенного сервера (NoLoginTicket). Сервер не готов. Установка Steam не требует повторной загрузки. Проверьте native-журнал и авторизацию EOS. Для закрытого Steam-only режима требуется отдельное явное согласие; автоматически защита не меняется.";if(key=="7dtd"&&line.IndexOf("Error starting dedicated server: Failed initializing cross platform user:",StringComparison.OrdinalIgnoreCase)>=0)return "7DTD: запуск отменён при инициализации кроссплатформенной учётной записи EOS. Проверьте следующую строку native-журнала и доступность авторизации.";if(key=="pz"&&line.IndexOf("WorldDictionaryException: World loading could not proceed",StringComparison.OrdinalIgnoreCase)>=0)return "Zomboid: загрузка мира прервана из-за WorldDictionaryException — скрипты или моды не совместимы с этой сборкой либо неполны. В журнале найдите предыдущую конкретную ошибку; проверяйте другой набор модов на новом мире. Существующие моды не отключались автоматически.";if(key=="pz"&&line.IndexOf("java.lang.Exception: Fluid not found:",StringComparison.OrdinalIgnoreCase)>=0)return "Zomboid: при загрузке скриптов не найден ресурс жидкости (Fluid not found). Проверьте моды и предыдущие ошибки в журнале.";return null;}
 internal static bool TerminalFailure(string key,string reason){return reason!=null&&(key=="7dtd"||key=="pz"&&reason.Contains("WorldDictionaryException"));}
 internal static string Phase(string key,int signals,bool port,bool stopping,string failure,bool stopTimedOut=false){if(stopping)return "Stopping";if(!ConfirmedSignals(key,signals)&&TerminalFailure(key,failure))return "FailedActive";if(stopTimedOut)return "StopTimedOut";return ConfirmedSignals(key,signals)&&port?"Ready":"Running";}
 internal static bool SavingAcknowledged(string key,string line){return key=="pz"&&!String.IsNullOrEmpty(line)&&line.IndexOf("World saved",StringComparison.OrdinalIgnoreCase)>=0&&line.IndexOf("not saved",StringComparison.OrdinalIgnoreCase)<0;}
 static bool SevenLine(string line,string text){return !String.IsNullOrEmpty(line)&&System.Text.RegularExpressions.Regex.IsMatch(line.TrimEnd('\r'),@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2} \d+\.\d+ INF "+text+"$");}
 internal static int SevenShutdownBits(string line){return SevenLine(line,"Shutdown game from Terminal Window")?1:SevenLine(line,"SaveAndCleanupWorld")?2:SevenLine(line,"OnApplicationQuit")?4:0;}
 internal static bool NativeSignal(string key,string line){return SignalBits(key,0,line)!=0;}
 internal static int SignalBits(string key,int port,string line){if(String.IsNullOrEmpty(line))return 0;
  if(key=="valheim")return line.TrimEnd().EndsWith("Game server connected",StringComparison.OrdinalIgnoreCase)?1:0;
  if(key=="7dtd"){int bits=SevenLine(line,"StartGame done")?1:0;if(SevenLine(line,@"\[Steamworks\.NET\] GameServer\.LogOn successful, SteamID=[^,]+, public IP=.+"))bits|=2;return bits;}
  if(key=="pz"){
   int bits=line.IndexOf("*** SERVER STARTED ****",StringComparison.Ordinal)>=0?1:0;
   if(port>0&&line.IndexOf("Server is listening on port "+port+" (for Steam connection) and port "+(port+1)+" (for UDPRakNet connection)",StringComparison.OrdinalIgnoreCase)>=0)bits|=2;
   return bits;
  }
  return 0;
 }
 internal static bool ConfirmedSignals(string key,int bits){return key=="valheim"?(bits&1)==1:(key=="pz"||key=="7dtd")?(bits&3)==3:false;}
 internal static void RecordSignal(ref int state,int bits){if(bits==0)return;int prev,next;do{prev=Interlocked.CompareExchange(ref state,0,0);next=prev|bits;}while(Interlocked.CompareExchange(ref state,next,prev)!=prev);}
 static bool OwnedBy(Instance i,Process child,int pid){
  if(i.Settings.GameKey!="pz")return pid==child.Id;
  try{using(var p=Process.GetProcessById(pid)){if(p.HasExited||p.StartTime.ToUniversalTime()<child.StartTime.ToUniversalTime())return false;string exe=Path.GetFullPath(p.MainModule.FileName);string expected=Safe.Sub(i.Install,@"jre64\bin\java.exe");return String.Equals(exe,expected,StringComparison.OrdinalIgnoreCase);}}catch{return false;}
 }
 internal static bool OwnedListener(Instance i,Process child){if(child==null||child.HasExited)return false;try{
  var table=UdpOwners();int p=i.Settings.Port;Func<int,bool> own=port=>{HashSet<int> ids;return table.TryGetValue(port,out ids)&&ids.Any(pid=>OwnedBy(i,child,pid));};
  if(i.Settings.GameKey=="valheim")return own(p)||own(p+1);
  if(i.Settings.GameKey=="pz")return own(p)&&own(p+1);
  if(i.Settings.GameKey=="7dtd")return own(p)&&own(p+2);
  return own(p);
 }catch{return false;}}
 internal static string Tests(){using(var u=new UdpClient(new IPEndPoint(IPAddress.Loopback,0))){int port=((IPEndPoint)u.Client.LocalEndPoint).Port;int pid=Process.GetCurrentProcess().Id;HashSet<int> ids;if(!UdpOwners().TryGetValue(port,out ids)||!ids.Contains(pid))throw new IOException("UDP owner proof failed for local test socket.");}
 if(NativeFailure("pz","zombie.world.WorldDictionaryException: World loading could not proceed, there are script load errors.")==null||NativeFailure("pz","java.lang.Exception: Fluid not found: Alcohol. line: fluid 0.1 [Alcohol]")==null||NativeFailure("pz","duplicate RoomDef.metaID")!=null||NativeFailure("pz","Server Terminated.")!=null)throw new IOException("actual incompatible script classifier");if(NativeFailure("7dtd","ERR Error starting dedicated server: Failed initializing cross platform user:")==null||NativeFailure("7dtd","ERR NoLoginTicket:")==null||NativeFailure("7dtd","Normal shutdown")!=null)throw new IOException("EOS classification fixture");string fatal=NativeFailure("pz","zombie.world.WorldDictionaryException: World loading could not proceed");if(Phase("pz",0,false,false,fatal)!="FailedActive"||Phase("pz",0,false,true,fatal)!="Stopping"||Phase("pz",0,false,false,NativeFailure("pz","java.lang.Exception: Fluid not found: Alcohol"))!="Running"||!SavingAcknowledged("pz","LOG : General> World saved")||SavingAcknowledged("pz","World not saved"))throw new IOException("failed-active / save acknowledgment states");
 int signals=0;RecordSignal(ref signals,SignalBits("pz",16271,"LOG *** SERVER STARTED ****"));if(ConfirmedSignals("pz",signals))throw new IOException("start banner alone is not Ready");RecordSignal(ref signals,SignalBits("pz",16271,"Server is listening on port 16270 (for Steam connection) and port 16271 (for UDPRakNet connection)"));if(ConfirmedSignals("pz",signals))throw new IOException("wrong port false positive");RecordSignal(ref signals,SignalBits("pz",16271,"Server is listening on port 16271 (for Steam connection) and port 16272 (for UDPRakNet connection)"));if(!ConfirmedSignals("pz",signals)||Phase("pz",signals,true,false,null,true)!="StopTimedOut")throw new IOException("actual split PZ signals or timeout not confirmed");if(!NativeSignal("valheim","12:00:00 Game server connected")||NativeSignal("valheim","Game server disconnected")||NativeSignal("pz","process started"))throw new IOException("signal fixture mismatch");
 return "PASS: exact known readiness log and live loopback-only UDP owner table; generic process start not ready.";
 }
}
}