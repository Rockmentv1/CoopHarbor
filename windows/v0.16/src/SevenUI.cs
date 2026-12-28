using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace Rockmen {
public sealed class SevenMapWindow:Form {
 SevenModel m;ComboBox maps,sizes;TextBox seed;Label status;Button save,pro;bool busy;
 public SevenMapWindow(Instance i){
  m=SevenConfig.Read(i);var frame=DialogLayout.Frame(this,"Настройки мира · 7 Days to Die","Выберите карту по фактической установке и сохранениям. Имя мира и пароль задаются в профиле. Движок запускается только после сохранения настроек.",880,700);
  var grid=DialogLayout.Fields();frame.Controls.Add(grid,0,2);
  DialogLayout.Row(grid,"Сборка Steam",Theme.Label(m.Build+" · "+m.Properties.Count+" штатных полей XML",11,true));
  DialogLayout.Row(grid,"Имя мира (GameName)",Theme.Label(i.Settings.World,11,true));
  var mode=Theme.Label(i.Settings.SevenSteamOnly?"Steam-only · EAC и crossplay выключены при запуске":"Штатный Steam + EOS / EAC",11,true); mode.MaximumSize=new Size(500,0);DialogLayout.Row(grid,"Режим подключения",mode);
  maps=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Font=Theme.Font(11)};
  maps.Items.AddRange(m.Maps.Cast<object>().ToArray());DialogLayout.Row(grid,"Карта и размер",maps);
  seed=Theme.Box(String.IsNullOrEmpty(i.Settings.WorldGenSeed)?SevenConfig.Property(m.Stock,"WorldGenSeed")??"":i.Settings.WorldGenSeed);DialogLayout.Row(grid,"RWG · seed",seed);
  sizes=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Font=Theme.Font(11)};sizes.Items.AddRange(m.RwgSizes.Select(x=>(object)x.ToString()).ToArray());DialogLayout.Row(grid,"RWG · сторона (блоков)",sizes);
  string expected=String.IsNullOrEmpty(i.Settings.MapName)?SevenConfig.Property(m.Stock,"GameWorld"):i.Settings.MapName;
  var candidates=m.Maps.Where(x=>String.Equals(x.Id,expected,StringComparison.OrdinalIgnoreCase)).ToList();
  if(candidates.Count==1)maps.SelectedItem=candidates[0];
  if(sizes.Items.Count>0){string current=String.IsNullOrEmpty(i.Settings.WorldGenSize)?SevenConfig.Property(m.Stock,"WorldGenSize"):i.Settings.WorldGenSize;sizes.SelectedIndex=sizes.Items.IndexOf(current)>=0?sizes.Items.IndexOf(current):0;}
  status=Theme.Label("",11);status.MaximumSize=new Size(500,0);DialogLayout.Row(grid,"Сведения о карте",status);
  string warn=String.IsNullOrWhiteSpace(m.Warning)?"В профессиональном режиме доступны штатные поля установки и код правил мира.":m.Warning;
  var note=Theme.Label(warn,10);note.MaximumSize=new Size(500,0);DialogLayout.Row(grid,"Обратите внимание",note);
  if(m.HasSave)DialogLayout.Row(grid,"Сохранение",Theme.Label("Мир уже существует. Карта, seed и размер защищены от регенерации. Изменения правил требуют резервной копии.",10,true));
  maps.SelectedIndexChanged+=(o,e)=>Change();
  var bottom=DialogLayout.Footer(frame);save=Theme.Button("Сохранить",Save,true);pro=Theme.Button("Профессиональный режим",OpenPro);bottom.Controls.Add(save);bottom.Controls.Add(pro);bottom.Controls.Add(Theme.Button(i.Settings.SevenSteamOnly?"Вернуть EOS / EAC":"Режим Steam-only",ChangeMode));bottom.Controls.Add(Theme.Button("Отмена",(o,e)=>{if(!busy)Close();}));
  Change();FormClosing+=(o,e)=>{if(busy)e.Cancel=true;};
 }
 void Change(){
  var v=maps.SelectedItem as MapInfo;bool rwg=v!=null&&v.IsRwg;
  maps.Enabled=!busy&&!(m.HasSave&&!String.IsNullOrEmpty(m.Instance.Settings.MapName));
  seed.Enabled=sizes.Enabled=!busy&&rwg&&!m.HasSave&&!(m.HasGenerated&&m.Instance.Settings.MapName=="RWG");
  if(save!=null)save.Enabled=!busy&&v!=null;
  if(status!=null)status.Text=v==null?"Проверенная карта не найдена или имя неоднозначно. Импортируйте родную карту либо установите сервер нужной версии.":v.ToString()+(rwg?"\nРазмеры взяты из текущего шаблона; новый мир генерируется только при запуске.":"\nКаталог подтверждён: "+v.Folder);
 }
 async void ChangeMode(object o,EventArgs e){
  if(busy)return;bool enable=!m.Instance.Settings.SevenSteamOnly;
  string question=enable?SevenModeRuntime.Warning+"\n\nТолько отдельный пароль от 8 символов. Сохранить выбор для этого сервера?": "Вернуть штатный EOS/EAC при следующем запуске? Существующий мир сначала копируется.";
  if(!Theme.Confirm(this,question))return;
  try{busy=true;UseWaitCursor=true;Change();pro.Enabled=false;await Task.Run(()=>SevenModeRuntime.SetMode(m.Instance,enable));busy=false;UseWaitCursor=false;DialogResult=DialogResult.OK;Close();}
  catch(Exception ex){busy=false;UseWaitCursor=false;pro.Enabled=true;Change();Theme.Error(this,ex);}
 }
 void OpenPro(object o,EventArgs e){try{using(var win=new SevenProWindow(m))win.ShowDialog(this);}catch(Exception ex){Theme.Error(this,ex);}}
 async void Save(object o,EventArgs e){
  if(busy)return;try{
   var map=maps.SelectedItem as MapInfo;string newSeed=seed.Text,newSize=sizes.SelectedItem==null?"":sizes.SelectedItem.ToString();
   if(!Theme.Confirm(this,SevenConfig.Changes(m,map,newSeed,newSize)+"\n\nСохранить настройки остановленного экземпляра?"))return;
   busy=true;UseWaitCursor=true;pro.Enabled=false;Change();status.Text="Проверяю установку и исходные настройки. При необходимости создаю резервную копию мира…";
   await Task.Run(()=>SevenConfig.Save(m,map,newSeed,newSize));
   busy=false;UseWaitCursor=false;DialogResult=DialogResult.OK;Close();
  }catch(Exception ex){busy=false;UseWaitCursor=false;pro.Enabled=true;Change();Theme.Error(this,ex);}
 }
}
public sealed class SevenProWindow:Form {
 SevenModel m;TabControl tabs;TextBox codeBox,search;CheckBox review;Label stats;
 readonly Dictionary<SevenSetting,DataGridViewRow> rows=new Dictionary<SevenSetting,DataGridViewRow>();
 readonly List<DataGridView> nativeGrids=new List<DataGridView>(),ruleGrids=new List<DataGridView>();
 static readonly string[] NativeGroups={"Сервер","Мир","Производительность","Мультиплеер","Прочее"};
 static readonly string[] RuleGroups={"Игрок","Существа","Мир","Ресурсы","Изготовление","Торговцы","Задачи","Прочее"};
 public SevenProWindow(SevenModel model){
  m=model;
  bool hasCode=m.Properties.Any(f=>f.Name=="SandboxCode");
  string hint="Сборка Steam "+m.Build+" · "+m.Properties.Count+" реальных полей конфигурации.";
  if(hasCode)hint+=" Правила V3.x: "+m.Sandbox.Count+" наименований из поставляемых данных. Поля SandboxCode редактируются только родным меню или его экспортом.";
  var frame=DialogLayout.Frame(this,"Профессиональный режим · 7 Days to Die",hint,1120,830);
  var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.Percent,100));frame.Controls.Add(content,0,2);
  var filter=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=3,Padding=new Padding(0,2,0,6)};filter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));filter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));filter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  var searchLabel=Theme.Label("Поиск",11,true);searchLabel.Margin=new Padding(0,9,10,0);filter.Controls.Add(searchLabel,0,0);search=Theme.Box("");search.AccessibleName="Поиск по параметрам 7 Days to Die";filter.Controls.Add(search,1,0);stats=Theme.Label("",10);stats.Margin=new Padding(12,9,0,0);filter.Controls.Add(stats,2,0);content.Controls.Add(filter,0,0);
  tabs=new TabControl{Dock=DockStyle.Fill,Font=Theme.Font(10,FontStyle.Bold),Multiline=true};
  if(hasCode){
   var f=m.Properties.First(x=>x.Name=="SandboxCode");
   var box=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=4,Padding=new Padding(0,2,0,5)};
   box.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));box.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));box.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
   var lab=Theme.Label("SandboxCode",11,true);lab.Margin=new Padding(0,9,10,0);box.Controls.Add(lab,0,0);
   codeBox=Theme.Box(f.Value);codeBox.MaxLength=65536;box.Controls.Add(codeBox,1,0);
   box.Controls.Add(Theme.Button("Копировать",Copy),2,0);box.Controls.Add(Theme.Button("Штатный код",(o,e)=>codeBox.Text=f.Default),3,0);
   review=new CheckBox{AutoSize=true,Text="Подтверждаю: этот нестандартный код получен из меню игры версии установленного сервера.",Font=Theme.Font(10),Margin=new Padding(0,4,0,8)};
   review.Checked=f.Value==m.ReviewedCode;box.Controls.Add(review,0,1);box.SetColumnSpan(review,4);
   var instructions=Theme.Label("В игре: Новая игра → Sandbox Options → настройте параметры → Скопировать код. Вставьте код сюда. После обновления игры требуется новый экспорт. Для просмотра действующих правил в своей консоли: getsandboxoptions. CoopHarbor не переводит непрозрачный код сам.",10);
   instructions.MaximumSize=new Size(990,0);box.Controls.Add(instructions,0,2);box.SetColumnSpan(instructions,4);
   codeBox.TextChanged+=(o,e)=>{review.Checked=false;CodeStyle();};CodeStyle();content.Controls.Add(box,0,1);
  }
  content.Controls.Add(tabs,0,2);
  foreach(string group in NativeGroups){
   var list=m.Properties.Where(f=>f.Name!="SandboxCode"&&f.Category==group).ToList();
   if(list.Count==0)continue;
   var grid=NewGrid(true);tabs.TabPages.Add(new TabPage("XML · "+group){BackColor=Theme.BG});tabs.TabPages[tabs.TabPages.Count-1].Controls.Add(grid);nativeGrids.Add(grid);
   foreach(var f in list)AddNative(grid,f);
  }
  // No examples are fabricated or shown as if independently changeable: all these names come from the installed game data.
  if(hasCode){
   foreach(string group in RuleGroups){
    var list=m.Sandbox.Where(f=>f.Category==group).ToList();if(list.Count==0)continue;
    var grid=NewGrid(false);var tab=new TabPage("Правила · "+group){BackColor=Theme.BG};tabs.TabPages.Add(tab);tab.Controls.Add(grid);ruleGrids.Add(grid);
    foreach(var f in list){int n=grid.Rows.Add(f.Label,f.Name,"Из SandboxCode",f.Source);grid.Rows[n].Tag=f;}
   }
   if(m.Sandbox.Count==0){var tab=new TabPage("Правила мира"){BackColor=Theme.BG};tab.Controls.Add(new Label{Dock=DockStyle.Fill,Text="В установленном выделенном сервере нет опубликованного списка sandbox_overrides.xml. Используйте родное меню игры той же версии и вставьте код; отдельные параметры не выдумываются.",Font=Theme.Font(12),Padding=new Padding(16)});tabs.TabPages.Add(tab);}
  }
  var bottom=DialogLayout.Footer(frame);bottom.Controls.Add(Theme.Button("Применить",Apply,true));bottom.Controls.Add(Theme.Button("Импорт XML",Import));bottom.Controls.Add(Theme.Button("По умолчанию",Reset));bottom.Controls.Add(Theme.Button("Отмена",(o,e)=>Close()));
  search.TextChanged+=(o,e)=>Filter();UpdateCount();
 }
 void CodeStyle(){
  if(codeBox==null)return;var f=m.Properties.First(x=>x.Name=="SandboxCode");
  codeBox.ForeColor=codeBox.Text==f.Default?Theme.Accent:Theme.Warm;
  review.Enabled=codeBox.Text!=f.Default;
 }
 void Copy(object o,EventArgs e){try{string s=codeBox.Text.Trim();if(s.Length>0)Clipboard.SetText(s);}catch(Exception ex){Theme.Error(this,ex);}}
 static DataGridView NewGrid(bool editable){
  var g=new DataGridView{Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AllowUserToResizeRows=true,BackgroundColor=Theme.BG,BorderStyle=BorderStyle.None,ReadOnly=!editable,Font=Theme.Font(10),SelectionMode=DataGridViewSelectionMode.CellSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
  g.DefaultCellStyle.BackColor=Theme.Card;g.DefaultCellStyle.WrapMode=DataGridViewTriState.True;g.RowTemplate.Height=42;g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.DisplayedCells;
  g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Параметр",FillWeight=29,ReadOnly=true});
  g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Технический ключ",FillWeight=25,ReadOnly=true});
  g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=editable?"Текущее значение":"Редактирование",FillWeight=editable?24:20,ReadOnly=!editable});
  g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=editable?"По умолчанию / состояние":"Источник",FillWeight=editable?22:26,ReadOnly=true});
  foreach(DataGridViewColumn column in g.Columns)column.SortMode=DataGridViewColumnSortMode.NotSortable;
  g.DataError+=(o,e)=>{e.ThrowException=false;};g.CellValueChanged+=(o,e)=>{if(e.RowIndex>=0&&e.ColumnIndex==2&&e.RowIndex<g.Rows.Count){var row=g.Rows[e.RowIndex];var f=row.Tag as SevenSetting;if(f!=null&&!f.Locked)row.Cells[2].Style.ForeColor=Value(row)==f.Default?Theme.Accent:Theme.Warm;}};g.CurrentCellDirtyStateChanged+=(o,e)=>{if(g.IsCurrentCellDirty&&g.CurrentCell is DataGridViewComboBoxCell)g.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  return g;
 }
 void AddNative(DataGridView grid,SevenSetting f){
  string value=SevenNative.Secret(f.Name)?"[скрыто]":ManagedDisplay(f);string def=SevenNative.Secret(f.Name)?"[скрыто]":f.Default;
  int rowIndex=grid.Rows.Add(f.Label,f.Name,value,f.Locked?"Служебное · "+def:def);var row=grid.Rows[rowIndex];row.Tag=f;
  if(!f.Locked&&f.Choices.Length>1){
   var cell=new DataGridViewComboBoxCell{FlatStyle=FlatStyle.Flat,DisplayStyle=DataGridViewComboBoxDisplayStyle.ComboBox};
   cell.Items.AddRange(f.Choices.Cast<object>().ToArray());if(!cell.Items.Contains(value))cell.Items.Add(value);
   row.Cells[2]=cell;cell.Value=value;
  }
  row.Cells[2].ReadOnly=f.Locked;row.Cells[2].Style.ForeColor=f.Locked?Theme.Muted:f.Value==f.Default?Theme.Accent:Theme.Warm;
  string tip=SevenNative.Constraint(f.Name,f.Default)+(String.IsNullOrEmpty(f.Description)?"":"\nШтатное описание: "+f.Description);
  foreach(DataGridViewCell cell in row.Cells)cell.ToolTipText=tip;
  
  rows.Add(f,row);
 }
 string ManagedDisplay(SevenSetting f){
  if(!f.Locked)return f.Value;var s=m.Instance.Settings;
  switch(f.Name){
   case "ServerName":return s.Name;
   case "ServerPort":return s.Port.ToString();
   case "ServerVisibility":return "0 (скрытый)";
   case "ServerMaxPlayerCount":return s.MaxPlayers.ToString();
   case "GameWorld":return String.IsNullOrEmpty(s.MapName)?"Выбирается в мастере":s.MapName;
   case "GameName":return s.World;
   case "WorldGenSeed":return String.IsNullOrEmpty(s.WorldGenSeed)?f.Value:s.WorldGenSeed;
   case "WorldGenSize":return String.IsNullOrEmpty(s.WorldGenSize)?f.Value:s.WorldGenSize;
   case "TelnetEnabled":case "WebDashboardEnabled":return "false (отключено)";
   case "UserDataFolder":return m.Instance.Data;
   default:return f.Value;
  }
 }
 static string Value(DataGridViewRow row){return Convert.ToString(row.Cells[2].Value,System.Globalization.CultureInfo.InvariantCulture)??"";}
 void EndEdits(){foreach(var g in nativeGrids)g.EndEdit();}
 void SetValue(SevenSetting f,string v){
  DataGridViewRow row;if(!rows.TryGetValue(f,out row)||f.Locked)return;
  var combo=row.Cells[2] as DataGridViewComboBoxCell;if(combo!=null&&!combo.Items.Contains(v))combo.Items.Add(v);
  row.Cells[2].Value=v;row.Cells[2].Style.ForeColor=v==f.Default?Theme.Accent:Theme.Warm;
 }
 void Filter(){
  EndEdits();string q=search.Text.Trim();foreach(var g in nativeGrids.Concat(ruleGrids)){
   g.CurrentCell=null;foreach(DataGridViewRow row in g.Rows)
    row.Visible=q.Length==0||row.Cells.Cast<DataGridViewCell>().Any(c=>Convert.ToString(c.Value).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0);
  }UpdateCount();
 }
 void UpdateCount(){stats.Text=(nativeGrids.Sum(g=>g.Rows.Cast<DataGridViewRow>().Count(r=>r.Visible)))+" полей XML · "+ruleGrids.Sum(g=>g.Rows.Cast<DataGridViewRow>().Count(r=>r.Visible))+" правил";}
 void Import(object o,EventArgs e){
  try{using(var dialog=new OpenFileDialog{Title="Выберите исходный serverconfig.xml",Filter="Конфигурация XML (*.xml)|*.xml",CheckFileExists=true,Multiselect=false}){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;var d=SevenNative.CheckDocument(SevenConfig.LoadXml(dialog.FileName));var pending=new Dictionary<SevenSetting,string>();
   foreach(var f in m.Properties.Where(x=>!x.Locked)){string v;if(!d.TryGetValue(f.Name,out v))continue;SevenNative.ValidateValue(f.Name,f.Default,v,m.Instance.Settings.MaxPlayers);pending.Add(f,v);}
   if(!Theme.Confirm(this,"Найдено "+pending.Count+" поддерживаемых полей. Совместимость кода с текущим Steam build нужно подтвердить отдельно. Карта, пароль, пути и неизвестные поля не импортируются. Исходный файл не изменяется."))return;
   foreach(var pair in pending)if(pair.Key.Name=="SandboxCode"){codeBox.Text=pair.Value;review.Checked=false;}else SetValue(pair.Key,pair.Value);
  }}catch(Exception ex){Theme.Error(this,ex);}
 }
 void Reset(object o,EventArgs e){
  EndEdits();var changes=rows.Where(x=>!x.Key.Locked&&Value(x.Value)!=x.Key.Default).Select(x=>x.Key.Label).ToList();var code=m.Properties.FirstOrDefault(x=>x.Name=="SandboxCode");
  if(code!=null&&codeBox.Text!=code.Default)changes.Add("SandboxCode");
  if(changes.Count==0)return;
  if(!Theme.Confirm(this,"Будет сброшено "+changes.Count+" редактируемых значений:\n"+String.Join(", ",changes.Take(12))+(changes.Count>12?"…":"")+"\nЭто только предпросмотр. Существующий мир пока не изменяется."))return;
  foreach(var pair in rows)SetValue(pair.Key,pair.Key.Default);if(code!=null)codeBox.Text=code.Default;
 }
 void Apply(object o,EventArgs e){
  try{
   EndEdits();var staged=new Dictionary<SevenSetting,string>();
   foreach(var pair in rows.Where(x=>!x.Key.Locked)){string v=Value(pair.Value);SevenNative.ValidateValue(pair.Key.Name,pair.Key.Default,v,m.Instance.Settings.MaxPlayers);staged.Add(pair.Key,v);}
   var cf=m.Properties.FirstOrDefault(x=>x.Name=="SandboxCode");string code=cf==null?null:codeBox.Text.Trim();
   if(cf!=null){SevenNative.ValidateValue(cf.Name,cf.Default,code,m.Instance.Settings.MaxPlayers);if(m.CodeNeedsReview(code)&&!review.Checked)throw new InvalidOperationException("Подтвердите, что код экспортирован из меню соответствующей версии игры, или выберите штатный код.");staged.Add(cf,code);}
   foreach(var pair in staged)pair.Key.Value=pair.Value;
   if(cf!=null&&review.Checked)m.ReviewedCode=code;
   DialogResult=DialogResult.OK;Close();
  }catch(Exception ex){Theme.Error(this,ex);}
 }
}
}