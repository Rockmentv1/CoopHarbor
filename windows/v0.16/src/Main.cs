using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.CompilerServices;
namespace Rockmen {
static class Theme {
 static GamePalette palette=GamePalette.For(null);
 public static Color BG {get{return palette.BG;}}public static Color Card {get{return palette.Card;}}public static Color Side {get{return palette.Side;}}public static Color Ink {get{return palette.Ink;}}public static Color Muted {get{return palette.Muted;}}public static Color Accent {get{return palette.Accent;}}public static Color Primary {get{return palette.Primary;}}public static Color Border {get{return palette.Border;}}public static Color Warm {get{return palette.Warm;}}
 static Color Map(Color c,GamePalette old,GamePalette next){if(c==old.BG)return next.BG;if(c==old.Card)return next.Card;if(c==old.Side)return next.Side;if(c==old.Ink)return next.Ink;if(c==old.Muted)return next.Muted;if(c==old.Accent)return next.Accent;if(c==old.Primary)return next.Primary;if(c==old.Border)return next.Border;if(c==old.Warm)return next.Warm;return c;}
 sealed class ButtonRole{public bool Primary;}
 static readonly ConditionalWeakTable<Button,ButtonRole> buttonRoles=new ConditionalWeakTable<Button,ButtonRole>();
 static void StyleButton(Button b,GamePalette p,bool primary){Color bg=primary?p.Primary:p.Card,fg=primary?Color.White:p.Ink,border=primary?p.Primary:p.Border;if(b.BackColor!=bg)b.BackColor=bg;if(b.ForeColor!=fg)b.ForeColor=fg;b.UseVisualStyleBackColor=false;b.FlatAppearance.BorderColor=border;b.FlatAppearance.MouseOverBackColor=bg;b.FlatAppearance.MouseDownBackColor=bg;}
 static bool SystemSurface(Color c){return c==SystemColors.Window||c==SystemColors.Control||c==SystemColors.ControlLight||c==SystemColors.ControlLightLight;}
 static void Recolour(Control c,GamePalette old,GamePalette next){
  Color beforeBg=c.BackColor,beforeFg=c.ForeColor;var b=c as Button;ButtonRole role;
  if(b!=null&&buttonRoles.TryGetValue(b,out role))StyleButton(b,next,role.Primary);
  else{
   Color bg=Map(beforeBg,old,next),fg=Map(beforeFg,old,next);
   if(c is TextBoxBase||c is ComboBox||c is NumericUpDown||c is ListBox||c is ListView){if(SystemSurface(bg))bg=next.Card;if(fg==SystemColors.WindowText||fg==SystemColors.ControlText)fg=next.Ink;}
   else if(SystemSurface(bg)&&!(c is Form))bg=next.BG;
   if(fg==SystemColors.ControlText||fg==SystemColors.WindowText)fg=next.Ink;
   if(c.BackColor!=bg)c.BackColor=bg;if(c.ForeColor!=fg)c.ForeColor=fg;
  }
  foreach(Control child in c.Controls)Recolour(child,old,next);
 }
 public static void Select(Control root,string game){var old=palette;palette=GamePalette.For(game);if(root!=null){root.SuspendLayout();try{Recolour(root,old,palette);}finally{root.ResumeLayout(true);}}}
 public static Font Font(float size,FontStyle style=FontStyle.Regular){return new Font("Segoe UI",size,style);}
 public static Label Label(string t,int size=11,bool bold=false){return new Label{Text=t,AutoSize=true,ForeColor=Ink,Font=Font(size,bold?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(0,0,0,8)};}
 public static Button Button(string t,EventHandler click,bool primary=false){
  var b=new StableButton{Text=t,AutoSize=true,MinimumSize=new Size(130,42),Height=42,FlatStyle=FlatStyle.Flat,BackColor=primary?Primary:Card,ForeColor=primary?Color.White:Ink,Font=Font(11,FontStyle.Bold),Margin=new Padding(0,0,9,10),Padding=new Padding(12,2,12,2),Cursor=Cursors.Hand};
  buttonRoles.Add(b,new ButtonRole{Primary=primary});StyleButton(b,palette,primary);b.FlatAppearance.BorderSize=1;if(click!=null)b.Click+=click;return b;
 }
 public static TextBox Box(string text="",bool password=false){return new TextBox{Text=text,UseSystemPasswordChar=password,Font=Font(11),BorderStyle=BorderStyle.FixedSingle,ForeColor=Ink,BackColor=Card,Dock=DockStyle.Fill,Margin=new Padding(0,4,0,8)};}
 public static void Base(Form f){f.Font=Font(11);f.ForeColor=Ink;f.BackColor=BG;f.AutoScaleMode=AutoScaleMode.Dpi;f.StartPosition=FormStartPosition.CenterScreen;f.Shown+=(s,e)=>{if(!f.IsDisposed)Recolour(f,palette,palette);};}
 public static void Error(IWin32Window o,Exception e){DiagnosticReport.Record("fault","ui.callback",null,e);MessageBox.Show(o,e.Message,"CoopHarbor · не выполнено",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 public static bool Confirm(IWin32Window o,string t){return MessageBox.Show(o,t,"CoopHarbor · подтверждение",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
}
sealed class Wizard : Form {
 HelpGuide help;HelpOfferClock helpClock;System.Windows.Forms.Timer helpTimer;Panel helpScroller;bool helpSmoke;
 ComboBox game,asaMap;Label asaMapCaption,clusterWizardCaption;CheckBox clusterWizard;public bool OpenClusterOnFinish{get{return game.SelectedItem!=null&&((Game)game.SelectedItem).Key=="asa"&&clusterWizard.Checked;}}TextBox name,world,map,pass,admin,root;NumericUpDown port,players;Label info,mapHint,mapCaption,adminCaption,licenseCaption,termsCaption,draftStatus;Button create;CheckBox license;
 public Instance CreatedInstance;public string Root {get;private set;}
 readonly bool existingQa;public Wizard(string existing,string selectedGame=null,Func<TimeSpan> helpTestClock=null,bool autoHelp=false){helpSmoke=helpTestClock!=null;helpClock=new HelpOfferClock(helpTestClock??HelpOfferClock.MonoNow);existingQa=!String.IsNullOrEmpty(existing)&&QaBoundary.IsQaRoot(existing);
  Theme.Base(this);Text="CoopHarbor · Новый сервер";Size=new Size(760,780);MinimumSize=new Size(650,660);if(!helpSmoke){var wa=Screen.FromPoint(Cursor.Position).WorkingArea;Width=Math.Min(Width,wa.Width);Height=Math.Min(Height,wa.Height);}MaximizeBox=false;
  var outer=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(27),ColumnCount=1,RowCount=3};outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(outer);
  var title=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,AutoSize=true,WrapContents=false};title.Controls.Add(Theme.Label("Создайте свой игровой мир",23,true));title.Controls.Add(Theme.Label("Выберите игру и задайте несколько параметров. Скачивания пока не будет.",11));outer.Controls.Add(title);
  var scroller=new Panel{AutoScroll=true,Dock=DockStyle.Fill,BackColor=Theme.BG};helpScroller=scroller;outer.Controls.Add(scroller);
  var grid=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Dock=DockStyle.Top,Padding=new Padding(0,13,16,0)};grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,182));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroller.Controls.Add(grid);
  game=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Font=Theme.Font(12),Margin=new Padding(0,4,0,8)};game.Items.AddRange(Game.All.Cast<object>().ToArray());
  Add(grid,"1. Игра",game);
  info=Theme.Label("",10);info.MaximumSize=new Size(420,0);info.ForeColor=Theme.Muted;Add(grid,"",info);
  name=Theme.Box("MyWorld");Add(grid,"2. Название сервера",name);
  world=Theme.Box("MyWorld");world.ReadOnly=true;Add(grid,"3. Внутреннее имя мира",world);
  var sameName=new CheckBox{Text="Создавать безопасное внутреннее имя автоматически",Checked=true,AutoSize=true,MaximumSize=new Size(420,0)};Add(grid,"",sameName);
  var wh=Theme.Label("Можно написать «Мой мир» в названии. Внутреннее имя Moy-mir нужно игре; меняйте его вручную только при необходимости.",10);wh.MaximumSize=new Size(420,0);Add(grid,"",wh);
  Action autoWorld=()=>{if(sameName.Checked)world.Text=WorldNameDraft.FromDisplay(name.Text,game.SelectedItem==null?"valheim":((Game)game.SelectedItem).Key);};
  name.TextChanged+=(a,b)=>{autoWorld();CheckDraft();};world.TextChanged+=(a,b)=>CheckDraft();
  sameName.CheckedChanged+=(a,b)=>{world.ReadOnly=sameName.Checked;autoWorld();CheckDraft();};
  map=Theme.Box("");mapCaption=Add(grid,"Карта 7 Days to Die",map);map.Visible=false;mapCaption.Visible=false;
  asaMap=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDown,MaxLength=72};asaMap.Items.AddRange(AsaCluster.StockMaps);asaMap.SelectedIndex=0;asaMapCaption=Add(grid,"Карта ARK",asaMap);asaMap.Visible=asaMapCaption.Visible=false;clusterWizard=new CheckBox{Text="Сразу настроить переход между картами",AutoSize=true};clusterWizardCaption=Add(grid,"Кластер",clusterWizard);mapHint=Theme.Label("",10);mapHint.MaximumSize=new Size(420,0);mapHint.ForeColor=Theme.Muted;Add(grid,"",mapHint);
  pass=Theme.Box("123456",true);Add(grid,"4. Пароль входа",pass);
  var passHelp=Theme.Label("123456 предложен только для нового закрытого мира друзей. Слабый пароль: для Интернета замените на уникальный (латиница, цифры, - и _).",10);passHelp.MaximumSize=new Size(420,0);passHelp.ForeColor=Theme.Muted;Add(grid,"",passHelp);
  admin=Theme.Box("",true);adminCaption=Add(grid,"Пароль администратора",admin);
  var reveal=new CheckBox{Text="Показать пароли",AutoSize=true,Margin=new Padding(0,5,0,7)};reveal.CheckedChanged+=(a,b)=>{pass.UseSystemPasswordChar=!reveal.Checked;admin.UseSystemPasswordChar=!reveal.Checked;};Add(grid,"",reveal);
  port=new NumericUpDown{Minimum=1024,Maximum=65532,Value=2456,Dock=DockStyle.Fill,Font=Theme.Font(11),Margin=new Padding(0,4,0,8)};Add(grid,"5. Порт",port);
  players=new NumericUpDown{Minimum=1,Maximum=100,Value=10,Dock=DockStyle.Fill,Font=Theme.Font(11),Margin=new Padding(0,4,0,8)};Add(grid,"Игроков",players);
  root=Theme.Box(String.IsNullOrEmpty(existing)?Engine.DefaultRoot:existing);root.ReadOnly=!String.IsNullOrEmpty(existing);Add(grid,"6. Папка игровых данных",root);
  var rootHelp=Theme.Label("Отдельная короткая папка на локальном диске с буквами A–Z, цифрами, - и _. Сама программа остаётся в своей папке.",10);rootHelp.MaximumSize=new Size(420,0);rootHelp.ForeColor=Theme.Muted;Add(grid,"",rootHelp);
  license=new CheckBox{Text="Прочитал условия: только личный хостинг ARK ASA",AutoSize=true,Visible=false,Margin=new Padding(0,5,0,5)};licenseCaption=Add(grid,"",license);
  var terms=new LinkLabel{Text="Условия ARK ASA (Steam)",AutoSize=true,Visible=false,Font=Theme.Font(10),LinkColor=Theme.Accent};terms.LinkClicked+=(a,b)=>{try{Process.Start(Game.By("asa").Source);}catch(Exception ex){Theme.Error(this,ex);}};termsCaption=Add(grid,"",terms);draftStatus=Theme.Label("",11,true);draftStatus.MaximumSize=new Size(420,0);Add(grid,"Проверка",draftStatus);
  game.SelectedIndexChanged+=(a,b)=>{
   if(game.SelectedItem==null)return;var g=(Game)game.SelectedItem;helpClock.Select(g.Key);if(help!=null)help.Guard(()=>help.CloseGuide());
   port.Value=g.Port;players.Enabled=g.Key!="valheim";players.Value=g.Key=="valheim"?10:8;admin.Enabled=g.HasAdmin;admin.Visible=g.HasAdmin;adminCaption.Visible=g.HasAdmin;map.Enabled=false;map.Visible=false;mapCaption.Visible=false;
   if(g.HasAdmin&&String.IsNullOrEmpty(admin.Text))admin.Text=Safe.NewNonce().Substring(0,20);
   clusterWizard.Visible=clusterWizardCaption.Visible=asaMap.Visible=asaMapCaption.Visible=g.Key=="asa";license.Visible=g.Key=="asa";licenseCaption.Visible=g.Key=="asa";terms.Visible=g.Key=="asa";termsCaption.Visible=g.Key=="asa";license.Checked=false;
   info.Text=g.Info+"\nОценка запаса при первой установке: "+g.GiB+" ГиБ. Фактический SteamCMD может потребовать больше.";
   mapHint.Text=g.Key=="asa"?"Одна карта = один сервер. После создания откройте «Кластер ARK», чтобы присоединить вторую карту и настроить переход игроков.":g.Key=="7dtd"?"Карта выбирается после установки по фактическим map_info.xml. Имя мира = GameName.":g.Key=="pz"?"Это ServerName и имя файлов сохранения.":"Латинское имя файла мира, до 40 символов.";autoWorld();CheckDraft();
  };
  game.SelectedIndex=Math.Max(0,Array.FindIndex(Game.All,g=>g.Key==selectedGame));
  var bottom=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,AutoSize=true,WrapContents=false,Padding=new Padding(0,15,0,0)};
  create=Theme.Button("Создать сервер",Create,true);bottom.Controls.Add(create);bottom.Controls.Add(Theme.Button("Отмена",(a,b)=>Close()));var bottomStack=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,RowCount=2,Margin=new Padding(0)};help=new HelpGuide(600,WizardHelpSteps,()=>helpClock.Manual(),()=>{if(help.Target!=null&&helpScroller.Contains(help.Target))helpScroller.ScrollControlIntoView(help.Target);},null,()=>GamePalette.ReduceMotion);bottomStack.Controls.Add(help,0,0);bottomStack.Controls.Add(bottom,0,1);outer.Controls.Add(bottomStack);AcceptButton=create;pass.TextChanged+=(a,b)=>CheckDraft();admin.TextChanged+=(a,b)=>CheckDraft();root.TextChanged+=(a,b)=>CheckDraft();asaMap.TextChanged+=(a,b)=>CheckDraft();license.CheckedChanged+=(a,b)=>CheckDraft();CheckDraft();
  helpTimer=new System.Windows.Forms.Timer{Interval=3000};helpTimer.Tick+=(a,b)=>OfferHelp(Form.ActiveForm==this&&Enabled&&WindowState!=FormWindowState.Minimized&&!Application.OpenForms.Cast<Form>().Any(f=>f!=this&&f.Modal&&f.Visible&&f.Owner==this));Shown+=(a,b)=>{helpClock.Begin(((Game)game.SelectedItem).Key);if(!helpSmoke){OfferHelp(true);helpTimer.Start();}if(autoHelp)help.Guard(()=>help.Start());};Activated+=(a,b)=>{if(!helpSmoke)OfferHelp(true);};Deactivate+=(a,b)=>{if(!helpSmoke)helpClock.Tick(false);};FormClosed+=(a,b)=>{helpClock.End();help.Guard(()=>help.CloseGuide());helpTimer.Stop();helpTimer.Dispose();};
 }
 void OfferHelp(bool active){help.Guard(()=>{if(helpClock.Tick(active))help.Invite();});}
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==Keys.Escape&&help!=null&&help.CloseGuide())return true;return base.ProcessCmdKey(ref msg,keyData);}
 internal bool SmokeHelpEscape(){Message m=new Message();return ProcessCmdKey(ref m,Keys.Escape);}
 internal HelpGuide SmokeHelp{get{if(!helpSmoke)throw new InvalidOperationException();return help;}} internal string SmokeWizardGame{get{if(!helpSmoke)throw new InvalidOperationException();return ((Game)game.SelectedItem).Key;}}
 internal void SmokeHelpTick(bool active){if(!helpSmoke)throw new InvalidOperationException();OfferHelp(active);}
 internal void SmokeHelpSelect(string key){if(!helpSmoke)throw new InvalidOperationException();game.SelectedIndex=Array.FindIndex(Game.All,g=>g.Key==key);}
 List<HelpStep> WizardHelpSteps(){var g=(Game)game.SelectedItem;var s=new List<HelpStep>();s.Add(new HelpStep(game,"Выберите игру",g.Name+": нажмите стрелку справа и выберите нужную игру. Список меняет поля ниже. Здесь создаётся только профиль, загрузка будет позже."));s.Add(new HelpStep(name,"Имя сервера", "Введите название, которое друзья узнают в списке серверов. Например: «Наш кооператив». Для существующего мира импортируйте сохранение — не создавайте поверх него новый мир."));
  if(g.Key=="asa"){s.Add(new HelpStep(asaMap,"Карта ARK", "Выберите The Island или другую карту ARK: Survival Ascended. Одна карта — один профиль; перемещение между картами настраивается позднее в кластере."));s.Add(new HelpStep(license,"Условия ASA", "Прочитайте условия личного хостинга ASA. Если согласны, самостоятельно поставьте отметку рядом с условиями. Без неё создание профиля будет недоступно."));}
  else if(g.Key=="7dtd")s.Add(new HelpStep(mapHint,"Карта 7 Days to Die", "После загрузки в «Настройки мира» появятся установленные карты. Можно выбрать готовую карту или RWG, если это поддержано версией. Имя сохранения — GameName."));
  else if(g.Key=="pz")s.Add(new HelpStep(world,"Мир Project Zomboid", "Внутреннее имя мира автоматически формируется латиницей. Для ручного ввода снимите отметку ниже; оно определяет имя файлов сервера. Для переноса Host-сохранения используйте мастер импорта; моды добавьте после первого успешного входа."));
  else s.Add(new HelpStep(world,"Мир Valheim", "Имя мира формируется латиницей автоматически. Для ручного ввода снимите отметку ниже. Для уже существующего мира сначала создайте пустой профиль, затем импортируйте его сохранение до первого запуска."));
  s.Add(new HelpStep(pass,"Пароль игроков", "Введите пароль, который сообщите только друзьям. Он отличается от пароля администратора. Для внешнего доступа используйте уникальный пароль."));if(g.HasAdmin&&admin.Visible)s.Add(new HelpStep(admin,"Пароль администратора","Задайте отдельный пароль для управления сервером. Не передавайте его обычным игрокам; права другим людям можно выдать в настройках профиля."));s.Add(new HelpStep(port,"Порт сервера", "Оставьте предложенный порт, если это первый сервер игры. Для второго профиля выберите свободный порт. В другой сети потребуется отдельно настроить подключение."));s.Add(new HelpStep(root,"Папка данных", "Введите короткий путь к папке на диске с достаточным местом, например D:\\CoopData. Если папка уже задана, оставьте её. Не выбирайте папки существующих профилей и копий."));s.Add(new HelpStep(create,"Создать сервер", "Если под полями написано «Можно создать сервер», нажмите выделенную кнопку. После подтверждения появится профиль слева: выберите его, затем скачайте сервер."));return s;}
 void CheckDraft(){if(create==null||game.SelectedItem==null)return;var g=(Game)game.SelectedItem;string problem=WorldNameDraft.Error(g.Key,name.Text.Trim(),world.Text.Trim(),pass.Text,admin.Text,license.Checked,root.Text.Trim());if(problem==""&&g.Key=="asa"&&!System.Text.RegularExpressions.Regex.IsMatch(asaMap.Text??"",@"\A[A-Za-z][A-Za-z0-9_]{0,68}_WP\z"))problem="Выберите карту ARK из списка или введите её точный внутренний идентификатор.";create.Enabled=problem=="";draftStatus.Text=problem==""?"Всё заполнено. Можно создать сервер.":problem;draftStatus.ForeColor=problem==""?Theme.Accent:Theme.Muted;}
 Label Add(TableLayoutPanel p,string label,Control input){
  int row=p.RowCount;p.RowCount++;p.RowStyles.Add(new RowStyle(SizeType.AutoSize));var l=Theme.Label(label,10,true);l.Margin=new Padding(0,7,8,7);p.Controls.Add(l,0,row);p.Controls.Add(input,1,row);return l;
 }
 void Create(object o,EventArgs e){
  try{
   var g=(Game)game.SelectedItem;string r=Safe.DataRoot(root.Text.Trim());
   if(g.Key=="asa"&&!license.Checked)throw new InvalidOperationException("Сначала прочитайте применимые условия ARK ASA.");
   var s=new ServerSettings{Schema=g.Key=="asa"?6:g.Key=="pz"||g.Key=="7dtd"?7:5,Id=(existingQa?"qa-":"")+g.Key+"-"+Guid.NewGuid().ToString("N").Substring(0,12),GameKey=g.Key,Name=name.Text.Trim(),World=world.Text.Trim(),MapName="",AsaMap=g.Key=="asa"?asaMap.Text.Trim():"",PasswordProtected=Safe.Encrypt(pass.Text),AdminProtected=Safe.Encrypt(g.HasAdmin?admin.Text:""),Port=(int)port.Value,MaxPlayers=(int)players.Value};
   if(g.Key=="asa"&&String.IsNullOrEmpty(s.AsaMap))throw new InvalidOperationException("Выберите или введите идентификатор карты ASA.");Safe.Validate(s);
   helpClock.Tick(false);if(!Theme.Confirm(this,"Создать новый отдельный экземпляр "+g.Name+" в папке\n"+r+"\\instances?\n\nИгра не скачивается и сервер не запускается. Существующие экземпляры не изменяются."))return;
   CreatedInstance=Engine.Create(r,s);helpClock.End();Root=r;DialogResult=DialogResult.OK;Close();
  }catch(Exception ex){Theme.Error(this,ex);}
 }
}

public sealed class MainWindow : Form {
 sealed class NavRow {public string GameKey;public Instance Item;}
 Button addServer;HelpGuide help;readonly Dictionary<string,Bitmap> navIcons=new Dictionary<string,Bitmap>(); ScrollableControl contextScroller; TableLayoutPanel rightSurface; Button appearanceButton,themeButton,modeButton,gameHelpButton,copyPlayerPassword; Label playerPasswordStatus; internal Action<Wizard> SmokeWizardOpened; internal Action<BasicSettingsWindow> SmokeBasicOpened; internal Action<string> SmokePasswordCopied; TableLayoutPanel navTiles; readonly Dictionary<string,Button> navTileButtons=new Dictionary<string,Button>();TableLayoutPanel layoutPanel,homeGrid,homeSteps;readonly Dictionary<string,Button> homeTiles=new Dictionary<string,Button>(StringComparer.Ordinal);bool? showingHomeTiles;
 string root,appOptions,selectedGame;ListBox list;ThemeArt art;Panel progressPanel;SolidProgress progressBar;Label progressText,progressRaw;CheckBox quietMode,liveConsole;Button refreshLog;Label connectionTitle,connectionLocal,connectionLan,connectionInfo;Button copyLocal,copyLan;AppOptions preferences=new AppOptions();HashSet<string> expanded=new HashSet<string>();Label header,subtitle,state,network,storage,footer,logtitle;RichTextBox log;Panel welcome; FlowLayoutPanel actions;
 Button copyCenter,advancedToggle,localSeed,asaRcon,asaSchedule,cluster,asaLaunch,overrides,install,start,stop,update,backup,import,repair,folder,passwords,mods,settings,migration,changePass,protection,adopt,otherServers,admins,recover;bool busy,refreshing,streamingSteam;volatile bool closing;readonly int uiThread=Thread.CurrentThread.ManagedThreadId;DateTime lastProgressUtc;SteamProgress lastProgress;System.Windows.Forms.Timer timer;List<Instance> items=new List<Instance>();bool smoke,showAdvanced;string visualInstance,summaryText,preferredLan="";DateTime nextNetRefresh=DateTime.MinValue,nextStorageRefresh=DateTime.MinValue;string cachedStorage="";readonly Dictionary<string,string> navStatus=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);readonly Dictionary<Control,bool> enabledState=new Dictionary<Control,bool>(),visibleState=new Dictionary<Control,bool>();readonly StableLogBatch logBatch=new StableLogBatch();List<FileTailCursor> cursors=new List<FileTailCursor>();readonly object progressGate=new object();SteamProgress pendingProgress;bool progressDirty;int uiChanges,logAppends,logResets,navRefreshes,themeChanges;
 readonly FaultBoundary sectors;readonly HashSet<string> injected=new HashSet<string>();Button retryFaults;string statusSummary="",statusSummaryKey="";
 readonly bool qaMode;public MainWindow(bool smokeMode=false,string qaRoot=null){
  smoke=smokeMode;var faultJournal=new FaultJournal(Engine.AppDir,smokeMode?"smoke-ui-faults.log":"ui-faults.log");sectors=new FaultBoundary(faultJournal.Write,FaultChanged,null,smokeMode?(Action<string>)(key=>{if(injected.Contains(key))throw new IOException("Synthetic fault; secret=NEVER_LOG");}):null,()=>selectedGame);showAdvanced=smokeMode;qaMode=qaRoot!=null;Theme.Select(null,null);SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);Theme.Base(this);if(smoke){StartPosition=FormStartPosition.Manual;Location=new Point(-32000,-32000);ShowInTaskbar=false;}Text=qaMode?"CoopHarbor 0.16 · ИЗОЛИРОВАННЫЙ ТЕСТ":"CoopHarbor 0.16 · Игровые серверы";Width=1240;Height=900;MinimumSize=new Size(970,660);if(!smoke){var wa=Screen.FromPoint(Cursor.Position).WorkingArea;Width=Math.Min(Width,wa.Width);Height=Math.Min(Height,wa.Height);}
  appOptions=Safe.Sub(Engine.AppDir,"options-v0.16.xml");if(qaMode){root=QaBoundary.Validate(qaRoot);preferences.Root=root;preferences.QuietMode=true;preferences.ShowGameImages=false;}
  string loadOptions=File.Exists(appOptions)?appOptions:(File.Exists(Safe.Sub(Engine.AppDir,"options-v0.7.xml"))?Safe.Sub(Engine.AppDir,"options-v0.7.xml"):Safe.Sub(Engine.AppDir,"options-v0.5.xml"));if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.8.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.8.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.9.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.9.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.10.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.10.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.11.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.11.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.12.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.12.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.12.1.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.12.1.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.13.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.13.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.14.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.14.xml");if(!File.Exists(appOptions)&&File.Exists(Safe.Sub(Engine.AppDir,"options-v0.15.xml")))loadOptions=Safe.Sub(Engine.AppDir,"options-v0.15.xml");if(!smoke&&!qaMode&&File.Exists(loadOptions)){try{preferences=Safe.Read<AppOptions>(loadOptions);root=preferences.Root;if(!String.IsNullOrEmpty(root))Safe.DataRoot(root);}catch(Exception ex){Theme.Error(this,ex);root=null;}}
  showAdvanced=smoke||preferences.AdvancedMode;var initialAppearance=AppearanceSettings.Choose(preferences,Engine.AppDir,!smoke&&!qaMode&&File.Exists(loadOptions),smoke||qaMode);initialAppearance.Apply(preferences);GamePalette.Configure("Harbor",initialAppearance.Theme);GamePalette.ReduceMotion=preferences.QuietMode||preferences.ReducedMotion;Theme.Select(this,null);
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};layoutPanel=layout;layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,315));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(layout);
  var rail=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Theme.Side,ColumnCount=1,RowCount=9,Padding=new Padding(25,27,17,20)};
  rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));rail.RowStyles.Add(new RowStyle(SizeType.Percent,100));rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));rail.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(rail,0,0);
  var brand=Theme.Label("CoopHarbor",22,true);try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}brand.ForeColor=Theme.Accent;rail.Controls.Add(brand);
  var tag=Theme.Label("Свой сервер. Просто.",12);tag.ForeColor=Theme.Muted;tag.Margin=new Padding(0,0,0,28);rail.Controls.Add(tag);
  addServer=Theme.Button("+  Новый сервер",(a,b)=>sectors.Run("ui.wizard",()=>Add(a,b),true),true);addServer.Name="NewServer";addServer.Dock=DockStyle.Fill;rail.Controls.Add(addServer);
  var home=Theme.Button("Все игры · нейтрально",(o,e)=>ReturnHome());home.Dock=DockStyle.Fill;rail.Controls.Add(home);
  list=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=Theme.Side,ForeColor=Theme.Ink,Font=Theme.Font(11),IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=53};
  list.DrawItem+=DrawItem;list.SelectedIndexChanged+=(o,e)=>{if(!refreshing)SelectNavigation();};list.MouseClick+=(o,e)=>{int n=list.IndexFromPoint(e.Location);if(n>=0&&((NavRow)list.Items[n]).Item==null)ToggleGroup(((NavRow)list.Items[n]).GameKey);};list.KeyDown+=(o,e)=>{var n=list.SelectedItem as NavRow;if(e.KeyCode==Keys.Enter&&n!=null&&n.Item==null){ToggleGroup(n.GameKey);e.Handled=true;}};var navSurface=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0)};navSurface.RowStyles.Add(new RowStyle(SizeType.AutoSize));navSurface.RowStyles.Add(new RowStyle(SizeType.Percent,100));navTiles=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,AutoSize=true,Margin=new Padding(0,0,0,5),Visible=false};navTiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));navTiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));int tileNo=0;foreach(var g in Game.All){string k=g.Key;var b=Theme.Button(k=="asa"?"ARK ASA":g.Name,(o,e)=>ChooseTile(k));b.AutoSize=false;b.MinimumSize=new Size(0,48);b.Height=48;b.Font=Theme.Font(9,FontStyle.Bold);b.Padding=new Padding(2);b.Margin=new Padding(2);b.Dock=DockStyle.Fill;navTiles.Controls.Add(b,tileNo%2,tileNo/2);navTileButtons.Add(k,b);tileNo++;}navSurface.Controls.Add(navTiles,0,0);navSurface.Controls.Add(list,0,1);rail.Controls.Add(navSurface,0,4);
  storage=Theme.Label("",10);storage.ForeColor=Theme.Muted;storage.MaximumSize=new Size(266,0);rail.Controls.Add(storage,0,7);
  quietMode=new CheckBox{Text="Спокойный режим / Без фона",Checked=preferences.QuietMode,AutoSize=true,MaximumSize=new Size(270,0),ForeColor=Theme.Ink,Margin=new Padding(0,8,0,0)};quietMode.CheckedChanged+=(o,e)=>{preferences.QuietMode=quietMode.Checked;preferences.ShowGameImages=!quietMode.Checked;GamePalette.ReduceMotion=preferences.QuietMode||preferences.ReducedMotion;ApplyGameTheme(selectedGame);SavePreferences();};
  help=new HelpGuide(270,MainHelpSteps,null,()=>{if(contextScroller!=null&&help.Target!=null&&contextScroller.Contains(help.Target)){contextScroller.PerformLayout();contextScroller.ScrollControlIntoView(help.Target);var p=contextScroller.PointToClient(help.Target.PointToScreen(Point.Empty));int y=p.Y<0?p.Y:p.Y+help.Target.Height>contextScroller.ClientSize.Height?p.Y+help.Target.Height-contextScroller.ClientSize.Height:0;if(y!=0){var old=contextScroller.AutoScrollPosition;contextScroller.AutoScrollPosition=new Point(-old.X,Math.Max(0,-old.Y+y));}}},sectors,()=>preferences.QuietMode||preferences.ReducedMotion);rail.Controls.Add(help,0,8);
  var right=new TableLayoutPanel{Dock=DockStyle.Top,AutoScroll=false,Padding=new Padding(29,20,29,18),ColumnCount=1,RowCount=9};rightSurface=right;for(int n=0;n<7;n++)right.RowStyles.Add(new RowStyle(SizeType.AutoSize));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.AutoSize));var contentArea=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=new Padding(0),ColumnCount=1,RowCount=2};contentArea.RowStyles.Add(new RowStyle(SizeType.Absolute,48));contentArea.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.Controls.Add(contentArea,1,0);var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,6,25,0),Margin=new Padding(0)};appearanceButton=Theme.Button("⚙",(o,e)=>sectors.Run("ui.appearance",OpenAppearance,true));appearanceButton.Name="AppSettings";appearanceButton.AccessibleName="Настройки приложения";appearanceButton.AutoSize=false;appearanceButton.MinimumSize=new Size(44,34);appearanceButton.Size=new Size(44,34);appearanceButton.Font=new Font("Segoe UI Symbol",17);appearanceButton.Padding=new Padding(0);appearanceButton.Margin=new Padding(5,0,0,0);themeButton=Theme.Button("◐",(o,e)=>sectors.Run("ui.appearance",ToggleTheme,true));themeButton.Name="ToggleTheme";themeButton.AutoSize=false;themeButton.MinimumSize=new Size(117,34);themeButton.Size=new Size(117,34);themeButton.Font=Theme.Font(10,FontStyle.Bold);themeButton.Padding=new Padding(3);themeButton.Margin=new Padding(5,0,0,0);var tips=new ToolTip();tips.SetToolTip(appearanceButton,"Настройки приложения");toolbar.Controls.Add(appearanceButton);toolbar.Controls.Add(themeButton);modeButton=Theme.Button("Режим: простой",(o,e)=>sectors.Run("ui.mode",ToggleAdvanced,true));modeButton.Name="ViewMode";modeButton.AutoSize=false;modeButton.MinimumSize=new Size(170,34);modeButton.Size=new Size(170,34);modeButton.Font=Theme.Font(10,FontStyle.Bold);modeButton.Padding=new Padding(3);modeButton.Margin=new Padding(5,0,0,0);toolbar.Controls.Add(modeButton);gameHelpButton=Theme.Button("Помощь",(o,e)=>help.Guard(()=>help.Start()));gameHelpButton.Name="GameHelp";gameHelpButton.AutoSize=false;gameHelpButton.MinimumSize=new Size(190,34);gameHelpButton.Size=new Size(190,34);gameHelpButton.Font=Theme.Font(10,FontStyle.Bold);gameHelpButton.Padding=new Padding(3);gameHelpButton.Margin=new Padding(5,0,0,0);toolbar.Controls.Add(gameHelpButton);contentArea.Controls.Add(toolbar,0,0);var viewport=new Panel{AutoScroll=true,Dock=DockStyle.Fill,Margin=new Padding(0)};contextScroller=viewport;viewport.Controls.Add(right);contentArea.Controls.Add(viewport,0,1);viewport.SizeChanged+=(o,e)=>ApplyAppearanceGeometry();
  art=new ThemeArt{Dock=DockStyle.Top,Height=210,Margin=new Padding(0,0,0,10),ImageEnabled=false};right.Controls.Add(art,0,0);art.Postcard=preferences.PostcardStyle;
  var headline=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=false,ColumnCount=2,RowCount=1,Margin=new Padding(0),Padding=new Padding(19,22,18,8),BackColor=Color.Transparent};
  headline.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,49));headline.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,51));art.Controls.Add(headline);
  var titleStack=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=new Padding(0),BackColor=Color.Transparent};headline.Controls.Add(titleStack,0,0);header=Theme.Label("Добро пожаловать",26,true);header.MaximumSize=new Size(390,0);header.BackColor=Color.Transparent;titleStack.Controls.Add(header);
  var joinCard=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,RowCount=6,BackColor=Theme.Card,Padding=new Padding(12,9,12,6),Margin=new Padding(0,0,0,5)};
  connectionTitle=Theme.Label("Подключение",11,true);joinCard.Controls.Add(connectionTitle);
  var localRow=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,ColumnCount=2};localRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));localRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));connectionLocal=Theme.Label("На этом ПК: —",10);connectionLocal.MaximumSize=new Size(240,0);localRow.Controls.Add(connectionLocal);copyLocal=Theme.Button("Копировать",(o,e)=>CopyConnection(false));copyLocal.MinimumSize=new Size(80,26);copyLocal.Height=26;copyLocal.Padding=new Padding(5,0,5,0);copyLocal.Margin=new Padding(0,0,0,4);localRow.Controls.Add(copyLocal);joinCard.Controls.Add(localRow);
  var lanRow=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,ColumnCount=2};lanRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));lanRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));connectionLan=Theme.Label("Локальная сеть: —",10);connectionLan.MaximumSize=new Size(240,0);lanRow.Controls.Add(connectionLan);copyLan=Theme.Button("Копировать",(o,e)=>CopyConnection(true));copyLan.MinimumSize=new Size(80,26);copyLan.Height=26;copyLan.Padding=new Padding(5,0,5,0);copyLan.Margin=new Padding(0,0,0,4);lanRow.Controls.Add(copyLan);joinCard.Controls.Add(lanRow);playerPasswordStatus=Theme.Label("Пароль входа: —",11,true);playerPasswordStatus.Name="PlayerPasswordStatus";playerPasswordStatus.Margin=new Padding(0,2,0,2);joinCard.Controls.Add(playerPasswordStatus);copyPlayerPassword=Theme.Button("Скопировать пароль", (o,e)=>CopyPlayerPassword(),true);copyPlayerPassword.Name="CopyPlayerPassword";copyPlayerPassword.AccessibleName="Скопировать пароль входа текущего профиля";copyPlayerPassword.MinimumSize=new Size(150,33);copyPlayerPassword.Height=33;copyPlayerPassword.Padding=new Padding(5,0,5,0);copyPlayerPassword.Margin=new Padding(0,0,0,5);copyPlayerPassword.Dock=DockStyle.Fill;joinCard.Controls.Add(copyPlayerPassword);
  connectionInfo=Theme.Label("Внешний доступ не проверен.",9);connectionInfo.MaximumSize=new Size(360,0);joinCard.Controls.Add(connectionInfo);
  subtitle=Theme.Label("Разместите сервер на своём компьютере, без облака и сложных команд.",12);subtitle.ForeColor=Theme.Muted;subtitle.MaximumSize=new Size(365,0);subtitle.BackColor=Color.Transparent;titleStack.Controls.Add(subtitle);
  var statusRow=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=2,RowCount=1,Margin=new Padding(0,4,0,10)};statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));right.Controls.Add(statusRow,0,3);
  var sc=new Panel{Dock=DockStyle.Fill,MinimumSize=new Size(0,128),BackColor=Theme.Card,Padding=new Padding(15,10,15,8),Margin=new Padding(0,0,10,0)};
  var labels=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,Dock=DockStyle.Fill};sc.Controls.Add(labels);
  state=Theme.Label("Новый сервер",14,true);state.ForeColor=Theme.Accent;labels.Controls.Add(state);network=Theme.Label("Выберите игру в мастере слева.",10);network.MaximumSize=new Size(390,0);labels.Controls.Add(network);statusRow.Controls.Add(sc,0,0);joinCard.Margin=new Padding(0);statusRow.Controls.Add(joinCard,1,0);
  actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoSize=true,Padding=new Padding(0,2,0,0)};right.Controls.Add(actions,0,4);
  install=Theme.Button("Скачать и установить",(a,b)=>sectors.Run("install.ui",()=>Install(a,b),true),true);actions.Controls.Add(install);
  start=Theme.Button("Запустить",(a,b)=>sectors.Run("runtime.start-ui",()=>Start(a,b),true),true);actions.Controls.Add(start);
  stop=Theme.Button("Остановить",(a,b)=>sectors.Run("runtime.stop-ui",()=>Stop(a,b),true));actions.Controls.Add(stop);
  update=Theme.Button("Обновить",(a,b)=>sectors.Run("install.update-ui",()=>UpdateGame(a,b),true));actions.Controls.Add(update);
  backup=Theme.Button("Резервная копия",(a,b)=>sectors.Run("backup.ui",()=>BackupGame(a,b),true));actions.Controls.Add(backup);copyCenter=Theme.Button("Центр копий",(a,b)=>{var i=Selected;if(i==null)return;try{using(var f=new CopyDeskWindow(i)){if(smoke){f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-32000,-32000);f.ShowInTaskbar=false;}f.ShowDialog(this);}}catch(Exception ex){Theme.Error(this,ex);}});copyCenter.Name="openBackupCenter";actions.Controls.Add(copyCenter);
  import=Theme.Button("Импорт мира",(a,b)=>sectors.Run("backup.import-ui",()=>ImportGame(a,b),true));actions.Controls.Add(import);
  repair=Theme.Button("Проверить файлы",(a,b)=>sectors.Run("install.repair-ui",()=>RepairGame(a,b),true));actions.Controls.Add(repair);
  folder=Theme.Button("Папка сервера",OpenFolder);actions.Controls.Add(folder);
  passwords=Theme.Button("Пароли",ShowPasswords);actions.Controls.Add(passwords);
  changePass=Theme.Button("Изменить пароль",ChangePassword);actions.Controls.Add(changePass);
  mods=Theme.Button("Моды",(a,b)=>sectors.Run("mods.ui",()=>OpenMods(a,b),true));actions.Controls.Add(mods);
  localSeed=Theme.Button("Копировать готовую установку",OpenLocalSeed);actions.Controls.Add(localSeed);settings=Theme.Button("Настройки мира",(a,b)=>sectors.Run("settings.ui",()=>OpenSettings(a,b),true));actions.Controls.Add(settings);cluster=Theme.Button("Кластер ARK",OpenCluster);actions.Controls.Add(cluster);asaLaunch=Theme.Button("Параметры запуска ARK",OpenAsaStartup);actions.Controls.Add(asaLaunch);overrides=Theme.Button("Правила Game.ini",OpenOverrides);actions.Controls.Add(overrides);asaRcon=Theme.Button("Локальная консоль ARK (RCON)",OpenRcon);actions.Controls.Add(asaRcon);
  migration=Theme.Button("Найти и перенести мир",OpenMigration);actions.Controls.Add(migration);
  protection=Theme.Button("Защита мира",OpenProtection);actions.Controls.Add(protection);asaSchedule=Theme.Button("Расписание копий",(o,e)=>OpenAsa(i=>new AsaBackupWindow(i)));actions.Controls.Add(asaSchedule);
  adopt=Theme.Button("Перенести управление",AdoptOld,true);actions.Controls.Add(adopt);
  otherServers=Theme.Button("Найти другие серверы",OtherServers);actions.Controls.Add(otherServers);
  admins=Theme.Button("Администраторы",(a,b)=>sectors.Run("admin.ui",()=>OpenAdmins(a,b),true));actions.Controls.Add(admins);
  recover=Theme.Button("Проверить выход и копию",RecoverOld,true);actions.Controls.Add(recover);advancedToggle=Theme.Button("Расширенный режим",(o,e)=>ToggleAdvanced());advancedToggle.Name="ProfileViewMode";actions.Controls.Add(advancedToggle);
  var logToolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=new Padding(0,4,0,3)};
  logtitle=Theme.Label("Как это работает",13,true);logtitle.Margin=new Padding(0,5,15,0);logToolbar.Controls.Add(logtitle);
  liveConsole=new CheckBox{Text="Автообновление журнала",Checked=preferences.LiveConsole,AutoSize=true,Margin=new Padding(0,8,10,0)};logToolbar.Controls.Add(liveConsole);
  refreshLog=Theme.Button("Обновить журнал",(o,e)=>sectors.Run("console.view",RefreshLogNow,true));refreshLog.MinimumSize=new Size(116,28);refreshLog.Height=28;refreshLog.Padding=new Padding(6,0,6,0);refreshLog.Margin=new Padding(0,0,0,0);logToolbar.Controls.Add(refreshLog);
  liveConsole.CheckedChanged+=(o,e)=>{preferences.LiveConsole=liveConsole.Checked;SavePreferences();if(liveConsole.Checked)sectors.Run("console.view",RefreshLogNow,true);};right.Controls.Add(logToolbar,0,6);
  progressPanel=new Panel{AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(12,9,12,9),BackColor=Theme.Card,Visible=false};
  var pg=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=1,RowCount=3};progressPanel.Controls.Add(pg);
  progressText=Theme.Label("SteamCMD",11,true);progressText.MaximumSize=new Size(740,0);pg.Controls.Add(progressText);
  progressBar=new SolidProgress{Dock=DockStyle.Fill,Height=12};pg.Controls.Add(progressBar);
  progressRaw=Theme.Label("",9);progressRaw.ForeColor=Theme.Muted;progressRaw.MaximumSize=new Size(740,0);pg.Controls.Add(progressRaw);
  right.Controls.Add(progressPanel,0,5);
  var content=new Panel{Dock=DockStyle.Fill,MinimumSize=new Size(0,150)};right.Controls.Add(content,0,7);
  log=new RichTextBox{ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Theme.Card,ForeColor=Theme.Ink,Dock=DockStyle.Fill,Font=new Font("Consolas",10),WordWrap=true,DetectUrls=false};content.Controls.Add(log);
  welcome=new Panel{Dock=DockStyle.Fill,BackColor=Theme.BG};content.Controls.Add(welcome);
  var steps=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=false,ColumnCount=1,RowCount=3};for(int n=0;n<3;n++)steps.RowStyles.Add(new RowStyle(SizeType.Absolute,100));welcome.Controls.Add(steps);homeSteps=steps;int stepRow=0;
  foreach(var pair in new[]{new[]{"01","Выберите игру","Четыре готовых профиля. Название мира, пароль и папка."},new[]{"02","Установите сервер","CoopHarbor сам подготовит SteamCMD и загрузит нужный сервер после подтверждения."},new[]{"03","Начните играть","Запустите сервер и подключитесь в игре. Данные и резервные копии остаются на вашем HDD."}}){
   var card=new TableLayoutPanel{ColumnCount=2,RowCount=2,AutoSize=true,Dock=DockStyle.Top,BackColor=Theme.Card,Margin=new Padding(0,0,0,10),Padding=new Padding(14)};card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,54));card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   var badge=Theme.Label(pair[0],17,true);badge.ForeColor=Theme.Accent;card.Controls.Add(badge,0,0);card.SetRowSpan(badge,2);card.Controls.Add(Theme.Label(pair[1],13,true),1,0);var desc=Theme.Label(pair[2],11);desc.ForeColor=Theme.Muted;desc.MaximumSize=new Size(700,0);card.Controls.Add(desc,1,1);
   card.Dock=DockStyle.Fill;steps.Controls.Add(card,0,stepRow++);
  }
  CreateHomeTiles();ApplyAppearanceGeometry();UpdateHomeLayout();Resize+=(o,e)=>ApplyAppearanceGeometry();
  footer=Theme.Label("CoopHarbor v0.16 · Локальные данные · Порты не открываются автоматически",10);footer.ForeColor=Theme.Muted;footer.Margin=new Padding(0,9,0,0);var faultRow=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};faultRow.Controls.Add(footer);retryFaults=Theme.Button("Повторить после сбоя",(a,b)=>{sectors.Retry();ApplyGameTheme(selectedGame);RefreshTick(this,EventArgs.Empty);});retryFaults.Visible=false;faultRow.Controls.Add(retryFaults);right.Controls.Add(faultRow,0,8);
  LoadList();timer=new System.Windows.Forms.Timer{Interval=3000};timer.Tick+=RefreshTick;timer.Start();
  FormClosing+=(a,b)=>{if(busy||AsaBackupSchedule.IsBusy){b.Cancel=true;MessageBox.Show(this,"Дождитесь окончания операции. Закрытие во время копирования или SteamCMD запрещено.");return;}closing=true;StopTimer();foreach(var icon in navIcons.Values)if(icon!=null)icon.Dispose();navIcons.Clear();};
  FormClosed+=(a,b)=>{closing=true;StopTimer();foreach(var icon in navIcons.Values)if(icon!=null)icon.Dispose();navIcons.Clear();};
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==Keys.Escape&&help!=null&&help.Mode!="closed"){help.Guard(()=>help.CloseGuide());return true;}return base.ProcessCmdKey(ref msg,keyData);}
 internal bool SmokeHelpEscape(){Message m=new Message();return ProcessCmdKey(ref m,Keys.Escape);}
 internal HelpGuide SmokeHelp{get{if(!smoke)throw new InvalidOperationException();return help;}}
 List<HelpStep> MainHelpSteps(){
  var i=Selected;string k=i==null?selectedGame:i.Settings.GameKey;var s=new List<HelpStep>();
  if(i==null){
   string gameName=k==null?"выбранной игры":Game.By(k).Name;
   string prep=k=="valheim"?"Имя мира формируется латиницей. После установки можно менять сложность; сохранения Valheim импортируются до первого запуска.":k=="asa"?"Новый профиль ASA относится к одной карте. В мастере выберите карту и самостоятельно подтвердите условия личного хостинга.":k=="7dtd"?"Создайте имя мира. Карту 7 Days to Die выбирают после загрузки выделенного сервера; для старого мира используйте перенос.":k=="pz"?"Название профиля определяет файлы сервера Project Zomboid. Первый запуск лучше без модов, Workshop добавляется позднее.":"Выберите одну из четырёх игр. Название, порт и пароль задаются в мастере.";
   s.Add(new HelpStep(addServer,"Создайте профиль "+gameName,(k==null?"Выберите игру. ":gameName+" уже выбрана. ")+prep+" Нажмите «Новый сервер»: пошаговая помощь продолжится в мастере."));
   s.Add(new HelpStep(list,"Выберите сервер "+gameName,"После создания профиль появится слева под игрой. Выберите его: кнопка установки скачает необходимые файлы после вашего подтверждения. Настройки мира будут в карточке профиля."));
   s.Add(new HelpStep(modeButton,"Простой и расширенный режим","Простой режим показывает основные действия и пароль рядом с адресом. Расширенный режим добавляет настройки игры, моды, перенос, администрирование и обслуживание."));
   s.Add(new HelpStep(gameHelpButton,"Вернитесь к помощи "+gameName,"Когда выберете созданный профиль, нажмите эту кнопку снова: шаги изменятся и покажут актуальные настройки, запуск, подключение и резервные копии."));
   return s;
  }
  string map=k=="asa"?"Выберите точную карту ASA в настройках. Кластер ARK связывает отдельные профили, а параметры Game.ini и моды CurseForge доступны в дополнительных действиях.":k=="7dtd"?"После установки выберите готовую карту или поддерживаемый RWG, задайте GameName. Не меняйте карту существующего мира без резервной копии.":k=="pz"?"Проверьте настройки мира и сложность. Первый запуск лучше без модов; Workshop добавляйте после проверки совпадения версии клиента/сервера.":"Проверьте имя Valheim и модификаторы сложности. Для старого мира сначала импортируйте его сохранение и не создавайте новый поверх него.";
  string join=k=="asa"?"В ARK: Survival Ascended откройте Join Game → Unofficial. Ищите точное имя сервера, включите отображение серверов с паролем, введите пароль.":k=="7dtd"?"В 7 Days to Die откройте Join a Game → Connect to IP, введите IP, порт и пароль. В частном Steam-only режиме клиент должен поддерживать выбранные параметры.":k=="pz"?"В Project Zomboid откройте Join, укажите IP, порт, имя пользователя и пароль. Версия игры и моды должны совпасть.":"В Valheim откройте Join Game → Add Server (или Join IP), укажите адрес и порт из карточки, затем пароль; используйте совместимую версию игры.";
  if(busy||AsaBackupSchedule.IsBusy){s.Add(new HelpStep(state,"Дождитесь операции","Не закрывайте программу и не запускайте повторно. Журнал покажет, что происходит, а прогресс установки — количество скачанных данных."));return s;}
  if(install.Visible)s.Add(new HelpStep(install,"Установите сервер","Нажмите кнопку. Проверьте папку и свободное место в подтверждении; согласитесь на загрузку SteamCMD. Дождитесь сообщения об успешной установке."));
  s.Add(new HelpStep(settings.Visible?(Control)settings:state,"Настройки "+Game.By(k).Name,showAdvanced?map:"В простом режиме здесь имя мира, карта, порт, количество игроков и изменение пароля. "+map+" Для полного списка включите расширенный режим."));
  if(!showAdvanced)s.Add(new HelpStep(modeButton,"Расширенный режим","Нажмите переключатель, когда нужны параметры мира, моды, импорт и администраторы. В простом режиме этих кнопок нет. После смены режима откройте помощь снова."));else {if(mods.Visible)s.Add(new HelpStep(mods,"Моды "+Game.By(k).Name,k=="asa"?"Моды CurseForge для ASA: проверяйте идентификаторы и совместимость.":k=="pz"?"Добавляйте Workshop-моды только совместимой версии; сначала проверьте чистый сервер.":k=="valheim"?"Моды и загрузчик устанавливаются отдельно; клиент и сервер должны быть совместимы.":"Устанавливайте совместимые локальные моды и проверьте резервную копию."));if(admins.Visible)s.Add(new HelpStep(admins,"Администраторы","Права администратора выдаются отдельно от пароля игроков. Не сообщайте этот пароль обычным игрокам."));}if(import.Visible)s.Add(new HelpStep(import,"Перенесите сохранение","Если хотите продолжить старый мир, импортируйте его до запуска нового сервера. Выберите сохранение, проверьте список файлов и подтвердите только правильный мир."));
  if(start.Visible)s.Add(new HelpStep(start,"Запуск","Нажмите «"+start.Text+"» и проверьте подтверждение. Ждите состояния готовности: запуск процесса ещё не означает, что игроки уже могут войти."));
  else if(!install.Visible)s.Add(new HelpStep(state,"Состояние сервера","Посмотрите состояние и журнал. Повторный запуск запрещён, когда сервер уже работает или его состояние неизвестно."));
  s.Add(new HelpStep(connectionLocal,"Подключение с этого ПК",join+" Адрес из этой карточки подходит для игры с того же компьютера."));
  s.Add(new HelpStep(connectionLan,"Подключение друзей","Друзьям в той же сети отправьте адрес и порт из этой строки. Из другой сети нужен отдельно настроенный доступ; внешний доступ программа не подтверждает."));if(copyPlayerPassword.Enabled)s.Add(new HelpStep(copyPlayerPassword,"Пароль входа","Нажмите выделенную кнопку: она копирует только пароль игрока текущего закрытого профиля. Передайте его друзьям лично. Пароль администратора не копируется."));
  if(stop.Visible)s.Add(new HelpStep(stop,"Остановите аккуратно","Когда закончили играть, нажмите «Остановить». Дождитесь сохранения мира и завершения процесса; не закрывайте консоль крестиком."));
  s.Add(new HelpStep(copyCenter.Visible?(Control)copyCenter:state,"Сохраните мир","В «Центр копий» проверьте резервные копии перед модами, обновлением или переносом. Храните ещё одну проверенную копию на отдельном диске."));
  return s;
 }
 bool CanTouch(Control c){return !closing&&!IsDisposed&&!Disposing&&c!=null&&!c.IsDisposed&&!c.Disposing;}
 void StopTimer(){var t=timer;if(t==null)return;timer=null;t.Tick-=RefreshTick;t.Stop();t.Dispose();}
 protected override void Dispose(bool disposing){if(disposing){closing=true;StopTimer();foreach(var icon in navIcons.Values)if(icon!=null)icon.Dispose();navIcons.Clear();}base.Dispose(disposing);}
 void RefreshTick(object sender,EventArgs e){
  if(closing)return;
  sectors.Run("ui.progress",ApplyPendingProgress);
  sectors.Run("backup.schedule",()=>{if(!smoke&&!qaMode&&!busy&&Enabled&&!Application.OpenForms.Cast<Form>().Any(f=>f!=this&&f.Modal))AsaBackupSchedule.Poll(items.ToArray(),Append);});
  RefreshInfo();
  if(CanTouch(liveConsole)&&liveConsole.Checked)sectors.Run("console.view",RefreshLogNow);
 }
 void FaultChanged(string key,bool recovered){
  if(Thread.CurrentThread.ManagedThreadId!=uiThread){if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>FaultChanged(key,recovered)));}catch{}return;}
  if(!CanTouch(footer)||!CanTouch(retryFaults))return;
  var failed=sectors.Failed;string text=failed.Length==0?"CoopHarbor v0.16 · Локальные данные · Порты не открываются автоматически":"Сбой сектора: "+String.Join(", ",failed)+". Другие сектора продолжают работу; при необходимости повторите.";
  SetText(footer,text);retryFaults.Visible=failed.Length!=0;
 }
 internal void SmokeFault(string key,bool on){if(!smoke)throw new InvalidOperationException("Test only.");if(on)injected.Add(key);else{injected.Remove(key);sectors.Retry();}}
 internal string[] SmokeFaults(){if(!smoke)throw new InvalidOperationException("Test only.");return sectors.Failed;}
 internal bool SmokeFaultRetryVisible(){if(!smoke)throw new InvalidOperationException("Test only.");return retryFaults.Visible;}
 internal void SmokeFaultRetry(){if(!smoke)throw new InvalidOperationException("Test only.");retryFaults.PerformClick();}
 void SavePreferences(){
  if(smoke||qaMode||closing)return;
  try{preferences.Root=root;if(!qaMode)Safe.Write(appOptions,preferences);}catch(Exception ex){if(CanTouch(log))Theme.Error(this,ex);}
 }
 string paletteKey;
 void ApplyGameTheme(string key){CloseHelp();sectors.Run("ui.theme",()=>ApplyGameThemeCore(key),true);}
 void CloseHelp(){if(help!=null)sectors.Run("ui.help",()=>help.CloseGuide(),true);}
 void ApplyGameThemeCore(string key){
  string wanted=preferences.QuietMode?null:key;
  string surface=preferences.PostcardStyle?null:wanted;
  string visualKey=preferences.AppearanceTheme+"|"+(surface??"");if(paletteKey!=visualKey){Theme.Select(this,surface);paletteKey=visualKey;if(art!=null)art.RefreshAppearance();if(list!=null)list.Invalidate();themeChanges++;}
  // Explicit navigation only; no timer or progress callback reaches this method.
  // Setting the key while disabled avoids loading an old game's photo first.
  if(wanted==null){art.ImageEnabled=false;art.GameKey=key;}
  else{art.GameKey=wanted;art.ImageEnabled=true;}
 }
 void CreateHomeTiles(){
  homeGrid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=new Padding(0),BackColor=Theme.BG};
  homeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));homeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
  homeGrid.RowStyles.Add(new RowStyle(SizeType.Percent,50));homeGrid.RowStyles.Add(new RowStyle(SizeType.Percent,50));
  int at=0;foreach(var g in Game.All){string k=g.Key;
   var card=Theme.Button(g.Name,(o,e)=>ChooseTile(k));card.Name="appearanceTile_"+k;card.AccessibleName="Выбрать "+g.Name;card.AutoSize=false;card.MinimumSize=new Size(110,52);card.Dock=DockStyle.Fill;card.Font=Theme.Font(13,FontStyle.Bold);card.TextAlign=ContentAlignment.MiddleLeft;card.Padding=new Padding(16,6,6,6);card.Margin=new Padding(0,0,9,9);
   Bitmap img;if(!navIcons.TryGetValue(k,out img)){img=VisualLibrary.Read(k,"icon");navIcons[k]=img;}
   if(img!=null){card.Image=img;card.ImageAlign=ContentAlignment.MiddleLeft;card.TextImageRelation=TextImageRelation.ImageBeforeText;}
   homeTiles.Add(k,card);homeGrid.Controls.Add(card,at%2,at/2);at++;
  }
  welcome.Controls.Add(homeGrid);
 }
 void ChooseTile(string key){if(busy)return;selectedGame=key;expanded.Add(key);ApplyGameTheme(key);RebuildNavigation(null,key);}
 void UpdateHomeLayout(){
  if(homeGrid==null||homeSteps==null||closing)return;
  bool useTiles=selectedGame==null&&preferences.AppearanceLayout!="List";
  bool compactTiles=selectedGame!=null&&preferences.AppearanceLayout=="Tiles";if(navTiles!=null&&navTiles.Visible!=compactTiles)navTiles.Visible=compactTiles;if(showingHomeTiles!=useTiles){
   welcome.SuspendLayout();try{homeSteps.Visible=!useTiles;homeGrid.Visible=useTiles;if(useTiles)homeGrid.BringToFront();else homeSteps.BringToFront();showingHomeTiles=useTiles;}finally{welcome.ResumeLayout(true);}
  }
  foreach(var g in Game.All){Button card;if(homeTiles.TryGetValue(g.Key,out card)){int n=items.Count(i=>i.Settings.GameKey==g.Key);SetText(card,g.Name+"\r\n"+(n==0?"Нет профилей":n+" проф."));}}
 }
 void ApplyAppearanceGeometry(){
  if(layoutPanel==null||art==null)return;if(contextScroller!=null&&rightSurface!=null){int want=Math.Max(contextScroller.ClientSize.Height,showAdvanced?1020:650);if(rightSurface.Height!=want)rightSurface.Height=want;}int heroHeight=ClientSize.Height<760?145:210;if(art.Height!=heroHeight)art.Height=heroHeight;
  if(themeButton!=null){themeButton.Text=preferences.AppearanceTheme=="Dark"?"☀ Светлая":"☾ Тёмная";themeButton.AccessibleName="Переключить на "+(preferences.AppearanceTheme=="Dark"?"светлую":"тёмную")+" тему";}
 }
 void ToggleTheme(){ApplyAppearance(new AppearanceSettings("Harbor",preferences.AppearanceTheme=="Dark"?"Light":"Dark",preferences.AppearanceLayout));SavePreferences();}
 void OpenAppearance(){
  using(var dlg=new AppearanceDialog(AppearanceSettings.FromOptions(preferences),preferences.QuietMode,preferences.ReducedMotion,preferences.PostcardStyle)){
   if(smoke){dlg.StartPosition=FormStartPosition.Manual;dlg.Location=new Point(-32000,-32000);dlg.ShowInTaskbar=false;}
   if(dlg.ShowDialog(this)==DialogResult.OK){preferences.ReducedMotion=dlg.MotionChoice;preferences.PostcardStyle=dlg.PostcardChoice;art.Postcard=preferences.PostcardStyle;quietMode.Checked=dlg.QuietChoice;GamePalette.ReduceMotion=preferences.QuietMode||preferences.ReducedMotion;ApplyAppearance(dlg.Chosen);ApplyGameTheme(selectedGame);SavePreferences();}
  }
 }
 void ApplyAppearance(AppearanceSettings choice){
  if(choice==null||!choice.Valid)throw new ArgumentException("Неверное оформление.");
  var current=AppearanceSettings.FromOptions(preferences);if(current.Style==choice.Style&&current.Theme==choice.Theme&&current.Layout==choice.Layout)return;
  var i=Selected;string id=i==null?null:i.Settings.Id;bool layoutChanged=current.Layout!=choice.Layout;
  choice.Apply(preferences);GamePalette.Configure(choice.Style,choice.Theme);ApplyGameTheme(selectedGame);ApplyAppearanceGeometry();
  if(layoutChanged){if(selectedGame!=null&&choice.Layout!="List")expanded.Add(selectedGame);RebuildNavigation(id,selectedGame);}else RefreshInfo();
  UpdateHomeLayout();
 }
 internal void SmokeAppearance(string design,string theme,string layout){if(!smoke)throw new InvalidOperationException("Test only.");ApplyAppearance(new AppearanceSettings(design,theme,layout));}
 internal bool SmokeCompactTilesVisible(){if(!smoke)throw new InvalidOperationException();return navTiles.Visible;} internal void SmokeToggleTheme(){if(!smoke)throw new InvalidOperationException();themeButton.PerformClick();} internal bool SmokeToolbarOrder(){if(!smoke)throw new InvalidOperationException();return appearanceButton.Visible&&themeButton.Visible&&themeButton.Right<=appearanceButton.Left;} internal bool SmokeTilesVisible(){if(!smoke)throw new InvalidOperationException("Test only.");return showingHomeTiles==true&&homeGrid.Visible;}
 internal int SmokeNavigationGroups(){if(!smoke)throw new InvalidOperationException("Test only.");return list.Items.Cast<NavRow>().Count(n=>n.Item==null);}
 internal void SmokeTile(string k){if(!smoke)throw new InvalidOperationException("Test only.");homeTiles[k].PerformClick();}
 internal string SmokeSelectedId(){if(!smoke)throw new InvalidOperationException("Test only.");return Selected==null?null:Selected.Settings.Id;}
 internal string SmokeSelectedGame(){if(!smoke)throw new InvalidOperationException("Test only.");return selectedGame;}
 void ReturnHome(){
   CloseHelp();
  if(busy)return;
  selectedGame=null;expanded.Clear();ApplyGameTheme(null);
  SetVisible(progressPanel,false);lock(progressGate){pendingProgress=null;progressDirty=false;}lastProgress=null;
  RebuildNavigation(null,null);
 }
 internal void SmokeStyle(bool card){if(!smoke)throw new InvalidOperationException();preferences.PostcardStyle=card;art.Postcard=card;ApplyGameTheme(selectedGame);}
 internal string SmokeThemeSignature(){if(!smoke)throw new InvalidOperationException("Test only");return Theme.BG.ToArgb()+":"+Theme.Side.ToArgb()+":"+Theme.Card.ToArgb()+":"+Theme.Accent.ToArgb()+":"+Theme.Primary.ToArgb();}
 internal bool SmokeImageLoaded(){if(!smoke)throw new InvalidOperationException("Test only");return art.ImageLoaded;}
 internal void SmokeSelectHeader(string game){if(!smoke)throw new InvalidOperationException("Test only");for(int n=0;n<list.Items.Count;n++){var row=(NavRow)list.Items[n];if(row.Item==null&&row.GameKey==game){list.SelectedIndex=n;if(!expanded.Contains(game))ToggleGroup(game);return;}}throw new InvalidOperationException("No game header");}
 internal void SmokeSeedChild(Instance i){if(!smoke)throw new InvalidOperationException("Test only");items.Add(i);expanded.Add(i.Settings.GameKey);RebuildNavigation(null,selectedGame);for(int n=0;n<list.Items.Count;n++){var row=(NavRow)list.Items[n];if(row.Item==i){list.SelectedIndex=n;return;}}throw new InvalidOperationException("No child");}
 internal void SmokeQuiet(bool quiet){if(!smoke)throw new InvalidOperationException("Test only");quietMode.Checked=quiet;}
 internal void SmokeHome(){if(!smoke)throw new InvalidOperationException("Test only");ReturnHome();}

 void SetText(Control c,string text){text=text??"";if(c.Text==text)return;c.Text=text;uiChanges++;}
 void SetEnabled(Control c,bool wanted){bool prev;if(enabledState.TryGetValue(c,out prev)&&prev==wanted)return;enabledState[c]=wanted;if(c.Enabled!=wanted)c.Enabled=wanted;uiChanges++;}
 void SetVisible(Control c,bool wanted){bool prev;if(visibleState.TryGetValue(c,out prev)&&prev==wanted)return;visibleState[c]=wanted;c.Visible=wanted;uiChanges++;}
 void ButtonState(Button b,bool visible,bool enabled){bool secondary=b==mods||b==migration||b==cluster||b==localSeed||b==repair||b==folder||b==passwords||b==changePass||b==admins||b==asaLaunch||b==overrides||b==asaRcon||b==asaSchedule||b==import||b==protection||b==otherServers||b==update||b==backup;
  if(Selected!=null&&secondary&&!showAdvanced)visible=false;SetVisible(b,visible);SetEnabled(b,enabled);}
 void ToggleAdvanced(){CloseHelp();showAdvanced=!showAdvanced;preferences.AdvancedMode=showAdvanced;ApplyModeLabel();ApplyAppearanceGeometry();RefreshInfo();SavePreferences();} void ApplyModeLabel(){if(modeButton!=null){SetText(modeButton,showAdvanced?"Режим: расширенный":"Режим: простой");modeButton.AccessibleName=showAdvanced?"Включить простой режим":"Включить расширенный режим";}} internal void SmokeAdvanced(bool show){if(!smoke)throw new InvalidOperationException("Test only");showAdvanced=show;ApplyModeLabel();ApplyAppearanceGeometry();RefreshInfo();}
 void UpdateNavStatus(){
  for(int n=0;n<list.Items.Count;n++){var row=(NavRow)list.Items[n];if(row.Item==null)continue;string s;try{s=row.Item.StateLabel();}catch{s="Статус недоступен";}string old;
   if(navStatus.TryGetValue(row.Item.Root,out old)&&old==s)continue;
   navStatus[row.Item.Root]=s;Rectangle r=list.GetItemRectangle(n);if(r.IntersectsWith(list.ClientRectangle)){list.Invalidate(r,false);navRefreshes++;}
  }
 }

 void UiPost(Control control,Action action){
  if(!CanTouch(control))return;
  Action run=()=>{if(CanTouch(control))sectors.Run("ui.callback",action,true);};
  if(Thread.CurrentThread.ManagedThreadId==uiThread){run();return;}
  if(!IsHandleCreated)return;
  try{BeginInvoke(run);}
  catch(ObjectDisposedException){if(CanTouch(control)&&IsHandleCreated)throw;}
  catch(InvalidOperationException){if(CanTouch(control)&&IsHandleCreated)throw;}
 }
 Instance Selected {get{if(!CanTouch(list))return null;var n=list.SelectedItem as NavRow;return n==null?null:n.Item;}}
 void DrawItem(object o,DrawItemEventArgs e){
  if(e.Index<0||e.Index>=list.Items.Count)return;var row=(NavRow)list.Items[e.Index];var x=row.Item;bool selected=(e.State&DrawItemState.Selected)!=0;bool groupActive=row.Item==null&&row.GameKey==selectedGame;
  using(var brush=new SolidBrush(selected||groupActive?Theme.Card:Theme.Side))e.Graphics.FillRectangle(brush,e.Bounds);if(selected||groupActive)using(var mark=new SolidBrush(Theme.Accent))e.Graphics.FillRectangle(mark,e.Bounds.Left,e.Bounds.Top,4,e.Bounds.Height);
  if(x==null){
   var g=Game.By(row.GameKey);Bitmap ico;
   if(!navIcons.TryGetValue(row.GameKey,out ico)){ico=VisualLibrary.Read(row.GameKey,"icon");navIcons[row.GameKey]=ico;}
   int px=Math.Max(21,Math.Min(32,e.Bounds.Height-14));var tile=new Rectangle(e.Bounds.X+22,e.Bounds.Top+(e.Bounds.Height-px)/2,px,px);
   if(ico!=null)e.Graphics.DrawImage(ico,tile);else{using(var bg=new SolidBrush(Theme.Card))e.Graphics.FillRectangle(bg,tile);TextRenderer.DrawText(e.Graphics,VisualLibrary.Initials(row.GameKey),list.Font,tile,Theme.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
   int offset=tile.Right+9;int count=items.Count(i=>i.Settings.GameKey==row.GameKey);
   using(var brush=new SolidBrush(Theme.Accent))using(var font=Theme.Font(12,FontStyle.Bold))e.Graphics.DrawString(expanded.Contains(row.GameKey)?"▾":"▸",font,brush,e.Bounds.X+4,e.Bounds.Y+13);
   using(var brush=new SolidBrush(Theme.Ink))using(var font=Theme.Font(10,FontStyle.Bold))TextRenderer.DrawText(e.Graphics,g.Key=="asa"?"ARK: Survival Ascended":g.Name,font,new Rectangle(offset,e.Bounds.Y+5,Math.Max(12,e.Bounds.Right-offset-2),24),Theme.Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
   using(var brush=new SolidBrush(Theme.Muted))using(var font=Theme.Font(9))e.Graphics.DrawString(count==0?"Нет профилей":count+" проф.",font,brush,offset,e.Bounds.Y+27);
  }else{
   using(var brush=new SolidBrush(Theme.Ink))using(var font=Theme.Font(10,FontStyle.Bold))e.Graphics.DrawString(x.Settings.Name,font,brush,e.Bounds.X+31,e.Bounds.Y+6);
   string cached;if(!navStatus.TryGetValue(x.Root,out cached))cached="Состояние уточняется";using(var brush=new SolidBrush(selected?Theme.Accent:Theme.Muted))using(var font=Theme.Font(9))e.Graphics.DrawString((x.Legacy?"v0."+x.Settings.Schema+" · ":"")+cached,font,brush,e.Bounds.X+31,e.Bounds.Y+27);
  }
 }
 void RebuildNavigation(string id,string game){
  refreshing=true;try{
   list.BeginUpdate();list.Items.Clear();navStatus.Clear();
   foreach(var g in Game.All){
    if(preferences.AppearanceLayout!="List"&&selectedGame!=null&&g.Key!=selectedGame)continue;
    if(preferences.AppearanceLayout!="List"&&g.Key==selectedGame)expanded.Add(g.Key);
    list.Items.Add(new NavRow{GameKey=g.Key});
    if(expanded.Contains(g.Key))foreach(var i in items.Where(x=>x.Settings.GameKey==g.Key)){navStatus[i.Root]=i.StateLabel();list.Items.Add(new NavRow{GameKey=g.Key,Item=i});}
   }
   for(int n=0;n<list.Items.Count;n++){var row=(NavRow)list.Items[n];if((id!=null&&row.Item!=null&&row.Item.Settings.Id==id)||(id==null&&row.Item==null&&row.GameKey==game)){list.SelectedIndex=n;break;}}
  }finally{list.EndUpdate();refreshing=false;}
  UpdateHomeLayout();RefreshInfo();
 }
 void SelectNavigation(){
   CloseHelp();
  var row=list.SelectedItem as NavRow;string key=row==null?null:row.GameKey;
  if(selectedGame!=key){selectedGame=key;ApplyGameTheme(key);UpdateHomeLayout();}
  SetVisible(progressPanel,false);lock(progressGate){pendingProgress=null;progressDirty=false;}lastProgress=null;RefreshInfo();
 }
 void ToggleGroup(string key){
  if(busy)return;if(preferences.AppearanceLayout!="List")expanded.Add(key);else if(expanded.Contains(key))expanded.Remove(key);else expanded.Add(key);
  selectedGame=key;ApplyGameTheme(key);RebuildNavigation(null,key);
 }
 void LoadList(string selectId=null){
  try{
   string id=selectId??(Selected==null?null:Selected.Settings.Id);
   var problems=new List<string>();items=String.IsNullOrEmpty(root)?new List<Instance>():Engine.List(root,problems);if(qaMode)foreach(var inst in items.ToArray()){try{QaBoundary.CheckProfile(inst);}catch{items.Remove(inst);problems.Add("Неподтверждённый профиль скрыт из тестовой среды.");}}
   if(!smoke&&!qaMode){foreach(string n in new[]{"options.xml","options-v0.2.xml","options-v0.3.xml","options-v0.4.xml"}){
    string oldOptions=Safe.Sub(Engine.AppDir,n);if(File.Exists(oldOptions)){try{var old=Safe.Read<AppOptions>(oldOptions);if(!String.IsNullOrEmpty(old.Root))items.AddRange(Engine.ListLegacy(old.Root,problems));}catch(Exception ex){problems.Add("Предыдущая версия: "+ex.Message);}
   }}}
   var match=items.FirstOrDefault(x=>x.Settings.Id==id);if(match!=null){selectedGame=match.Settings.GameKey;expanded.Add(selectedGame);ApplyGameTheme(selectedGame);}
   RebuildNavigation(id,selectedGame);
   if(problems.Count>0)Append("Не удалось прочитать некоторые записи: "+String.Join("; ",problems));
  }catch(Exception ex){Theme.Error(this,ex);}
 }

 void RefreshInfo(){
  if(closing||!CanTouch(list))return;
  var i=Selected;string key=i==null?"":i.Root;bool changed=visualInstance!=key;
  sectors.Run("ui.storage",()=>RefreshStorage(changed));
  sectors.Run("ui.navigation",UpdateNavStatus);
  bool ok=sectors.Run("ui.status",()=>RefreshStatus(i,key,changed));
  if(!ok){sectors.Run("ui.status.safe",()=>DisableUnsafeActions(i),true);statusSummaryKey=key;statusSummary="Состояние профиля не подтверждено. Журнал и отдельный сервер продолжают работать независимо, изменяющие действия временно заблокированы.";}
  sectors.Run("console.selection",()=>RefreshConsoleSelection(i,key));
 }
 void RefreshStorage(bool selectionChanged){
if(DateTime.UtcNow>=nextStorageRefresh||selectionChanged){nextStorageRefresh=DateTime.UtcNow.AddSeconds(45);try{cachedStorage=smoke?"Демонстрационные данные · отдельный тестовый профиль":String.IsNullOrEmpty(root)?"Игровые данные ещё не созданы.\nПо умолчанию: "+Engine.DefaultRoot:"Игровые данные:\n"+root+"\nСвободно "+Path.GetPathRoot(root).TrimEnd('\\')+" "+(Safe.Free(root)/1073741824L)+" ГиБ";}catch{cachedStorage="Игровая папка недоступна";}}
    SetText(storage,cachedStorage);
 }
 void DisableUnsafeActions(Instance i){
  foreach(Control c in actions.Controls){var b=c as Button;if(b==null)continue;if(b!=copyCenter&&b!=folder&&b!=asaRcon&&b!=stop)SetEnabled(b,false);}
  bool control=i!=null&&RuntimeBridge.CanControl(i);SetEnabled(stop,control&&!busy);SetVisible(stop,control);
  SetEnabled(copyPlayerPassword,false);SetText(playerPasswordStatus,"Пароль входа: недоступен");SetEnabled(asaRcon,control&&!busy&&!qaMode&&i.Settings.GameKey=="asa");SetEnabled(copyCenter,i!=null&&!busy);SetEnabled(folder,i!=null&&!busy);
  SetText(state,"Статус недоступен");SetText(network,"Проверьте журнал или повторите обновление. Сервер не остановлен автоматически.");
 }
 void RefreshStatus(Instance i,string key,bool selectionChanged){if(gameHelpButton!=null){string gameLabel=selectedGame==null?"":" · "+Game.By(selectedGame).Name;SetText(gameHelpButton,"Помощь"+(selectedGame=="asa"?" · ARK ASA":gameLabel));gameHelpButton.AccessibleName="Помощь"+gameLabel;help.SetContext(selectedGame==null?null:Game.By(selectedGame).Name);}ApplyModeLabel();
SetVisible(actions,i!=null||selectedGame!=null);
  if(i==null){
   foreach(Control c in actions.Controls){var button=c as Button;if(button!=null)ButtonState(button,c==otherServers&&!qaMode&&selectedGame!=null,c==otherServers&&!qaMode&&!busy&&selectedGame!=null);}
   SetText(header,selectedGame==null?"Добро пожаловать":Game.By(selectedGame).Name);SetText(subtitle,"Ваш сервер работает на этом компьютере, а не в облаке.");SetText(state,selectedGame==null?"Выберите игру":"Выберите существующий сервер или создайте новый");SetText(network,selectedGame==null?"Valheim · ARK Survival Ascended · 7 Days to Die · Project Zomboid":Game.By(selectedGame).Info);
   SetText(connectionTitle,"Подключение");SetText(connectionLocal,"На этом ПК: —");SetText(connectionLan,"Локальная сеть: —");SetText(connectionInfo,"Выберите сервер. Внешний доступ не проверен.");SetEnabled(copyLocal,false);SetEnabled(copyLan,false);SetEnabled(copyPlayerPassword,false);SetText(playerPasswordStatus,"Пароль входа: —");
   statusSummary="";statusSummaryKey=key;return;
  }
  var g=i.Settings.Game;var proof=SteamReceipt.Check(i.Install,g);string label=i.StateLabel();
  SetText(header,i.Settings.Name);SetText(subtitle,g.Name+" · Мир: "+i.Settings.World+" · Порт "+i.Settings.Port);
  if(!i.Legacy)SetText(state,label);
  if(DateTime.UtcNow>=nextNetRefresh||selectionChanged){nextNetRefresh=DateTime.UtcNow.AddSeconds(45);preferredLan=smoke?"192.0.2.10":Lan();}
  string local=i.Settings.GameKey=="asa"?i.Settings.Name:"127.0.0.1:"+i.Settings.Port;
  string lan=String.IsNullOrEmpty(preferredLan)?"":preferredLan+":"+i.Settings.Port;
  SetText(connectionTitle,i.Settings.GameKey=="asa"?"Найти в Unofficial":"Прямое подключение");
  SetText(connectionLocal,i.Settings.GameKey=="asa"?"Имя: "+local:"На этом ПК: "+local);
  SetText(connectionLan,"Друзьям в той же сети: "+(lan.Length==0?"—":lan));
  string mode=g.Key=="valheim"?"Steam · скрыт (-public 0)":g.Key=="7dtd"?(i.Settings.SevenSteamOnly?"Steam-only · EAC и crossplay выключены при запуске · приватно":"Прямой IP · частный (ServerVisibility=0), EOS/EAC"):g.Key=="pz"?"Прямой IP · Public=false":"Unofficial · защищён паролем";
  SetText(connectionInfo,mode+" · "+g.PortInfo(i.Settings.Port)+(proof.Complete?" · Steam build "+proof.Build:"")+"\nИз другой сети: этот локальный адрес не подходит. Внешний доступ не проверен.");
  SetEnabled(copyLocal,true);SetEnabled(copyLan,lan.Length>0&&g.Key!="asa");bool supportsPassword=PlayerPasswordAccess.MayOffer(i);SetEnabled(copyPlayerPassword,supportsPassword);SetText(playerPasswordStatus,supportsPassword?"Пароль профиля · скрыт":"Пароль входа: недоступен");

  bool idle=false,ins=false,canAdopt=false,canResume=false,running=false;
  try{i.EnsureIdle();idle=true;ins=i.Installed;}catch{ins=proof.Complete;}
  if(i.Legacy&&!busy)try{Adoption.CheckStopped(i);canAdopt=true;}catch{}
  if(!i.Legacy&&!busy)canResume=Engine.CanResume(i);
  try{var r=i.Run;running=r!=null&&Safe.Alive(r.HostPid,r.HostTicks)&&r.Phase!="Stopped"&&r.Phase!="FailedBeforeStart";}catch{}
  bool managed=!i.Legacy,ready=!busy&&!AsaBackupSchedule.IsBusy,edit=managed&&idle&&ready;
  ButtonState(adopt,i.Legacy,canAdopt&&ready);bool sevenRecovery=g.Key=="7dtd"&&!running&&SevenModeRuntime.CanOffer(i);bool recoveryCandidate=i.Legacy&&i.Settings.Schema==4&&g.Key=="valheim"&&!canAdopt&&!running;ButtonState(recover,sevenRecovery||recoveryCandidate,ready&&(sevenRecovery||recoveryCandidate&&RecoveryExit.CanOffer(i)));SetText(recover,sevenRecovery?"Восстановить режим подключения":"Проверить выход и копию");ButtonState(folder,true,ready);ButtonState(otherServers,!qaMode,ready&&!qaMode);
  ButtonState(admins,true,ready); // legacy/active is instructions/read-only, no privileged file edit.
  ButtonState(passwords,true,ready);ButtonState(changePass,managed,edit);
  ButtonState(install,managed&&!ins,managed&&ready&&(idle&&!ins||canResume));SetText(install,canResume?"Продолжить установку":"Скачать и установить");
  bool runtimeReady=!running&&proof.Complete&&RuntimeBridge.CanStart(i);bool recoverAndStart=!running&&proof.Complete&&!runtimeReady&&RuntimeBridge.CanRecoverStart(i);bool canControl=running&&RuntimeBridge.CanControl(i);
  ButtonState(start,!running&&(proof.Complete||i.Legacy),!running&&ready&&proof.Complete&&!sevenRecovery);SetText(start,recoverAndStart?"Проверить и запустить":i.Legacy?(runtimeReady?"Запустить на месте":"Проверить запуск"):"Запустить");
  ButtonState(stop,running&&canControl,!busy&&canControl);SetText(stop,i.Legacy?"Штатно остановить":"Остановить");
  if(i.Legacy){SetText(state,"v0."+i.Settings.Schema+" · "+(runtimeReady?"совместимый запуск на месте":recoverAndStart?"сохранение проверить и запустить":running?(canControl?"совместимый работающий хост":"просмотр, хост не подтверждён"):label));}
  ButtonState(update,managed&&ins,edit&&ins);ButtonState(repair,managed&&ins,edit&&ins);
  ButtonState(copyCenter,true,!busy);ButtonState(backup,managed,edit&&Directory.Exists(i.GameDataRoot));ButtonState(import,managed&&!qaMode,edit&&!qaMode);ButtonState(mods,managed,edit);
  ButtonState(localSeed,managed&&g.Key=="asa"&&!proof.Complete,edit);ButtonState(asaRcon,managed&&g.Key=="asa"&&!qaMode,ready&&!qaMode);ButtonState(asaSchedule,!qaMode&&i.Settings.Schema==6&&g.Key=="asa",edit&&!qaMode);ButtonState(cluster,managed&&g.Key=="asa",ready);ButtonState(asaLaunch,managed&&g.Key=="asa",edit);ButtonState(overrides,managed&&g.Key=="asa",edit);SetText(mods,g.Key=="asa"?"Моды · CurseForge":"Моды");SetText(settings,showAdvanced?(g.Key=="asa"?"Настройки INI · Pro":"Настройки мира · Pro"):"Настройки мира");ButtonState(settings,managed,edit&&(g.Key!="7dtd"||ins));ButtonState(migration,managed&&!qaMode,edit&&!qaMode);ButtonState(protection,managed&&!qaMode,edit&&!qaMode);
  ButtonState(advancedToggle,true,!busy);SetText(advancedToggle,showAdvanced?"Простой режим":"Расширенный режим");ApplyModeLabel();
  if(busy||AsaBackupSchedule.IsBusy)SetText(network,"Выполняется операция. Дождитесь окончания и посмотрите журнал ниже.");
  else if(running){var currentRun=i.Run;SetText(network,currentRun!=null&&currentRun.Phase=="Ready"?"Следующий шаг: подключитесь к серверу в игре. "+g.Join:currentRun!=null&&currentRun.Phase=="FailedActive"?"Запуск прерван ошибкой, но процесс остался жив. Откройте журнал, используйте штатную остановку. CoopHarbor не завершает мир принудительно.":currentRun!=null&&currentRun.Phase=="StopTimedOut"?"Штатная остановка не завершилась. Сервер ещё работает; не закрывайте консоль крестиком. Откройте журнал, можно повторить штатную команду.":"Процесс запущен, готовность входа ещё не подтверждена. Дождитесь сообщения о готовности в журнале.");}
  else if(sevenRecovery)SetText(network,"Незавершённое временное изменение 7DTD. Выберите «Восстановить режим подключения» после полной остановки. Не обновляйте и не переустанавливайте игру.");
  else if(!proof.Complete&&managed)SetText(network,"Шаг 1: «Скачать и установить». Мир можно перенести или настроить до первого запуска, если доступны нужные файлы.");
  else if(i.Run!=null&&i.Run.Phase=="FailedBeforeStart")SetText(network,g.Key=="7dtd"&&(i.Run.Detail??"").Contains("NoLoginTicket")?"Файлы установлены. EOS отказал в авторизации. Не скачивайте заново; проверьте EOS. Только для закрытого сервера друзей можно явно выбрать Steam-only в настройках мира (без EAC / crossplay).":"Прошлый запуск не состоялся. Посмотрите журнал; после устранения причины можно повторить запуск без скачивания.");
  else if(runtimeReady)SetText(network,"Шаг 2: «Запустить». Остальные настройки необязательны. После запуска используйте поле «Подключение».");
  else if(!idle)SetText(network,"Действия ограничены: прежний запуск или изменение не завершены подтверждённо. Откройте журнал, не перезаписывайте мир.");
  else if(proof.Complete)SetText(network,g.Key=="7dtd"&&String.IsNullOrEmpty(i.Settings.MapName)?"Шаг 2: выберите карту в настройках мира.":"Шаг 2: «"+start.Text+"» проверит возможность запуска. Готовность сервера ещё не подтверждена."); else SetText(network,g.Join+"\n"+g.PortInfo(i.Settings.Port)+". Брандмауэр и маршрутизатор не меняются.");
    statusSummary=BuildSummary(i,proof,label,canAdopt,runtimeReady,recoverAndStart,canControl);statusSummaryKey=key;
 }
 void RefreshConsoleSelection(Instance i,string key){
  if(!CanTouch(log))return;bool selectionChanged=visualInstance!=key;
  SetVisible(log,i!=null);SetVisible(welcome,i==null);
  SetVisible(liveConsole,i!=null);SetVisible(refreshLog,i!=null);SetEnabled(refreshLog,i!=null);SetText(logtitle,i==null?(showingHomeTiles==true?"Выберите игру":"Как это работает"):"Журнал действий");
  if(selectionChanged){
   if(i!=null)log.BringToFront();else welcome.BringToFront();cursors.Clear();logBatch.Reset();summaryText=null;
   if(i==null){log.Text="";visualInstance=key;logResets++;return;}
   cursors.Add(new FileTailCursor(i.SteamLogPath,12000));cursors.Add(new FileTailCursor(i.LogPath,24000));
   if(i.Settings.GameKey=="7dtd")cursors.Add(new FileTailCursor(Safe.Sub(i.Logs,"7dtd-native.log"),12000));
   string initial=statusSummaryKey==key?statusSummary:"";
   log.Text=initial+"\r\n";log.Select(log.TextLength,0);summaryText=initial;visualInstance=key;logResets++;
   sectors.Run("console.view",RefreshLogNow,true);
  }else if(i!=null&&statusSummaryKey==key&&statusSummary!=summaryText){summaryText=statusSummary;logBatch.Offer("\r\n[Состояние]\r\n"+summaryText+"\r\n");}
 }
 string BuildSummary(Instance i,SteamReceipt proof,string label,bool canAdopt,bool runtimeReady,bool recoverAndStart,bool canControl){
  var s=new System.Text.StringBuilder();s.AppendLine(i.Settings.Game.Join);s.AppendLine(label);
  if(i.Legacy)s.AppendLine("Предыдущая версия. "+(proof.Complete?proof.Detail:"Установка не подтверждена")+". "+(runtimeReady?"Можно запустить на месте в прежней папке.":recoverAndStart?"Кнопка «Проверить и запустить» проверит сохранение и попросит одно явное подтверждение запуска на месте.":canControl?"Хост и игровой процесс совпадают с проверенным протоколом.":"Запуск требует проверки состояния и установленного файла.")+" Перенос не обязателен. Просмотр не останавливает сервер.");
  else if(i.Settings.GameKey=="7dtd"&&proof.Complete&&String.IsNullOrEmpty(i.Settings.MapName))s.AppendLine("Сервер установлен. Выберите проверенную карту в настройках.");
  try{var r=i.Run;if(r!=null)s.AppendLine("Последний запуск: "+r.Detail);var op=i.Operation;if(op!=null)s.AppendLine("SteamCMD: "+op.Detail);}catch(Exception ex){s.AppendLine(ex.Message);}
  if(!i.Legacy)try{s.AppendLine(PostStop.Summary(i));}catch(Exception ex){s.AppendLine("Статус защиты: "+ex.Message);}
  return s.ToString();
 }
 static string Lan(){
  try{
   var addresses=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&(n.NetworkInterfaceType==NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)&&!System.Text.RegularExpressions.Regex.IsMatch(n.Name+" "+n.Description,"(?i)virtual|hyper-v|wsl|tailscale|vmware|docker|loopback|vethernet")).SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address).Where(x=>x.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(x)&&!x.ToString().StartsWith("169.254.")).Select(x=>x.ToString()).Distinct().ToList();
   return addresses.OrderByDescending(x=>x.StartsWith("192.168.")).FirstOrDefault()??"";
  }catch{return "";}
 }
 void CopyPlayerPassword(){var i=Selected;if(i==null)return;try{string value=PlayerPasswordAccess.Read(i);if(String.IsNullOrEmpty(value)){SetText(playerPasswordStatus,"Пароль не задан или недоступен");return;}if(smoke){if(SmokePasswordCopied!=null)SmokePasswordCopied(value);else return;}else Clipboard.SetText(value);SetText(playerPasswordStatus,"Пароль скопирован");}catch{SetText(playerPasswordStatus,"Не удалось скопировать пароль");}} void CopyConnection(bool lan){
  var i=Selected;if(i==null)return;string text=i.Settings.GameKey=="asa"?i.Settings.Name:(lan?preferredLan:"127.0.0.1")+":"+i.Settings.Port;
  if(lan&&(String.IsNullOrEmpty(preferredLan)||i.Settings.GameKey=="asa"))return;
  try{Clipboard.SetText(text);}catch(Exception ex){Theme.Error(this,ex);}
 }
 void RefreshLogNow(){
  if(!CanTouch(log)||Selected==null)return;
  var i=Selected;if(visualInstance!=i.Root)return;for(int n=0;n<cursors.Count;n++){
   if(n==0&&streamingSteam)continue; // install callback already carries these same lines.
   int ix=n;sectors.Run("console.source."+ix,()=>{string chunk=cursors[ix].Read(16384,true);if(chunk.Length>0)logBatch.Offer(Safe.Clean(chunk,i.Settings));});
  }
  string text=logBatch.Pull();if(text.Length==0)return;
  if(StableRichEdit.Append(log,text))logAppends++;
  else logBatch.Offer("[Лимит отображения. Дойдите до конца журнала или откройте исходные логи из папки сервера.]\r\n");
 }
 void Append(string x){if(closing)return;logBatch.Offer((x??"")+"\r\n");}
 async void RecoverOld(object o,EventArgs e){
  var i=Selected;if(i==null||busy)return;
  if(i.Settings.GameKey=="7dtd"&&SevenModeRuntime.CanOffer(i)){if(Theme.Confirm(this,"Восстановить исходный platform.cfg по проверенным SHA-256? Только если сервер и SteamCMD полностью остановлены. Мир не изменяется; прежнее сохранение не считается подтверждённым."))Work(()=>SevenModeRuntime.Recover(i),false,false,"runtime.recovery");return;}
  busy=true;sectors.Run("ui.work-begin",()=>{SetEnabled(list,false);RefreshInfo();},true);
  try{var proof=await Task.Run(()=>RecoveryExit.Inspect(i));if(!CanTouch(log))return;
   if(!Theme.Confirm(this,"Проверена завершённая запись мира и уже существующая отдельная копия.\n\n"+proof.Summary()+"\n\nПодтвердить только исправление устаревшего статуса запуска v0.4? Существующий run.xml будет сохранён отдельно. Мир, игровые файлы и ZIP не изменятся; сервер не запустится. После этого можно отдельно подтвердить перенос управления."))return;
   await Task.Run(()=>RecoveryExit.Reconcile(i,proof));if(CanTouch(log)){Append("Состояние восстановлено по доказательствам: сохранение движка подтверждено; код выхода хоста неизвестен. Перенос управления отдельным действием.");MessageBox.Show(this,"Статус исправлен. Мир и копия проверены, старый run.xml сохранён. Теперь можно отдельно подтвердить перенос управления.","CoopHarbor");}
  }catch(Exception ex){if(CanTouch(log))Theme.Error(this,ex);}finally{busy=false;if(CanTouch(list)){sectors.Run("ui.work-end",()=>SetEnabled(list,true),true);LoadList(i.Settings.Id);}}
 }
 void OpenAdmins(object o,EventArgs e){var i=Selected;if(i==null)return;try{using(var w=new AdminWindow(i))w.ShowDialog(this);RefreshInfo();}catch(Exception ex){Theme.Error(this,ex);}}

 void Add(object o,EventArgs e){bool guided=help!=null&&help.Mode=="guide";CloseHelp();
  if(busy||AsaBackupSchedule.IsBusy)return;
  using(var w=new Wizard(root,selectedGame,smoke?(Func<TimeSpan>)(()=>TimeSpan.Zero):null,guided)){if(smoke){w.StartPosition=FormStartPosition.Manual;w.Location=new Point(-32000,-32000);w.ShowInTaskbar=false;w.Shown+=(a,b)=>{if(SmokeWizardOpened!=null)SmokeWizardOpened(w);else w.Close();};}if(w.ShowDialog(this)==DialogResult.OK){root=w.Root;try{preferences.Root=root;if(!qaMode)Safe.Write(appOptions,preferences);}catch(Exception ex){Theme.Error(this,ex);return;}LoadList(w.CreatedInstance.Settings.Id);if(guided)help.Guard(()=>help.Start());if(w.OpenClusterOnFinish)using(var c=new AsaClusterWindow(w.CreatedInstance)){c.ShowDialog(this);LoadList(w.CreatedInstance.Settings.Id);}}}
 }
 async void Work(Action op,bool streamedSteam=false,bool controlOtherRunningHost=false,string feature="runtime.operation"){
  var opTarget=Selected;if(busy||AsaBackupSchedule.IsBusy&&!controlOtherRunningHost||opTarget==null)return;CloseHelp();busy=true;streamingSteam=streamedSteam;sectors.Run("ui.work-begin",()=>{SetEnabled(list,false);RefreshInfo();},true);
  try{Exception failure=null;bool done=await Task.Run(()=>sectors.Run(feature,()=>{try{op();}catch(Exception e){failure=e;throw;}},true));if(done)Append("Готово.");else {Append("Сбой операции: "+feature+". Подробности в журнале диагностики.");if(failure!=null&&CanTouch(log))Theme.Error(this,new IOException(Safe.Clean(failure.Message,opTarget.Settings)));}}catch(Exception ex){Append("Сбой операции: "+feature);if(CanTouch(log))Theme.Error(this,new IOException(ex.GetType().Name));}
  finally{bool streamed=streamingSteam;streamingSteam=false;busy=false;if(streamed&&cursors.Count>0)sectors.Run("console.skip",()=>cursors[0].SkipToEnd(),true);if(CanTouch(list)){sectors.Run("ui.work-end",()=>SetEnabled(list,true),true);sectors.Run("ui.progress",ApplyPendingProgress,true);RefreshInfo();if(liveConsole.Checked)sectors.Run("console.view",RefreshLogNow,true);}}
 }
 void Download(bool validate,bool updating){
  var i=Selected;if(i==null)return;string r=Engine.OwnerRoot(i);var existing=SteamReceipt.Check(i.Install,i.Settings.Game);
  if(!validate&&!updating&&existing.Complete){if(Theme.Confirm(this,"Steam уже подтверждает установку: "+existing.Detail+"\nПодтвердить состояние без скачивания?"))Work(()=>Engine.InstallGame(r,i,InstallMode.Install,Append,ShowProgress),true,false,"install");return;}
  SetVisible(progressPanel,false);
  string msg=(validate?"Проверить и при необходимости скачать повреждённые или отсутствующие файлы":updating?"Обновить сервер SteamCMD":"Установить выделенный сервер SteamCMD")+"?\n\n"+i.Settings.Game.Name+" · AppID "+i.Settings.Game.AppId+"\nПапка: "+i.Install+"\nСвободно: "+Safe.Size(Safe.Free(i.Install))+"\nОценка первой установки: "+i.Settings.Game.GiB+" ГиБ плюс резерв 10 ГиБ. Это не точный размер; Steam может потребовать дополнительные блоки для установки.\nСервер должен быть остановлен. Существующие данные будут скопированы и проверены перед обновлением.\n\nРазрешить реальную загрузку из Steam?";
  if(Theme.Confirm(this,msg)){ShowProgress(new SteamProgress{Kind="prepare",Phase="Подготовка установки",Raw="Проверяем место и сохранения"});Work(()=>Engine.InstallGame(r,i,validate?InstallMode.Repair:updating?InstallMode.Update:InstallMode.Install,Append,ShowProgress),true,false,"install");}
 }
 internal void SmokeLogBurst(int n){if(!smoke)throw new InvalidOperationException("Only smoke fixture.");Append("Synthetic background log "+n);ShowProgress(new SteamProgress{Kind="synthetic",Phase="Synthetic lifecycle test",Raw="Synthetic callback "+n});}
 internal void ShowSmokeState(Instance i,bool withProgress=false,bool images=true){
  if(!smoke)throw new InvalidOperationException("Only smoke fixture.");
  items=new List<Instance>{i};selectedGame=i.Settings.GameKey;expanded.Add(selectedGame);quietMode.Checked=!images;ApplyGameTheme(selectedGame);
  RebuildNavigation(i.Settings.Id,selectedGame);
  if(withProgress){ShowProgress(new SteamProgress{Phase="Загрузка данных сервера",Kind="app:downloading",Current=1048576000,Total=2112876241,Fraction=1048576000d/2112876241,Rate=24159191,Eta=44,Raw="Update state (0x61) downloading, progress: 49.63 (1048576000 / 2112876241)"});}
 }
 void ShowProgress(SteamProgress p){
  if(closing)return;
  lock(progressGate){pendingProgress=p;progressDirty=true;lastProgressUtc=DateTime.UtcNow;}
  if(Thread.CurrentThread.ManagedThreadId==uiThread)sectors.Run("ui.progress",ApplyPendingProgress);
 }
 void ApplyPendingProgress(){
  if(!CanTouch(progressText)||!CanTouch(progressBar)||!CanTouch(progressRaw))return;
  SteamProgress p=null;DateTime last;
  lock(progressGate){if(progressDirty){p=pendingProgress;}last=lastProgressUtc;}
  if(p!=null){
   lastProgress=p;SetVisible(progressPanel,true);SetText(progressText,p.Describe());SetText(progressRaw,p.Raw);
   int f=p.Fraction>=0&&p.Fraction<=1?(int)Math.Round(p.Fraction*1000):-1;if(progressBar.Fraction!=f){progressBar.Fraction=f;uiChanges++;}lock(progressGate){if(Object.ReferenceEquals(p,pendingProgress))progressDirty=false;}
  }else if(busy&&lastProgress!=null&&DateTime.UtcNow-last>TimeSpan.FromSeconds(8)){SetText(progressText,lastProgress.Phase+" · нет новых измерений · скорость и время: —");}
 }
 internal string SmokeStartState(){if(!smoke)throw new InvalidOperationException("Test only");var i=Selected;return start.Visible+"|"+start.Enabled+"|"+start.Text+"|"+(i==null?"":i.Root);}
 internal int[] SteadySnapshot(){return new[]{uiChanges,logAppends,logResets,navRefreshes,themeChanges};}
 internal void SmokeRefresh(){if(!smoke)throw new InvalidOperationException("Test only");RefreshTick(this,EventArgs.Empty);}
 internal RichTextBox SmokeLogControl(){if(!smoke)throw new InvalidOperationException("Test only");return log;}
 internal void SmokeEnableLive(){if(!smoke)throw new InvalidOperationException("Test only");liveConsole.Checked=true;}

 async void AdoptOld(object o,EventArgs e){
  var old=Selected;if(old==null||!old.Legacy||busy)return;
  string target=String.IsNullOrEmpty(root)?Engine.DefaultRoot:root;
  var proof=SteamReceipt.Check(old.Install,old.Settings.Game);
  if(!Theme.Confirm(this,"Перенести управление старым сервером в v0.5?\n\n"+old.Settings.Name+" · "+old.Settings.Game.Name+"\nИз: "+old.Root+"\nВ: "+target+"\\instances\\"+old.Settings.Id+"\n"+proof.Detail+"\n\nПеремещается весь каталог на том же диске D: (без копирования игровых файлов и без скачивания). Старый EXE больше не будет показывать этот профиль; исходные настройки сохраняются в отдельной папке внутри него. Данные не перезаписываются. Проверим остановку и пути ещё раз; при риске не будем переносить. Продолжить?"))return;
  busy=true;sectors.Run("ui.work-begin",()=>{SetEnabled(list,false);RefreshInfo();},true);
  try{var next=await Task.Run(()=>Adoption.Move(old,target,Append));root=target;preferences.Root=root;if(!qaMode)Safe.Write(appOptions,preferences);busy=false;LoadList(next.Settings.Id);Append("Готово: старый сервер принят без загрузки.");}
  catch(Exception ex){if(CanTouch(log))Theme.Error(this,ex);}
  finally{busy=false;if(CanTouch(list)){sectors.Run("ui.work-end",()=>SetEnabled(list,true),true);LoadList();}}
 }
 void OtherServers(object o,EventArgs e){if(selectedGame!=null)using(var w=new ExternalWindow(selectedGame))w.ShowDialog(this);}
 void Install(object o,EventArgs e){Download(false,false);}
 void UpdateGame(object o,EventArgs e){Download(false,true);}
 void RepairGame(object o,EventArgs e){Download(true,true);}
 async void Start(object o,EventArgs e){
  var i=Selected;if(i==null||busy)return;
  string caveats=i.Settings.Password=="123456"?"\nВНИМАНИЕ: пароль входа 123456 слабый, используйте только доверенную локальную сеть или замените пароль.":"";
  if(i.Settings.GameKey=="asa"&&!String.IsNullOrEmpty(i.Settings.ArkModIds)||i.Settings.GameKey=="pz"&&!String.IsNullOrEmpty(Mods.CurrentPzWorkshop(i)))caveats+="\nВыбранные моды могут загрузиться и исполниться при запуске. Убедитесь в совместимости и доверии к авторам.";
  if(i.Settings.GameKey=="valheim"&&i.Settings.ValheimApplyModifiers)caveats+="\nМодификаторы будут заменены по выбранному набору после проверенной резервной копии существующего мира.";
  if(i.Settings.GameKey=="7dtd"&&i.Settings.SevenSteamOnly)caveats+="\n"+SevenModeRuntime.Warning+"\nПодтвердите запуск именно в выбранном режиме.";
  string prompt="Запустить "+i.Settings.Name+" на месте?\n\nПапка: "+i.Root+"\nСхема "+i.Settings.Schema+" сохраняется. Игровые файлы не переносятся и не скачиваются повторно. Хост v0.15 проверит каталог, установку и занятость портов. При необходимости создаст копию мира/исходных настроек.\nWindows может показать запрос брандмауэра; CoopHarbor не добавляет правила и не меняет роутер. Запуск может изменить мир. Не закрывайте консоль крестиком."+caveats;
  if(RuntimeBridge.CanStart(i)){if(Theme.Confirm(this,prompt))Work(()=>Host.Launch(i),false,false,"runtime.launch");return;}
  bool stale=false;try{var r=i.Run;stale=i.Settings.Schema==4&&i.Settings.GameKey=="valheim"&&r!=null&&(r.Phase=="Ready"||r.Phase=="Running"||r.Phase=="Stopping"||r.Phase=="Uncertain")&&!Safe.Alive(r.HostPid,r.HostTicks)&&!Safe.Alive(r.GamePid,r.GameTicks);}catch{}
  if(!stale){Theme.Error(this,new InvalidOperationException(RuntimeBridge.Why(i)));return;}
  busy=true;sectors.Run("ui.work-begin",()=>{SetEnabled(list,false);RefreshInfo();},true);
  try{
   var proof=await Task.Run(()=>RecoveryExit.Inspect(i));if(!CanTouch(log))return;
   if(!Theme.Confirm(this,"Проверена завершённая запись старого мира и отдельная резервная копия.\n\n"+proof.Summary()+"\n\nОдним действием: сохранить оригинал устаревшего run.xml, исправить только статус завершения и затем ЗАПУСТИТЬ тот же сервер на прежнем месте. Никакого переноса и повторного скачивания.\n\n"+prompt))return;
   await Task.Run(()=>{using(var reservation=RuntimeBridge.Acquire(i)){RecoveryExit.Reconcile(i,proof);}var current=new Instance(i.Root);Host.Launch(current);});
   Append("Запрос запуска на месте принят. Дождитесь сообщения о готовности игрового сервера.");
  }catch(Exception ex){Append("Запуск не выполнен: "+ex.Message);if(CanTouch(log))Theme.Error(this,ex);}
  finally{busy=false;if(CanTouch(list)){sectors.Run("ui.work-end",()=>SetEnabled(list,true),true);RefreshInfo();if(liveConsole.Checked)sectors.Run("console.view",RefreshLogNow,true);}}
 }
 void Stop(object o,EventArgs e){
  var i=Selected;if(i==null)return;
  if(!RuntimeBridge.CanControl(i)){Theme.Error(this,new InvalidOperationException("Хост и игровой процесс не совпадают с проверенным протоколом. Запрос не отправлен."));return;}
  string text=Adapters.StopAdvice(i.Settings.GameKey);
  if(!RuntimeBridge.AutomaticStopFor(i)){MessageBox.Show(this,text,"Штатная остановка игры",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
  if(Theme.Confirm(this,text+"\n\nИгроки отключатся. Запрос будет отправлен именно подтверждённому хосту этого профиля. Дождитесь завершения и проверенной копии. Продолжить?"))Work(()=>{Host.RequestStop(i);Append("Запрос передан подтверждённому хосту. Это ещё не доказательство завершения/сохранения.");},false,true);
 }

 void BackupGame(object o,EventArgs e){
  var i=Selected;if(i==null)return;
  if(Theme.Confirm(this,"Создать отдельную проверенную резервную копию сохранений и конфигураций?\n\nСервер должен быть остановлен. Источник не удаляется. ZIP будет прочитан повторно, каждый файл проверен SHA-256."))Work(()=>{Backup.Make(i,Append);},false,false,"backup.manual");
 }
 void ImportGame(object o,EventArgs e){
  var i=Selected;if(i==null)return;
  var answer=MessageBox.Show(this,"Импортировать мир в пустой экземпляр?\n\nДа — ZIP резервной копии CoopHarbor.\nНет — папка сохранений из игры.\nОтмена — ничего не менять.\n\nСуществующие файлы НЕ перезаписываются. "+i.ImportHint(),"Импорт",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button3);
  if(answer==DialogResult.Yes){using(var d=new OpenFileDialog{Filter="Резервная копия CoopHarbor (*.zip)|*.zip",CheckFileExists=true,Multiselect=false})if(d.ShowDialog(this)==DialogResult.OK){string p=d.FileName;if(Theme.Confirm(this,"Проверить и восстановить из\n"+p+"?\nИсточник останется неизменным."))Work(()=>Backup.RestoreZip(i,p,Append),false,false,"backup.restore");}}
  if(answer==DialogResult.No){using(var d=new FolderBrowserDialog{Description=i.ImportHint(),ShowNewFolderButton=false})if(d.ShowDialog(this)==DialogResult.OK){string p=d.SelectedPath;if(Theme.Confirm(this,"Скопировать все данные из\n"+p+"?\nПуть назначения: "+i.GameDataRoot+"\nИсточник останется неизменным."))Work(()=>Backup.ImportFolder(i,p,Append),false,false,"backup.import");}}
 }
 void OpenMods(object o,EventArgs e){var i=Selected;if(i==null)return;try{using(Form w=i.Settings.GameKey=="asa"?(Form)new AsaCurseWindow(i):i.Settings.GameKey=="pz"?(Form)new PzProWindow(i):new ModsWindow(i))if(w.ShowDialog(this)==DialogResult.OK)LoadList(i.Settings.Id);}catch(Exception ex){Theme.Error(this,ex);}}
 void OpenAsa(Func<Instance,Form> factory){var i=Selected;if(i==null||i.Settings.GameKey!="asa")return;try{i.EnsureIdle();using(var w=factory(i))w.ShowDialog(this);LoadList(i.Settings.Id);}catch(Exception ex){Theme.Error(this,ex);}}
 void OpenCluster(object o,EventArgs e){var i=Selected;if(i==null||i.Settings.GameKey!="asa")return;try{using(var w=new AsaClusterWindow(i))w.ShowDialog(this);LoadList(i.Settings.Id);}catch(Exception ex){Theme.Error(this,ex);}}
 void OpenLocalSeed(object o,EventArgs e){var i=Selected;if(i==null)return;try{var choices=AsaInstallReuse.Candidates(i,items);if(choices.Count==0){MessageBox.Show(this,"Нужна свежая установка SteamCMD CoopHarbor, которую ещё не запускали. Скопировать уже запущенную карту нельзя: так не попадут чужие сейвы или настройки. Выберите «Скачать и установить».","Локальная установка");return;}using(var f=new Form()){var frame=DialogLayout.Frame(f,"Установить без загрузки","Выберите свежий сервер ASA из этого же каталога. Копируем только файлы установки; новые сохранения и настройки создаются отдельно.",850,450);var cb=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};cb.Items.AddRange(choices.Cast<object>().ToArray());cb.SelectedIndex=0;frame.Controls.Add(cb,0,2);var bot=DialogLayout.Footer(frame);bot.Controls.Add(Theme.Button("Копировать",(a,b)=>{f.DialogResult=DialogResult.OK;f.Close();},true));bot.Controls.Add(Theme.Button("Отмена",(a,b)=>f.Close()));if(f.ShowDialog(this)==DialogResult.OK){var source=(Instance)cb.SelectedItem;if(Theme.Confirm(this,"Копировать проверенные файлы установки из «"+source.Settings.Name+"»? Потребуется обычное место для второй установки. Сетевой загрузки не будет, никаких жёстких ссылок."))Work(()=>AsaInstallReuse.Copy(source,i,Append,ShowProgress),true,false,"install.reuse");}}}catch(Exception ex){Theme.Error(this,ex);}}
 void OpenAsaStartup(object o,EventArgs e){OpenAsa(i=>new AsaStartupWindow(i));}
 void OpenOverrides(object o,EventArgs e){OpenAsa(i=>new AsaOverridesWindow(i));}
 void OpenRcon(object o,EventArgs e){var i=Selected;if(i==null||i.Settings.GameKey!="asa"||qaMode)return;try{using(var w=new AsaRconWindow(i))w.ShowDialog(this);RefreshInfo();}catch(Exception ex){Theme.Error(this,ex);}}
 void OpenSettings(object o,EventArgs e){
  var i=Selected;if(i==null)return;try{
   if(!showAdvanced){
    bool canEdit=!i.Legacy&&!busy;try{i.EnsureIdle();}catch{canEdit=false;}
    using(var basic=new BasicSettingsWindow(i,canEdit)){if(smoke){basic.StartPosition=FormStartPosition.Manual;basic.Location=new Point(-32000,-32000);basic.ShowInTaskbar=false;basic.Shown+=(a,b)=>{if(SmokeBasicOpened!=null)SmokeBasicOpened(basic);else basic.Close();};}if(basic.ShowDialog(this)!=DialogResult.OK)return;if(basic.RequestPassword){ChangePassword(o,e);return;}if(!basic.RequestAdvanced)return;}
    ToggleAdvanced();
   }
   Form w=i.Settings.GameKey=="7dtd"?(Form)new SevenMapWindow(i):i.Settings.GameKey=="valheim"?(Form)new ValheimWindow(i):i.Settings.GameKey=="pz"?(Form)new PzProWindow(i):new NativeIniWindow(i);
   using(w)if(w.ShowDialog(this)==DialogResult.OK)LoadList(i.Settings.Id);
  }catch(Exception ex){Theme.Error(this,ex);}
 }
 void OpenProtection(object o,EventArgs e){var i=Selected;if(i==null)return;try{using(var w=new ProtectionWindow(i))if(w.ShowDialog(this)==DialogResult.OK)LoadList(i.Settings.Id);}catch(Exception ex){Theme.Error(this,ex);}}
 void OpenMigration(object o,EventArgs e){var i=Selected;if(i==null)return;try{using(var w=new MigrationWindow(i))if(w.ShowDialog(this)==DialogResult.OK)LoadList(i.Settings.Id);}catch(Exception ex){Theme.Error(this,ex);}}
 void ChangePassword(object o,EventArgs e){
  var i=Selected;if(i==null)return;
  try{i.EnsureIdle();using(var f=new Form()){
   var layout=DialogLayout.Frame(f,"Пароль входа","Пароль игроков меняется отдельно от пароля администратора. Для открытого Интернета не используйте 123456.",700,350);
   var p=Theme.Box("",true);p.Text=i.Settings.Password;layout.Controls.Add(p,0,2);var bottom=DialogLayout.Footer(layout);
   bottom.Controls.Add(Theme.Button("Сохранить",(a,b)=>{try{using(var lease=ProfileEditLease.Open(i)){lease.Current.Settings.PasswordProtected=Safe.Encrypt(p.Text);lease.CommitSettings();}f.DialogResult=DialogResult.OK;f.Close();}catch(Exception ex){Theme.Error(f,ex);}},true));bottom.Controls.Add(Theme.Button("Отмена",(a,b)=>f.Close()));if(f.ShowDialog(this)==DialogResult.OK)LoadList(i.Settings.Id);
  }}catch(Exception ex){Theme.Error(this,ex);}
 }
 void ShowPasswords(object o,EventArgs e){
  var i=Selected;if(i==null)return;
  if(Theme.Confirm(this,"Показать пароли только в этом локальном окне? Не показывайте пароли посторонним."))MessageBox.Show(this,"Пароль входа: "+i.Settings.Password+(i.Settings.Game.HasAdmin?"\nПароль администратора: "+i.Settings.Admin:"")+(i.Settings.GameKey=="pz"?"\nВ импортированном мире может сохраниться прежний пароль администратора.":""),"Пароли "+i.Settings.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 void OpenFolder(object o,EventArgs e){var i=Selected;if(i!=null)try{Process.Start("explorer.exe",Safe.Quote(i.Root));}catch(Exception ex){Theme.Error(this,ex);}}
}
public static class Program {
 [STAThread] public static int Main(string[] args){
  AppDomain.CurrentDomain.UnhandledException+=(sender,e)=>DiagnosticReport.FlushCritical("unhandled","process.unhandled",null,e.ExceptionObject as Exception);
  if(args.Length==3&&args[0]=="--host")return Host.Run(args[1],args[2]);
#if QA_NATIVE
  if(args.Length>=1&&args[0]=="--qa-native")return QaNativeCommand.Run(args);
#endif
  if(args.Length==1&&args[0]=="--ui-smoke-diagnostics"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return DiagnosticSmoke.Run();}
  if(args.Length==1&&args[0]=="--ui-smoke-updater"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return UpdateSmoke.Run();}
  if(args.Length==1&&args[0]=="--ui-smoke-faults"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return FaultSmoke.Run();}
   if(args.Length==1&&args[0]=="--ui-smoke-help"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return HelpSmoke.Run();}
  if(args.Length==1&&args[0]=="--ui-smoke-copydesk"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return CopyDeskSmoke.Run();}
  if(args.Length==1&&args[0]=="--discover-report")return DiscoveryReport.Run();
  if(args.Length==1&&args[0]=="--server-report")return ServerReport.Run();
  if(args.Length==1&&args[0]=="--recovery-report")return RecoveryReport.Run();
  if(args.Length==1&&args[0]=="--compat-report")return CompatibilityReport.Run();
  if(args.Length==1&&args[0]=="--ui-smoke-simple"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return SimpleUxSmoke.Run();}if(args.Length==1&&args[0]=="--ui-smoke-asa"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return AsaSmoke.Run();}if(args.Length==1&&args[0]=="--ui-smoke-lifecycle"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return LifecycleSmoke.Run();}
  if(args.Length==1&&args[0]=="--ui-smoke-steady"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return SteadySmoke.Run();}
  if(args.Length==1&&args[0]=="--ui-smoke-appearance"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return AppearanceSmoke.Run();}
  if(args.Length==1&&args[0]=="--ui-smoke-themes"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return ThemeNavigationSmoke.Run();}
  if(args.Length==1&&args[0]=="--ui-smoke-compat"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return CompatibilitySmoke.Run(false);}
  if(args.Length==2&&args[0]=="--qa-root"){try{string qr=QaBoundary.Validate(args[1]);Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);bool qaOwned=false;using(var mx=new Mutex(true,@"Local\Rockmen-QA-v07",out qaOwned)){if(!qaOwned)return 4;using(var window=new MainWindow(false,qr))Application.Run(window);mx.ReleaseMutex();}return 0;}catch(Exception e){MessageBox.Show("Тестовая среда не подтверждена: "+e.Message);return 3;}}
  bool smoke=args.Length==1&&args[0]=="--ui-smoke";
  bool featureSmoke=args.Length==1&&args[0]=="--ui-smoke-features";
  if(featureSmoke){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);return FeatureSmoke.Run();}
  if(args.Length>0&&!smoke)return 2;
  bool owned=false;
  using(var mutex=new Mutex(true,@"Local\Rockmen-Desktop-v1",out owned)){
   if(!owned&&!smoke){MessageBox.Show("CoopHarbor уже открыт.","CoopHarbor");return 0;}
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   if(!smoke){Application.ThreadException+=(sender,e)=>{DiagnosticReport.Record("unhandled","ui.unhandled",null,e.Exception);try{MessageBox.Show("Операция приложения не завершена. Диагностический отчёт доступен в настройках. Отдельные серверы не останавливаем автоматически.","CoopHarbor");}catch{}};}
   using(var window=new MainWindow(smoke)){
    int smokeError=0;
    if(smoke){
     var t=new System.Windows.Forms.Timer{Interval=1000};
     t.Tick+=(o,e)=>{
      t.Stop();
      try{
       string output=Safe.Sub(Engine.AppDir,@"v0.16\tests");string run=Guid.NewGuid().ToString("N").Substring(0,8);
       using(var bmp=new Bitmap(window.Width,window.Height)){window.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Safe.Sub(output,"ui-main-"+run+".png"),System.Drawing.Imaging.ImageFormat.Png);}
       using(var wizard=new Wizard(null)){wizard.StartPosition=FormStartPosition.Manual;wizard.Location=new Point(-32000,-32000);wizard.ShowInTaskbar=false;
        var wt=new System.Windows.Forms.Timer{Interval=600};wt.Tick+=(wo,we)=>{wt.Stop();try{using(var bmp=new Bitmap(wizard.Width,wizard.Height)){wizard.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Safe.Sub(output,"ui-wizard-"+run+".png"),System.Drawing.Imaging.ImageFormat.Png);}}catch{smokeError=1;}wizard.Close();};
        wizard.Shown+=(wo,we)=>wt.Start();wizard.ShowDialog(window);wt.Dispose();
       }
       Safe.TextWrite(Safe.Sub(output,"ui-smoke-"+run+".txt"),"ENTRYPOINT: CoopHarbor-v0.16.exe --ui-smoke\r\nMain window and wizard shown on Windows.\r\nNo application data, SteamCMD or game process created.\r\nResult: "+(smokeError==0?"PASS":"FAIL"));
      }catch{smokeError=1;}
      window.Close();
     };
     window.Shown+=(o,e)=>t.Start();
    }
    Application.Run(window);
    if(smokeError!=0)return smokeError;
   }
   if(owned)mutex.ReleaseMutex();
  }return 0;
 }
}
}