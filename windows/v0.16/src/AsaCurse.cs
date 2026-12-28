using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
namespace Rockmen {
// Metadata only, authorized REST API. Never request/distribute mod files, cache response bodies or read a key from other programs.
public static class AsaCurse {
 public const int GameId=83374, PageSize=20, ResponseLimit=4*1024*1024;
 public const string Catalog="https://www.curseforge.com/ark-survival-ascended";
 const string Api="https://api.curseforge.com/v1/";
 public sealed class Project {
  public string Id,Name,Summary,Slug,Category,Author,Modified,Page;public bool Available,Special;
  public override string ToString(){return Name+"   ·   "+Id;}
 }
 public sealed class PageData {public List<Project> Projects=new List<Project>();public int Index,Total,Count;}
 static string Clean(string s,int max){return new string((s??"").Where(c=>!Char.IsControl(c)&&!(c>='\u202A'&&c<='\u202E')&&!(c>='\u2066'&&c<='\u2069')).Take(max).ToArray()).Trim();}
 public static string Id(string s){string t=(s??"").Trim();int v;if(!Regex.IsMatch(t,@"^[0-9]{1,10}$",RegexOptions.CultureInvariant)||!int.TryParse(t,NumberStyles.None,CultureInfo.InvariantCulture,out v)||v<1)throw new FormatException("Нужен числовой Project ID CurseForge, не File ID, ссылка или название.");return v.ToString(CultureInfo.InvariantCulture);}
 public static List<string> Ids(string input){if((input??"").Length>16384)throw new FormatException("Список слишком длинный.");var output=new List<string>();foreach(var x in (input??"").Split(new[]{',',';',' ','\r','\n','\t'},StringSplitOptions.RemoveEmptyEntries)){string id=Id(x);if(!output.Contains(id))output.Add(id);if(output.Count>500)throw new FormatException("Не более 500 проектов.");}return output;}
 public static string Key(string input){string k=(input??"").Trim();if(k.Length<1||k.Length>1024||k.Any(c=>c<'!'||c>'~'))throw new FormatException("Введите действующий API-ключ CurseForge для этого приложения или используйте ручной режим.");return k;}
 public static string Query(string text){string q=(text??"").Trim();if(q.Length>120||q.Any(Char.IsControl))throw new FormatException("Для поиска введите до 120 символов в одну строку.");return q;}
 public static Uri SearchUri(string text,int offset){if(offset<0||offset>9980||offset%PageSize!=0)throw new FormatException("Некорректная страница поиска.");return new Uri(Api+"mods/search?gameId="+GameId+"&searchFilter="+Uri.EscapeDataString(Query(text))+"&pageSize="+PageSize+"&index="+offset);}
 public static Uri ProjectUri(string id){return new Uri(Api+"mods/"+Id(id));}
 public static string CatalogSearch(string q){return Catalog+"/search?class=mods&page=1&pageSize=20&sortBy=relevancy&search="+Uri.EscapeDataString(Query(q));}
 public static bool OfficialProject(string link){Uri u;return link!=null&&Uri.TryCreate(link,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.Host=="www.curseforge.com"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Query.Length==0&&u.Fragment.Length==0&&Regex.IsMatch(u.AbsolutePath,@"^/ark-survival-ascended/(?:mods|maps|custom-cosmetics)/[a-zA-Z0-9_-]+/?$");}
 static IDictionary<string,object> Dict(object o){return o as IDictionary<string,object>;}
 static object Val(IDictionary<string,object>d,string k){object o;return d!=null&&d.TryGetValue(k,out o)?o:null;}
 static string Str(IDictionary<string,object>d,string k,int max){var x=Val(d,k);return Clean(x as string,max);}
 static int Number(IDictionary<string,object>d,string k){object v=Val(d,k);int n;return v!=null&&int.TryParse(Convert.ToString(v,CultureInfo.InvariantCulture),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?n:-1;}
 static IEnumerable<object> Items(object o){var a=o as IEnumerable;return a==null||o is string||Dict(o)!=null?Enumerable.Empty<object>():a.Cast<object>();}
 static IDictionary<string,object> Envelope(string json){if(String.IsNullOrEmpty(json)||json.Length>ResponseLimit)throw new InvalidDataException("Ответ каталога пуст или слишком велик.");try{var o=Dict(new JavaScriptSerializer{MaxJsonLength=ResponseLimit,RecursionLimit=48}.DeserializeObject(json));if(o==null||!o.ContainsKey("data"))throw new FormatException();return o;}catch(Exception ex){if(ex is OutOfMemoryException)throw;throw new InvalidDataException("Некорректная структура ответа CurseForge.");}}
 static Project ParseProject(IDictionary<string,object>d){
  if(d==null||Number(d,"gameId")!=GameId)return null;int n=Number(d,"id");string name=Str(d,"name",150);
  if(n<1||name=="")return null;
  string cats=String.Join(", ",Items(Val(d,"categories")).Take(24).Select(x=>Str(Dict(x),"name",80)).Where(x=>x!="").Distinct());
  string url=Str(Dict(Val(d,"links")),"websiteUrl",1024);if(!OfficialProject(url))url="";
  string c=(cats+" "+url).ToLowerInvariant();
  bool special=Regex.IsMatch(cats,@"(?:^|,\s*)(?:maps?|custom[ -]cosmetics?|total[ -]conversions?)(?:,|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)||c.Contains("/maps/")||c.Contains("/custom-cosmetics/");
  var available=Val(d,"isAvailable");
  return new Project{Id=n.ToString(CultureInfo.InvariantCulture),Name=name,Summary=Str(d,"summary",1000),Slug=Str(d,"slug",200),Category=cats,Author=String.Join(", ",Items(Val(d,"authors")).Take(8).Select(x=>Str(Dict(x),"name",90)).Where(x=>x!="")),Modified=Str(d,"dateModified",32),Page=url,Available=available is bool&&(bool)available,Special=special};
 }
 public static PageData ParsePage(string data,int requestedIndex){
  var e=Envelope(data);var p=Dict(Val(e,"pagination"));object a=Val(e,"data");
  if(!(a is IList)||p==null||Number(p,"index")!=requestedIndex||Number(p,"totalCount")<0)throw new InvalidDataException("CurseForge вернул неполную страницу.");
  var page=new PageData{Index=requestedIndex,Total=Number(p,"totalCount"),Count=Number(p,"resultCount")};
  if(page.Count<0||page.Count>PageSize||((IList)a).Count!=page.Count)throw new InvalidDataException("Размер страницы не совпал с ответом CurseForge.");
  foreach(object raw in Items(a)){var row=ParseProject(Dict(raw));if(row!=null&&!page.Projects.Any(x=>x.Id==row.Id))page.Projects.Add(row);}return page;
 }
 public static Project ParseSingle(string data,string expected){var e=Envelope(data);var d=Dict(Val(e,"data"));if(d==null||Number(d,"gameId")!=GameId)throw new InvalidDataException("По этому ID нет проекта ARK: Survival Ascended. Проверьте игру и именно Project ID.");var r=ParseProject(d);if(r==null||r.Id!=Id(expected))throw new InvalidDataException("Идентификатор ответа не совпал с запросом.");return r;}
 internal static string Read(Uri uri,string key,CancellationToken cancel){
  if(uri==null||uri.Scheme!="https"||uri.Host!="api.curseforge.com"||!uri.IsDefaultPort||uri.UserInfo.Length!=0||!Regex.IsMatch(uri.AbsolutePath,@"^/v1/mods/(?:search|[0-9]+)$"))throw new InvalidOperationException("Неизвестный адрес каталога.");
  var q=(HttpWebRequest)WebRequest.Create(uri);q.Method="GET";q.Accept="application/json";q.Headers.Add("x-api-key",Key(key));q.AllowAutoRedirect=false;q.UseDefaultCredentials=false;q.PreAuthenticate=false;q.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
  q.Timeout=12000;q.ReadWriteTimeout=12000;q.UserAgent="Rockmen/0.6";
  // A finite deadline covers the entire request, not just individual reads. No custom certificates or TLS bypass.
  using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel)){deadline.CancelAfter(20000);
   using(deadline.Token.Register(()=>q.Abort())){try{
    deadline.Token.ThrowIfCancellationRequested();using(var response=(HttpWebResponse)q.GetResponse()){
     if((int)response.StatusCode!=200||response.ContentLength>ResponseLimit)throw new IOException("Ответ каталога отклонён (статус или размер).");
     using(var stream=response.GetResponseStream())using(var bytes=new MemoryStream()){byte[] b=new byte[8192];int n;while((n=stream.Read(b,0,b.Length))>0){deadline.Token.ThrowIfCancellationRequested();if(bytes.Length+n>ResponseLimit)throw new IOException("Ответ CurseForge слишком велик. Уточните поиск.");bytes.Write(b,0,n);}return Encoding.UTF8.GetString(bytes.ToArray());}
    }
   }catch(WebException ex){if(cancel.IsCancellationRequested)throw new OperationCanceledException();var r=ex.Response as HttpWebResponse;int status=0;if(r!=null){status=(int)r.StatusCode;r.Close();}
    string explain=status==401||status==403?"Ключ не принят или не даёт доступа к ASA. Доступен ручной режим.":status==404?"Проект с этим ID не найден.":status==429?"Лимит запросов CurseForge. Повторите позже.":deadline.IsCancellationRequested?"Каталог не ответил вовремя.":"Не удалось получить данные CurseForge. Проверьте соединение или откройте сайт.";
    throw new IOException(explain+(status>0?" [HTTP "+status+"]":""));}
   }
  }
 }
 public static void Tests(string sandboxRoot){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("AsaCurse "+name);};
  check(String.Join(",",Ids("00015,30 ; 15\n9"))=="15,30,9","stable order/dedup");
  foreach(string x in new[]{"0","123file","١١","-42","8000000000","1 -mods=2"}){bool no=false;try{Id(x);}catch(FormatException){no=true;}check(no,"reject invalid ID");}
  check(SearchUri("A&B",0).Host=="api.curseforge.com"&&SearchUri("A&B",0).Query.Contains("A%26B"),"escaped query");
  check(!OfficialProject("https://www.curseforge.com.attacker.test/ark-survival-ascended/mods/test")&&!OfficialProject("https://example.com@www.curseforge.com/ark-survival-ascended/mods/test")&&OfficialProject(Catalog+"/mods/sample"),"official project link");
  string item="{\"id\":15,\"gameId\":83374,\"name\":\"Example\",\"summary\":\"Test\",\"isAvailable\":true,\"categories\":[{\"name\":\"Maps\"}],\"links\":{\"websiteUrl\":\"https://www.curseforge.com/ark-survival-ascended/mods/sample\"}}";
  var o=ParseSingle("{\"data\":"+item+"}","15");check(o.Available&&o.Special&&o.Page.Length>0,"detail and category");
  string page="{\"pagination\":{\"index\":0,\"totalCount\":2,\"resultCount\":2},\"data\":["+item+","+item.Replace("83374","777")+"]}";check(ParsePage(page,0).Projects.Count==1,"drop foreign game");
  foreach(string j in new[]{"{}","{\"data\":null}","{\"data\":"+item.Replace("83374","7")+"}","{\"data\":"+item.Replace("\"id\":15","\"id\":9")+"}"}){bool no=false;try{ParseSingle(j,"15");}catch(InvalidDataException){no=true;}check(no,"reject bad detail");}
  bool off=false;try{Read(new Uri("https://example.com/v1/mods/15"),"synthetic",CancellationToken.None);}catch(InvalidOperationException){off=true;}check(off,"never send key outside API");
 }
}
}