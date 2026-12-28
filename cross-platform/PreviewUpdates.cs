using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace CoopHarbor.CrossPlatform;
record PreviewUpdateStatus(string State,string Message,string Installed,string? Available,string Repository);
static class PreviewUpdates {
 internal const string Repository="https://github.com/Rockmentv1/CoopHarbor";
 internal const string Endpoint="https://api.github.com/repos/Rockmentv1/CoopHarbor/releases/latest";
 internal const string Installed="0.1";
 static PreviewUpdateStatus Status(string state,string message,string? available=null)=>new(state,message,Installed,available,Repository);
 internal static string Rid(PlatformInfo p)=>p.Os switch{
  "linux" when p.Architecture=="x64"=>"linux-x64",
  "linux" when p.Architecture=="arm64"=>"linux-arm64",
  "macos" when p.Architecture=="x64"=>"osx-x64",
  "macos" when p.Architecture=="arm64"=>"osx-arm64",
  "windows" when p.Architecture=="x64"=>"win-x64",
  _=>""
 };
 internal static async Task<PreviewUpdateStatus> Check(CancellationToken cancel,HttpMessageHandler? injected=null,string? targetRid=null){
  string rid=targetRid??Rid(PlatformInfo.Current());
  if(!new[]{"linux-x64","linux-arm64","osx-x64","osx-arm64","win-x64"}.Contains(rid))return Status("unsupported","Для этой архитектуры нет пакета CrossPlatform.");
  using var handler=injected??new HttpClientHandler{AllowAutoRedirect=false};
  using var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(8)};using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);deadline.CancelAfter(TimeSpan.FromSeconds(8));CancellationToken bounded=deadline.Token;
  using var request=new HttpRequestMessage(HttpMethod.Get,Endpoint);
  request.Headers.UserAgent.ParseAdd("CoopHarbor-CrossPlatform/0.1");
  request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
  request.Headers.Add("X-GitHub-Api-Version","2022-11-28");
  try{
   using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,bounded);
   if(response.StatusCode==HttpStatusCode.NotFound)return Status("not_published","Публичный релиз пока отсутствует или недоступен. Ничего не скачано.");
   if(!response.IsSuccessStatusCode)return Status("unavailable","GitHub не предоставил сведения о релизе. Попробуйте позже.");
   if(response.Content.Headers.ContentLength is >262144)return Status("invalid","Некорректные или слишком большие метаданные.");
   using var stream=await response.Content.ReadAsStreamAsync(bounded);using var memory=new MemoryStream();var b=new byte[4096];int n;
   while((n=await stream.ReadAsync(b.AsMemory(),bounded))>0){if(memory.Length+n>262144)return Status("invalid","Некорректные или слишком большие метаданные.");memory.Write(b,0,n);}
   using var doc=JsonDocument.Parse(memory.ToArray(),new JsonDocumentOptions{MaxDepth=20});
   var root=doc.RootElement;
   if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("draft",out var draft)||draft.ValueKind!=JsonValueKind.False||!root.TryGetProperty("prerelease",out var pre)||pre.ValueKind!=JsonValueKind.False||!root.TryGetProperty("assets",out var assets)||assets.ValueKind!=JsonValueKind.Array)return Status("no_compatible_preview","Стабильный пакет CrossPlatform не найден.");
   string platform=rid switch{"osx-x64"=>"macos-x64","osx-arm64"=>"macos-arm64","linux-x64"=>"linux-x64","linux-arm64"=>"linux-arm64",_=>""};
   if(platform==""||!root.TryGetProperty("tag_name",out var tag)||tag.ValueKind!=JsonValueKind.String)return Status("no_compatible_preview","Нет подходящего архива для платформы.");
   var tagMatch=Regex.Match(tag.GetString()??"",@"\Av(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})(?:\.(0|[1-9][0-9]{0,3}))?\z",RegexOptions.CultureInvariant);
   if(!tagMatch.Success)return Status("no_compatible_preview","Нет подходящего стабильного выпуска.");
   var ver=new Version(tagMatch.Value.Substring(1));
   var latest=new Version(ver.Major,ver.Minor,Math.Max(0,ver.Build));
   string expected="CoopHarbor-"+tagMatch.Value.Substring(1)+"-"+platform+".tar.gz";
   int matches=0;
   foreach(var asset in assets.EnumerateArray()){
    if(asset.ValueKind!=JsonValueKind.Object||!asset.TryGetProperty("name",out var an)||an.ValueKind!=JsonValueKind.String)continue;
    var name=an.GetString()??"";
    if(String.Equals(name,expected,StringComparison.OrdinalIgnoreCase)){
     if(name!=expected)return Status("invalid","Некорректное имя архива.");
     matches++;
    }
   }
   if(matches!=1)return Status("no_compatible_preview","В релизе нет единственного подходящего архива.");
   return latest>new Version(0,1,0)?Status("available","Есть новый пакет CrossPlatform. Проверьте релиз вручную; автоустановка недоступна.",latest.ToString()):Status("current","Нового совместимого пакета CrossPlatform не найдено.",latest.ToString());
  }catch(OperationCanceledException){return Status("unavailable","Проверка отменена или истекло время ожидания.");}
  catch(HttpRequestException){return Status("unavailable","Нет связи с GitHub; обновление не скачано.");}
  catch(JsonException){return Status("invalid","Не удалось прочитать метаданные GitHub.");}
  catch(IOException){return Status("unavailable","Не удалось получить метаданные GitHub.");}
 }
 // No real GitHub request in the automated suite.
 sealed class Stub:HttpMessageHandler{
  readonly HttpStatusCode code;readonly string data;
  public Stub(HttpStatusCode code,string data){this.code=code;this.data=data;}
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel){
   if(req.Method!=HttpMethod.Get||req.RequestUri?.AbsoluteUri!=Endpoint||req.Headers.Authorization!=null)throw new InvalidOperationException("Request not fixed read-only repository endpoint.");
   return Task.FromResult(new HttpResponseMessage(code){Content=new StringContent(data)});
  }
 }
 internal static async Task Test(Action<bool,string> must){
  async Task<PreviewUpdateStatus> Fetch(HttpStatusCode code,string json,string rid="linux-x64")=>await Check(CancellationToken.None,new Stub(code,json),rid);
  string Release(string tag,bool pre,params string[] files)=>JsonSerializer.Serialize(new{tag_name=tag,draft=false,prerelease=pre,assets=files.Select(name=>new{name}).ToArray()});
  must((await Fetch(HttpStatusCode.NotFound,"{}")).State=="not_published","updater 404 ambiguous, no compatible release");
  must((await Fetch(HttpStatusCode.Redirect,"{}")).State=="unavailable","updater does not follow redirect");
  must((await Fetch(HttpStatusCode.OK,Release("v0.1",false,"CoopHarbor-0.1-windows-x64.exe"))).State=="no_compatible_preview","Windows host release not mistaken for CP");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2.0",false,"CoopHarbor-0.2.0-linux-arm64.tar.gz"))).State=="no_compatible_preview","wrong CPU refused");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2.0",true,"CoopHarbor-0.2.0-linux-x64.tar.gz"))).State=="no_compatible_preview","ignores prerelease");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2.0",false,"CoopHarbor-0.2.0-linux-x64.tar.gz"))).State=="available","canonical compatible preview available");
  must((await Fetch(HttpStatusCode.OK,Release("v0.1",false,"CoopHarbor-0.1-linux-x64.tar.gz"))).State=="current","recognizes 0.1");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2",false,"CoopHarbor-0.2-macos-arm64.tar.gz"),"osx-arm64")).State=="available","macOS canonical mapping");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2",false,"CoopHarbor-0.9-linux-x64.tar.gz"))).State=="no_compatible_preview","archive/tag mismatch refused");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2",false,"CoopHarbor-0.2-linux-x64.tar.gz","CoopHarbor-0.2-linux-x64.tar.gz"))).State=="no_compatible_preview","duplicate archive refused");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2",false,"CoopHarbor-CrossPlatform-0.2-linux-x64.zip"))).State=="no_compatible_preview","legacy archive not published");
  must((await Fetch(HttpStatusCode.OK,Release("v0.2",false,"CoopHarbor-0.2-windows-x64.exe"),"win-x64")).State=="no_compatible_preview","Windows CP never offers host EXE");
  must((await Fetch(HttpStatusCode.OK,"{bad")).State=="invalid","updater malformed metadata fail closed");
 }
}
