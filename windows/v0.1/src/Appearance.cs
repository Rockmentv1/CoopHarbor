using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
namespace Rockmen {
 internal sealed class AppearanceSettings {
  internal const string FileName="appearance-v01.txt";
  internal static readonly string[] Styles={"Harbor"};
  internal static readonly string[] Themes={"Light","Dark"};
  internal static readonly string[] Layouts={"Tiles","List","Focus"};
  internal static readonly string[] ThemeLabels={"Светлая","Тёмная"};
  internal static readonly string[] LayoutLabels={"Плитки 2×2","Список игр","Фокус выбранной игры"};
  internal string Style="Harbor",Theme,Layout;
  internal AppearanceSettings(string s,string t,string l){Theme=t;Layout=l;}
  internal bool Valid {get{return Themes.Contains(Theme)&&Layouts.Contains(Layout);}}
  internal static AppearanceSettings FromOptions(AppOptions options){return new AppearanceSettings("Harbor",options.AppearanceTheme,options.AppearanceLayout);}
  internal void Apply(AppOptions options){if(!Valid)throw new ArgumentException("Неверные настройки.");options.AppearanceStyle=null;options.AppearanceTheme=Theme;options.AppearanceLayout=Layout;}
  internal static AppearanceSettings Defaults(bool oldOrIsolated){return new AppearanceSettings("Harbor","Light","List");}
  internal static AppearanceSettings Parse(byte[] bytes){return ParseCore(bytes,false);}
  static AppearanceSettings ParseCore(byte[] bytes,bool legacy){
   if(bytes==null||bytes.Length<1||bytes.Length>160)return null;
   try{
    string txt=new UTF8Encoding(false,true).GetString(bytes);
    if(txt.Length>0&&txt[0]=='\uFEFF')txt=txt.Substring(1);
    txt=txt.Replace("\r\n","\n");
    if(txt.EndsWith("\n",StringComparison.Ordinal))txt=txt.Substring(0,txt.Length-1);
    var a=txt.Split('\n');int offset=legacy?1:0;
    if(a.Length!=2+offset||!a[offset].StartsWith("Theme=",StringComparison.Ordinal)||!a[offset+1].StartsWith("Layout=",StringComparison.Ordinal))return null;
    if(legacy&&!new[]{"Style=Harbor","Style=Studio","Style=Atlas","Style=Console"}.Contains(a[0]))return null;
    var x=new AppearanceSettings("Harbor",a[offset].Substring(6),a[offset+1].Substring(7));return x.Valid?x:null;
   }catch(DecoderFallbackException){return null;}
  }
  internal static AppearanceSettings FromInstaller(string root){return ReadInstaller(root,FileName,false);}
  static AppearanceSettings ReadInstaller(string root,string name,bool legacy){
   try{
    string file=Safe.Sub(root,name);if(!File.Exists(file))return null;Safe.GuardExisting(file);
    using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
     if(f.Length<1||f.Length>160)return null;byte[] b=new byte[(int)f.Length];int got=0,n;
     while(got<b.Length&&(n=f.Read(b,got,b.Length-got))>0)got+=n;
     return got==b.Length&&f.ReadByte()==-1?ParseCore(b,legacy):null;
    }
   }catch{return null;}
  }
  internal static AppearanceSettings Choose(AppOptions options,string root,bool oldPrefs,bool isolated){
   var saved=FromOptions(options);if(!isolated&&saved.Valid)return saved;
   return (!isolated?FromInstaller(root):null)??Defaults(oldPrefs||isolated);
  }
  internal string Label(){return ThemeLabels[Array.IndexOf(Themes,Theme)];}
 }
 internal sealed class AppearanceDialog : Form {
  readonly ComboBox layout,artStyle,language;readonly CheckBox calm,motion;readonly Button ok;
  internal AppearanceSettings Chosen {get;private set;}
  internal bool QuietChoice{get{return calm.Checked;}}
  internal bool MotionChoice{get{return motion.Checked;}}
  internal string LanguageChoice{get{return L.Codes[language.SelectedIndex];}} internal bool PostcardChoice{get{return artStyle.SelectedIndex==1;}}
  internal AppearanceDialog(AppearanceSettings current,bool quiet=false,bool reducedMotion=false,bool postcard=false){
   Rockmen.Theme.Base(this);Text="CoopHarbor · Настройки приложения";ClientSize=new Size(600,680);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
   var grid=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),ColumnCount=1,RowCount=2};grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(grid);
   var picks=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
   picks.Controls.Add(Rockmen.Theme.Label("Настройки приложения",20,true));picks.Controls.Add(Rockmen.Theme.Label("Язык приложения",11,true));language=Picker(L.Names,L.Codes,L.Current);language.AccessibleName=L.T("Язык приложения");picks.Controls.Add(language);picks.Controls.Add(Rockmen.Theme.Label("Расположение игр",11,true));
   layout=Picker(AppearanceSettings.LayoutLabels,AppearanceSettings.Layouts,current.Layout);layout.AccessibleName="Расположение игр";picks.Controls.Add(layout);
   picks.Controls.Add(Rockmen.Theme.Label("Изображение игры",11,true));artStyle=Picker(new[]{"Панорама","Открытка"},new[]{"Panorama","Postcard"},postcard?"Postcard":"Panorama");artStyle.AccessibleName="Вид шапки игры";picks.Controls.Add(artStyle);
   calm=new CheckBox{Text="Спокойный режим / Без фона",AutoSize=true,Checked=quiet,Margin=new Padding(0,8,0,6)};motion=new CheckBox{Text="Без анимации подсказок",AutoSize=true,Checked=reducedMotion,Margin=new Padding(0,0,0,15)};picks.Controls.Add(calm);picks.Controls.Add(motion);
   var info=Rockmen.Theme.Label("Цветовая тема переключается кнопкой рядом с шестерёнкой. Серверы, миры и их процессы не затрагиваются.",10);info.MaximumSize=new Size(445,0);info.ForeColor=Rockmen.Theme.Muted;picks.Controls.Add(info);
   var diag=Rockmen.Theme.Button("Диагностика и отчёты",(o,e)=>{using(var f=new DiagnosticWindow()){if(Location.X < -30000&&!ShowInTaskbar){f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-32000,-32000);f.ShowInTaskbar=false;}else f.StartPosition=FormStartPosition.CenterParent;f.ShowDialog(this);}});diag.Name="OpenDiagnostics";picks.Controls.Add(diag);
   var updates=Rockmen.Theme.Button("Проверить обновления",(o,e)=>UpdateCenter.Show(this));updates.Name="OpenUpdates";picks.Controls.Add(updates);
   grid.Controls.Add(picks,0,0);
   var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
   ok=Rockmen.Theme.Button("Применить",(o,e)=>{Chosen=new AppearanceSettings("Harbor",current.Theme,AppearanceSettings.Layouts[layout.SelectedIndex]);DialogResult=DialogResult.OK;Close();},true);
   var cancel=Rockmen.Theme.Button("Отмена",(o,e)=>{DialogResult=DialogResult.Cancel;Close();});buttons.Controls.Add(ok);buttons.Controls.Add(cancel);
   grid.Controls.Add(buttons,0,1);AcceptButton=ok;CancelButton=cancel;
  }
  static ComboBox Picker(string[] labels,string[] values,string value){var cb=new ComboBox{Width=360,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(0,0,0,14),Font=Rockmen.Theme.Font(11)};cb.Items.AddRange(L.Many(labels).Cast<object>().ToArray());cb.SelectedIndex=Math.Max(0,Array.IndexOf(values,value));return cb;}
 }
}
