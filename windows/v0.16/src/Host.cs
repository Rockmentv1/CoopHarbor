using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
namespace Rockmen {
public static class Adapters {
 static void IniSection(string path,string section,Dictionary<string,string> set) {
  Directory.CreateDirectory(Path.GetDirectoryName(path));Safe.GuardExisting(path);
  var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
  int start=lines.FindIndex(l=>l.Trim().Equals("["+section+"]",StringComparison.OrdinalIgnoreCase));
  if(start<0){if(lines.Count>0)lines.Add("");start=lines.Count;lines.Add("["+section+"]");}
  if(lines.Skip(start+1).Any(l=>l.Trim().Equals("["+section+"]",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Повторяющийся раздел INI. Конфигурацию не изменяем.");
  int end=lines.FindIndex(start+1,l=>l.TrimStart().StartsWith("["));
  if(end<0)end=lines.Count;
  for(int n=end-1;n>start;n--){
   int eq=lines[n].IndexOf('=');if(eq>0&&set.Keys.Any(k=>k.Equals(lines[n].Substring(0,eq).Trim(),StringComparison.OrdinalIgnoreCase))){lines.RemoveAt(n);end--;}
  }
  foreach(var kv in set)lines.Insert(end++,kv.Key+"="+kv.Value);
  Safe.TextWrite(path,String.Join("\r\n",lines)+"\r\n");
 }
 static void FlatIni(string path,Dictionary<string,string> set){
  Directory.CreateDirectory(Path.GetDirectoryName(path));Safe.GuardExisting(path);
  var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
  for(int n=lines.Count-1;n>=0;n--){int eq=lines[n].IndexOf('=');if(eq>0&&set.Keys.Any(k=>k.Equals(lines[n].Substring(0,eq).Trim(),StringComparison.OrdinalIgnoreCase)))lines.RemoveAt(n);}
  foreach(var kv in set)lines.Add(kv.Key+"="+kv.Value);
  Safe.TextWrite(path,String.Join("\r\n",lines)+"\r\n");
 }
 static void XmlConfig(Instance i){
  string stock=Safe.Sub(i.Install,"serverconfig.xml");
  string source=File.Exists(i.PrivateXml)?i.PrivateXml:stock;
  Safe.GuardExisting(source);if(!File.Exists(source))throw new InvalidOperationException("SteamCMD не установил штатный serverconfig.xml.");
  XDocument d=SevenConfig.LoadXml(source);
  if(d.Root==null||d.Root.Name.LocalName!="ServerSettings")throw new InvalidOperationException("Неизвестный формат serverconfig.xml.");
  var s=i.Settings;string currentTemplateHash=Safe.Hash(stock);
  if(File.Exists(i.PrivateXml)&&!String.IsNullOrEmpty(s.SevenTemplateHash)&&s.SevenTemplateHash!=currentTemplateHash)throw new InvalidOperationException("Шаблон 7DTD изменился после обновления. Откройте настройки мира и проверьте SandboxCode текущей версии; запуск заблокирован.");
  var installedTemplate=SevenConfig.LoadXml(stock);SevenNative.VerifyStockAndPrivate(i,installedTemplate,d);SevenConfig.ValidateMap(i,s,installedTemplate);
  SevenModeRuntime.CheckStandard(i);if(SevenConfig.Property(installedTemplate,"EACEnabled")=="true")SevenConfig.Set(d,"EACEnabled","true");if(SevenConfig.Property(installedTemplate,"IgnoreEOSSanctions")=="false")SevenConfig.Set(d,"IgnoreEOSSanctions","false");
  if(s.MapName=="RWG"){SevenConfig.Set(d,"WorldGenSeed",s.WorldGenSeed);SevenConfig.Set(d,"WorldGenSize",s.WorldGenSize);}
  // Preserve all game-owned properties (including modern SandboxCode), change only reviewed settings.
  var set=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"ServerName",s.Name},{"ServerPassword",s.Password},{"ServerPort",s.Port.ToString()},{"ServerVisibility","0"},{"ServerMaxPlayerCount",s.MaxPlayers.ToString()},{"GameWorld",s.MapName},{"GameName",s.World},{"UserDataFolder",i.Data},{"TelnetEnabled","false"},{"WebDashboardEnabled","false"}};
#if QA_NATIVE
  if(QaBoundary.IsQaRoot(Engine.OwnerRoot(i)))QaSevenTelnet.Configure(i,set);
#endif
  // Named maps and RWG sizes are verified against actual installed metadata/template above.
  foreach(var kv in set){
   var matches=d.Root.Elements("property").Where(x=>String.Equals((string)x.Attribute("name"),kv.Key,StringComparison.OrdinalIgnoreCase)).ToList();
   if(matches.Count>1)throw new InvalidOperationException("Повторяющееся поле в serverconfig.xml: "+kv.Key);
   if(matches.Count==1)matches[0].SetAttributeValue("value",kv.Value);
   else d.Root.Add(new XElement("property",new XAttribute("name",kv.Key),new XAttribute("value",kv.Value)));
  }
  // Existing custom SaveGameFolder may escape the instance. Never permit a stale external path.
  foreach(var p in d.Root.Elements("property").Where(x=>String.Equals((string)x.Attribute("name"),"SaveGameFolder",StringComparison.OrdinalIgnoreCase)))
   p.SetAttributeValue("value",Safe.Sub(i.Data,"Saves"));
  Safe.TextWrite(i.PrivateXml,d.ToString(SaveOptions.DisableFormatting));if(s.SevenTemplateHash!=currentTemplateHash){s.SevenTemplateHash=currentTemplateHash;Safe.Write(i.Config,s);}
 }
 static string PzScript(Instance i){
  // Use the installed publisher script and classpath, not a copied version-specific command.
  string[] stock=File.ReadAllLines(i.Exe);
  var indices=Enumerable.Range(0,stock.Length).Where(n=>stock[n].IndexOf("zombie.network.GameServer",StringComparison.Ordinal)>=0).ToArray();
  if(indices.Length!=1)throw new InvalidOperationException("Штатный запуск Project Zomboid изменился. Не запускаем с непроверенными аргументами.");
  int at=indices[0];string line=stock[at];
  if(line.TrimEnd().EndsWith("^")||line.IndexOf(" -servername ",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf(" -cachedir",StringComparison.OrdinalIgnoreCase)>=0||line.TrimStart().StartsWith("start ",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Неподдерживаемая форма штатного запуска Project Zomboid.");
  if(!Regex.IsMatch(line,@"(?i)java(?:\.exe)?"+ "\"" )&&!Regex.IsMatch(line,@"(?i)java(?:\.exe)?\s"))throw new InvalidOperationException("В штатном запуске не найден Java.");
  // Paths are validated ASCII and contain no cmd metacharacters. Passwords are NOT in this command line.
  string extra=" -servername "+Safe.Quote(i.Settings.World)+" "+Safe.Quote("-cachedir="+i.Data);
#if QA_NATIVE
  if(QaBoundary.IsQaRoot(Engine.OwnerRoot(i)))extra+=" -ip 127.0.0.1";
#endif

  if(line.Contains("%*"))line=line.Replace("%*",extra);else line+=extra;
  for(int n=at+1;n<stock.Length;n++){
   string t=stock[n].Trim();
   if(t.Length!=0&&!t.Equals("pause",StringComparison.OrdinalIgnoreCase)&&!t.Equals("@pause",StringComparison.OrdinalIgnoreCase)&&!t.StartsWith("rem ",StringComparison.OrdinalIgnoreCase)&&!t.StartsWith("::"))throw new InvalidOperationException("Неизвестные действия после Java в исходном BAT. Остановлено.");
  }
  var result=stock.Take(at).Concat(new[]{line,"exit /b %errorlevel%"}).ToArray();
  string script=Safe.Sub(i.Install,"rockmen-start.bat");
  Safe.TextWrite(script,String.Join("\r\n",result)+"\r\n");
  return script;
 }
 public static ProcessStartInfo Prepare(Instance i){
  Safe.Validate(i.Settings);if(!i.Installed)throw new InvalidOperationException("Сначала завершите установку игры.");
  string exe=i.Exe;string[] args;var s=i.Settings;var si=new ProcessStartInfo();
  si.UseShellExecute=false;si.CreateNoWindow=false;si.RedirectStandardOutput=true;si.RedirectStandardError=true;si.RedirectStandardInput=true;si.WorkingDirectory=i.Install;if(s.GameKey=="valheim"||s.GameKey=="pz"){si.StandardOutputEncoding=new UTF8Encoding(false,false);si.StandardErrorEncoding=new UTF8Encoding(false,false);}
  switch(s.GameKey){
   case "valheim":
    args=new[]{"-nographics","-batchmode","-name",s.Name,"-port",s.Port.ToString(),"-world",s.World,"-password",s.Password,"-savedir",i.Data,"-public","0","-logFile","-"};
    args=args.Concat(ValheimModifiers.Args(s)).ToArray();si.EnvironmentVariables["SteamAppId"]="892970";break;
   case "asa":
    string[] validated=AsaPlan.Tokens(i);AsaHostIni.Apply(i);args=validated;break;
   case "7dtd":
    XmlConfig(i);args=new[]{"-logfile",Safe.Sub(i.Logs,"7dtd-native.log"),"-quit","-batchmode","-nographics","-configfile="+i.PrivateXml,"-dedicated"};
    si.EnvironmentVariables["SteamAppId"]="251570";si.EnvironmentVariables["SteamGameId"]="251570";break;
   case "pz":
    string ini=Safe.Sub(i.Data,@"Server\"+s.World+".ini");
    var pzSettings=new Dictionary<string,string>{{"Public","false"},{"PublicName",s.Name},{"Password",s.Password},{"Open","true"},{"UPnP","false"},{"DefaultPort",s.Port.ToString()},{"UDPPort",(s.Port+1).ToString()},{"MaxPlayers",s.MaxPlayers.ToString()},{"RCONPort","27015"},{"RCONPassword",""}};
    PzWorkshopPlan.Prepare(i,pzSettings);
    PzConfig.ApplyHost(i,pzSettings);
    string script=PzScript(i);exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"cmd.exe");
    // All parts of script path are restricted to ASCII safe segments, no spaces or metacharacters.
    si.FileName=exe;si.Arguments="/d /v:off /s /c "+script;return si;
   default:throw new InvalidOperationException("Игра не поддерживается.");
  }
  si.FileName=exe;si.Arguments=Safe.Args(args);return si;
 }
 public static bool AutomaticStop(string k){return k=="valheim"||k=="pz"||k=="7dtd";}
 public static bool AutomaticStopFor(Instance i){
#if QA_NATIVE
  if(i.Settings.GameKey=="7dtd"&&QaBoundary.IsQaRoot(Engine.OwnerRoot(i)))return QaSevenTelnet.Supported(i);
#endif
  return AutomaticStop(i.Settings.GameKey);
 }
 public static string StopAdvice(string k){
  if(k=="asa")return "Авторизуйтесь администратором ARK (enablecheats с вашим паролем), затем выполните cheat SaveWorld, дождитесь сохранения, затем cheat DoExit. Если консоль недоступна, не закрывайте окно и не завершайте процесс принудительно.";
  if(k=="7dtd")return "В штатной консоли выделенного сервера 7 Days to Die выполните saveworld, дождитесь сохранения, затем shutdown. Не закрывайте окно крестиком.";
  if(k=="valheim")return "Отправляем Ctrl+C только в собственную консоль сервера; ждём реального завершения процесса.";
  return "Отправляем save, затем quit; ждём завершения Java.";
 }
 public static void CheckPorts(Instance i){
  var net=IPGlobalProperties.GetIPGlobalProperties();var udp=new HashSet<int>(net.GetActiveUdpListeners().Select(x=>x.Port));var tcp=new HashSet<int>(net.GetActiveTcpListeners().Select(x=>x.Port));
  var s=i.Settings;for(int p=s.Port;p<s.Port+s.Game.PortCount;p++){if(udp.Contains(p)||s.GameKey=="7dtd"&&p==s.Port&&tcp.Contains(p))throw new InvalidOperationException("Порт "+p+" уже занят. Не запускаем второй сервер на нём.");}
 }
}

public static class Host {
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool AllocConsole();
#if QA_NATIVE
 [DllImport("kernel32.dll")]static extern IntPtr GetConsoleWindow();
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int command);
#endif
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GenerateConsoleCtrlEvent(uint e,uint group);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetConsoleCtrlHandler(ConsoleHandler handler,bool add);
 delegate bool ConsoleHandler(uint code);
 static ConsoleHandler control;
 static void Update(Instance i,LaunchState state,string p,string detail){state.Phase=p;state.Detail=detail;state.UpdatedUtc=DateTime.UtcNow;Safe.Write(i.RunPath,state);}
 public static void Launch(Instance i){RuntimeBridge.Launch(i);}
 public static void RequestStop(Instance i){RuntimeBridge.RequestStop(i);}

 public static int Run(string config,string nonce){
  Instance i=null;LaunchState state=null;Process game=null;object sync=new object();StreamWriter wr=null;FileStream lease=null;
  bool gameStarted=false,stopping=false,sawReady=false,everReady=false;int nativeReady=0,promptCount=0,stopRequested=0,nativeSaveAck=0;bool stopTimedOut=false;string nativeFailure=null;FileTailCursor nativeTail=null;DateTime stopDeadline=DateTime.MaxValue;string prevPhase="";object inputSync=new object(),observeSync=new object();FaultBoundary hostFaults=null;bool persisted=false;
  try{
   string r=Path.GetFullPath(Path.GetDirectoryName(config));i=new Instance(r);
   if(!String.Equals(i.Config,Path.GetFullPath(config),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Некорректный экземпляр.");
   RuntimeBridge.CheckOwner(i);
   lease=RuntimeBridge.Acquire(i,5000);
   var candidate=i.Run;RuntimeBridge.Accept(i,candidate,nonce);
   state=candidate;var journal=new FaultJournal(i.Logs,"host-faults.log");hostFaults=new FaultBoundary(line=>{try{journal.Write(line);}finally{try{Console.Error.WriteLine(line);}catch{}}},gameKey:()=>i.Settings.GameKey);
   using(var me=Process.GetCurrentProcess()){state.HostPid=me.Id;state.HostTicks=me.StartTime.ToUniversalTime().Ticks;}
   if(!AllocConsole())throw new InvalidOperationException("Не удалось создать отдельную консоль сервера.");
#if QA_NATIVE
   if(QaBoundary.IsQaRoot(Engine.OwnerRoot(i))){IntPtr w=GetConsoleWindow();if(w!=IntPtr.Zero)ShowWindow(w,0);}
#endif
   Console.Title="CoopHarbor • "+i.Settings.Name+" (не закрывать крестиком)";
   control=(code)=>code==0;SetConsoleCtrlHandler(control,true);
   wr=new StreamWriter(new FileStream(i.LogPath,FileMode.Append,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false));wr.AutoFlush=true;
   Action<string> write=(raw)=>{if(raw==null)return;lock(sync){
     string text=null;if(!hostFaults.Run("host.redaction",()=>{text=Safe.Clean(raw,i.Settings);},true))return;
     hostFaults.Run("host.log-file",()=>{try{if(wr==null){wr=new StreamWriter(new FileStream(i.LogPath,FileMode.Append,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(false));wr.AutoFlush=true;}wr.WriteLine(DateTime.Now.ToString("HH:mm:ss")+" "+text);}catch{try{if(wr!=null)wr.Dispose();}catch{}wr=null;throw;}});
     hostFaults.Run("host.console-output",()=>Console.WriteLine(text));
    }};
    Action<string,string> publish=(phase,detail)=>{persisted=hostFaults.Run("host.state",()=>Update(i,state,phase,detail));};
   write("Запуск "+i.Settings.Game.Name+"; не закрывайте эту консоль крестиком.");
   Update(i,state,"Launching","Подготовка");
   Adapters.CheckPorts(i);var si=Adapters.Prepare(i);
   if(i.Settings.GameKey=="7dtd"&&i.Settings.SevenSteamOnly){string cfg=SevenModeRuntime.Begin(i,nonce);si.Arguments=Safe.Args(new[]{"-logfile",Safe.Sub(i.Logs,"7dtd-native.log"),"-quit","-batchmode","-nographics","-configfile="+cfg,"-dedicated"});write("Закрытый режим Steam-only выбран пользователем. EAC и EOS crossplay временно выключены; Steam-аутентификация сохранена.");}
   Action<string> observe=(line)=>{GameReadyEvidence.RecordSignal(ref nativeReady,GameReadyEvidence.SignalBits(i.Settings.GameKey,i.Settings.Port,line));if(i.Settings.GameKey=="7dtd")GameReadyEvidence.RecordSignal(ref nativeSaveAck,GameReadyEvidence.SevenShutdownBits(line));else if(Interlocked.CompareExchange(ref stopRequested,0,0)!=0&&GameReadyEvidence.SavingAcknowledged(i.Settings.GameKey,line))Interlocked.Exchange(ref nativeSaveAck,1);string reason=GameReadyEvidence.NativeFailure(i.Settings.GameKey,line);if(reason!=null){bool terminal=reason.Contains("NoLoginTicket")||reason.Contains("WorldDictionaryException");string old=terminal?Interlocked.Exchange(ref nativeFailure,reason):Interlocked.CompareExchange(ref nativeFailure,reason,null);if(terminal?old!=reason:old==null)DiagnosticReport.Record("native-failure",DiagnosticReport.NativeSector(reason),i.Settings.GameKey);}};
   if(i.Settings.GameKey=="7dtd"){nativeTail=new FileTailCursor(Safe.Sub(i.Logs,"7dtd-native.log"),65536);nativeTail.SkipToEnd();}
   Action drainNative=()=>{if(nativeTail==null)return;for(int n=0;n<8;n++){string fresh=nativeTail.Read(65536,true);if(fresh.Length==0)break;foreach(string line in fresh.Split('\n'))observe(line);}};
   game=new Process{StartInfo=si};
   DataReceivedEventHandler output=(sender,e)=>{
    if(e.Data==null)return;
    try{
     lock(observeSync)hostFaults.Run("host.observe",()=>observe(e.Data),true);
      write(e.Data);
     if(i.Settings.GameKey=="pz"&&(!stopping)&&promptCount<2){
      string low=e.Data.ToLowerInvariant();
      if((promptCount==0&&low.Contains("enter new administrator password"))||(promptCount==1&&low.Contains("confirm")&&low.Contains("password"))){
       lock(inputSync){hostFaults.Run("host.admin-input",()=>{game.StandardInput.WriteLine(i.Settings.Admin);game.StandardInput.Flush();promptCount++;},true);}
       write("Пароль администратора передан в консоль без отображения.");
      }
     }
    }catch(Exception unexpected){hostFaults.Run("host.output-callback",()=>{throw unexpected;},true); /* No forced process termination. */ }
   };
   game.OutputDataReceived+=output;game.ErrorDataReceived+=output;
   if(!game.Start())throw new InvalidOperationException("Процесс не запущен.");gameStarted=true;
   state.GamePid=game.Id;state.GameTicks=game.StartTime.ToUniversalTime().Ticks;publish("Running","Процесс работает; готовность не подтверждена");
   game.BeginOutputReadLine();game.BeginErrorReadLine();if(i.Settings.GameKey=="asa")hostFaults.Run("host.priority",()=>{string issue=AsaStartup.ApplyPriority(i,game);if(!String.IsNullOrEmpty(issue))write(issue);},true);
   if(i.Settings.GameKey=="pz"){
    write("Если штатная версия просит дополнительный ввод, можно ввести строку в этой консоли. Не публикуйте пароль.");
    var input=new Thread(()=>{
     try{string line;while((line=Console.ReadLine())!=null&&!game.HasExited){string command=line;lock(inputSync){hostFaults.Run("host.manual-input",()=>{game.StandardInput.WriteLine(command);game.StandardInput.Flush();},true);}}}catch(Exception unexpected){hostFaults.Run("host.console-input",()=>{throw unexpected;},true);}
    });input.IsBackground=true;input.Start();
   }
   DateTime lastBeat=DateTime.MinValue,lastReq=DateTime.MinValue;
   while(!game.HasExited){
    if(DateTime.UtcNow-lastBeat>TimeSpan.FromSeconds(2)){
     lastBeat=DateTime.UtcNow;hostFaults.Run("host.native-tail",drainNative);
     if(stopping&&DateTime.UtcNow>stopDeadline){stopping=false;stopTimedOut=true;DiagnosticReport.Record("fault","host.stop-timeout",i.Settings.GameKey,null);stopDeadline=DateTime.MaxValue;write("Штатная команда не завершила процесс за отведённое время. Принудительный выход не выполняется.");}
     int signals=Interlocked.CompareExchange(ref nativeReady,0,0);sawReady=false;hostFaults.Run("host.readiness",()=>{sawReady=GameReadyEvidence.ConfirmedSignals(i.Settings.GameKey,signals)&&GameReadyEvidence.OwnedListener(i,game);if(sawReady)everReady=true;});
     string why=Interlocked.CompareExchange(ref nativeFailure,null,null);string phase=GameReadyEvidence.Phase(i.Settings.GameKey,signals,sawReady,stopping,why,stopTimedOut);
     string detail=stopping?"Дожидаемся штатного завершения процесса":phase=="Ready"?"Подтверждены событие готовности и UDP игрового процесса":phase=="FailedActive"?(why+" Процесс всё ещё жив. "+(stopTimedOut?"Штатные команды не завершили его за 2 минуты; не завершайте важный мир принудительно.":"Можно запросить штатную остановку.")):stopTimedOut?"Штатная остановка не подтверждена; процесс всё ещё работает.":"Процесс запущен; готовность входа не подтверждена";
     if(!persisted||phase!=prevPhase||state.Detail!=detail){prevPhase=phase;publish(phase,detail);}
    }
    if(File.Exists(i.StopPath)){
     try{
      var request=Safe.Read<StopRequest>(i.StopPath);
      if(request.Nonce==nonce&&request.Utc>lastReq&&request.Utc>DateTime.UtcNow.AddMinutes(-5)&&request.Utc<DateTime.UtcNow.AddSeconds(5)){
       lastReq=request.Utc;
       if(Adapters.AutomaticStopFor(i)){
        stopping=true;stopTimedOut=false;Interlocked.Exchange(ref stopRequested,1);Interlocked.Exchange(ref nativeSaveAck,0);stopDeadline=DateTime.UtcNow.AddMinutes(2);write(Adapters.StopAdvice(i.Settings.GameKey));publish("Stopping","Ожидаем штатную остановку");
        if(i.Settings.GameKey=="valheim"){if(!GenerateConsoleCtrlEvent(0,0))write("Не удалось передать Ctrl+C. Сохраните мир и остановите сервер вручную.");}
        else if(i.Settings.GameKey=="7dtd"){
#if QA_NATIVE
         if(QaBoundary.IsQaRoot(Engine.OwnerRoot(i)))QaSevenTelnet.Stop(i,game,write);else
#endif
         if(!SevenNativeStop.Request(i,game,write))write("Штатное окно 7DTD не подтверждено. Если показано окно Shutdown, подтвердите штатное завершение. Иначе воспользуйтесь native-консолью: saveworld, затем shutdown; не завершайте процесс принудительно.");
        }
        else {lock(inputSync){game.StandardInput.WriteLine("save");game.StandardInput.Flush();Thread.Sleep(2500);if(!game.HasExited){game.StandardInput.WriteLine("quit");game.StandardInput.Flush();}}}
       }
      }
     }catch(Exception e){hostFaults.Run("host.stop-request",()=>{throw e;},true);write("Запрос остановки не обработан. Повторите после проверки.");}
    }
    Thread.Sleep(500);
   }
   game.WaitForExit();hostFaults.Run("host.native-tail",drainNative,true);state.ExitCode=game.ExitCode;if(state.ExitCode!=0)DiagnosticReport.FlushCritical("exit","host.exit",i.Settings.GameKey,null,state.ExitCode);else if(!everReady&&!stopping)DiagnosticReport.FlushCritical("exit","host.exit-before-ready",i.Settings.GameKey,null,state.ExitCode);
   if(i.Settings.GameKey=="7dtd"&&SevenModeRuntime.HasPending(i)){SevenModeRuntime.Restore(i);write("Штатный platform.cfg восстановлен и подтверждён SHA-256.");}
   write("Процесс завершился, код "+state.ExitCode+". Сохранность мира не доказана самим кодом завершения.");
   if(i.Settings.GameKey=="valheim"&&i.Settings.ValheimApplyModifiers&&Interlocked.CompareExchange(ref nativeReady,0,0)!=0&&stopping&&state.ExitCode==0){hostFaults.Run("host.modifier-settings",()=>{i.Settings.ValheimApplyModifiers=false;Safe.Write(i.Config,i.Settings);write("Набор модификаторов больше не будет повторно сбрасываться при следующем запуске.");},true);}
   string protect="";
   if(i.Settings.AutoBackupAfterStop){
    publish("BackingUp","Процесс завершён; создаём и проверяем отдельную резервную копию.");
    bool confirmedStart=GameReadyEvidence.ConfirmedSignals(i.Settings.GameKey,Interlocked.CompareExchange(ref nativeReady,0,0));int saveBits=Interlocked.CompareExchange(ref nativeSaveAck,0,0);bool acknowledged=i.Settings.GameKey=="7dtd"?(saveBits&7)==7:i.Settings.GameKey!="pz"||saveBits!=0;bool graceful=confirmedStart&&acknowledged&&(i.Settings.GameKey!="7dtd"||everReady)&&(stopping||i.Settings.GameKey=="7dtd");if(!hostFaults.Run("backup.after-stop",()=>{protect=PostStop.AfterExit(i,state,graceful,write);},true))protect="Резервная копия не подтверждена; журнал диагностики содержит сектор ошибки.";
   }
   string knownFailure=Interlocked.CompareExchange(ref nativeFailure,null,null);
   if(knownFailure!=null&&!GameReadyEvidence.ConfirmedSignals(i.Settings.GameKey,Interlocked.CompareExchange(ref nativeReady,0,0))){DiagnosticReport.FlushCritical("native-failure",DiagnosticReport.NativeSector(knownFailure),i.Settings.GameKey);write(knownFailure);Update(i,state,"FailedBeforeStart",knownFailure+(String.IsNullOrEmpty(protect)?"":"; "+protect));return 1;}
   Update(i,state,"Stopped","Процесс завершился, код "+state.ExitCode+(String.IsNullOrEmpty(protect)?"":"; "+protect));return state.ExitCode;
  }catch(Exception e){
   DiagnosticReport.FlushCritical("fault","host.launch",i==null||i.Settings==null?null:i.Settings.GameKey,e);
   try{if(i!=null&&i.Settings.GameKey=="7dtd"&&SevenModeRuntime.HasPending(i)&&(!gameStarted||game!=null&&game.HasExited))SevenModeRuntime.Restore(i);}catch(Exception rollback){e=new IOException("Временная конфигурация 7DTD требует восстановления: "+rollback.Message+"; "+e.Message);}
   try{if(wr!=null){lock(sync)wr.WriteLine("Ошибка: "+Safe.Clean(e.Message,i.Settings));}if(i!=null&&state!=null){bool launched=gameStarted;Update(i,state,launched||SevenModeRuntime.HasPending(i)?"Uncertain":"FailedBeforeStart",Safe.Clean(e.Message,i.Settings));}else if(i!=null&&lease!=null)RuntimeBridge.FailPending(i,nonce,e.Message);}
   catch{}
   return 1;
  }finally{try{if(wr!=null)wr.Dispose();}catch{}try{if(game!=null)game.Dispose();}finally{if(lease!=null)lease.Dispose();}}
 }
}
}