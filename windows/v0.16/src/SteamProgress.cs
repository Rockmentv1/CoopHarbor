using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
namespace Rockmen {
public sealed class SteamReceipt {
 public string AppId,Build,Path,Detail;
 public bool Complete;
 public long Size,Download,Staged;
 public static SteamReceipt Check(string install,Game game) {
  var r=new SteamReceipt{AppId=game.AppId,Path=install,Detail="Нет подтверждённого manifest SteamCMD."};
  try {
   string mf=Safe.Sub(install,@"steamapps\appmanifest_"+game.AppId+".acf");
   if(!File.Exists(mf))return r;
   var m=Vdf.FileNode(mf).Get("AppState");
   if(m==null||m.Value("appid")!=game.AppId){r.Detail="AppID не совпадает.";return r;}
   r.Build=m.Value("buildid");long flags;
   if(!Int64.TryParse(m.Value("StateFlags"),out flags)||flags!=4){r.Detail="Steam не в состоянии Fully Installed (StateFlags="+m.Value("StateFlags")+").";return r;}
   long size,download,staged;ulong target,build;
   if(!Int64.TryParse(m.Value("SizeOnDisk"),out size)||size<=0||!CanonicalBuild(r.Build,false,out build)){r.Detail="В manifest нет допустимого размера или номера сборки.";return r;}
   if(!Counter(m,"BytesToDownload","BytesDownloaded",out download)||!Counter(m,"BytesToStage","BytesStaged",out staged)){r.Detail="Остались незавершённые данные загрузки/установки.";return r;}
   string desired=m.Value("TargetBuildID");if(desired!=null&&(!CanonicalBuild(desired,true,out target)||target!=0&&build!=target)){r.Detail="Целевая сборка отличается от установленной.";return r;}
   string exe=Safe.Sub(install,game.Exe);if(!File.Exists(exe)||new FileInfo(exe).Length==0){r.Detail="Не найден исполняемый файл выделенного сервера.";return r;}
   var depots=m.Get("InstalledDepots");
   if(depots==null||depots.Children==null||depots.Children.Count==0){r.Detail="Нет установленных депо.";return r;}
   r.Size=size;r.Staged=staged;r.Download=download;r.Complete=true;r.Detail="Steam: Fully Installed · Build "+r.Build+" · "+SteamMeter.FormatBytes(size);return r;
  }catch(Exception e){r.Detail="Manifest не проверен: "+e.Message;return r;}
 }
 static bool CanonicalBuild(string s,bool zero,out ulong n){n=0;return s!=null&&s.Length<=20&&s.All(c=>c>='0'&&c<='9')&&UInt64.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&(zero||n!=0)&&s==n.ToString(CultureInfo.InvariantCulture);}
 static bool Counter(VdfNode m,string a,string b,out long value){
  value=0;string at=m.Value(a),bt=m.Value(b);
  if(at==null&&bt==null)return true;
  long total,done;if(!Int64.TryParse(at,out total)||!Int64.TryParse(bt,out done)||total<0||done<0||done!=total)return false;
  value=done;return true;
 }
}
public sealed class SteamProgress {
 public string Phase,Raw,Kind;
 public long Current=-1,Total=-1;
 public double Fraction=-1,Rate=-1,Eta=-1;
 public string Describe(){
  string bytes=Current<0||Total<=0?"": " · "+SteamMeter.FormatBytes(Current)+" / "+SteamMeter.FormatBytes(Total);
  string speed=Rate>0?" · "+SteamMeter.FormatBytes((long)Rate)+"/с ("+(Kind=="local-copy"?"проверенная локальная копия":"темп SteamCMD")+")":" · скорость: —";
  string eta=Eta>=0?" · осталось "+TimeSpan.FromSeconds(Math.Min(Eta,35999999)).ToString(@"hh\:mm\:ss"):" · время: —";
  return Phase+(Fraction>=0?" · "+(Fraction*100).ToString("0.0",CultureInfo.CurrentCulture)+"%":"")+bytes+speed+eta;
 }
}
public sealed class SteamMeter {
 sealed class Point{public DateTime T;public long N;}
 readonly List<Point> samples=new List<Point>();string phase="";long total=-1,last=-1;DateTime lastTime;bool boot;
 static readonly Regex app=new Regex(@"Update state \(0x[0-9a-f]+\)\s+([^,]+),\s*progress:\s*([0-9.,]+)\s*\(\s*([0-9,]+)\s*/\s*([0-9,]+)\s*\)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex bootstrap=new Regex(@"(?:Downloading update|Загрузка обновления)\s*\(\s*([0-9,.\s]+)\s+(?:of|из)\s+([0-9,.\s]+)\s*(?:KB|КБ)\)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 public static string FormatBytes(long bytes){
  string[] names={"Б","КиБ","МиБ","ГиБ","ТиБ"};double n=Math.Max(0,bytes);int i=0;while(n>=1024&&i<names.Length-1){n/=1024;i++;}
  return n.ToString(i==0?"0":"0.00",CultureInfo.CurrentCulture)+" "+names[i];
 }
 public static string Normalize(string raw){
  if(String.IsNullOrEmpty(raw))return raw??"";
  // A bootstrapper sometimes decodes its UTF-8 output as CP1251. Restore only a valid round-trip with recognizable Steam words.
  try {if(raw.Contains("Р")&&raw.Contains("С")){var b=Encoding.GetEncoding(1251,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback).GetBytes(raw);var corrected=new UTF8Encoding(false,true).GetString(b);if(corrected.Contains("обновлен")||corrected.Contains("пакета")||corrected.Contains("установк")||corrected.Contains("Очистка")||corrected.Contains("Загрузка")||corrected.Contains("Разархив"))return corrected;}}catch{}
  return raw;
 }
 static long ParseN(string s){long n;return Int64.TryParse(s.Replace(",","").Replace(".","").Replace(" ","").Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out n)?n:-1;}
 SteamProgress Set(string kind,string label,long n,long all,DateTime now,string line,bool isBoot=false){
  if(kind!=phase||all!=total||n<last||now<lastTime){samples.Clear();}
  phase=kind;total=all;last=n;lastTime=now;boot=isBoot;
  var p=new SteamProgress{Kind=kind,Phase=label,Raw=line,Current=n,Total=all};
  if(n<0||all<=0||n>all){samples.Clear();p.Current=-1;p.Total=-1;return p;}
  p.Fraction=(double)n/all;
  if(samples.Count==0||now>samples.Last().T)samples.Add(new Point{T=now,N=n});
  samples.RemoveAll(x=>(now-x.T).TotalSeconds>12);if(samples.Count>24)samples.RemoveRange(0,samples.Count-24);
  if(samples.Count>=3){
   var first=samples[0];double secs=(now-first.T).TotalSeconds;long delta=n-first.N;
   int positives=0;for(int j=1;j<samples.Count;j++)if(samples[j].N>samples[j-1].N)positives++;
   if(secs>=2&&delta>0&&positives>=2){
    p.Rate=delta/secs;
    if(n==all)p.Eta=0;else if(n>0&&p.Rate>0&&samples.Last().N>samples[samples.Count-2].N)p.Eta=(all-n)/p.Rate;
   }
  }
  return p;
 }
 public SteamProgress Begin(DateTime now,bool bootstrapOnly,string raw){return Set(bootstrapOnly?"bootstrap":"connecting",bootstrapOnly?"Подготовка SteamCMD":"Подключение к Steam",-1,-1,now,raw,bootstrapOnly);}
 public SteamProgress Feed(string raw,DateTime now){
  string s=Normalize(raw);var m=app.Match(s);
  if(m.Success){
   string k=m.Groups[1].Value.Trim().ToLowerInvariant(),label="Steam: "+k;
   if(k.Contains("download"))label="Загрузка данных сервера";
   else if(k.Contains("verif")||k.Contains("valid"))label="Проверка данных сервера";
   else if(k.Contains("prealloc"))label="Подготовка места";
   else if(k.Contains("commit")||k.Contains("install")||k.Contains("staging"))label="Установка данных сервера";
   else if(k.Contains("reconfig"))label="Подготовка обновления сервера";
   else if(k=="unknown")label="Ожидание итога Steam";
   return Set("app:"+k,label,ParseN(m.Groups[3].Value),ParseN(m.Groups[4].Value),now,s);
  }
  m=bootstrap.Match(s);
  if(m.Success){long n=ParseN(m.Groups[1].Value),t=ParseN(m.Groups[2].Value);if(n>=0&&t>0&&t<=Int64.MaxValue/1024)return Set("boot-download","Обновление SteamCMD (инструмент)",n*1024,t*1024,now,s,true);}
  string low=s.ToLowerInvariant();
  if(low.Contains("checking for available update")||low.Contains("проверка на наличие обновлений")||low.Contains("verifying installation")||low.Contains("проверка установки"))return Set("boot-check","Проверка SteamCMD",-1,-1,now,s,true);
  if(low.Contains("extracting package")||low.Contains("applying update")||low.Contains("installing update")||low.Contains("разархивирование")||low.Contains("установка обновления")||low.Contains("очистка"))return Set("boot-install","Распаковка и обновление SteamCMD",-1,-1,now,s,true);
  if(low.Contains("update complete, launching")||low.Contains("обновление завершено"))return Set("boot-restart","SteamCMD перезапускается",-1,-1,now,s,true);
  if(low.Contains("download complete")||low.Contains("загрузка выполнена"))return Set("boot-install","SteamCMD скачан, применяется обновление",-1,-1,now,s,true);
  if(low.StartsWith("appid :",StringComparison.Ordinal)||low.StartsWith("appid:",StringComparison.Ordinal))return Set("metadata","Steam: получаем конфигурацию приложения",-1,-1,now,s);if(low.Contains("logging in")||low.Contains("connecting anonymously"))return Set("connecting","Подключение к Steam",-1,-1,now,s);
  if(low.Contains("success! app"))return Set("confirming","Steam сообщил об успехе; проверяем manifest",-1,-1,now,s);
  return null; // Raw lines remain in the console, not invented progress.
 }
}
public sealed class SteamAttempt {
 public int ExitCode;
 public bool Timeout,Restart,AppActivity,Success,Fatal,MissingConfiguration,OtherFatal,TransferActivity,MetadataSeen;
 public bool MetadataBodyLine {get;private set;}
 public string LastError;
 readonly string id;
 readonly Regex missing,header;
 int metadataState,depth,metadataProperties;
 public SteamAttempt(string app){
  id=app;
  missing=new Regex(@"^\s*ERROR!\s+Failed to install app '"+Regex.Escape(id)+@"'\s+\(Missing configuration\)\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  header=new Regex(@"^\s*AppID\s*:\s*"+Regex.Escape(id)+@",\s*change number\s*:\s*([1-9][0-9]*)(?:/[0-9]+)?(?:\s*,.*)?\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 // app_info_print is structured VDF. Do not confuse strings inside it with terminal status.
 // Require the exact requested AppID header, exact root and closed root block, not just exit zero.
 bool ObserveMetadata(string line){
  MetadataBodyLine=false;
  string t=line.Trim();
  if(header.IsMatch(line)){metadataState=1;depth=0;metadataProperties=0;MetadataSeen=false;return true;}
  if(metadataState==1){if(t.Length==0)return true;if(t=="\""+id+"\""){metadataState=2;MetadataBodyLine=true;return true;}metadataState=0;}
  if(metadataState==2){if(t.Length==0)return true;if(t=="{"){metadataState=3;depth=1;MetadataBodyLine=true;return true;}metadataState=0;}
  if(metadataState==3){
   if(t=="{")depth++;
   else if(t=="}"){depth--;if(depth==0){MetadataSeen=metadataProperties>0;metadataState=0;}}
   else if(t.Length!=0&&!t.StartsWith("\"",StringComparison.Ordinal)){metadataState=0;depth=0;MetadataSeen=false;return false;}else if(t.StartsWith("\"",StringComparison.Ordinal)&&t.LastIndexOf('"')>t.IndexOf('"',1))metadataProperties++;
   MetadataBodyLine=true;return true;
  }
  return false;
 }
 public void Observe(string raw){
  string s=SteamMeter.Normalize(raw),low=s.ToLowerInvariant();
  if(ObserveMetadata(s))return;
  if(low.Contains("update complete, launching")||low.Contains("обновление завершено")||low.Contains("restart steamcmd"))Restart=true;
  if(low.Contains("update state (0x")){TransferActivity=true;AppActivity=true;}
  if(low.Contains("success! app")||low.Contains("error! app")||low.Contains("failed to install app"))AppActivity=true;
  if(s.Trim().Equals("Success! App '"+id+"' fully installed.",StringComparison.OrdinalIgnoreCase)||s.Trim().Equals("Success! App '"+id+"' already up to date.",StringComparison.OrdinalIgnoreCase))Success=true;
  if(low.Contains("error! app")||low.Contains("failed to install app")||low.Contains("not enough disk space")||low.Contains("no subscription")||low.Contains("failed to log in")||low.Contains("failed to login")||low.Contains("invalid platform")||low.Contains("disk write failure")||low.Contains("failed to download")||low.TrimStart().StartsWith("error!",StringComparison.Ordinal)||low.TrimStart().StartsWith("error:",StringComparison.Ordinal)){
   Fatal=true;LastError=s;if(missing.IsMatch(s))MissingConfiguration=true;else OtherFatal=true;
  }
 }
 public bool Accepted(SteamReceipt proof,bool requireMetadata=false){return !Timeout&&!Fatal&&Success&&(!requireMetadata||MetadataSeen)&&proof!=null&&proof.AppId==id&&proof.Complete&&(ExitCode==0||Restart);}
 public bool CanRelaunch {get{return !Timeout&&!Fatal&&!AppActivity&&Restart;}}
 public bool CanRecoverConfiguration {get{return !Timeout&&Fatal&&MissingConfiguration&&!OtherFatal&&!TransferActivity&&!Success;}}
}
// One rebootstrap before app activity, one exact configuration retry, and three attempts maximum.
// State is per operation. The same directory, locks and requested mode are retained.
public sealed class SteamInstallFlow {
 public const int Limit=3;
 public bool RefreshMetadata {get;private set;}
 public int Attempts {get;private set;}
 bool relaunched,configurationRetried;
 public SteamInstallFlow(bool freshOrPartial){RefreshMetadata=freshOrPartial;}
 public bool Begin(){if(Attempts>=Limit)return false;Attempts++;return true;}
 public string Recover(SteamAttempt a){
  if(Attempts>=Limit||a==null)return null;
  if(a.CanRecoverConfiguration&&!configurationRetried){configurationRetried=true;RefreshMetadata=true;return "configuration";}
  if(a.CanRelaunch&&!relaunched){relaunched=true;return "restart";}
  return null;
 }
}
public static class SteamRunner {
 // The older bootstrapper may exit before a replacement process runs. Never start a second
 // SteamCMD while any process at this exact tool path exists; if its image can't be read, block.
 public static bool Active(string exe){
  string want=Path.GetFullPath(exe);foreach(var p in Process.GetProcessesByName("steamcmd"))using(p){
   try{if(p.HasExited)continue;if(String.Equals(Path.GetFullPath(p.MainModule.FileName),want,StringComparison.OrdinalIgnoreCase))return true;}
   catch(ArgumentException){}catch(InvalidOperationException){}catch{return true;}
  }return false;
 }
 static bool AwaitQuiescent(string exe,int seconds){
  // Require continuous quiet period to cover a self-relaunch gap; no force kill.
  DateTime until=DateTime.UtcNow.AddSeconds(seconds);DateTime quiet=DateTime.MinValue;
  while(DateTime.UtcNow<until){
   if(Active(exe))quiet=DateTime.MinValue;
   else if(quiet==DateTime.MinValue)quiet=DateTime.UtcNow;
   else if((DateTime.UtcNow-quiet).TotalSeconds>=3)return true;
   Thread.Sleep(250);
  }return false;
 }
 public static SteamAttempt Run(string steam,string[] args,string id,bool toolOnly,Action<Process> started,Action<string> log,Action<SteamProgress> progress){
  var meter=new SteamMeter();var a=new SteamAttempt(id);var sync=new object();
  if(!AwaitQuiescent(steam,12))throw new InvalidOperationException("SteamCMD ещё работает или его состояние неизвестно. Дождитесь окончания; файлы не изменены.");
  try{progress(meter.Begin(DateTime.UtcNow,toolOnly,""));}catch{}
  var si=new ProcessStartInfo{FileName=steam,Arguments=Safe.Args(args),WorkingDirectory=Path.GetDirectoryName(steam),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  var lastLine=DateTime.UtcNow;bool metadataRequested=args.Contains("+app_info_print");var preflight=Stopwatch.StartNew();
  using(var p=new Process{StartInfo=si}){
   Action<string> line=(x)=>{if(x==null)return;lock(sync){string n=SteamMeter.Normalize(x);lastLine=DateTime.UtcNow;bool confirmed=a.MetadataSeen;a.Observe(n);if(a.MetadataBodyLine){if(!confirmed&&a.MetadataSeen)log("SteamCMD: конфигурация выбранного AppID "+id+" подтверждена.");return;}log(n);var pr=meter.Feed(n,lastLine);if(pr!=null)try{progress(pr);}catch{}}};
   p.OutputDataReceived+=(s,e)=>line(e.Data);p.ErrorDataReceived+=(s,e)=>line(e.Data);
   if(!p.Start())throw new InvalidOperationException("SteamCMD не запущен.");
   started(p);p.BeginOutputReadLine();p.BeginErrorReadLine();
   // Only the small bootstrap command is time-limited. Never kill a game download.
   if(toolOnly&&!p.WaitForExit(300000)){a.Timeout=true;return a;}
   if(!toolOnly)while(!p.WaitForExit(500)){if(metadataRequested&&preflight.Elapsed.TotalSeconds>=300){lock(sync){if(!a.AppActivity){a.Timeout=true;return a;}}}} 
   a.ExitCode=p.ExitCode;
   // Descendants may inherit redirected pipes; drain only after SteamCMD itself is quiet.
   if(!AwaitQuiescent(steam,toolOnly?120:180)){a.Timeout=true;return a;}
   Thread.Sleep(500);
   // .NET's final parameterless wait drains output. An unrelated inherited writer cannot hang UI.
   var drain=new Thread(()=>{try{p.WaitForExit();}catch{}}){IsBackground=true};drain.Start();
   if(!drain.Join(6000)){a.Timeout=true;return a;}
  }
  return a;
 }
}
}
