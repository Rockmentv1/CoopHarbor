using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
namespace Rockmen {
public sealed class AsaStartupWindow:Form {
 readonly Instance inst; readonly Func<IWin32Window,string,bool> confirm; readonly string hash; readonly AsaStartupProfile initial;
 readonly Dictionary<string,CheckBox> flags=new Dictionary<string,CheckBox>();
 ComboBox platform,culture,mode,ev,ip,priority,spawn;CheckBox noai; CheckedListBox cores; TextBox mapId,preview; Label status;
 static ComboBox Choose(string[] values,string[] titles,string current){
  if(values.Length!=titles.Length)throw new ArgumentException("Неверный список");
  var c=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat};
  c.Items.AddRange(L.Many(titles).Cast<object>().ToArray());c.Tag=values;c.SelectedIndex=Array.IndexOf(values,current);return c;
 }
 static string Get(ComboBox c){if(c.SelectedIndex<0)throw new InvalidOperationException("Выберите значение из списка.");return ((string[])c.Tag)[c.SelectedIndex];}
 static TabPage Page(TabControl t,string title){var p=new TabPage(title){Padding=new Padding(10),BackColor=Theme.BG};t.TabPages.Add(p);return p;}
 static string[] Names(string[] vals,string first){return vals.Select(x=>x==""?first:x).ToArray();}
 static void Info(Control parent,string text){var t=DialogLayout.Area(text,true);t.Font=Theme.Font(10);t.ForeColor=Theme.Ink;t.BackColor=Theme.Card;parent.Controls.Add(t);}
 internal static readonly string Limitations =
  "Игровой порт и лимит игроков задаются профилем. Порт RCON и TCP-доступ не включаются этим экраном. Кластер и пути межсерверных передач принадлежат мастеру кластеров. Порядок модов задаётся в менеджере модов.\r\n\r\n"+
  "Карта-мод: введите положительный Project ID именно карты для ASA и добавьте его в список модов профиля. При запуске CoopHarbor убирает позиционное имя обычной карты и добавляет -MapModID. Если в мире уже играли, не меняйте карту: создайте отдельный экземпляр. Для карт-модов ещё не проверен перенос в кластере.\r\n\r\n"+
  "Владельцам кластера: выставляйте совместимые платформы, моды и версии всех карт. MultiHome лишь привязывает процесс к выбранному локальному адресу: не включает RCON, не открывает сетевые порты, не меняет роутер и не публикует IP.\r\n\r\n"+
  "Не выполняются автоматически: Convert to Store и иные конвертации, очистка строений/предметов, Force Respawn / Wipe, сброс диких существ, отключение BattlEye и защит карты, автоперезапуск по лимиту памяти, внешние IP и динамические URL, приоритет Real Time. Эти действия могут повредить прогресс, остановить доступ или уменьшить защиту.\r\n\r\n"+
  "No AI, No Dinos и исключения спавна доступны только для пустого одиночного серверного профиля до первого запуска, не для кластера. Экспериментальный UDP Socket Port, CRC-лог косметики и сетевое управление через RCON только справочные. При нестандартных параметрах нагрузки проверяйте работу на копии мира. Наличие флага в менеджере ещё не доказывает его эффект в вашей сборке ARK.\r\n\r\n"+
  "Источники: установленный ASA Dedicated Manager 3.8.2.7, его журнал изменений, документация Studio Wildcard (devkit.studiowildcard.com/changelog, раздел MapModID), справочник командной строки Unreal Engine (dev.epicgames.com).";
 public AsaStartupWindow(Instance i):this(i,Theme.Confirm){}
 internal AsaStartupWindow(Instance i, Func<IWin32Window,string,bool> ask){
  confirm=ask;inst=i;i.EnsureIdle();hash=AsaStartup.Fingerprint(i);initial=AsaStartup.Load(i);
  var frame=DialogLayout.Frame(this,"Параметры запуска ARK","Остановленный сервер · "+i.Settings.Name+". Пока не нажмёте «Сохранить», ничего не меняется. Неуказанные параметры остаются под управлением игры.",940,734);
  var tabs=new TabControl{Dock=DockStyle.Fill};frame.Controls.Add(tabs,0,2);
  var general=Page(tabs,"Сервер и сеть");var g=DialogLayout.Fields();general.Controls.Add(g);
  platform=Choose(AsaStartup.Platforms,new[]{"Как в игре","Только Steam (PC)","Все платформы (ALL)"},initial.Platform);DialogLayout.Row(g,"Платформы игроков",platform);
  culture=Choose(AsaStartup.Cultures,Names(AsaStartup.Cultures,"Как в игре"),initial.Culture);DialogLayout.Row(g,"Язык игрового сервера",culture);
  string[] ips;try{ips=AsaStartup.BindChoices();}catch{ips=new string[0];}ips=(new[]{""}).Concat(ips).Concat(initial.MultiHome==""?new string[0]:new[]{initial.MultiHome}).Distinct().ToArray();
  ip=Choose(ips,Names(ips,"Автоматически (без MultiHome)"),initial.MultiHome);DialogLayout.Row(g,"Локальный интерфейс",ip);
  DialogLayout.Row(g,"Игровой UDP-порт",Theme.Label(i.Settings.Port.ToString(CultureInfo.InvariantCulture)+"  ·  из профиля",10));
  DialogLayout.Row(g,"Количество игроков",Theme.Label(i.Settings.MaxPlayers.ToString(CultureInfo.InvariantCulture)+"  ·  из профиля",10));
  mapId=Theme.Box(initial.MapMod);mapId.MaxLength=10;DialogLayout.Row(g,"Карта-мод · Project ID",mapId);
  var m=Theme.Label("Оставь пустым для обычной карты. Для карты-мода сначала добавь её ID в список модов. Действующий мир заменить нельзя.",10);m.MaximumSize=new Size(525,0);DialogLayout.Row(g,"Выбор карты",m);
  var perf=Page(tabs,"Процессор");var p=DialogLayout.Fields();perf.Controls.Add(p);
  mode=Choose(AsaStartup.Threads,new[]{"Автоматически","Один поток · диагностика","Принудительные потоки производительности","Без потоков производительности"},initial.ThreadMode);DialogLayout.Row(p,"Режим потоков ARK",mode);
  priority=Choose(AsaStartup.Priorities,new[]{"Как назначит Windows","Ниже обычного","Обычный"},initial.Priority);DialogLayout.Row(p,"Приоритет на Windows",priority);
  long avail=AsaStartup.AvailableMask(), selected=AsaStartup.CoreMask(initial.Cores);cores=new CheckedListBox{Dock=DockStyle.Top,Height=138,CheckOnClick=true,IntegralHeight=false};
  for(int n=0;n<63;n++){long bit=1L<<n;if(((avail|selected)&bit)!=0)cores.Items.Add(n,(selected&bit)!=0);}
  cores.Enabled=avail!=0||selected!=0;DialogLayout.Row(p,"Логические ядра CPU",cores);
  var cpuHint=Theme.Label("Без отметок Windows выбирает сама. Для систем с несколькими процессорными группами ручная привязка отключена. Настройки применяются только к процессу выбранного сервера.",10);cpuHint.MaximumSize=new Size(500,0);DialogLayout.Row(p,"По умолчанию",cpuHint);
  var gameplay=Page(tabs,"Игра и журналы");
  var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill};gameplay.Controls.Add(scroll);
  var checks=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(3),Margin=new Padding(0)};scroll.Controls.Add(checks);
  foreach(var group in AsaStartup.Features.GroupBy(f=>f.Group)){
   var head=Theme.Label(group.Key,12,true);head.Margin=new Padding(0,7,0,2);checks.Controls.Add(head);
   foreach(var f in group){var c=new CheckBox{Text=f.Title+"   (-"+f.Key+")",AutoSize=true,Checked=initial.Flags.Contains(f.Key),Margin=new Padding(9,3,4,3)};flags.Add(f.Key,c);checks.Controls.Add(c);}
  }
  var sandbox=Page(tabs,"Песочница");var sc=DialogLayout.Fields();sandbox.Controls.Add(sc);
  spawn=Choose(AsaStartup.SpawnModes,new[]{"Штатный спавн","Без динозавров","Только принудительный спавн","Только спавн при стриминге мира","Только ручной спавн","Только водный спавн"},initial.SpawnMode);DialogLayout.Row(sc,"Спавн существ",spawn);
  noai=new CheckBox{Text="Отключить ИИ (NoAI)",AutoSize=true,Checked=initial.NoAI};DialogLayout.Row(sc,"Искусственный интеллект",noai);
  var caution=Theme.Label("Только для экспериментов на новом, пустом сервере. Существующий мир или профиль с историей запуска переключить нельзя. Эти параметры недоступны для кластеров и могут нарушить обычный игровой процесс.",10);caution.MaximumSize=new Size(500,0);DialogLayout.Row(sc,"Ограничение",caution);
  var eventPage=Page(tabs,"Цвета");var ec=DialogLayout.Fields();eventPage.Controls.Add(ec);ev=Choose(AsaStartup.Events,new[]{"Обычные цвета","Pride Colors","Olympic Colors","Halloween Colors"},initial.Event);DialogLayout.Row(ec,"Цвета новых существ",ev);
  var note=Theme.Label("Эффект зависит от сборки и события. Уже существующих динозавров CoopHarbor не удаляет и не перекрашивает.",10);note.MaximumSize=new Size(500,0);DialogLayout.Row(ec,"Как это работает",note);
  var pv=Page(tabs,"Предпросмотр");preview=DialogLayout.Area("",true);pv.Controls.Add(preview);
  var help=Page(tabs,"Справка");Info(help,Limitations);tabs.SelectedIndexChanged+=(a,b)=>{if(tabs.SelectedTab==pv)RefreshPreview();};
  var foot=DialogLayout.Footer(frame);foot.Controls.Add(Theme.Button("Сохранить",Save,true));foot.Controls.Add(Theme.Button("Отмена",(a,b)=>Close()));status=Theme.Label("",10);foot.Controls.Add(status);
 }
 AsaStartupProfile Draft(){return new AsaStartupProfile{Owner=initial.Owner,Platform=Get(platform),Culture=Get(culture),ThreadMode=Get(mode),Event=Get(ev),MultiHome=Get(ip),MapMod=mapId.Text.Trim(),Priority=Get(priority),NoAI=noai.Checked,SpawnMode=Get(spawn),Cores=String.Join(",",cores.CheckedItems.Cast<int>().OrderBy(x=>x).Select(x=>x.ToString(CultureInfo.InvariantCulture))),Flags=AsaStartup.Features.Where(f=>flags[f.Key].Checked).Select(f=>f.Key).ToList()};}
 void RefreshPreview(){try{var q=Draft();string[] args=AsaStartup.Build(q);preview.Text="Дополнительные аргументы одного запуска (не команда для оболочки):\r\n\r\n"+(args.Length==0?"[параметры игры по умолчанию]":String.Join("\r\n",args))+"\r\n\r\nПриоритет Windows: "+(q.Priority==""?"по умолчанию":q.Priority)+"\r\nЛогические CPU: "+(q.Cores==""?"автоматически":q.Cores)+"\r\n\r\nСохранённые пароли здесь не отображаются. Порт и системные аргументы добавляет CoopHarbor."; }catch(Exception e){preview.Text=e.Message;}}
 internal static void SmokeEdit(Instance fixture){
  bool asked=false;using(var w=new AsaStartupWindow(fixture,(owner,message)=>{asked=true;return true;})){
   w.StartPosition=FormStartPosition.Manual;w.Location=new Point(-16000,-16000);w.ShowInTaskbar=false;w.Show();Application.DoEvents();
   w.platform.SelectedIndex=1;w.culture.SelectedIndex=1;w.flags["servergamelog"].Checked=true;
   w.RefreshPreview();if(!w.preview.Text.Contains("-ServerPlatform=PC")||!w.preview.Text.Contains("-culture=ru"))throw new InvalidOperationException("Startup preview mismatch");
   var button=Walk(w).OfType<Button>().Single(b=>b.Text=="Сохранить");button.PerformClick();Application.DoEvents();
   if(!asked||w.DialogResult!=DialogResult.OK)throw new InvalidOperationException("Startup save did not complete");
  }
 }
 static IEnumerable<Control> Walk(Control p){foreach(Control c in p.Controls){yield return c; foreach(var cc in Walk(c))yield return cc;}}
 void Save(object sender,EventArgs e){try{var q=Draft();var args=AsaStartup.Build(q);if(initial.Priority==q.Priority&&initial.Cores==q.Cores&&AsaStartup.Build(initial).SequenceEqual(args)){DialogResult=DialogResult.OK;Close();return;}
  if(!confirm(this,"Сохранить новые параметры для следующего запуска? "+(inst.Settings.Schema<6?"После подтверждения профиль будет открываться для управления в Rockmen 0.6 и новее. Текущий instance.xml получит резервную копию. ":"")+"Действующие процессы, исходные миры и настройки Windows других приложений не меняются."))return;
  AsaStartup.Save(inst,q,hash);DialogResult=DialogResult.OK;Close();
 }catch(Exception ex){status.Text="Не сохранено";Theme.Error(this,ex);}}
}
}