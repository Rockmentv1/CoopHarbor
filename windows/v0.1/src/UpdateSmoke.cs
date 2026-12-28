using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Drawing;

namespace Rockmen {
 // No live endpoint, game process, clipboard, or downloaded executable is used by this fixture.
 internal static class UpdateSmoke {
  static int count;static void Ok(bool v,string label){if(!v)throw new Exception(label);count++;}
  static void Reject(Action a,string label){bool rejected=false;try{a();}catch{rejected=true;}Ok(rejected,label);}
  static void Wait(Func<bool> done){DateTime end=DateTime.UtcNow.AddSeconds(5);while(!done()&&DateTime.UtcNow<end){Application.DoEvents();Thread.Sleep(10);}Ok(done(),"window action timeout");}
  internal static int Run(){
   string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"v0.1","tests","updater-"+Guid.NewGuid().ToString("N").Substring(0,8));
   try{
    Directory.CreateDirectory(root);count=0;string tag="v10.22.1";string name="CoopHarbor-"+tag.Substring(1)+"-windows-x64.exe";byte[] bytes=Encoding.UTF8.GetBytes("synthetic archive; not executable");string sha=UpdateFeed.Hash(bytes);
    byte[] sums=Encoding.UTF8.GetBytes(sha+"  "+name+"\n");
    var dto=new UpdateFeed.ReleaseDto{tag_name=tag,draft=false,prerelease=false,assets=new[]{
      new UpdateFeed.AssetDto{name=name,size=bytes.Length,state="uploaded",digest="sha256:"+sha,browser_download_url=UpdateFeed.Base+tag+"/"+name},
      new UpdateFeed.AssetDto{name="SHA256SUMS",size=sums.Length,state="uploaded",digest="sha256:"+UpdateFeed.Hash(sums),browser_download_url=UpdateFeed.Base+tag+"/SHA256SUMS"}}};
    var ser=new JavaScriptSerializer();Func<UpdateFeed.Offer> parse=()=>UpdateFeed.Parse(ser.Serialize(dto),new Version(0,1,0));
    var o=parse();Ok(o.Tag==tag&&o.Name==name,"stable version");Ok(UpdateFeed.Installed()==new Version(0,1,0),"first public version");var latestTag=dto.tag_name;dto.tag_name="v0.1";Ok(UpdateFeed.Parse(ser.Serialize(dto),new Version(0,16,0))==null,"internal 0.16 never offered downgrade");dto.tag_name=latestTag;Ok(UpdateFeed.Parse(ser.Serialize(dto),o.Version)==null,"no downgrade");
    Ok(UpdateFeed.ParseTag("v0.1")==new Version(0,1,0),"two components");foreach(string t in new[]{"foo","v1.001","v-2.0","v0.17-preview","v1.2/3","v1.2.3.4","v1.2\n"})Reject(()=>UpdateFeed.ParseTag(t),"invalid tag");
    dto.prerelease=true;Reject(()=>parse(),"prerelease");dto.prerelease=false;dto.draft=true;Reject(()=>parse(),"draft");dto.draft=false;
    var before=System.Net.ServicePointManager.SecurityProtocol;
    using(var handler=UpdateFeed.NewHandler()){
     var proto=handler.SslProtocols;
     Ok((proto&System.Security.Authentication.SslProtocols.Tls12)!=0&&(((int)proto)&~(3072|12288))==0,"dedicated TLS1.2 or newer only");
     Ok(!handler.UseCookies&&!handler.UseDefaultCredentials&&!handler.PreAuthenticate&&handler.Credentials==null&&!handler.AllowAutoRedirect,"anonymous client, no auto redirect");
    }
    Ok(before==System.Net.ServicePointManager.SecurityProtocol,"other traffic protocol settings unchanged");
    string old=dto.assets[0].digest;dto.assets[0].digest=null;Reject(()=>parse(),"missing digest");dto.assets[0].digest=old;
    string oldurl=dto.assets[0].browser_download_url;dto.assets[0].browser_download_url="https://example.invalid/file";Reject(()=>parse(),"wrong release URL");dto.assets[0].browser_download_url=oldurl;
    var assets=dto.assets;string canonical=assets[0].name;assets[0].name="CoopHarbor-Setup-"+tag+".exe";Reject(()=>parse(),"legacy naming not offered");assets[0].name="CoopHarbor-"+tag.Substring(1)+"-linux-x64.tar.gz";Reject(()=>parse(),"wrong platform not offered");assets[0].name=canonical;dto.assets=new[]{assets[0],assets[0],assets[1]};Reject(()=>parse(),"duplicate");dto.assets=new[]{assets[0]};Reject(()=>parse(),"missing manifest");dto.assets=assets;
    Ok(UpdateFeed.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com/download")),"github storage");
    foreach(string u in new[]{"http://release-assets.githubusercontent.com/a","https://valid.example.org/a","https://release-assets.githubusercontent.com:8080/a","https://name@objects.githubusercontent.com/a"})Ok(!UpdateFeed.AllowedRedirect(new Uri(u)),"redirect fail closed");
    byte[] bad=(byte[])sums.Clone();bad[0]=(byte)'Z';Reject(()=>UpdateFeed.VerifyManifest(o,bad),"bad manifest digest");
    var duplicate=(byte[])sums.Concat(sums).ToArray();var o2=parse();o2.SumsHash=UpdateFeed.Hash(duplicate);o2.SumsSize=duplicate.Length;Reject(()=>UpdateFeed.VerifyManifest(o2,duplicate),"duplicate manifest entry");
    byte[] wrong=Encoding.UTF8.GetBytes(new string('0',64)+"  "+name+"\n");o2.SumsHash=UpdateFeed.Hash(wrong);o2.SumsSize=wrong.Length;Reject(()=>UpdateFeed.VerifyManifest(o2,wrong),"digest disagreement");
    string oldApp=Path.Combine(root,"old-app.fixture"),world=Path.Combine(root,"world.fixture");File.WriteAllText(oldApp,"working");File.WriteAllText(world,"unchanged");
    string cache=Path.Combine(root,"stage");
    Func<byte[],Action<Uri,Stream,int,int,CancellationToken>> fetch=b=>(u,s,cap,n,t)=>{byte[] body=u.AbsolutePath.EndsWith("/SHA256SUMS",StringComparison.Ordinal)?sums:b;using(var m=new MemoryStream(body))UpdateFeed.Copy(m,s,cap,n,t);};
    Reject(()=>UpdateFeed.Stage(o,cache,fetch(bytes.Take(3).ToArray()),CancellationToken.None),"truncated download");
    Reject(()=>UpdateFeed.Stage(o,cache,fetch(Enumerable.Repeat((byte)2,bytes.Length).ToArray()),CancellationToken.None),"corrupt installer");
    Ok(Directory.GetFiles(cache,"*.part",SearchOption.AllDirectories).Length==0,"no incomplete cache");
    Reject(()=>UpdateFeed.Stage(o,cache,fetch(bytes),new CancellationToken(true)),"cancelled download");
    // Fail during body reception and at the atomic rename; never overwrite another writer.
    var killed=new CancellationTokenSource();
    try{Reject(()=>UpdateFeed.Stage(o,cache,(u,outStream,cap,n,t)=>{
      if(u.AbsolutePath.EndsWith("/SHA256SUMS",StringComparison.Ordinal)){fetch(bytes)(u,outStream,cap,n,t);return;}
      outStream.WriteByte(0);killed.Cancel();t.ThrowIfCancellationRequested();
    },killed.Token),"cancel mid-transfer");}finally{killed.Dispose();}
    string race=Path.Combine(root,"race"),raced=Path.Combine(race,o.Tag,o.Name);
    Reject(()=>UpdateFeed.Stage(o,race,(u,outStream,cap,n,t)=>{
     fetch(bytes)(u,outStream,cap,n,t);
     if(!u.AbsolutePath.EndsWith("/SHA256SUMS",StringComparison.Ordinal))File.WriteAllText(raced,"other-writer");
    },CancellationToken.None),"final commit collision");
    Ok(File.ReadAllText(raced)=="other-writer"&&Directory.GetFiles(race,"*.part",SearchOption.AllDirectories).Length==0,"race winner only");
    Ok(Directory.GetFiles(cache,"*.part",SearchOption.AllDirectories).Length==0,"no incomplete file after cancel mid-transfer");
    string p=UpdateFeed.Stage(o,cache,fetch(bytes),CancellationToken.None);
    using(var f=UpdateFeed.OpenVerified(p,o))Ok(f.Length==bytes.Length,"verified staged");
    Ok(UpdateFeed.Stage(o,cache,fetch(bytes),CancellationToken.None)==p,"reuse verified cache");
    File.WriteAllText(p,"foreign");Reject(()=>UpdateFeed.Stage(o,cache,fetch(bytes),CancellationToken.None),"existing foreign file");
    Ok(File.ReadAllText(p)=="foreign","no clobber foreign");Reject(()=>UpdateFeed.OpenVerified(p,o),"tamper before launch");
    Ok(File.ReadAllText(oldApp)=="working"&&File.ReadAllText(world)=="unchanged","original app/world untouched");
    UpdateHandoffSmoke.Run(root,Ok,Reject);
    int look=0,loads=0,opens=0;
    using(var w=new UpdateWindow(t=>{look++;return o;},(r,t)=>{loads++;return "test-only";},(path,r)=>{if(path=="test-only")opens++;},false)){
     w.ShowInTaskbar=false;w.StartPosition=FormStartPosition.Manual;w.Location=new Point(-16000,-16000);w.Show();Wait(()=>w.Phase==1&&w.action.Enabled);
     Ok(look==1&&loads==0&&opens==0,"check does not install");w.action.PerformClick();Wait(()=>w.Phase==2&&w.action.Enabled);Ok(loads==1&&opens==0,"manual download");
     w.action.PerformClick();Wait(()=>w.Phase==3);Ok(opens==1,"manual launcher gate (test sink)");w.Close();
    }
    using(var w=new UpdateWindow(t=>o,(r,t)=>"test-only",(path,r)=>{throw new IOException("fixture process start fault");},false)){
     w.ShowInTaskbar=false;w.StartPosition=FormStartPosition.Manual;w.Location=new Point(-16000,-16000);w.Show();Wait(()=>w.Phase==1&&w.action.Enabled);
     w.action.PerformClick();Wait(()=>w.Phase==2&&w.action.Enabled);w.action.PerformClick();Wait(()=>w.Phase==0&&w.action.Enabled);
     Ok(File.ReadAllText(oldApp)=="working"&&File.ReadAllText(world)=="unchanged","failed launch contained");w.Close();
    }
    using(var w=new UpdateWindow(t=>{throw new UpdateFeed.Absent();},(r,t)=>{throw new Exception();},(p2,r)=>{},false)){
     w.ShowInTaskbar=false;w.StartPosition=FormStartPosition.Manual;w.Location=new Point(-16000,-16000);w.Show();Wait(()=>w.action.Enabled&&w.state.Text.StartsWith("Публичный"));Ok(w.Phase==0,"404 not installed");w.Close();
    }
    File.WriteAllText(Path.Combine(root,"result.txt"),"PASS "+count+" assertions. Exact GUI shown offscreen; network and process launch replaced with test data. No live GitHub release or update installed.",new UTF8Encoding(false));return 0;
   }catch(Exception e){try{File.WriteAllText(Path.Combine(root,"result.txt"),"FAIL "+count+" "+e.GetType().Name+" "+e.Message);}catch{}return 1;}
  }
 }
}