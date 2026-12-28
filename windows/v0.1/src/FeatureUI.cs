using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace Rockmen {
static class DialogLayout {
 public static TableLayoutPanel Frame(Form f,string title,string hint,int width=850,int height=690){
  Theme.Base(f);f.Text="CoopHarbor · "+L.T(title);f.Size=new Size(width,height);f.MinimumSize=new Size(650,520);
  var p=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(23),ColumnCount=1,RowCount=4};
  p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.AutoSize));f.Controls.Add(p);
  p.Controls.Add(Theme.Label(title,23,true),0,0);var l=Theme.Label(hint,11);l.ForeColor=Theme.Muted;l.MaximumSize=new Size(width-85,0);p.Controls.Add(l,0,1);return p;
 }
 public static FlowLayoutPanel Footer(TableLayoutPanel p){var b=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,12,0,0)};p.Controls.Add(b,0,3);return b;}
 public static TextBox Area(string text="",bool readOnly=false){return new TextBox{Multiline=true,ReadOnly=readOnly,ScrollBars=ScrollBars.Vertical,Text=text,RightToLeft=RightToLeft.No,Dock=DockStyle.Fill,Font=Theme.Font(10),BackColor=Theme.Card,BorderStyle=BorderStyle.FixedSingle};}
 public static TableLayoutPanel Fields(){var x=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,AutoScroll=true};x.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,230));x.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return x;}
 public static void Row(TableLayoutPanel t,string l,Control c){int r=t.RowCount;t.RowCount++;t.RowStyles.Add(new RowStyle(SizeType.AutoSize));var lab=Theme.Label(l,11,true);lab.MaximumSize=new Size(220,0);lab.Margin=new Padding(0,8,7,9);t.Controls.Add(lab,0,r);c.Margin=new Padding(0,5,0,10);t.Controls.Add(c,1,r);}
}
public sealed class ModsWindow:Form {
 Instance i;TextBox workshop,ids;Label status;Button import,save;UiLifetime life;
 public ModsWindow(Instance instance){
  i=instance;i.EnsureIdle();life=new UiLifetime(this);
  var frame=DialogLayout.Frame(this,"Моды · "+i.Settings.Game.Name,"Моды устанавливаются только после отдельного подтверждения. Сторонний код может менять мир; сделайте резервную копию. Совместимость с версией сервера и клиентами нужно проверять.",850,620);
  var grid=DialogLayout.Fields();frame.Controls.Add(grid,0,2);var bottom=DialogLayout.Footer(frame);bottom.Controls.Add(Theme.Button("Закрыть",(o,e)=>Close()));
  if(i.Settings.GameKey=="asa"){
   ids=Theme.Box(i.Settings.ArkModIds);DialogLayout.Row(grid,"CurseForge Mod ID",ids);
   DialogLayout.Row(grid,"Разделители",Theme.Label("Числовые ID через запятую. Игра загрузит моды при следующем запуске. Steam Workshop для ASA не используется.",10));
   save=Theme.Button("Сохранить ID",Save,true);bottom.Controls.Add(save);
  }else if(i.Settings.GameKey=="pz"){
   workshop=Theme.Box(Mods.CurrentPzWorkshop(i));ids=Theme.Box(Mods.CurrentPzMods(i));DialogLayout.Row(grid,"Steam Workshop ID",workshop);DialogLayout.Row(grid,"Внутренние Mod ID",ids);
   DialogLayout.Row(grid,"Разделители",Theme.Label("WorkshopItems: числовые ID через ;. Mods: внутренние ID через ;, сохраните порядок и зависимости. ID Workshop не является Mod ID.",10));
   DialogLayout.Row(grid,"Прочитать mod.info",Theme.Button("Выбрать файл",(o,e)=>{
    try{using(var file=new OpenFileDialog{Filter="mod.info|mod.info",CheckFileExists=true})if(file.ShowDialog(this)==DialogResult.OK){var pair=Mods.ReadPzModInfo(file.FileName);ids.Text=Mods.PzIds(ids.Text+";"+pair.Item1);status.Text="Добавлен "+pair.Item1+". Зависимости: "+pair.Item2;}}catch(Exception ex){Theme.Error(this,ex);}
   }));
   status=Theme.Label("Map и прочие настройки INI не изменяются.",10);status.MaximumSize=new Size(440,0);DialogLayout.Row(grid,"",status);
   save=Theme.Button("Сохранить ID",Save,true);bottom.Controls.Add(save);
  }else{
   bool val=i.Settings.GameKey=="valheim";
   status=Theme.Label(val?"Iron Gate не поддерживает сторонние моды официально. Требуется установленный совместимый BepInEx. CoopHarbor проверяет наличие загрузчика, но сам не устанавливает его.":SevenNative.ModSupportNote,11);
   status.MaximumSize=new Size(480,0);DialogLayout.Row(grid,"Локальная папка",status);
   if(val&&i.Installed)DialogLayout.Row(grid,"BepInEx",Theme.Label(Mods.ValheimLoaderPresent(i)?"Обнаружены необходимые файлы загрузчика.":"Совместимый загрузчик не обнаружен.",11,true));
   if(!val){var mods=SevenNative.ListMods(i);var inventory=new ListBox{Height=135,Dock=DockStyle.Fill,IntegralHeight=false};inventory.Items.AddRange(mods.Cast<object>().ToArray());DialogLayout.Row(grid,"Установленные моды ("+mods.Count+")",inventory);DialogLayout.Row(grid,"Найти мод",Theme.Button("Открыть каталог модов",(o,e)=>{try{System.Diagnostics.Process.Start(SevenNative.ModCatalog);}catch(Exception ex){Theme.Error(this,ex);}}));}
   import=Theme.Button("Выбрать папку и импортировать",Import,true);import.Enabled=i.Installed&&(!val||Mods.ValheimLoaderPresent(i));bottom.Controls.Add(import);
  }
 }
 void Save(object o,EventArgs e){
  try{
   if(!Theme.Confirm(this,"Сохранить список модов? При следующем запуске сервер может загрузить файлы из официального каталога. Убедитесь в совместимости и доверяйте авторам."))return;
   if(i.Settings.GameKey=="asa")Mods.SaveArk(i,ids.Text);else Mods.SavePz(i,workshop.Text,ids.Text);
   DialogResult=DialogResult.OK;Close();
  }catch(Exception ex){Theme.Error(this,ex);}
 }
 async void Import(object o,EventArgs e){
  try{using(var f=new FolderBrowserDialog{Description="Выберите папку только одного доверенного мода",ShowNewFolderButton=false}){
   if(f.ShowDialog(this)!=DialogResult.OK)return;string src=f.SelectedPath,dest=Mods.LocalModDestination(i,src);
   if(!Theme.Confirm(this,"Скопировать мод в\n"+dest+"?\nЕго содержимое будет проверено SHA-256, но код может быть опасным. Ранее установленные моды не заменяются. При наличии мира сначала создаётся резервная копия."))return;
   life.Busy=true;Enabled=false;await Task.Run(()=>Mods.ImportLocal(i,src,x=>{}));life.Busy=false;if(!life.Alive())return;Enabled=true;MessageBox.Show(this,"Мод скопирован. Безопасность и совместимость его исполняемого кода не подтверждены.","CoopHarbor");DialogResult=DialogResult.OK;Close();
  }}catch(Exception ex){life.Busy=false;if(life.Alive()){Enabled=true;Theme.Error(this,ex);}}
 }
}
public sealed class MigrationWindow:Form {
 Instance target;ListView candidates;TextBox source,preview;CheckBox characters,store;Button go,export,scan;MigrationPlan plan;FoundWorld found;bool scanning,previewing;int selectionVersion;UiLifetime life;
 public MigrationWindow(Instance i,bool smoke=false){
  target=i;i.EnsureIdle();life=new UiLifetime(this);var frame=DialogLayout.Frame(this,"Найти и перенести мир · "+i.Settings.Game.Name,"CoopHarbor сам ищет установленные игры Steam, штатные сохранения, предыдущие экземпляры и спасённые копии. Ничего не переносится без выбора и подтверждения.",1120,790);
  var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6};content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.Absolute,230));content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.Percent,100));frame.Controls.Add(content,0,2);
  var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=false};scan=Theme.Button("Обновить автоматический поиск",(o,e)=>AutoDiscover(),true);toolbar.Controls.Add(scan);toolbar.Controls.Add(Theme.Button("Папка вручную…",(o,e)=>{using(var d=new FolderBrowserDialog{Description="Дополнительный источник вне автоматически найденных",ShowNewFolderButton=false})if(d.ShowDialog(this)==DialogResult.OK){source.Text=d.SelectedPath;Manual();}}));toolbar.Controls.Add(Theme.Button("Выбрать ZIP…",ManualArchive));content.Controls.Add(toolbar,0,0);
  source=Theme.Box();source.ReadOnly=true;source.Text="Автоматический поиск · ручной путь не требуется";content.Controls.Add(source,0,1);
  candidates=new ListView{Dock=DockStyle.Fill,BackColor=Theme.Card,ForeColor=Theme.Ink,Font=Theme.Font(10),View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};
  candidates.Columns.Add("Мир",135);candidates.Columns.Add("Карта",105);candidates.Columns.Add("Источник",160);candidates.Columns.Add("Дата",120);candidates.Columns.Add("Подтверждение структуры",220);candidates.Columns.Add("Путь",440);
  candidates.SelectedIndexChanged+=(o,e)=>Preview();content.Controls.Add(candidates,0,2);
  characters=new CheckBox{Text="Сохранить отдельные клиентские персонажи (если найдены)",Checked=true,AutoSize=true,Visible=i.Settings.GameKey=="valheim"||i.Settings.GameKey=="pz"};characters.CheckedChanged+=(o,e)=>Preview();content.Controls.Add(characters,0,3);
  store=new CheckBox{Text="ARK: исходный мир точно использовал -usestore (не конвертировать)",AutoSize=true,Visible=i.Settings.GameKey=="asa"};store.CheckedChanged+=(o,e)=>Preview();content.Controls.Add(store,0,4);
  preview=DialogLayout.Area("Нажмите на найденный мир. Дата помогает выбрать, но программа не выбирает автоматически.",true);content.Controls.Add(preview,0,5);
  var bottom=DialogLayout.Footer(frame);bottom.Controls.Add(Theme.Button("Закрыть",(o,e)=>Close()));go=Theme.Button("Перенести выбранный мир",Apply,true);go.Enabled=false;bottom.Controls.Add(go);export=Theme.Button("Экспорт ZIP…",Export);export.Enabled=false;bottom.Controls.Add(export);
  if(!smoke)Shown+=(o,e)=>AutoDiscover();
 }
 internal void ShowSmokeResult(DiscoveryResult result){Display(result);}
 void Display(DiscoveryResult result){
  candidates.BeginUpdate();candidates.Items.Clear();foreach(var w in result.Worlds){var item=new ListViewItem(w.World);item.SubItems.Add(w.Map);item.SubItems.Add(w.Type);item.SubItems.Add(w.TimestampUtc==DateTime.MinValue?"неизвестна":w.TimestampUtc.ToLocalTime().ToString("g"));item.SubItems.Add(w.Confidence);item.SubItems.Add(w.Path);item.Tag=w;candidates.Items.Add(item);}candidates.EndUpdate();
  found=null;plan=null;go.Enabled=export.Enabled=false;preview.Text="Найдено "+result.Worlds.Count+" вариантов. Выберите нужный мир самостоятельно; время файла не доказывает актуальность прогресса.\r\n\r\n"+(result.Installs.Count>0?"Установки Steam:\r\n"+String.Join("\r\n",result.Installs.Select(x=>x.AppId+" · "+x.Path))+"\r\n\r\n":"")+String.Join("\r\n",result.Issues.Take(16));
 }
 async void AutoDiscover(){
  if(scanning)return;scanning=true;scan.Enabled=false;go.Enabled=export.Enabled=false;preview.Text="Ищу установленные игры, штатные миры, спасённые копии и архивы. Недоступные пути пропускаются по тайм-ауту…";
  try{var r=await Discovery.Scan(target.Settings.GameKey,DiscoveryScope.Current(target.Settings.GameKey));if(life.Alive(candidates))Display(r);}catch(Exception e){if(life.Alive())Theme.Error(this,e);}finally{scanning=false;if(life.Alive(scan))scan.Enabled=true;}
 }
 async void Manual(){
  if(scanning||String.IsNullOrWhiteSpace(source.Text))return;scanning=true;scan.Enabled=false;
  try{string p=source.Text;string game=target.Settings.GameKey;var r=await Task.Run(()=>{var list=Migration.Discover(game,p);var d=new DiscoveryResult();foreach(var c in list)d.Worlds.Add(new FoundWorld{Native=c,GameKey=c.GameKey,World=c.World,Map=c.Map??"",Path=c.NativePath,Type="Ручной источник",Confidence="Нативная структура",TimestampUtc=Directory.GetLastWriteTimeUtc(c.NativePath),Notes=c.Info,Importable=c.Importable});return d;});if(life.Alive(candidates))Display(r);}catch(Exception ex){if(life.Alive())Theme.Error(this,ex);}finally{scanning=false;if(life.Alive(scan))scan.Enabled=true;}
 }
 async void ManualArchive(object o,EventArgs e){
  if(scanning)return;try{using(var d=new OpenFileDialog{Filter="Резервная копия (*.zip)|*.zip",CheckFileExists=true}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;string f=d.FileName;scanning=true;scan.Enabled=false;var r=await Task.Run(()=>new DiscoveryResult{Worlds=ArchiveDiscovery.Find(f,target.Settings.GameKey,"Выбранный ZIP")});if(life.Alive(candidates))Display(r);
  }}catch(Exception ex){if(life.Alive())Theme.Error(this,ex);}finally{scanning=false;if(life.Alive(scan))scan.Enabled=true;}
 }
 async void Preview(){
  if(!life.Alive(candidates))return;int ver=++selectionVersion;plan=null;found=null;go.Enabled=export.Enabled=false;if(candidates.SelectedItems.Count!=1)return;
  var w=(FoundWorld)candidates.SelectedItems[0].Tag;found=w;string detail=w.World+" · "+w.Map+"\r\n"+w.Type+"\r\n"+w.Path+"\r\n"+w.Confidence+"\r\n"+w.Notes;preview.Text=detail;
  if(w.Type.StartsWith("Steam Cloud cache",StringComparison.Ordinal)){preview.Text+="\r\nОткройте Manage saves в игре и переместите мир в Local. Кэш не импортируется автоматически.";return;}
  if(!String.IsNullOrEmpty(w.ArchiveKind)){preview.Text+=w.ArchiveFiles==null?"\r\nПри переносе будет проверен манифест и весь SHA-256.":"\r\nФайлов мира в архиве: "+w.ArchiveFiles.Count+"; содержимое проверяется при переносе.";go.Enabled=w.Importable;return;}
  if(w.Native==null)return;bool ch=characters!=null&&characters.Checked,st=store!=null&&store.Checked;
  try{previewing=true;var p=await Task.Run(()=>Migration.Plan(w.Native,ch,st));if(!life.Alive(preview)||ver!=selectionVersion)return;plan=p;preview.Text=detail+"\r\n\r\n"+p.Summary();go.Enabled=w.Importable;export.Enabled=true;}catch(Exception ex){if(life.Alive(preview)&&ver==selectionVersion)preview.Text=detail+"\r\nОшибка подготовки: "+ex.Message;}finally{previewing=false;}
 }
 async void Apply(object o,EventArgs e){
  if(found==null||!found.Importable||previewing)return;
  try{
   if(!Theme.Confirm(this,"Перенести выбранный мир "+found.World+" в пустой экземпляр "+target.Settings.Name+"?\n\nПодтвердите, что исходная игра/сервер остановлены. Имя мира и карта берутся из источника. Исходный мир не заменяется; копии проверяются SHA-256."))return;
   life.Busy=true;Enabled=false;var p=plan;var w=found;bool st=store.Checked;
   await Task.Run(()=>{if(!String.IsNullOrEmpty(w.ArchiveKind))Migration.ImportFoundArchive(target,w,st,x=>{});else if(p!=null)Migration.Apply(target,p,x=>{});else throw new InvalidOperationException("Сначала выберите нативный мир.");});
   life.Busy=false;if(!life.Alive())return;Enabled=true;MessageBox.Show(this,"Выбранные данные перенесены и проверены. Игровая загрузка ещё не проверена.","CoopHarbor");DialogResult=DialogResult.OK;Close();
  }catch(Exception ex){life.Busy=false;if(life.Alive()){Enabled=true;Theme.Error(this,ex);}}
 }
 async void Export(object o,EventArgs e){
  if(plan==null||previewing)return;try{using(var d=new SaveFileDialog{Filter="Пакет миграции CoopHarbor (*.zip)|*.zip",FileName="Rockmen-"+plan.Candidate.World+".zip",InitialDirectory=Path.GetPathRoot(target.Root)}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;if(!Theme.Confirm(this,"Создать локальный ZIP? Конфигурации могут содержать пароли и ID игроков. Архив НЕ шифруется. Источник должен быть штатно остановлен; не публикуйте пакет."))return;
   string output=d.FileName;life.Busy=true;Enabled=false;var p=plan;await Task.Run(()=>Migration.Export(p,output,x=>{}));life.Busy=false;if(!life.Alive())return;Enabled=true;MessageBox.Show(this,"Пакет создан и полностью проверен SHA-256:\n"+output,"CoopHarbor");
  }}catch(Exception ex){life.Busy=false;if(life.Alive()){Enabled=true;Theme.Error(this,ex);}}
 }
}
}
