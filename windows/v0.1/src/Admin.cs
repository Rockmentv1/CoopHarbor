using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Xml;
using System.Xml.Linq;
namespace Rockmen {
public static class AdminTools {
 static readonly Regex PlatformId=new Regex(@"^[A-Za-z][A-Za-z0-9]{0,23}_[A-Za-z0-9\-]{1,80}$",RegexOptions.CultureInvariant);
 static readonly Regex NameRx=new Regex(@"^[\p{L}\p{N}_.\- ]{1,64}$",RegexOptions.CultureInvariant);
 static readonly Regex Eos=new Regex(@"^[0-9a-fA-F]{32}$",RegexOptions.CultureInvariant);
 static readonly Regex Steam=new Regex(@"^[0-9]{17}$",RegexOptions.CultureInvariant);
 public static string ValheimId(string id){
  if(id==null||!PlatformId.IsMatch(id)||id.StartsWith("Steam_",StringComparison.Ordinal)&&!Steam.IsMatch(id.Substring(6)))throw new InvalidOperationException("Введите точный Platform_UserID из F2/журнала Valheim, с исходным регистром (например Steam_765... из настоящего профиля).");
  return id;
 }
 public static string AccountName(string name){
  if(name==null||!NameRx.IsMatch(name)||name.Trim()!=name)throw new InvalidOperationException("Введите точное имя учётной записи игрока: буквы, цифры, пробелы, _, -, точка. Не вводите кавычки, команды или перенос строки.");
  return name;
 }
 public static string PzCommand(string name,bool grant){name=AccountName(name);return grant?"setaccesslevel \""+name+"\" admin":"help setaccesslevel";}
 public static string SevenCommand(string name,bool grant){return "admin "+(grant?"add":"remove")+" \""+AccountName(name)+"\""+(grant?" 0":"");}
 static void CheckIdle(Instance i){i.EnsureIdle();if(Adoption.ProcessMayUse(i.Install,i.Settings.Game))throw new InvalidOperationException("Обнаружен работающий игровой процесс либо его состояние неясно. Файлы не изменяются.");}
 public static bool CanEdit(Instance i){try{CheckIdle(i);return true;}catch{return false;}}
 static void Game(Instance i,string key){if(i.Settings.GameKey!=key)throw new InvalidOperationException("Неверная игра.");}
 static byte[] ReadBytes(string path){Safe.GuardExisting(path);var f=new FileInfo(path);if(f.Length>8*1024*1024)throw new IOException("Файл прав слишком велик.");return File.ReadAllBytes(path);}
 static string Digest(byte[] bytes){using(var m=new MemoryStream(bytes,false))return Safe.Hash(m);}
 static void WriteNew(string path,byte[] bytes){Safe.GuardExisting(path);using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}}
 static string Commit(Instance i,string path,byte[] old,byte[] updated){using(var lease=ProfileEditLease.Open(i)){return CommitCore(lease.Current,path,old,updated,lease.Check);}}
 static string CommitCore(Instance i,string path,byte[] old,byte[] updated,Action gate){
  gate();CheckIdle(i);Safe.GuardExisting(path);
  if(old!=null&&old.SequenceEqual(updated))return "Без изменений: запись уже в требуемом состоянии.";
  if(old==null&&File.Exists(path)||old!=null&&(!File.Exists(path)||Safe.Hash(path)!=Digest(old)))throw new IOException("Файл прав изменился после чтения. Повторите проверку.");
  string tmp=Safe.Sub(Path.GetDirectoryName(path),".rma-"+Guid.NewGuid().ToString("N").Substring(0,12)+".tmp");
  string backup=null;WriteNew(tmp,updated);
  try{
   if(old!=null){
    Directory.CreateDirectory(i.Backups);backup=Safe.Sub(i.Backups,"admin-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".bak");
    WriteNew(backup,old);
    if(Safe.Hash(backup)!=Digest(old))throw new IOException("Проверка резервной копии не пройдена.");
   }
   gate();CheckIdle(i);Safe.GuardExisting(path);
   if(old==null&&File.Exists(path)||old!=null&&(!File.Exists(path)||Safe.Hash(path)!=Digest(old)))throw new IOException("Файл прав изменился до сохранения. Ничего не перезаписываем.");
   if(old!=null)File.Replace(tmp,path,null);else File.Move(tmp,path);
   if(Safe.Hash(path)!=Digest(updated))throw new IOException("Контрольная сумма после записи не совпадает. Сохраните резервную копию и проверьте файл вручную.");
   return backup==null?"Файл создан, проверен SHA-256.":"Изменено, проверено SHA-256. Исходная копия: "+backup;
  }finally{if(File.Exists(tmp)){Safe.GuardExisting(tmp);File.Delete(tmp);}}
 }
 public static string ValheimPath(Instance i){Game(i,"valheim");return Safe.Sub(i.Data,"adminlist.txt");}
 static string DecodeText(byte[] old,out bool bom){
  bom=old!=null&&old.Length>=3&&old[0]==239&&old[1]==187&&old[2]==191;
  return old==null?"":new UTF8Encoding(false,true).GetString(old,bom?3:0,old.Length-(bom?3:0));
 }
 static byte[] EncodeText(string text,bool bom){
  byte[] bytes=new UTF8Encoding(false,true).GetBytes(text);return bom?new byte[]{239,187,191}.Concat(bytes).ToArray():bytes;
 }
 public static byte[] ChangeValheimBytes(byte[] original,string id,bool grant){
  id=ValheimId(id);bool bom;string text=DecodeText(original,out bom);
  var lines=Regex.Matches(text,@"[^\r\n]*(?:\r\n|\n|\r|$)").Cast<Match>().Where(m=>m.Length>0).Select(m=>m.Value).ToList();
  bool found=lines.Any(x=>String.Equals(x.TrimEnd('\r','\n').Trim(),id,StringComparison.Ordinal));
  if(grant){
   if(found)return original??new byte[0];
   string nl=text.Contains("\r\n")?"\r\n":text.Contains("\n")?"\n":text.Contains("\r")?"\r":Environment.NewLine;
   if(text.Length>0&&!text.EndsWith("\r")&&!text.EndsWith("\n"))text+=nl;
   text+=id+nl;
  }else{
   if(!found)return original??new byte[0];
   text=String.Concat(lines.Where(x=>!String.Equals(x.TrimEnd('\r','\n').Trim(),id,StringComparison.Ordinal)));
  }
  return EncodeText(text,bom);
 }
 public static string ChangeValheim(Instance i,string id,bool grant){
  CheckIdle(i);var path=ValheimPath(i);byte[] old=File.Exists(path)?ReadBytes(path):null;
  if(!grant&&old==null)return "Список администраторов отсутствует. Без изменений.";
  return Commit(i,path,old,ChangeValheimBytes(old,id,grant));
 }
 public static string[] ValheimAdmins(Instance i){
  string path=ValheimPath(i);if(!File.Exists(path))return new string[0];bool bom;
  return Regex.Split(DecodeText(ReadBytes(path),out bom),@"\r\n|\n|\r").Select(x=>x.Trim()).Where(x=>PlatformId.IsMatch(x)).Distinct(StringComparer.Ordinal).ToArray();
 }
 static string SevenPathWithinData(Instance i,string value,string defaultRelative){
  if(String.IsNullOrEmpty(value))return Safe.Sub(i.Data,defaultRelative);
  if(!Path.IsPathRooted(value))return Safe.Sub(i.Data,value);
  string data=Path.GetFullPath(i.Data).TrimEnd('\\')+"\\";
  string full=Path.GetFullPath(value);
  if(!full.StartsWith(data,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Настроенная папка 7DTD вне экземпляра. Редактирование прав заблокировано.");
  return Safe.Sub(i.Data,full.Substring(data.Length));
 }
 public static string SevenAdminPath(Instance i){
  Game(i,"7dtd");if(!File.Exists(i.PrivateXml))throw new InvalidOperationException("Нет реально сформированного serverconfig.rockmen.xml. Сначала используйте штатный запуск/консоль игры.");
  var d=SevenConfig.LoadXml(i.PrivateXml);
  if(d.Root==null||d.Root.Name.LocalName!="ServerSettings")throw new InvalidOperationException("Неизвестный формат конфигурации 7DTD.");
  var u=SevenConfig.Property(d,"UserDataFolder");
  if(String.IsNullOrEmpty(u)||!Path.IsPathRooted(u)||!String.Equals(Path.GetFullPath(u).TrimEnd('\\'),Path.GetFullPath(i.Data).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Активная папка UserDataFolder не подтверждена как папка этого экземпляра.");
  var saves=SevenPathWithinData(i,SevenConfig.Property(d,"SaveGameFolder"),"Saves");
  var filename=SevenConfig.Property(d,"AdminFileName")??"serveradmin.xml";
  string path=Safe.Sub(saves,filename);
  if(!File.Exists(path))throw new InvalidOperationException("Файл serveradmin.xml по активному пути отсутствует. Используйте подтверждённую команду в консоли запущенного сервера.");
  return path;
 }
 static XDocument LoadAdmin(byte[] bytes){
  using(var ms=new MemoryStream(bytes,false))using(var reader=XmlReader.Create(ms,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8*1024*1024}))return XDocument.Load(reader,LoadOptions.PreserveWhitespace);
 }
 static XElement Admins(XDocument d){
  if(d.Root==null||d.Root.Name!="adminTools")throw new InvalidOperationException("Неизвестный корневой элемент serveradmin.xml.");
  var a=d.Root.Elements("admins").ToArray();
  if(a.Length!=1)throw new InvalidOperationException("В текущем serveradmin.xml нет однозначной секции admins; ничего не меняем.");
  return a[0];
 }
 static void ValidateSeven(XElement admins,string platform,string id){
  if(platform=="EOS"){if(id==null||!Eos.IsMatch(id))throw new InvalidOperationException("Введите точный EOS UserID: 32 шестнадцатеричных символа из lpi/журнала сервера.");}
  else if(platform=="Steam"){
   if(id==null||!Steam.IsMatch(id)||!admins.Elements("user").Any(e=>(string)e.Attribute("platform")=="Steam"&&Steam.IsMatch((string)e.Attribute("userid")??"")))throw new InvalidOperationException("Steam UserID разрешён только при наличии подтверждённой современной записи Steam в текущем serveradmin.xml. Предпочтителен точный EOS ID.");
  }else throw new InvalidOperationException("Неподтверждённая платформа.");
 }
 public static byte[] ChangeSevenBytes(byte[] original,string platform,string id,string name,bool grant){
  var d=LoadAdmin(original);var admins=Admins(d);ValidateSeven(admins,platform,id);
  if(grant)name=AccountName(name);
  var exact=admins.Elements("user").Where(e=>(string)e.Attribute("platform")==platform&&(string)e.Attribute("userid")==id).ToArray();
  // Preserve all other nodes, attributes, privileges; never conflate case variants.
  if(grant&&exact.Length==1&&(string)exact[0].Attribute("permission_level")=="0")return original;
  if(!grant&&exact.Length==0)return original;
  if(grant){
   if(exact.Length>1)throw new InvalidOperationException("В файле несколько одинаковых идентификаторов. Сначала проверьте записи; автоматическая выдача не меняет дубли.");
   if(exact.Length==1){exact[0].SetAttributeValue("permission_level","0");}
   else admins.Add(new XElement("user",new XAttribute("platform",platform),new XAttribute("userid",id),new XAttribute("name",name),new XAttribute("permission_level","0")));
  }else foreach(var e in exact)e.Remove();
  using(var ms=new MemoryStream()){
   var xs=new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=false,OmitXmlDeclaration=d.Declaration==null};
   using(var w=XmlWriter.Create(ms,xs))d.Save(w);
   return ms.ToArray();
  }
 }
 public static string ChangeSeven(Instance i,string platform,string id,string name,bool grant){
  CheckIdle(i);string path=SevenAdminPath(i);byte[] old=ReadBytes(path);
  return Commit(i,path,old,ChangeSevenBytes(old,platform,id,name,grant));
 }
 public static string[] SevenAdmins(Instance i){
  var a=Admins(LoadAdmin(ReadBytes(SevenAdminPath(i))));
  return a.Elements("user").Select(e=>((string)e.Attribute("platform")??"?")+" / "+((string)e.Attribute("userid")??"?")+" / уровень "+((string)e.Attribute("permission_level")??"?")).ToArray();
 }
}
public sealed class AdminWindow : Form {
 readonly Instance i;readonly string game;TextBox id,name,existing,command;ComboBox platform;Label status;Button grant,revoke;
 public AdminWindow(Instance instance){
  i=instance;game=i.Settings.GameKey;Theme.Base(this);Text="CoopHarbor · Администраторы";Size=new Size(780,730);MinimumSize=new Size(680,600);
  var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(23),BackColor=Theme.BG};Controls.Add(panel);
  panel.Controls.Add(Theme.Label("Права администратора",24,true));
  panel.Controls.Add(Wrap("Это отдельные права управления сервером, не пароль для входа в мир. Выдавайте их только проверенному владельцу указанной учётной записи."));
  if(game=="asa"){panel.Controls.Add(Wrap("ARK: Survival Ascended. Используйте отдельный пароль администратора из раздела «Пароли» CoopHarbor. В игровом консольном окне: enablecheats <пароль администратора>. Затем AdminCheat <команда>. Пароль не записывайте в журнал и не передавайте обычным игрокам."));panel.Controls.Add(Wrap("Пример проверки собственного EOS ID: команда whoami (если поддерживается текущей сборкой). Steam64 не заменяет EOS ID. Постоянный локальный список администраторов для данной сборки не подтверждён; CoopHarbor не будет создавать выдуманный файл или включать RCON. Завершение сессии снимает авторизацию команды enablecheats."));panel.Controls.Add(Theme.Button("Закрыть",(s,e)=>Close()));return;}
  if(game=="valheim"){panel.Controls.Add(Wrap("На сервере Valheim откройте F2 или штатный журнал и скопируйте точный Platform_UserID, включая префикс и регистр. Изменяем только adminlist.txt остановленного экземпляра. Запуск после изменения выполняется отдельно."));id=Field(panel,"Точный Platform_UserID");}
  if(game=="7dtd"){panel.Controls.Add(Wrap("7 Days to Die: полные права соответствуют permission_level=0. Вводите реальный EOS ID из команды lpi или журнала. Steam разрешён только если действующая схема уже содержит запись этого типа."));platform=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=300,Font=Theme.Font(11)};platform.Items.AddRange(new object[]{"EOS","Steam"});platform.SelectedIndex=0;panel.Controls.Add(platform);id=Field(panel,"Точный ID игрока");name=Field(panel,"Точное имя игрока (для новой записи / консольной команды)");}
  if(game=="pz"){panel.Controls.Add(Wrap("Project Zomboid: введите реальное имя учётной записи на этом сервере, не имя персонажа или Steam. Команда для локальной консоли уже авторизованного администратора; базы данных не редактируем."));name=Field(panel,"Имя учётной записи");}
  if(game=="valheim"||game=="7dtd"){
   existing=new TextBox{ReadOnly=true,Multiline=true,Width=680,Height=118,ScrollBars=ScrollBars.Vertical,Font=Theme.Font(10),BackColor=Theme.Card,ForeColor=Theme.Ink};
   panel.Controls.Add(Theme.Label("Подтверждённые записи текущего файла",12,true));panel.Controls.Add(existing);
   var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Width=680};
   grant=Theme.Button("Выдать права",delegate{Apply(true);});revoke=Theme.Button("Отозвать права",delegate{Apply(false);});row.Controls.Add(grant);row.Controls.Add(revoke);panel.Controls.Add(row);
  }
  if(game=="7dtd"||game=="pz"){
   panel.Controls.Add(Wrap("Ручной режим: сначала проверьте имя игрока. Копирование команды НЕ выполняет её. Введите её сами в настоящей локальной консоли сервера, проверьте результат штатной командой/интерфейсом."));
   command=new TextBox{ReadOnly=true,Width=680,Font=Theme.Font(11),BackColor=Theme.Card,ForeColor=Theme.Ink};panel.Controls.Add(command);
   var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false};row.Controls.Add(Theme.Button("Команда выдачи",delegate{Command(true);}));row.Controls.Add(Theme.Button("Команда отзыва",delegate{Command(false);}));row.Controls.Add(Theme.Button("Копировать",delegate{if(command.Text.Length>0)try{Clipboard.SetText(command.Text);}catch(Exception ex){Theme.Error(this,ex);}}));panel.Controls.Add(row);
  }
  status=Wrap("");panel.Controls.Add(status);panel.Controls.Add(Theme.Button("Закрыть",delegate{Close();}));RefreshList();
 }
 Label Wrap(string t){var l=Theme.Label(t,11);l.MaximumSize=new Size(670,0);return l;}
 TextBox Field(FlowLayoutPanel p,string label){p.Controls.Add(Theme.Label(label,10,true));var box=new TextBox{Width=680,Font=Theme.Font(11),BackColor=Theme.Card,ForeColor=Theme.Ink};p.Controls.Add(box);return box;}
 void RefreshList(){
  if(existing==null)return;
  bool allowed=AdminTools.CanEdit(i);bool known=true;
  try{existing.Text=String.Join(Environment.NewLine,game=="valheim"?AdminTools.ValheimAdmins(i):AdminTools.SevenAdmins(i));}
  catch(Exception e){known=false;existing.Text="Нет подтверждённого файла прав. "+e.Message;}
  grant.Enabled=revoke.Enabled=allowed&&known;
  status.Text=allowed&&known?"Остановленный управляемый экземпляр: доступно изменение с проверяемой резервной копией.":"Только чтение: сервер активен, состояние неизвестно, профиль предыдущей версии или файл отсутствует. Изменений не будет.";
 }
 void Command(bool g){try{command.Text=game=="pz"?AdminTools.PzCommand(name.Text,g):AdminTools.SevenCommand(name.Text,g);status.Text=game=="pz"&&!g?"Сначала проверьте help setaccesslevel в настоящей консоли вашей версии: B41 использует none; для B42 и неизвестной версии допустимую роль (встречается user) нужно подтвердить. Не выполняем отзыв автоматически.":"Команда подготовлена; не выполнена.";}catch(Exception e){Theme.Error(this,e);}}
 void Apply(bool g){
  try{
   if(!AdminTools.CanEdit(i))throw new InvalidOperationException("Остановите сервер штатно и выберите профиль текущей версии; права не изменены.");
   if(!Theme.Confirm(this,(g?"Выдать полные права администратора":"Отозвать права администратора")+" для точного указанного ID? Подтвердите владение этой учётной записью. Исходный файл будет отдельно сохранён и проверен SHA-256; сервер не запускается и не останавливается автоматически."))return;
   var result=game=="valheim"?AdminTools.ChangeValheim(i,id.Text,g):AdminTools.ChangeSeven(i,(string)platform.SelectedItem,id.Text,name.Text,g);
   RefreshList();status.Text=result+" Следующий запуск — отдельно; результат проверяйте в игре.";
  }catch(Exception e){Theme.Error(this,e);}
 }
}
}
