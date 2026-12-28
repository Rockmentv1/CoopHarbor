using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;

namespace CoopHarbor.CrossPlatform;

record PlatformInfo(string Os,string Architecture,string ProcessArchitecture,string Runtime,string Role) {
 public static PlatformInfo Current() {
  string os=OperatingSystem.IsLinux()?"linux":OperatingSystem.IsWindows()?"windows":OperatingSystem.IsMacOS()?"macos":"other";
  string arch=RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),proc=RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
  string role=os=="linux"&&arch=="x64"&&proc=="x64"?"linux-x64-planner":"controller-only";
  return new(os,arch,proc,RuntimeInformation.FrameworkDescription,role);
 }
}
record GameSpec(string Id,string Name,int AppId,int Port,int PortCount,string NativeEntry,string Note,string Official);
record PlanInput(string Game,string World,string Root,int? Port=null,string? Name=null,string? Target=null);
record LaunchPlan(string Game,string Target,string Role,string Status,bool CanExecute,string Reason,int AppId,string InstallRoot,string DataRoot,int Port,string[] InstallArguments,string[] NativeArguments,string[] RequiredFiles,string[] Network,string[] Notes);
static class Planner {
 public static readonly GameSpec[] Games=[
  new("valheim","Valheim",896660,2456,2,"valheim_server.x86_64","Linux native adapter; publisher documents start_server.sh.","https://www.valheimgame.com/support/a-guide-to-dedicated-servers/"),
  new("7dtd","7 Days to Die",294420,26900,4,"startserver.sh","Linux script plan is provisional until exact depot layout and native config are verified.","https://support.7daystodie.com/hc/en-us/articles/48451426400916-Opening-Ports-in-Firewall"),
  new("pz","Project Zomboid",380870,16261,2,"start-server.sh","Linux script plan is provisional until the exact dedicated-server branch and installed launcher are verified.","https://steamcommunity.com/app/108600/discussions/"),
  new("asa","ARK: Survival Ascended",2430930,7777,2,"","Windows dedicated-server adapter only in existing Windows edition. Linux Wine/Proton not proven here.","https://store.steampowered.com/eula/2430930_eula_0")
 ];
 static string Id(string x,string field) {
  if(string.IsNullOrEmpty(x)||!Regex.IsMatch(x,@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,39}\z")||Regex.IsMatch(x,@"\A(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\z",RegexOptions.IgnoreCase))throw new ArgumentException(field+" must be 1–40 safe Latin letters, digits, _ or -.");
  return x;
 }
 static string LinuxRoot(string x) {
  // Deliberately lexical only. We do not touch the target drive or assume the path exists.
  if(string.IsNullOrWhiteSpace(x)||x.Length>220||!x.StartsWith("/",StringComparison.Ordinal)||x.Any(c=>char.IsControl(c))||x.Contains('\\')||x.Contains('\0'))throw new ArgumentException("Use an absolute Linux data directory, e.g. /srv/coopharbor.");
  var a=x.TrimEnd('/').Split('/');
  if(a.Length<3||a.Skip(1).Any(s=>!Regex.IsMatch(s,@"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,60}\z")||s=="."||s==".."))throw new ArgumentException("Use a dedicated non-root directory without '.', '..', repeated slash, or shell-special characters.");
  string clean="/"+string.Join("/",a.Skip(1));
  foreach(var forbidden in new[]{"/etc","/proc","/sys","/dev","/boot","/usr","/bin","/sbin","/lib","/lib64","/run"})if(clean==forbidden||clean.StartsWith(forbidden+"/",StringComparison.Ordinal))throw new ArgumentException("Choose a dedicated data directory, not a system directory.");
  return clean;
 }
 public static LaunchPlan Create(PlanInput input,PlatformInfo actual) {
  ArgumentNullException.ThrowIfNull(input);
  var g=Games.SingleOrDefault(x=>x.Id==input.Game)??throw new ArgumentException("Unknown game key.");
  string target=input.Target??(actual.Os=="linux"&&actual.Role=="linux-x64-planner"?"linux-x64":"controller");
  if(target is not ("linux-x64" or "linux-arm64" or "osx-x64" or "osx-arm64" or "windows-x64" or "controller"))throw new ArgumentException("Unknown target.");
  string world=Id(input.World,"World"),name=input.Name??world;
  if(string.IsNullOrWhiteSpace(name)||name.Length>64||name.Any(c=>char.IsControl(c))||name.IndexOfAny(['"','\'','\\','&','?','='])>=0)throw new ArgumentException("Server name has unsafe characters.");
  int port=input.Port??g.Port;
  if(port<1024||port>65535-g.PortCount+1)throw new ArgumentException("Port range is invalid.");
  string reason=target!="linux-x64"?"This target is a controller, not a verified native game host. Use a remote Linux x64 server through an SSH loopback tunnel.":g.Id=="asa"?"No verified native Linux ASA adapter; use the existing Windows x64 CoopHarbor or wait for separately tested compatibility support.":"Plan only: native package/config, build compatibility, readiness, shutdown, backup and permissions must be tested before launch.";
  if(target!="linux-x64"||g.Id=="asa")return new(g.Name,target,actual.Role,"blocked",false,reason,g.AppId,"","",port,[],[],[],[],[g.Note,g.Official]);
  string root=LinuxRoot(input.Root),install=root+"/instances/"+world+"/server",data=root+"/instances/"+world+"/data";
  if(install.Length>240||data.Length>240)throw new ArgumentException("Planned path too long.");
  string[] steam=["steamcmd","+force_install_dir",install,"+login","anonymous","+app_update",g.AppId.ToString(),"+quit"];
  string[] cmd=g.Id switch {
   "valheim"=>["./valheim_server.x86_64","-nographics","-batchmode","-name",name,"-port",port.ToString(),"-world",world,"-password","<SECRET_REQUIRED_NOT_STORED>","-savedir",data,"-public","0","-logFile","-"],
   "7dtd"=>["./startserver.sh","-configfile="+data+"/serverconfig.coopharbor.xml"],
   "pz"=>["./start-server.sh","-servername",world,"-cachedir="+data],
   _=>throw new InvalidOperationException()
  };
  string[] files=g.Id switch {
   "valheim"=>[install+"/valheim_server.x86_64",install+"/linux64"],
   "7dtd"=>[install+"/startserver.sh",install+"/7DaysToDieServer.x86_64",install+"/serverconfig.xml",data+"/serverconfig.coopharbor.xml"],
   _=>[install+"/start-server.sh",data+"/Server/"+world+".ini"]
  };
  string[] network=g.Id=="7dtd"?[$"TCP {port}",$"UDP {port}–{port+3}"]:[$"UDP {port}–{port+1}"];
  string[] details=g.Id switch{
   "valheim"=>["Set SteamAppId and LD_LIBRARY_PATH exactly as the installed publisher start_server.sh; do not overwrite vendor script.","Stop uses graceful Ctrl+C per publisher guide. No game process is started by this prototype."],
   "7dtd"=>["Generate private configuration only from matching native template: ServerVisibility=0; password; data and save folders; keep EOS/EAC standard.","Do not overwrite existing worlds or native config. No launch or config-write implemented."],
   _=>["Require exact PZ version/branch; use Public=false and player password from profile; preserve native .ini and SandboxVars.","Do not convert B41/B42 or use mods before full compatibility validation."]
  };
  return new(g.Name,target,actual.Role,actual.Role=="linux-x64-planner"?"dry-plan":"simulated-remote-plan",false,reason,g.AppId,install,data,port,steam,cmd,files,network,[g.Note,g.Official,..details,"No command, download, firewall change or filesystem write is performed."]);
 }
}
record ProbeResult(int ExitCode,string Output,string Error);
static class SafeProcess {
 // The only executable action in this first slice is a self-probe using the current managed host.
 // It cannot launch user supplied programs, strings through a shell, or existing game processes.
 public static async Task<ProbeResult> Probe(string literal,CancellationToken cancel) {
  string proc=Environment.ProcessPath??throw new InvalidOperationException("No process path");
  string entry=Assembly.GetEntryAssembly()!.Location;
  var psi=new ProcessStartInfo(proc){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=AppContext.BaseDirectory};
  if(Path.GetFileNameWithoutExtension(proc).Equals("dotnet",StringComparison.OrdinalIgnoreCase))psi.ArgumentList.Add(entry);
  psi.ArgumentList.Add("__probe-child");psi.ArgumentList.Add(literal);
  using var p=new Process{StartInfo=psi};
  if(!p.Start())throw new InvalidOperationException("Own probe failed to launch.");
  p.StandardInput.Close();
  using var timer=CancellationTokenSource.CreateLinkedTokenSource(cancel);timer.CancelAfter(TimeSpan.FromSeconds(10));
  async Task<string> Drain(StreamReader r){
   var b=new StringBuilder();var chunk=new char[512];int got;
   while((got=await r.ReadAsync(chunk.AsMemory(),timer.Token))>0){if(b.Length+got>8192)throw new IOException("Own probe output exceeded limit.");b.Append(chunk,0,got);}
   return b.ToString();
  }
  var stdout=Drain(p.StandardOutput);var stderr=Drain(p.StandardError);
  try{await Task.WhenAll(p.WaitForExitAsync(timer.Token),stdout,stderr);return new(p.ExitCode,stdout.Result,stderr.Result);}
  catch{try{if(!p.HasExited)p.Kill(entireProcessTree:true);}catch{}throw;}
 }
}
static class Program {
 static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){WriteIndented=true};static readonly DiagnosticBuffer Diagnostics=new();
 static void Print(object value)=>Console.WriteLine(JsonSerializer.Serialize(value,Json));
 static int Port(string p)=>int.TryParse(p,out int n)&&n>=1024&&n<=65535?n:throw new ArgumentException("Invalid control port");
 static bool ValidHost(string h)=>h is "localhost" or "127.0.0.1";
 static async Task<int> Serve(int port,CancellationToken ct) {
  Diagnostics.Add("started","service");var builder=WebApplication.CreateSlimBuilder([]);builder.Logging.ClearProviders();
  builder.WebHost.UseUrls("http://127.0.0.1:"+port);
  var app=builder.Build();
  app.Use(async (ctx,next)=>{
   ctx.Response.Headers.CacheControl="no-store";
   ctx.Response.Headers["X-Content-Type-Options"]="nosniff";
   ctx.Response.Headers["X-Frame-Options"]="DENY";
   ctx.Response.Headers["Referrer-Policy"]="no-referrer";
   ctx.Response.Headers["Content-Security-Policy"]="default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
   if(!ValidHost(ctx.Request.Host.Host)||ctx.Connection.RemoteIpAddress==null||!IPAddress.IsLoopback(ctx.Connection.RemoteIpAddress)){
    Diagnostics.Add("request_rejected","service");ctx.Response.StatusCode=403;return;
   }
   if(ctx.Request.Headers.TryGetValue("Origin",out var origin)&&!String.Equals(origin,"http://127.0.0.1:"+port,StringComparison.Ordinal)&&!String.Equals(origin,"http://localhost:"+port,StringComparison.Ordinal)){
    Diagnostics.Add("request_rejected","service");ctx.Response.StatusCode=403;return;
   }
   await next();
  });
  app.MapGet("/",()=>Results.Content(WebUi.Html,"text/html; charset=utf-8"));
  app.MapGet("/app.js",()=>Results.Content(WebUi.Js,"text/javascript; charset=utf-8"));
  app.MapGet("/app.css",()=>Results.Content(WebUi.Css,"text/css; charset=utf-8"));
  app.MapGet("/api/status",()=>{Diagnostics.Add("request_ok","status");return Results.Json(new{version="0.1.2-cp",platform=PlatformInfo.Current(),mode="read-only-planner",canExecute=false,games=Planner.Games},Json);});app.MapPost("/api/update-check",(Func<HttpContext,Task<IResult>>)(async ctx=>Results.Json(await PreviewUpdates.Check(ctx.RequestAborted),Json)));app.MapGet("/api/diagnostics",()=>{Diagnostics.Add("request_ok","diagnostics");return Results.File(JsonSerializer.SerializeToUtf8Bytes(Diagnostics.Snapshot(),Json),"application/json","coopharbor-diagnostic.json");});
  app.MapPost("/api/plan",async (HttpContext ctx)=>{
   if(ctx.Request.ContentLength is >4096){Diagnostics.Add("invalid_request","planner");return Results.BadRequest(new{error="Plan request too large"});}
   var feature=ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
   if(feature is not null&&!feature.IsReadOnly)feature.MaxRequestBodySize=4096;
   try{var input=await ctx.Request.ReadFromJsonAsync<PlanInput>(cancellationToken:ctx.RequestAborted);if(input is null){Diagnostics.Add("invalid_request","planner");return Results.BadRequest(new{error="Missing plan"});}var plan=Planner.Create(input,PlatformInfo.Current());Diagnostics.Add(plan.Status=="blocked"?"unsupported_target":"request_ok","planner");return Results.Json(plan,Json);}
   catch(ArgumentException e){Diagnostics.Add("invalid_request","planner");return Results.BadRequest(new{error=e.Message});}
   catch(JsonException){Diagnostics.Add("invalid_request","planner");return Results.BadRequest(new{error="Invalid plan data"}); }
   catch(BadHttpRequestException){Diagnostics.Add("invalid_request","planner");return Results.BadRequest(new{error="Invalid plan request"});}catch{Diagnostics.Add("internal_error","planner");return Results.Problem("Plan failed without recording request data.");}
  });
  Console.WriteLine("Read-only local planner: http://127.0.0.1:"+port+"/");await app.RunAsync(ct);return 0;
 }
 static async Task<int> SelfTest(){
  int count=0;void Must(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);count++;Console.WriteLine("PASS "+msg);}
  var linux=new PlatformInfo("linux","x64","x64","fixture","linux-x64-planner");
  foreach(var g in Planner.Games){
   var p=Planner.Create(new(g.Id,"DemoWorld","/srv/coopharbor",null,"Friends","linux-x64"),linux);
   Must(!p.CanExecute,"no actual game execution "+g.Id);
   if(g.Id=="asa"){Must(p.Status=="blocked"&&p.NativeArguments.Length==0,"ASA Linux fail closed");continue;}
   Must(p.Status=="dry-plan"&&p.AppId==g.AppId&&p.NativeArguments.Length>0&&p.InstallArguments.Contains(g.AppId.ToString()),"exact adapter plan "+g.Id);
   Must(!p.NativeArguments.Contains("123456"),"no hardcoded or shown password "+g.Id);
  }
  foreach(var t in new[]{"linux-arm64","osx-arm64","osx-x64","windows-x64","controller"}){var p=Planner.Create(new("valheim","Demo","/srv/coopharbor",null,null,t),linux);Must(p.Status=="blocked"&&!p.CanExecute&&p.InstallArguments.Length==0,"controller only "+t);}
  foreach(var bad in new[]{"/","/srv/../etc","/srv//abc","/etc/test","/usr/test","/srv/foo;rm","C:\\bad"}){bool rejected=false;try{Planner.Create(new("valheim","Demo",bad,null,null,"linux-x64"),linux);}catch(ArgumentException){rejected=true;}Must(rejected,"unsafe Linux root rejected");}
  foreach(var bad in new[]{"..","A;B","CON","X\nY","a/b"}){bool rejected=false;try{Planner.Create(new("valheim",bad,"/srv/coopharbor",null,null,"linux-x64"),linux);}catch(ArgumentException){rejected=true;}Must(rejected,"invalid profile id rejected");}
  bool badPort=false;try{Planner.Create(new("7dtd","Demo","/srv/coopharbor",65534,null,"linux-x64"),linux);}catch(ArgumentException){badPort=true;}Must(badPort,"port range overflow rejected");
  var literal="argument with spaces ; $(not executed)";
  var probe=await SafeProcess.Probe(literal,CancellationToken.None);Must(probe.ExitCode==0&&probe.Output.TrimEnd('\r','\n')==literal&&probe.Error=="","real local child process; exact literal argument passed without shell");
  Must(!ValidHost("external.example")&&ValidHost("localhost")&&ValidHost("127.0.0.1"),"loopback host allowlist");var buf=new DiagnosticBuffer(3);for(int n=0;n<10;n++)buf.Add("request_ok","planner");buf.Add("token-secret /home/private 192.0.2.11","planner");buf.Add("probe_failed","password-123456");var report=buf.Snapshot();Must(report.Events.Length==3&&report.Events[0].Sequence==8&&report.Events[2].Sequence==10,"diagnostic ring bounded");var serialized=JsonSerializer.Serialize(report);Must(!serialized.Contains("token-secret")&&!serialized.Contains("/home/private")&&!serialized.Contains("192.0.2.11")&&!serialized.Contains("password-123456"),"diagnostics rejects raw secrets paths IP and arbitrary fields");Must(report.Events.All(e=>e.Code=="request_ok"&&e.Component=="planner"),"diagnostics uses categorical events only");
  await PreviewUpdates.Test(Must);Console.WriteLine($"TOTAL {count} PASS; no games, downloads, game credentials, or live worlds touched.");return 0;
 }
 public static async Task<int> Main(string[] args){
  try{
   if(args.Length==2&&args[0]=="__probe-child"){Console.WriteLine(args[1]);return 0;}
   if(args.Length==0||args[0]=="diagnose"){Print(new{version="0.1.2-cp",platform=PlatformInfo.Current(),games=Planner.Games,canExecute=false});return 0;}
   if(args.Length==1&&args[0]=="self-test")return await SelfTest();if(args.Length==1&&args[0]=="check-update"){Print(await PreviewUpdates.Check(CancellationToken.None));return 0;}
   if(args.Length==2&&args[0]=="serve")return await Serve(Port(args[1]),CancellationToken.None);
   if(args.Length==1&&args[0]=="diagnostics"){Diagnostics.Add("started","cli");Print(Diagnostics.Snapshot());return 0;}if(args.Length==2&&(args[0]=="remote-status"||args[0]=="diagnostics")){
    using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false};
    using var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(5)};
    var raw=await client.GetStringAsync("http://127.0.0.1:"+Port(args[1])+(args[0]=="diagnostics"?"/api/diagnostics":"/api/status"));
    using var document=JsonDocument.Parse(raw);
    if(!document.RootElement.TryGetProperty("mode",out var mode)||mode.GetString()!="read-only-planner")throw new IOException("Unexpected remote service response.");
    Console.WriteLine(raw);return 0;
   }
   if(args.Length>=4&&args.Length<=6&&args[0]=="plan"){
    string? target=args.Length>=5?args[4]:null;int? port=args.Length==6?Port(args[5]):null;
    Print(Planner.Create(new(args[1],args[2],args[3],port,null,target),PlatformInfo.Current()));return 0;
   }
   Console.Error.WriteLine("Usage: diagnose | self-test | serve PORT | remote-status PORT | diagnostics [PORT] | check-update | plan GAME WORLD /srv/coopharbor [TARGET] [PORT]");return 2;
  }catch(Exception e){Console.Error.WriteLine("ERROR: "+e.Message);return 1;}
 }
}
