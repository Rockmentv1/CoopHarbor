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
   Version? latest=null;
   foreach(var asset in assets.EnumerateArray()){
    if(asset.ValueKind!=JsonValueKind.Object||!asset.TryGetProperty("name",out var an)||an.ValueKind!=JsonValueKind.String)continue;
    var name=an.GetString()??"";
    var m=Regex.Match(name,@"\ACoopHarbor-CrossPlatform-(\d{1,4}\.\d{1,4}(?:\.\d{1,4})?)-"+Regex.Escape(rid)+@"\.zip\z",RegexOptions.CultureInvariant);
    if(m.Success&&Version.TryParse(m.Groups[1].Value,out var ver)){ver=new Version(ver.Major,ver.Minor,Math.Max(0,ver.Build));if(latest is null||ver>latest)latest=ver;}
   }
   if(latest is null)return Status("no_compatible_preview","Найден релиз GitHub, но нет пакета CrossPlatform для вашей архитектуры. Версия Windows отдельно.");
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
  async Task<PreviewUpdateStatus> Fetch(HttpStatusCode code,string json)=>await Check(CancellationToken.None,new Stub(code,json),"linux-x64");
  must((await Fetch(HttpStatusCode.NotFound,"{}")).State=="not_published","updater 404 ambiguous, no compatible release");
  must((await Fetch(HttpStatusCode.Redirect,"{}")).State=="unavailable","updater does not follow redirect");
  must((await Fetch(HttpStatusCode.OK,"{\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"CoopHarbor-Setup-v0.1.exe\"}]}")).State=="no_compatible_preview","updater Windows release not mistaken for CP");
  must((await Fetch(HttpStatusCode.OK,"{\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"CoopHarbor-CrossPlatform-0.2.0-linux-arm64.zip\"}]}")).State=="no_compatible_preview","updater wrong CPU architecture refused");
  must((await Fetch(HttpStatusCode.OK,"{\"draft\":false,\"prerelease\":true,\"assets\":[{\"name\":\"CoopHarbor-CrossPlatform-0.2.0-linux-x64.zip\"}]}")).State=="no_compatible_preview","updater ignores unstable prerelease");
  must((await Fetch(HttpStatusCode.OK,"{\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"CoopHarbor-CrossPlatform-0.2.0-linux-x64.zip\"}]}")).State=="available","updater compatible preview version comparison");
  must((await Fetch(HttpStatusCode.OK,"{\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"CoopHarbor-CrossPlatform-0.1-linux-x64.zip\"}]}")).State=="current","updater recognizes 0.1 with two components");
  must((await Fetch(HttpStatusCode.OK,"{bad")).State=="invalid","updater malformed metadata fail closed");
 }
}
