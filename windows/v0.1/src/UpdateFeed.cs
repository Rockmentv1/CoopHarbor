using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Rockmen {
 // Manual, anonymous feed. No arbitrary feed/asset URLs, cookies, credentials, or game data.
 internal static class UpdateFeed {
  internal const string Api="https://api.github.com/repos/Rockmentv1/CoopHarbor/releases/latest";
  internal const string Base="https://github.com/Rockmentv1/CoopHarbor/releases/download/";
  internal const int MaxInstaller=128*1024*1024, MaxManifest=128*1024, MaxJson=512*1024;
  internal const string ManifestName="SHA256SUMS";
  internal sealed class ReleaseDto {
   public string tag_name {get;set;} public bool? draft {get;set;} public bool? prerelease {get;set;}
   public AssetDto[] assets {get;set;}
  }
  internal sealed class AssetDto {
   public string name {get;set;} public string state {get;set;} public string digest {get;set;}
   public string browser_download_url {get;set;} public long size {get;set;}
  }
  internal sealed class Offer {
   internal string Tag,Name,Hash,SumsHash; internal int Size,SumsSize; internal Version Version;
   internal Uri Asset(string name){return new Uri(Base+Tag+"/"+name);}
  }
  internal static void Require(bool good,string message){if(!good)throw new InvalidDataException(message);}
  static readonly Regex TagSyntax=new Regex(@"^v(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})(?:\.(0|[1-9][0-9]{0,5}))?\z",RegexOptions.CultureInvariant);
  internal static Version ParseTag(string tag){var m=TagSyntax.Match(tag??"");Require(m.Success,"Тег должен обозначать стабильную версию Windows.");return new Version(Int32.Parse(m.Groups[1].Value),Int32.Parse(m.Groups[2].Value),m.Groups[3].Success?Int32.Parse(m.Groups[3].Value):0);}
  internal static Version Installed(){Version v=typeof(UpdateFeed).Assembly.GetName().Version;return new Version(v.Major,v.Minor,Math.Max(0,v.Build));}
  static string HashString(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
  internal static string Hash(Stream s){using(var h=SHA256.Create())return HashString(h.ComputeHash(s));}
  internal static string Hash(byte[] b){using(var s=new MemoryStream(b,false))return Hash(s);}
  internal static Offer Parse(string json, Version installed){
   var dto=new JavaScriptSerializer{MaxJsonLength=MaxJson,RecursionLimit=30}.Deserialize<ReleaseDto>(json);
   Require(dto!=null&&dto.draft==false&&dto.prerelease==false,"Нет стабильного релиза для Windows.");
   Version v=ParseTag(dto.tag_name);if(v<=installed)return null;
   string n="CoopHarbor-"+dto.tag_name.Substring(1)+"-windows-x64.exe";Require(dto.assets!=null&&dto.assets.Length<=250,"Неверный список файлов релиза.");
   var a=Exact(dto,n,MaxInstaller);var sums=Exact(dto,ManifestName,MaxManifest);
   return new Offer{Tag=dto.tag_name,Name=n,Hash=a.digest.Substring(7).ToLowerInvariant(),Size=(int)a.size,SumsHash=sums.digest.Substring(7).ToLowerInvariant(),SumsSize=(int)sums.size,Version=v};
  }
  static AssetDto Exact(ReleaseDto r,string n,int max){
   var a=r.assets.Where(x=>x!=null&&String.Equals(x.name,n,StringComparison.OrdinalIgnoreCase)).ToArray();
   Require(a.Length==1&&a[0].name==n&&a[0].state=="uploaded","В релизе отсутствует однозначный проверенный файл: "+n);
   var x0=a[0];Require(x0.browser_download_url==Base+r.tag_name+"/"+n,"Адрес файла не принадлежит ожидаемому релизу.");
   Require(x0.size>0&&x0.size<=max&&Regex.IsMatch(x0.digest??"",@"^sha256:[a-fA-F0-9]{64}\z"),"Нет обязательного SHA-256 или размер неверен.");return x0;
  }
  internal static bool AllowedRedirect(Uri u){
   if(u==null||!u.IsAbsoluteUri||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!=""||u.Fragment!="")return false;
   return u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com"||u.Host=="github-releases.githubusercontent.com";
  }
  internal sealed class Absent:Exception{}
  // Dedicated transport: .NET Framework executables compiled by the legacy compiler
  // otherwise offer TLS 1.0 by default. Never change ServicePointManager for game traffic.
  internal static System.Net.Http.HttpClientHandler NewHandler(){
   var h=new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,PreAuthenticate=false};
   try{
    // Allow TLS 1.3 when supported by this Framework/OS; otherwise keep TLS 1.2 only.
    try{h.SslProtocols=System.Security.Authentication.SslProtocols.Tls12|(System.Security.Authentication.SslProtocols)12288;}
    catch(ArgumentException){h.SslProtocols=System.Security.Authentication.SslProtocols.Tls12;}
    catch(NotSupportedException){h.SslProtocols=System.Security.Authentication.SslProtocols.Tls12;}
    return h;
   }catch{h.Dispose();throw;}
  }
  internal static void Get(Uri src,bool metadata,Stream output,int cap,int expected,CancellationToken cancel){
   Uri uri=src;
   using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel))
   using(var client=new System.Net.Http.HttpClient(NewHandler())){
    deadline.CancelAfter(TimeSpan.FromSeconds(metadata?30:300));client.Timeout=System.Threading.Timeout.InfiniteTimeSpan;
    for(int jump=0;jump<5;jump++){
     var ct=deadline.Token;ct.ThrowIfCancellationRequested();
     using(var q=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get,uri)){
      q.Headers.UserAgent.ParseAdd("CoopHarbor-Update-Check");q.Headers.Accept.ParseAdd(metadata?"application/vnd.github+json":"application/octet-stream");
      System.Net.Http.HttpResponseMessage response;
      try{response=client.SendAsync(q,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,ct).GetAwaiter().GetResult();}
      catch(System.Net.Http.HttpRequestException e){throw new WebException("GitHub HTTPS request failed.",e);}
      using(response){
       int code=(int)response.StatusCode;if(metadata&&code==404)throw new Absent();
       if(code==301||code==302||code==303||code==307||code==308){Uri next=null;var loc=response.Headers.Location;
        Require(!metadata&&loc!=null&&Uri.TryCreate(uri,loc,out next)&&AllowedRedirect(next),"Unexpected redirect.");uri=next;continue;}
       Require(code==200,"GitHub did not return the file.");long len=response.Content.Headers.ContentLength??-1;
       Require(len<=cap&&(expected<0||len<0||len==expected),"Unexpected response length.");
       using(Stream input=response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())using(ct.Register(input.Dispose)){
        if(input.CanTimeout)input.ReadTimeout=20000;Copy(input,output,cap,expected,ct);
       }return;
      }
     }
    }
   }throw new InvalidDataException("Too many redirects.");
  }
  internal static void Copy(Stream input,Stream output,int cap,int expected,CancellationToken cancel){
   byte[] b=new byte[65536];int n;long written=0;
   while(true){cancel.ThrowIfCancellationRequested();n=input.Read(b,0,b.Length);if(n==0)break;written+=n;Require(written<=cap&&(expected<0||written<=expected),"Превышен размер файла.");output.Write(b,0,n);}
   Require(written>0&&(expected<0||written==expected),"Файл получен не полностью.");
  }
  internal static Offer Check(CancellationToken c){using(var m=new MemoryStream()){Get(new Uri(Api),true,m,MaxJson,-1,c);return Parse(new UTF8Encoding(false,true).GetString(m.ToArray()),Installed());}}
  internal static void VerifyManifest(Offer o,byte[] content){
   Require(content.Length==o.SumsSize&&Hash(content)==o.SumsHash,"Повреждён список контрольных сумм.");
   string[] lines=new UTF8Encoding(false,true).GetString(content).TrimStart('\uFEFF').Split('\n');int matches=0;
   foreach(string s in lines){var m=Regex.Match(s.TrimEnd('\r'),@"^([a-fA-F0-9]{64}) [ *](.+)\z");if(m.Success&&String.Equals(m.Groups[2].Value,o.Name,StringComparison.OrdinalIgnoreCase)){
     Require(m.Groups[2].Value==o.Name&&m.Groups[1].Value.ToLowerInvariant()==o.Hash,"Контрольная сумма установщика расходится.");matches++;
   }}
   Require(matches==1,"В списке должна быть одна контрольная сумма установщика.");
  }
  internal static void NoLinks(string path){
   var full=Path.GetFullPath(path);Require(full.Length>3&&full[1]==':'&&!full.StartsWith(@"\\",StringComparison.Ordinal),"Нужен локальный каталог обновлений.");
   for(string p=full;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){try{Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Ссылки в каталоге обновлений недопустимы.");}catch(FileNotFoundException){}catch(DirectoryNotFoundException){}}
  }
  internal static string Stage(Offer o,string root,Action<Uri,Stream,int,int,CancellationToken> fetch,CancellationToken c){
   using(var sums=new MemoryStream()){fetch(o.Asset(ManifestName),sums,MaxManifest,o.SumsSize,c);VerifyManifest(o,sums.ToArray());}
   string dir=Path.Combine(root,o.Tag);NoLinks(dir);Directory.CreateDirectory(dir);NoLinks(dir);
   string final=Path.Combine(dir,o.Name);NoLinks(final);
   if(File.Exists(final)){using(var f=OpenVerified(final,o)){return final;}}
   string temp=Path.Combine(dir,"download-"+Guid.NewGuid().ToString("N")+".part");bool owned=false;
   try{
    using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){owned=true;fetch(o.Asset(o.Name),f,MaxInstaller,o.Size,c);f.Flush(true);f.Position=0;Require(f.Length==o.Size&&Hash(f)==o.Hash,"Загрузка не прошла проверку SHA-256.");}
    c.ThrowIfCancellationRequested();NoLinks(dir);File.Move(temp,final);owned=false;return final;
   }finally{if(owned)try{File.Delete(temp);}catch{}}
  }
  internal static FileStream OpenVerified(string file,Offer o){
   NoLinks(file);var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
   try{Require(f.Length==o.Size&&Hash(f)==o.Hash,"Проверка установщика не пройдена.");f.Position=0;return f;}catch{f.Dispose();throw;}
  }
  internal static string Download(Offer o,CancellationToken c){
   // Version-scoped cache beside this executable. Never enumerate servers, saves or profiles.
   string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"CoopHarborUpdateCache");
   return Stage(o,root,(uri,s,cap,n,t)=>Get(uri,false,s,cap,n,t),c);
  }
 }
}