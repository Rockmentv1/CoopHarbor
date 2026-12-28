using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
namespace Rockmen {
public sealed class IniOption {
 public string File,Section,Key,Group,Label,Value="",Original="",Type,Reason="",Note="",Base="";
 public bool Existing,Locked,Multiple,Remove;
 public override string ToString(){return Label;}
}
public static partial class NativeIni {
 public static readonly string[] AsaGroups=AsaCatalog.Create().Select(x=>x.Group).Distinct().Concat(new[]{AsaCatalog.Extra}).ToArray();
 public static readonly string[] PzGroups={"Игра","Игрок и PvP","Мир","Предметы","Связь","Дополнительные"};
 public static string PathFor(Instance i,string file){
  if(i.Settings.GameKey=="asa"&&(file==AsaCatalog.Gus||file==AsaCatalog.Game))return Safe.Sub(i.Install,@"ShooterGame\Saved\Config\WindowsServer\"+file);
  if(i.Settings.GameKey=="pz"&&file=="Server.ini")return Mods.PzIni(i);
  throw new InvalidOperationException("Неизвестный INI-файл.");
 }
 static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Protected(string k){return AsaCatalog.IsSecret(k)||Regex.IsMatch(k,@"(?:^|Server|Query|Peer|UDP|TCP|HTTP|RCON|Steam)Port(?:s|Number)?$|^RCON|^Admin|Address|^MaxPlayers$|^WinLiveMaxPlayers$|^MaxPlayerCount$|^Public(Name)?$|^Open$|^Server(Name|Password|IP)$|^SessionName$|^Map$|^Mod(s|Ids)$|^ActiveMod|^ActiveMapMod$|WorkshopItems|^Exclusive|^MultiHome|Cluster|(^|Server)IP$|BindAddress|UPnP|BattleEye|BattlEye|^EAC|^CommandLine|Executable|^Script|^Exec|Credential|Password|Directory|Folder|Path|URL|ServerBrowser|^API|WebHook|^Security|^PrivateKey",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
 static string PzGroup(string key){string k=key.ToLowerInvariant();if(k.Contains("pvp")||k.Contains("safety")||k.Contains("player")||k.Contains("respawn"))return "Игрок и PvP";if(k.Contains("loot")||k.Contains("item")||k.Contains("spawn"))return "Предметы";if(k.Contains("chat")||k.Contains("voice")||k.Contains("announce"))return "Связь";if(k.Contains("time")||k.Contains("world")||k.Contains("zombie")||k.Contains("day"))return "Мир";return "Дополнительные";}
 static string Identity(string f,string s,string k){return f+"\t"+s+"\t"+k;}
 static string SafeReason(string name){return "Защищённый параметр либо внешний источник. Измените в предназначенном для него разделе.";}
 static bool ValidKey(string k){return k!=null&&Regex.IsMatch(k,@"\A[A-Za-z][A-Za-z0-9_.-]{0,99}(?:\[[0-9]{1,3}\])?\z");}
 static bool ValidSection(string s){return s!=null&&Regex.IsMatch(s,@"\A[A-Za-z0-9_/.][-A-Za-z0-9_/. ]{0,149}\z");}
 static string Hash(byte[] bytes){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(bytes));}
 sealed class Line {public string V,N;public Line(string v,string n){V=v;N=n;}}
 sealed class Doc {
  public string Path,Stamp,Newline;public List<Line> Lines=new List<Line>();public Encoding E;public byte[] Bom;
  public Doc(string p){Path=p;Safe.GuardExisting(p);bool exists=File.Exists(p);if(exists&&new FileInfo(p).Length>16*1024*1024)throw new IOException("Слишком большой INI для редактора.");byte[] bytes=exists?File.ReadAllBytes(p):new byte[0];Stamp=exists?Hash(bytes):"-";int skip=0;
   if(bytes.Length>=4&&((bytes[0]==255&&bytes[1]==254&&bytes[2]==0&&bytes[3]==0)||(bytes[0]==0&&bytes[1]==0&&bytes[2]==254&&bytes[3]==255)))throw new IOException("UTF-32 INI не поддерживается. Исходник не изменён.");
   if(bytes.Length>=2&&bytes[0]==255&&bytes[1]==254){E=new UnicodeEncoding(false,false,true);skip=2;}else if(bytes.Length>=2&&bytes[0]==254&&bytes[1]==255){E=new UnicodeEncoding(true,false,true);skip=2;}else{E=new UTF8Encoding(false,true);if(bytes.Length>=3&&bytes[0]==239&&bytes[1]==187&&bytes[2]==191)skip=3;}
   Bom=bytes.Take(skip).ToArray();string text;try{text=E.GetString(bytes,skip,bytes.Length-skip);}catch(DecoderFallbackException){throw new IOException("Неизвестная кодировка INI; отказ от перезаписи.");}if(text.Contains("\0"))throw new IOException("В INI встретились двоичные данные.");
   int start=0;for(int j=0;j<text.Length;j++)if(text[j]=='\r'||text[j]=='\n'){int end=j;string n=text[j]=='\r'&&j+1<text.Length&&text[j+1]=='\n'?"\r\n":text[j].ToString();if(n.Length==2)j++;Lines.Add(new Line(text.Substring(start,end-start),n));start=j+1;}if(start<text.Length)Lines.Add(new Line(text.Substring(start),""));Newline=Lines.Where(l=>l.N!="").Select(l=>l.N).FirstOrDefault()??"\r\n";
  }
  public byte[] Bytes(){var body=E.GetBytes(String.Concat(Lines.Select(l=>l.V+l.N)));return Bom.Concat(body).ToArray();}
  public void Insert(int at,string text){if(at==Lines.Count&&at>0&&Lines[at-1].N=="")Lines[at-1].N=Newline;Lines.Insert(at,new Line(text,Newline));}
 }
 static bool Header(string l,out string sec){string t=l.Trim();sec=t.Length>1&&t[0]=='['&&t[t.Length-1]==']'?t.Substring(1,t.Length-2).Trim():null;return sec!=null;}
 static bool Key(string l,out string k,out string val){k=val=null;var t=l.TrimStart();if(t.StartsWith(";")||t.StartsWith("#"))return false;int ix=l.IndexOf('=');if(ix<=0)return false;k=l.Substring(0,ix).Trim();val=l.Substring(ix+1).Trim();return k.Length>0;}
 static string GetTypeGuess(string val){decimal f;return Eq(val,"true")||Eq(val,"false")?"bool":Decimal.TryParse(val,NumberStyles.Float,CultureInfo.InvariantCulture,out f)?"number":"text";}
 public static List<IniOption> Read(Instance i){i.EnsureIdle();return ReadCore(i);}
 static List<IniOption> ReadCore(Instance i){
  bool asa=i.Settings.GameKey=="asa";if(!asa&&i.Settings.GameKey!="pz")throw new InvalidOperationException("Другой редактор для этой игры.");
  var result=asa?AsaCatalog.Create():new List<IniOption>();var dict=result.ToDictionary(x=>Identity(x.File,x.Section,x.Key),StringComparer.OrdinalIgnoreCase);
  foreach(string file in asa?new[]{AsaCatalog.Gus,AsaCatalog.Game}:new[]{"Server.ini"}){
   var d=new Doc(PathFor(i,file));string sec="";var heads=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var dup=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var l in d.Lines){string h,k,v;if(Header(l.V,out h)){sec=h;if(!heads.Add(h))dup.Add(h);continue;}if(!Key(l.V,out k,out v))continue;
    string id=Identity(file,sec,k);IniOption o;if(!dict.TryGetValue(id,out o)){
      bool index=asa&&file==AsaCatalog.Game&&Eq(sec,AsaCatalog.Mode)&&AsaCatalog.IsIndex(k);
      o=new IniOption{File=file,Section=sec,Key=k,Group=asa?(index?AsaCatalog.Structured:AsaCatalog.Extra):PzGroup(k),Type=index?"number":GetTypeGuess(v),Label=k,Note=index?"Множитель характеристики по индексу.":"Неизвестная запись файла. Имя и секция сохранены."};dict.Add(id,o);result.Add(o);
    }
    if(!ValidKey(k)||!ValidSection(sec)&&sec!=""){o.Locked=true;o.Reason="Нестандартный синтаксис: сохранено без изменений.";}
    if(o.Existing&&!o.Multiple){o.Locked=true;o.Reason="Повторяющийся параметр без подтверждённой семантики списка. Сохранён без изменений.";}
    if(o.Existing&&o.Multiple)o.Original+="\n"+v;else if(!o.Existing)o.Original=v;o.Existing=true;o.Value=o.Original;
   }
   foreach(var o in result.Where(x=>x.File==file)){o.Base=d.Stamp;if(dup.Contains(o.Section)){o.Locked=true;o.Reason="Секция объявлена несколько раз. Сохранена без изменений.";}if(Protected(o.Key)&&!o.Locked){o.Locked=true;o.Reason=SafeReason(o.Key);}}
  }return result;
 }
 public static void Validate(IniOption o){
  if(o.Locked||(!o.Remove&&o.Value==o.Original))return;if(o.Remove)return;
  string v=o.Value??"";if(v.Length>262144)throw new InvalidOperationException(o.Key+": слишком большое значение.");
  if(v==""&&!o.Existing)return;string[] vals=o.Multiple?v.Replace("\r\n","\n").Split('\n'):new[]{v};
  foreach(string a in vals){if(a.Length>32768||a.Any(Char.IsControl))throw new InvalidOperationException(o.Key+": недопустимый перевод строки или управляющий символ.");if(a==""&&o.Type!="text")throw new InvalidOperationException(o.Key+": пусто. Для значения игры выберите «Убрать из INI».");if(o.Type=="bool"&&!Eq(a,"true")&&!Eq(a,"false"))throw new InvalidOperationException(o.Key+": выберите True или False.");decimal n=0;if(o.Type=="number"||o.Type=="integer"){if(!Decimal.TryParse(a,o.Type=="integer"?NumberStyles.AllowLeadingSign:NumberStyles.Float,CultureInfo.InvariantCulture,out n)||n>10000000000M||n< -10000000000M)throw new InvalidOperationException(o.Key+": требуется "+(o.Type=="integer"?"целое число.":"число через точку."));if(Eq(o.Key,"AutoSavePeriodMinutes")&&n<=0)throw new InvalidOperationException("Интервал автосохранения должен быть больше нуля.");}
   if(o.Type=="tuple"&&!TupleOk(a))throw new InvalidOperationException(o.Key+": требуется одна запись (Поле=Значение,…) со сбалансированными скобками и кавычками.");
  }
 }
 static bool TupleOk(string a){if(!a.StartsWith("(")||!a.EndsWith(")")||!a.Contains("="))return false;int depth=0;bool quote=false,escape=false;for(int n=0;n<a.Length;n++){char c=a[n];if(quote&&escape){escape=false;continue;}if(quote&&c=='\\'){escape=true;continue;}if(c=='"'){quote=!quote;continue;}if(!quote&&c=='(')depth++;else if(!quote&&c==')'){if(--depth<0||depth==0&&n<a.Length-1)return false;}}return depth==0&&!quote;}
 static void Apply(Doc d,IniOption o){string sec="";int heads=0,last=-1;var pos=new List<int>();for(int n=0;n<d.Lines.Count;n++){string h,k,v;if(Header(d.Lines[n].V,out h)){sec=h;if(Eq(h,o.Section)){heads++;last=n+1;}continue;}if(!Eq(sec,o.Section))continue;last=n+1;if(Key(d.Lines[n].V,out k,out v)&&Eq(k,o.Key))pos.Add(n);}
  if(heads>1||(!o.Multiple&&pos.Count>1))throw new InvalidOperationException(o.Key+": неоднозначные дубликаты.");
  if(o.Remove){foreach(int n in pos.OrderByDescending(x=>x))d.Lines.RemoveAt(n);return;}
  if(last<0){if(o.Section!=""&&heads==0){if(d.Lines.Count>0)d.Insert(d.Lines.Count,"");d.Insert(d.Lines.Count,"["+o.Section+"]");last=d.Lines.Count;}else last=0;}
  var values=o.Multiple?o.Value.Replace("\r\n","\n").Split('\n'):new[]{o.Value};int reuse=Math.Min(pos.Count,values.Length);
  for(int n=0;n<reuse;n++){var l=d.Lines[pos[n]];int ix=l.V.IndexOf('=')+1;if(l.V.Substring(ix).Trim()!=values[n])l.V=l.V.Substring(0,ix)+values[n];}
  if(pos.Count>values.Length){for(int n=pos.Count-1;n>=values.Length;n--)d.Lines.RemoveAt(pos[n]);}
  else {int at=pos.Count>0?pos[pos.Count-1]+1:last;for(int n=reuse;n<values.Length;n++)d.Insert(at++,o.Key+"="+values[n]);}
 }
 static void Commit(Doc d,string hist){Safe.GuardExisting(d.Path);Directory.CreateDirectory(Path.GetDirectoryName(d.Path));if(new Doc(d.Path).Stamp!=d.Stamp)throw new IOException("INI изменился другим процессом. Отказ от перезаписи.");string temp=Safe.Sub(Path.GetDirectoryName(d.Path),".rmi-"+Guid.NewGuid().ToString("N").Substring(0,12)+".tmp");byte[] bytes=d.Bytes();
  try{using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){fs.Write(bytes,0,bytes.Length);fs.Flush(true);}Safe.GuardExisting(d.Path);if(File.Exists(d.Path)){string backup=Safe.Sub(hist,Path.GetFileName(d.Path)+"-"+Guid.NewGuid().ToString("N")+".bak");File.Replace(temp,d.Path,backup);}else File.Move(temp,d.Path);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static void Save(Instance i,List<IniOption> options){
  using(var edit=ProfileEditLease.Open(i)){SaveCore(edit.Current,options,edit.Check);}
 }
 static void SaveCore(Instance i,List<IniOption> options,Action gate){
  i.EnsureIdle();var edits=options.Where(o=>o.Remove&&o.Existing||o.Value!=o.Original).ToArray();if(edits.Length==0)return;
  var fresh=ReadCore(i).ToDictionary(x=>Identity(x.File,x.Section,x.Key),StringComparer.OrdinalIgnoreCase);var docs=new Dictionary<string,Doc>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var e in edits){string id=Identity(e.File,e.Section,e.Key);if(!seen.Add(id))throw new InvalidOperationException("Повтор параметра: "+e.Key);IniOption old;
   if(!docs.ContainsKey(e.File))docs[e.File]=new Doc(PathFor(i,e.File));var d=docs[e.File];if(e.Base!=d.Stamp)throw new IOException("Файл изменился после открытия. Переоткройте настройки.");
   if(!fresh.TryGetValue(id,out old)){if(e.Existing||i.Settings.GameKey!="asa"||!ValidSection(e.Section)||!ValidKey(e.Key)||e.Locked||Protected(e.Key))throw new InvalidOperationException("Нельзя добавлять этот ключ.");old=e;}
   if(e.Locked||old.Locked||old.Existing!=e.Existing||old.Original!=e.Original||e.Multiple!=old.Multiple||old.Base!=d.Stamp)throw new InvalidOperationException("Запись защищена или изменилась: "+e.Key);
   e.Type=old.Type;Validate(e);Apply(d,e);
  }
  gate();string tx=Safe.Sub(i.Root,"edit-transaction.xml");i.EnsureIdle();string hist=Safe.Sub(i.Root,"config-history");Safe.GuardExisting(hist);Directory.CreateDirectory(hist);
  Safe.Write(tx,new EditTransaction{Pending=true,Kind="native INI",Utc=DateTime.UtcNow});foreach(var d in docs.Values)Commit(d,hist);Safe.Write(tx,new EditTransaction{Pending=false,Kind="native INI",Utc=DateTime.UtcNow});
 }
 public static IniOption NewCustom(Instance i,IList<IniOption> options,string f,string s,string k){if(i.Settings.GameKey!="asa"||!ValidKey(k)||!ValidSection(s)||Protected(k))throw new InvalidOperationException("Недопустимый или защищённый ключ/раздел.");if(options.Any(o=>Eq(o.File,f)&&Eq(o.Section,s)&&Eq(o.Key,k)))throw new InvalidOperationException("Ключ уже есть. Найдите его по имени.");var sameKey=AsaCatalog.Create().FirstOrDefault(x=>Eq(k,x.Key));if(sameKey!=null)throw new InvalidOperationException("Штатный ключ уже есть в каталоге со своей секцией.");
  bool ix=f==AsaCatalog.Game&&Eq(s,AsaCatalog.Mode)&&AsaCatalog.IsIndex(k);var x1=AsaCatalog.Make(f,s,ix?AsaCatalog.Structured:AsaCatalog.Extra,k,k,ix?"number":"text");x1.Note=ix?"Индексный параметр.":"Пользовательский ключ. Его поддержку определяет игра или мод."; x1.Base=options.Where(o=>o.File==f).Select(o=>o.Base).FirstOrDefault()??new Doc(PathFor(i,f)).Stamp;return x1;}
}
public static class AsaCatalogEdit{
 public static void AddRule(Instance i,string key,string value){if(i.Settings.GameKey!="asa"||value==null||String.IsNullOrWhiteSpace(value)||value.Any(Char.IsControl))throw new InvalidOperationException("Некорректное одиночное правило.");var fields=NativeIni.Read(i);var o=fields.FirstOrDefault(x=>x.File==AsaCatalog.Game&&x.Section.Equals(AsaCatalog.Mode,StringComparison.OrdinalIgnoreCase)&&x.Key.Equals(key,StringComparison.OrdinalIgnoreCase));
  if(o==null){if(!AsaCatalog.IsIndex(key))throw new InvalidOperationException("Неизвестный тип правила.");o=NativeIni.NewCustom(i,fields,AsaCatalog.Game,AsaCatalog.Mode,key);fields.Add(o);}
  if(o.Locked||(!o.Multiple&&!AsaCatalog.IsIndex(key)))throw new InvalidOperationException("Это поле недоступно для добавления правил.");if(o.Existing){if(!o.Multiple)throw new InvalidOperationException("Индекс уже задан. Измените его в каталоге.");if(o.Value.Split('\n').Contains(value,StringComparer.Ordinal))throw new InvalidOperationException("Такое правило уже задано.");o.Value=o.Value.Length==0?value:o.Value+"\n"+value;}else o.Value=value;NativeIni.Save(i,fields);}
}
public sealed class NativeIniWindow:Form {
 readonly Instance inst;readonly List<IniOption> opts;
 readonly TextBox search=new TextBox(),edit=new TextBox();
 readonly ComboBox file=new ComboBox(),group=new ComboBox(),bval=new ComboBox();
 readonly ListView list=new ListView();readonly Label title=new Label(),help=new Label(),count=new Label();readonly CheckBox diff=new CheckBox();
 Button remove;IniOption current;bool filling,filtering;readonly TableLayoutPanel editor=new TableLayoutPanel();
 public NativeIniWindow(Instance instance){
  inst=instance;opts=NativeIni.Read(inst);var frame=DialogLayout.Frame(this,"Профессиональные настройки · "+inst.Settings.Game.Name,inst.Settings.GameKey=="asa"?"Найдите ключ по-русски или по его имени. 188 параметров GameUserSettings и 109 Game, плюс списки, индексы и параметры модов. Отсутствующие значения не вписываются автоматически.":"Нативные настройки экземпляра. Выберите строку для редактирования.",1200,820);
  var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4};body.RowStyles.Add(new RowStyle(SizeType.Absolute,42));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,153));body.RowStyles.Add(new RowStyle(SizeType.Absolute,24));frame.Controls.Add(body,0,2);
  var filters=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};filters.Controls.Add(Theme.Label("Поиск",10,true));search.Width=180;search.Name="AsaIniSearch";filters.Controls.Add(search);
  file.DropDownStyle=group.DropDownStyle=bval.DropDownStyle=ComboBoxStyle.DropDownList;file.Width=170;group.Width=220;filters.Controls.Add(file);filters.Controls.Add(group);file.Items.Add(L.T("Все файлы"));foreach(var s in opts.Select(o=>o.File).Distinct())file.Items.Add(s);file.SelectedIndex=0;
  diff.Text="Изменённые";diff.AutoSize=true;filters.Controls.Add(diff);body.Controls.Add(filters,0,0);
  list.View=View.Details;list.GridLines=false;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;list.Dock=DockStyle.Fill;list.Name="AsaIniResults";list.BackColor=Theme.Card;list.ForeColor=Theme.Ink;list.Columns.Add("Параметр",335);list.Columns.Add("Ключ INI",320);list.Columns.Add("Значение",185);list.Columns.Add("Состояние",135);body.Controls.Add(list,0,1);
  editor.Dock=DockStyle.Fill;editor.Padding=new Padding(8,4,0,0);editor.ColumnCount=1;editor.RowCount=3;editor.RowStyles.Add(new RowStyle(SizeType.Absolute,25));editor.RowStyles.Add(new RowStyle(SizeType.Absolute,42));editor.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  title.Font=Theme.Font(11,FontStyle.Bold);title.Dock=help.Dock=DockStyle.Fill;help.ForeColor=Theme.Muted;editor.Controls.Add(title,0,0);editor.Controls.Add(help,0,1);var slot=new Panel{Dock=DockStyle.Fill};edit.Multiline=true;edit.WordWrap=false;edit.ScrollBars=ScrollBars.Both;edit.Dock=DockStyle.Fill;edit.Name="AsaIniValue";slot.Controls.Add(edit);bval.Width=240;bval.Items.AddRange(L.Many(new[]{"Не задано / значение игры","True — да","False — нет"}));slot.Controls.Add(bval);editor.Controls.Add(slot,0,2);body.Controls.Add(editor,0,2);count.Dock=DockStyle.Fill;body.Controls.Add(count,0,3);
  var bottom=DialogLayout.Footer(frame);bottom.AutoScroll=true;bottom.Controls.Add(Theme.Button("Сохранить",Save,true));bottom.Controls.Add(Theme.Button("Отмена",(s,e)=>Close()));bottom.Controls.Add(Theme.Button("Отменить правку",(s,e)=>{if(current!=null){current.Value=current.Original;current.Remove=false;Rebuild(current);}}));remove=Theme.Button("Убрать из INI",(s,e)=>{if(current!=null&&current.Existing&&!current.Locked){current.Remove=true;current.Value=current.Original;Rebuild(current);}});bottom.Controls.Add(remove);if(inst.Settings.GameKey=="asa")bottom.Controls.Add(Theme.Button("+ Свой ключ / индекс",Add));
  list.SelectedIndexChanged+=(s,e)=>{if(!filtering)SelectRow();};file.SelectedIndexChanged+=(s,e)=>SetGroups();group.SelectedIndexChanged+=(s,e)=>{if(!filtering)Rebuild(current);};search.TextChanged+=(s,e)=>Rebuild(current);diff.CheckedChanged+=(s,e)=>Rebuild(current);
  edit.TextChanged+=(s,e)=>{if(filling||current==null||current.Locked)return;current.Remove=false;current.Value=edit.Text.Replace("\r\n","\n");UpdateRow();};bval.SelectedIndexChanged+=(s,e)=>{if(filling||current==null||current.Locked)return;current.Remove=current.Existing&&bval.SelectedIndex==0;current.Value=bval.SelectedIndex==0?(current.Existing?current.Original:""):bval.SelectedIndex==1?"True":"False";UpdateRow();};
  SetGroups();
 }
 static bool Changed(IniOption o){return o.Remove||o.Original!=o.Value;}
 static string State(IniOption o){return o.Locked?"Только чтение":o.Remove?"Будет удалён":Changed(o)?"Изменён":o.Existing?"Задан":"Не задан";}
 static string Summary(IniOption o){return o.Remove?"—":AsaCatalog.IsSecret(o.Key)?"Скрыто":o.Multiple&&o.Value!=""?o.Value.Split('\n').Length+" строк":(o.Value.Length>80?o.Value.Substring(0,77)+"…":o.Value);}
 void SetGroups(){string prior=group.SelectedItem as string;filtering=true;group.Items.Clear();group.Items.Add(L.T("Все разделы"));foreach(var g in opts.Where(x=>file.SelectedIndex<=0||x.File==(string)file.SelectedItem).Select(x=>x.Group).Distinct())group.Items.Add(g);group.SelectedIndex=prior!=null&&group.Items.Contains(prior)?group.Items.IndexOf(prior):0;filtering=false;Rebuild(current);}
 void Rebuild(IniOption keep){filtering=true;list.BeginUpdate();try{list.Items.Clear();string q=search.Text.Trim();ListViewItem target=null;foreach(var o in opts){if(file.SelectedIndex>0&&o.File!=(string)file.SelectedItem||group.SelectedIndex>0&&o.Group!=(string)group.SelectedItem||diff.Checked&&!Changed(o))continue;if(q!=""&&(o.Label+" "+o.Key+" "+o.Group+" "+o.Section).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;var item=new ListViewItem(new[]{L.T(o.Label),o.Key,Summary(o),L.T(State(o))}){Tag=o};if(o.Locked)item.ForeColor=Theme.Muted;list.Items.Add(item);if(keep==o)target=item;}if(target==null&&list.Items.Count>0)target=list.Items[0];if(target!=null){target.Selected=true;target.Focused=true;target.EnsureVisible();}}finally{list.EndUpdate();filtering=false;}SelectRow();UpdateCount();}
 void UpdateCount(){count.Text=String.Format("Показано: {0}   ·   Изменено: {1}   ·   Выберите строку, затем введите значение внизу.",list.Items.Count,opts.Count(Changed));}
 void UpdateRow(){if(list.SelectedItems.Count>0){var r=list.SelectedItems[0];r.SubItems[2].Text=Summary(current);r.SubItems[3].Text=State(current);}UpdateCount();}
 void SelectRow(){filling=true;try{current=list.SelectedItems.Count>0?(IniOption)list.SelectedItems[0].Tag:null;var o=current;if(o==null){title.Text="Выберите параметр";help.Text="";edit.Text="";edit.Enabled=false;bval.Visible=false;remove.Enabled=false;return;}
   title.Text=o.Label+"  ·  "+o.File+" ["+o.Section+"]";help.Text=o.Key+"  ·  "+(o.Locked?o.Reason:o.Note)+(o.Multiple?" Одна запись на строку.":"");remove.Enabled=o.Existing&&!o.Locked;bool b=o.Type=="bool"&&(o.Value==""||o.Value.Equals("true",StringComparison.OrdinalIgnoreCase)||o.Value.Equals("false",StringComparison.OrdinalIgnoreCase));bval.Visible=b;edit.Visible=!b;edit.Enabled=true;edit.ReadOnly=o.Locked;edit.Text=AsaCatalog.IsSecret(o.Key)?"[скрыто]":o.Remove?"":(o.Value??"").Replace("\n","\r\n");edit.AcceptsReturn=o.Multiple;bval.Enabled=!o.Locked;bval.SelectedIndex=o.Value==""||o.Remove?0:o.Value.Equals("true",StringComparison.OrdinalIgnoreCase)?1:2;if(b)bval.BringToFront();
  }finally{filling=false;}}
 void Add(object sender,EventArgs e){using(var w=new Form()){var p=DialogLayout.Frame(w,"Свой параметр или индекс","Для индексов характеристик: Game.ini → /Script/ShooterGame.ShooterGameMode → например PerLevelStatsMultiplier_Player[0]. Не добавляйте наугад: имя и секция должны быть указаны игрой или модом.",820,420);var fields=DialogLayout.Fields();p.Controls.Add(fields,0,2);var f=new ComboBox{Width=300,DropDownStyle=ComboBoxStyle.DropDownList};f.Items.AddRange(new object[]{AsaCatalog.Game,AsaCatalog.Gus});f.SelectedIndex=0;var sec=Theme.Box(AsaCatalog.Mode);var key=Theme.Box("");var val=Theme.Box("");DialogLayout.Row(fields,"Файл",f);DialogLayout.Row(fields,"Секция без [ ]",sec);DialogLayout.Row(fields,"Ключ",key);DialogLayout.Row(fields,"Значение",val);f.SelectedIndexChanged+=(a,b)=>sec.Text=f.SelectedIndex==0?AsaCatalog.Mode:"ServerSettings";var footer=DialogLayout.Footer(p);footer.Controls.Add(Theme.Button("Добавить",(s,arg)=>{try{var o=NativeIni.NewCustom(inst,opts,(string)f.SelectedItem,sec.Text.Trim(),key.Text.Trim());if(String.IsNullOrWhiteSpace(val.Text))throw new InvalidOperationException("Введите значение.");o.Value=val.Text;NativeIni.Validate(o);opts.Add(o);w.DialogResult=DialogResult.OK;w.Close();search.Text="";file.SelectedIndex=0;SetGroups();group.SelectedIndex=0;Rebuild(o);}catch(Exception ex){Theme.Error(w,ex);}},true));footer.Controls.Add(Theme.Button("Отмена",(s,arg)=>w.Close()));w.ShowDialog(this);}}
 void Save(object sender,EventArgs e){try{var changes=opts.Where(Changed).ToList();if(changes.Count==0){DialogResult=DialogResult.OK;Close();return;}foreach(var o in changes)NativeIni.Validate(o);string caution=changes.Any(x=>x.Note.StartsWith("Влияет"))?"\nСреди изменений есть параметры, способные повлиять на сохранение и удаление игровых данных.":"";if(!Theme.Confirm(this,"Сохранить изменений: "+changes.Count+"? Предыдущие INI попадут в config-history. Сервер не запускается."+caution))return;NativeIni.Save(inst,opts);DialogResult=DialogResult.OK;Close();}catch(Exception ex){Theme.Error(this,ex);}}
}
}