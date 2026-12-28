using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Rockmen {
public sealed class AsaCurseWindow : Form {
 readonly Instance i;
 readonly List<string> ids;
 readonly Dictionary<string,AsaCurse.Project> seen=new Dictionary<string,AsaCurse.Project>();
 readonly HashSet<string> wrong=new HashSet<string>();
 readonly string original,originalHash;
 readonly Func<Uri,string,CancellationToken,string> transport;readonly Func<IWin32Window,string,bool> confirm;
 bool committed,closing;CancellationTokenSource request;
 TabControl tabs;TextBox manual,query,key,detail;ListBox order,results;
 Label feedback,orderHeader,catalogHeader;
 Button addResult,projectLink,next,prev,lookupResult,cancel,search,lookupId;
 int index,total,count;string criteria="";
 public AsaCurseWindow(Instance instance):this(instance,AsaCurse.Read,Theme.Confirm){}
 private AsaCurseWindow(Instance instance,Func<Uri,string,CancellationToken,string> read,Func<IWin32Window,string,bool> yes){transport=read;confirm=yes;
  if(instance==null||instance.Settings.GameKey!="asa")throw new InvalidOperationException("Менеджер CurseForge доступен только для ARK: Survival Ascended.");
  instance.EnsureIdle();i=instance;original=i.Settings.ArkModIds??"";originalHash=Safe.Hash(i.Config);ids=AsaCurse.Ids(original);
  var frame=DialogLayout.Frame(this,"Моды · ARK: Survival Ascended","Выберите проекты CurseForge и задайте порядок загрузки. Изменения вступят в силу при следующем запуске сервера; открытие этого окна ничего не скачивает.",1110,805);
  MinimumSize=new Size(780,625);
  tabs=new TabControl{Dock=DockStyle.Fill,Font=Theme.Font(10,FontStyle.Bold)};frame.Controls.Add(tabs,0,2);
  var set=new TabPage("Мой набор"){BackColor=Theme.BG,Padding=new Padding(8)};
  var catalog=new TabPage("Каталог CurseForge"){BackColor=Theme.BG,Padding=new Padding(8)};tabs.TabPages.Add(set);tabs.TabPages.Add(catalog);
  var g=Grid(6);set.Controls.Add(g);g.RowStyles[1]=new RowStyle(SizeType.Percent,100);
  orderHeader=Theme.Label("",11,true);g.Controls.Add(orderHeader,0,0);
  order=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,Font=Theme.Font(11),BackColor=Theme.Card,ForeColor=Theme.Ink,HorizontalScrollbar=true,BorderStyle=BorderStyle.FixedSingle};g.Controls.Add(order,0,1);
  var bar=Flow();g.Controls.Add(bar,0,2);
  bar.Controls.Add(B("↑ Выше",(a,b)=>MoveItem(-1)));bar.Controls.Add(B("↓ Ниже",(a,b)=>MoveItem(1)));bar.Controls.Add(B("Убрать из набора",(a,b)=>RemoveItem()));
  bar.Controls.Add(B("Найти в каталоге",(a,b)=>{if(order.SelectedIndex<0)return;tabs.SelectedIndex=1;query.Text=ids[order.SelectedIndex];Begin(true,0);}));
  g.Controls.Add(Hint("Без API-ключа: на странице мода справа в разделе About Project найдите Project ID (например 123456). Скопируйте именно ID, не ссылку и не File ID. Вставить можно несколько чисел через запятую. Ручные ID проверяет сама игра."),0,3);
  manual=Theme.Box();manual.AccessibleName="Вставьте Project ID, например 123456";g.Controls.Add(manual,0,4);
  var inbar=Flow();g.Controls.Add(inbar,0,5);
  inbar.Controls.Add(B("Добавить ID",(a,b)=>Act(()=>{var inputs=AsaCurse.Ids(manual.Text);if(inputs.Count==0)throw new FormatException("Введите Project ID.");Add(inputs);manual.Clear();})));
  inbar.Controls.Add(B("Открыть CurseForge",(a,b)=>OpenPage(AsaCurse.Catalog)));
  var cg=Grid(8);catalog.Controls.Add(cg);cg.RowStyles[4]=new RowStyle(SizeType.Percent,64);cg.RowStyles[6]=new RowStyle(SizeType.Percent,36);
  cg.Controls.Add(Hint("Онлайн-поиск и проверка ID: нужен ваш ключ API, разрешённый CurseForge для этого приложения. Отправляется только в api.curseforge.com после нажатия «Найти» или «Проверить ID»; ключ и данные каталога на диск не записываются."),0,0);
  var kr=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=3};kr.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));kr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));kr.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  kr.Controls.Add(Theme.Label("API-ключ:",10,true),0,0);key=Theme.Box("",true);key.MaxLength=1024;key.AccessibleName="Ключ CurseForge только для этой сессии";kr.Controls.Add(key,1,0);kr.Controls.Add(B("Правила и доступ",(a,b)=>OpenPage("https://support.curseforge.com/support/solutions/articles/9000208346")),2,0);cg.Controls.Add(kr,0,1);
  var sr=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=4};sr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int j=1;j<4;j++)sr.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  query=Theme.Box();query.AccessibleName="Название проекта или Project ID";query.MaxLength=120;sr.Controls.Add(query,0,0);
  search=B("Найти",(a,b)=>Begin(false,0));lookupId=B("Проверить ID",(a,b)=>Begin(true,0));sr.Controls.Add(search,1,0);sr.Controls.Add(lookupId,2,0);sr.Controls.Add(B("На сайте",(a,b)=>Act(()=>OpenPage(AsaCurse.CatalogSearch(query.Text)))),3,0);cg.Controls.Add(sr,0,2);
  catalogHeader=Theme.Label("Введите название и нажмите «Найти», либо числовой Project ID и «Проверить ID». Без ключа работает кнопка «На сайте».",10);catalogHeader.MaximumSize=new Size(930,0);cg.Controls.Add(catalogHeader,0,3);
  results=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,Font=Theme.Font(11),BackColor=Theme.Card,ForeColor=Theme.Ink,BorderStyle=BorderStyle.FixedSingle};results.SelectedIndexChanged+=(a,b)=>Detail();cg.Controls.Add(results,0,4);
  var rb=Flow();prev=B("← Назад",(a,b)=>Begin(false,Math.Max(0,index-AsaCurse.PageSize),true));next=B("Далее →",(a,b)=>Begin(false,index+AsaCurse.PageSize,true));cancel=B("Отменить запрос",(a,b)=>{if(request!=null)request.Cancel();});
  rb.Controls.Add(prev);rb.Controls.Add(next);rb.Controls.Add(cancel);cg.Controls.Add(rb,0,5);
  detail=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Font=Theme.Font(10),BackColor=Theme.Card,ForeColor=Theme.Ink,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Сведения о выбранном моде"};cg.Controls.Add(detail,0,6);
  var db=Flow();addResult=B("В набор",(a,b)=>Act(()=>{var p=Selected();if(p==null)return;Add(new[]{p.Id});}));
  projectLink=B("Страница проекта",(a,b)=>{var p=Selected();if(p!=null&&AsaCurse.OfficialProject(p.Page))OpenPage(p.Page);});
  lookupResult=B("Обновить сведения",(a,b)=>{var p=Selected();if(p!=null){query.Text=p.Id;Begin(true,0);}});db.Controls.Add(addResult);db.Controls.Add(projectLink);db.Controls.Add(lookupResult);cg.Controls.Add(db,0,7);
  var foot=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,RowCount=2,Padding=new Padding(0,5,0,0)};feedback=Theme.Label("Порядок сверху вниз соответствует -mods. Игра проверит установку при запуске. Для кластера сверяйте список на каждой карте.",10);feedback.MaximumSize=new Size(950,0);foot.Controls.Add(feedback,0,0);var buttons=Flow();buttons.FlowDirection=FlowDirection.RightToLeft;buttons.Controls.Add(Theme.Button("Сохранить набор",(a,b)=>Act(Save),true));buttons.Controls.Add(B("Закрыть",(a,b)=>Close()));foot.Controls.Add(buttons,0,1);frame.Controls.Add(foot,0,3);
  RefreshOrder(-1);ControlsState();query.KeyDown+=(a,b)=>{if(b.KeyCode==Keys.Enter&&request==null){b.SuppressKeyPress=true;Begin(false,0);}};manual.KeyDown+=(a,b)=>{if(b.KeyCode==Keys.Enter){b.SuppressKeyPress=true;Act(()=>{var list=AsaCurse.Ids(manual.Text);if(list.Count==0)return;Add(list);manual.Clear();});}};
  FormClosing+=(a,b)=>{if(!committed&&String.Join(",",ids)!=String.Join(",",AsaCurse.Ids(original))&&!confirm(this,"Закрыть окно без сохранения изменённого набора?")){b.Cancel=true;return;}closing=true;if(request!=null)request.Cancel();key.Clear();seen.Clear();wrong.Clear();};
 }
 static TableLayoutPanel Grid(int rows){var x=new TableLayoutPanel{ColumnCount=1,RowCount=rows,Dock=DockStyle.Fill};for(int n=0;n<rows;n++)x.RowStyles.Add(new RowStyle(SizeType.AutoSize));x.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return x;}
 static Label Hint(string s){var x=Theme.Label(s,10);x.ForeColor=Theme.Muted;x.Dock=DockStyle.Fill;x.MaximumSize=new Size(975,0);return x;}
 static FlowLayoutPanel Flow(){return new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,WrapContents=true,Margin=Padding.Empty};}
 static Button B(string s,EventHandler action){var b=Theme.Button(s,action);b.MinimumSize=new Size(75,32);b.Height=34;b.Font=Theme.Font(9,FontStyle.Bold);b.Padding=new Padding(7,1,7,1);b.Margin=new Padding(0,2,6,3);return b;}
 void Act(Action a){try{a();}catch(Exception ex){if(!closing)Theme.Error(this,ex);}}
 void OpenPage(string address){Act(()=>{Uri u;if(!Uri.TryCreate(address,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo.Length!=0||(u.Host!="www.curseforge.com"&&u.Host!="support.curseforge.com"))throw new InvalidOperationException("Неизвестный адрес.");Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});});}
 AsaCurse.Project Selected(){return results==null?null:results.SelectedItem as AsaCurse.Project;}
 void ControlsState(){bool idle=request==null;search.Enabled=lookupId.Enabled=idle;prev.Enabled=idle&&index>0;next.Enabled=idle&&index+count<Math.Min(total,10000)&&count==AsaCurse.PageSize;cancel.Enabled=!idle;Detail();}
 void Detail(){if(detail==null)return;var p=Selected();bool exists=p!=null;
  addResult.Enabled=exists&&p.Available&&!p.Special&&request==null;lookupResult.Enabled=exists&&request==null;projectLink.Enabled=exists&&AsaCurse.OfficialProject(p.Page);
  detail.Text=!exists?"Выберите проект из результатов.":p.Name+"  ·  Project ID "+p.Id+"\r\n"+p.Summary+"\r\nАвтор: "+(p.Author==""?"не указан":p.Author)+"   ·   "+p.Category+"\r\nОбновлён: "+(p.Modified==""?"не указано":p.Modified)+(p.Special?"\r\nОсобый тип проекта: карта, полная конверсия или клиентская косметика. Не добавляется как обычный серверный мод.":!p.Available?"\r\nПроект сейчас недоступен.":"\r\nПрава на платный контент, зависимости и совместимость платформ проверяются отдельно. Файлы запрашивает сама ASA.");}
 void RefreshOrder(int selected){order.BeginUpdate();try{order.Items.Clear();for(int n=0;n<ids.Count;n++){AsaCurse.Project p;var id=ids[n];order.Items.Add((n+1).ToString("00")+"    "+id+"    "+(seen.TryGetValue(id,out p)?p.Name:wrong.Contains(id)?"не подходит для ASA":"ID без проверки в этой сессии"));}if(selected>=0&&selected<ids.Count)order.SelectedIndex=selected;}finally{order.EndUpdate();}orderHeader.Text="Порядок загрузки   ·   "+ids.Count+" проектов";}
 void Add(IEnumerable<string> values){var list=values.Select(AsaCurse.Id).Distinct().ToList();var add=list.Where(x=>!ids.Contains(x)).ToList();if(ids.Count+add.Count>500)throw new InvalidOperationException("Не более 500 проектов.");foreach(var x in list){AsaCurse.Project p;if(wrong.Contains(x)||(seen.TryGetValue(x,out p)&&(!p.Available||p.Special)))throw new InvalidOperationException("Проект "+x+" недоступен или не является обычным модом ASA.");}
  ids.AddRange(add);RefreshOrder(list.Count>0?ids.IndexOf(list[0]):-1);feedback.Text=add.Count==0?"Этот мод уже в наборе.":"Добавлено: "+add.Count+". Нажмите «Сохранить набор», чтобы применить при следующем запуске.";}
 void MoveItem(int dir){int n=order.SelectedIndex,m=n+dir;if(n<0||m<0||m>=ids.Count)return;string x=ids[n];ids.RemoveAt(n);ids.Insert(m,x);RefreshOrder(m);feedback.Text="Порядок изменён, но ещё не сохранён.";}
 void RemoveItem(){int n=order.SelectedIndex;if(n<0)return;ids.RemoveAt(n);RefreshOrder(Math.Min(n,ids.Count-1));feedback.Text="Проект убран из набора. Уже загруженные файлы и мир не удаляются.";}
 async void Begin(bool single,int offset,bool paging=false){
  if(request!=null||closing)return;string k="",q="";Uri uri;try{k=AsaCurse.Key(key.Text);q=single?AsaCurse.Id(query.Text):AsaCurse.Query(paging?criteria:query.Text);uri=single?AsaCurse.ProjectUri(q):AsaCurse.SearchUri(q,offset);}catch(Exception ex){catalogHeader.Text=ex.Message;return;}
  if(paging)query.Text=q;var cts=new CancellationTokenSource();request=cts;catalogHeader.Text="Запрос к официальному каталогу CurseForge…";ControlsState();
  try{var data=await Task.Run(()=>transport(uri,k,cts.Token),cts.Token);if(closing||IsDisposed||cts.IsCancellationRequested)return;
   List<AsaCurse.Project> rows;if(single){AsaCurse.Project p;try{p=AsaCurse.ParseSingle(data,q);}catch(InvalidDataException ex){if(ex.Message.StartsWith("По этому ID нет проекта",StringComparison.Ordinal)){wrong.Add(q);seen.Remove(q);RefreshOrder(order.SelectedIndex);}throw;}
    rows=new List<AsaCurse.Project>{p};index=0;total=count=1;criteria="";}else{var page=AsaCurse.ParsePage(data,offset);rows=page.Projects;index=page.Index;total=page.Total;count=page.Count;criteria=q;}
   if(closing)return;results.BeginUpdate();try{results.Items.Clear();foreach(var p in rows){wrong.Remove(p.Id);seen[p.Id]=p;results.Items.Add(p);}if(results.Items.Count>0)results.SelectedIndex=0;}finally{results.EndUpdate();}
   catalogHeader.Text=single?"Проект найден в каталоге ASA.":rows.Count==0?"По запросу не найдено проектов ASA.":"Проекты "+(index+1)+"–"+(index+count)+" из "+total+". Выберите нужный.";
   RefreshOrder(order.SelectedIndex);
  }catch(OperationCanceledException){if(!closing&&!IsDisposed)catalogHeader.Text="Запрос отменён.";}catch(Exception ex){if(!closing&&!IsDisposed)catalogHeader.Text=ex.Message;}
  finally{k="";request=null;cts.Dispose();if(!closing&&!IsDisposed)ControlsState();}
 }
 void Save(){string final=String.Join(",",ids);if(final==String.Join(",",AsaCurse.Ids(original))){committed=true;Close();return;}if(ids.Any(x=>wrong.Contains(x)||(seen.ContainsKey(x)&&(!seen[x].Available||seen[x].Special))))throw new InvalidOperationException("Уберите из набора найденные несовместимые проекты.");
  var current=new Instance(i.Root);current.EnsureIdle();if(Safe.Hash(current.Config)!=originalHash)throw new InvalidOperationException("Профиль изменён после открытия окна. Закройте без сохранения и откройте снова.");
  if(!confirm(this,"Сохранить набор из "+ids.Count+" проектов в профиле "+current.Settings.Name+"?\nНовый порядок будет применён при следующем запуске. ASA сама загрузит и запустит моды. Удаление активного мода может изменить мир: сделайте резервную копию перед запуском. На картах кластера списки должны совпадать."))return;
  current.EnsureIdle();if(Safe.Hash(current.Config)!=originalHash)throw new InvalidOperationException("Профиль изменён до подтверждения. Операция отменена.");string history=Safe.Sub(i.Root,"config-history");Safe.GuardExisting(history);Directory.CreateDirectory(history);File.Copy(current.Config,Safe.Sub(history,"instance-before-mods-"+Guid.NewGuid().ToString("N")+".xml"),false);
  Mods.SaveArk(current,final);i.Settings.ArkModIds=final;committed=true;DialogResult=DialogResult.OK;Close();
 }
 // Runs only when explicitly invoked by the project test suite; network, confirmations and profile are synthetic.
 public static void Smoke(string sandboxRoot){
  string id="cf"+Guid.NewGuid().ToString("N").Substring(0,12);string root=Safe.Sub(sandboxRoot,id);
  if(Directory.Exists(root))throw new IOException("Fixture already exists");Directory.CreateDirectory(root);
  foreach(string n in new[]{"server","data","logs","backups"})Directory.CreateDirectory(Safe.Sub(root,n));
  var ss=new ServerSettings{Id=id,GameKey="asa",Name="Test "+id,World="TestWorld",MapName="TheIsland_WP",PasswordProtected=Safe.Encrypt("Player123"),AdminProtected=Safe.Encrypt("Admin12345678"),Port=7777,MaxPlayers=8};
  Safe.Write(Safe.Sub(root,"instance.xml"),ss);var i=new Instance(root);int calls=0;
  Func<Uri,string,CancellationToken,string> fake=(url,k,t)=>{Interlocked.Increment(ref calls);if(url.Host!="api.curseforge.com"||k!="TEST-ONLY"||t.IsCancellationRequested)throw new IOException("fixture request");return "{\"data\":[{\"id\":22,\"gameId\":83374,\"name\":\"Example Gameplay\",\"isAvailable\":true}],\"pagination\":{\"index\":0,\"totalCount\":1,\"resultCount\":1}}";};
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception("Curse UI: "+name);};
  Exception failure=null;
  using(var w=new AsaCurseWindow(i,fake,(owner,msg)=>true)){
   w.StartPosition=FormStartPosition.Manual;w.Location=new Point(-27000,-27000);w.ShowInTaskbar=false;
   w.Shown+=async (sender,ev)=>{try{
    await Task.Yield();w.tabs.SelectedIndex=1;w.query.Text="Sample Mod";w.search.PerformClick();check(calls==0&&w.catalogHeader.Text.Contains("ключ"),"missing key fallback");
    w.key.Text="TEST-ONLY";w.search.PerformClick();var d=DateTime.UtcNow.AddSeconds(5);while(w.request!=null&&DateTime.UtcNow<d)await Task.Delay(25);
    check(calls==1&&w.results.Items.Count==1&&w.Selected().Id=="22","search and results");
    check(w.addResult.Enabled,"API add button");w.addResult.PerformClick();check(w.ids.SequenceEqual(new[]{"22"}),"API item added");
    w.tabs.SelectedIndex=0;w.manual.Text="8, 22";Find(w,"Добавить ID").PerformClick();check(String.Join(",",w.ids)=="22,8","manual+API dedup");w.order.SelectedIndex=1;Find(w,"↑ Выше").PerformClick();check(String.Join(",",w.ids)=="8,22","order");
    Find(w,"Сохранить набор").PerformClick();check(w.committed&&new Instance(root).Settings.ArkModIds=="8,22","save/actual profile");
   }catch(Exception ex){failure=ex;w.committed=true;w.Close();}};
   w.ShowDialog();if(failure!=null)throw failure;if(File.ReadAllText(i.Config).Contains("TEST-ONLY")||File.ReadAllText(i.Config).Contains("Example Gameplay"))throw new Exception("Metadata persisted.");
  }
 }
 static Button Find(Control control,string title){foreach(Control c in control.Controls){var b=c as Button;if(b!=null&&b.Text==title)return b;var inner=Find(c,title);if(inner!=null)return inner;}return null;}
}
}