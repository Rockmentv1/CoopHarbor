using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;
namespace Rockmen {
 // Profile-only player credential. Never logs, renders, or returns administrator credentials.
 internal static class PlayerPasswordAccess {
  static bool PrivateNative(Instance i){
   if(i.Settings.GameKey=="pz"){
    string p=Mods.PzIni(i);Safe.GuardExisting(p);
    if(File.Exists(p)){var doc=new PzIniDoc(p);return String.Equals(doc.Value("Public").Trim(),"false",StringComparison.OrdinalIgnoreCase);}
   }
   if(i.Settings.GameKey=="7dtd"){
    string p=i.PrivateXml;Safe.GuardExisting(p);
    if(File.Exists(p)){
     if(new FileInfo(p).Length>2*1024*1024)return false;
     using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read))
     using(var rd=XmlReader.Create(f,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2*1024*1024})){
      var d=XDocument.Load(rd);var a=d.Descendants("property").Where(x=>String.Equals((string)x.Attribute("name"),"ServerVisibility",StringComparison.OrdinalIgnoreCase)).ToArray();
      return a.Length==1&&((string)a[0].Attribute("value")??"").Trim()=="0";
     }
    }
   }
   // Managed Valheim always launches -public 0. Managed ASA always requires its server password.
   return true;
  }
  internal static bool MayOffer(Instance i){
   try{return i!=null&&!i.Legacy&&!String.IsNullOrEmpty(i.Settings.PasswordProtected)&&PrivateNative(i);}catch{return false;}
  }
  internal static string Read(Instance selected){
   if(!MayOffer(selected))return null;
   // Read exactly the current persisted profile at click time, with an identity pin.
   var current=new Instance(selected.Root);
   if(current.Settings.Id!=selected.Settings.Id||current.Settings.GameKey!=selected.Settings.GameKey||!MayOffer(current))return null;
   string p=current.Settings.Password;
   if(String.IsNullOrWhiteSpace(p))return null;
   return p;
  }
 }
 internal sealed class BasicSettingsWindow:Form {
  internal bool RequestAdvanced{get;private set;}
  internal bool RequestPassword{get;private set;}
  internal BasicSettingsWindow(Instance i,bool editable){
   Theme.Base(this);Text="CoopHarbor · Основные настройки";ClientSize=new Size(650,430);MinimumSize=new Size(600,440);MaximizeBox=false;
   var grid=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(23),ColumnCount=1,RowCount=3};grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(grid);
   var title=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false};title.Controls.Add(Theme.Label("Основные настройки",20,true));title.Controls.Add(Theme.Label(i.Settings.Game.Name+" · "+i.Settings.Name,11));grid.Controls.Add(title);
   var details=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=5,Padding=new Padding(0,8,0,8)};details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,35));details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,65));
   Add(details,"Имя мира",i.Settings.World);Add(details,"Порт",i.Settings.Port.ToString());Add(details,"Игроков",i.Settings.MaxPlayers.ToString());Add(details,"Пароль входа",PlayerPasswordAccess.MayOffer(i)?"Скрыт · кнопка копирования рядом с IP":"Недоступен или внешнее управление");
   string map=i.Settings.GameKey=="asa"?i.Settings.AsaMap:i.Settings.GameKey=="7dtd"?i.Settings.MapName:"Обычный игровой мир";Add(details,"Карта",String.IsNullOrWhiteSpace(map)?"Выбирается в расширенных настройках":map);
   grid.Controls.Add(details);
   var bottom=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,FlowDirection=FlowDirection.LeftToRight};
   var edit=Theme.Button("Изменить пароль",(o,e)=>{RequestPassword=true;DialogResult=DialogResult.OK;Close();},true);edit.Name="BasicEditPassword";edit.Enabled=editable&&PlayerPasswordAccess.MayOffer(i);bottom.Controls.Add(edit);
   var advance=Theme.Button("Настройки игры · Pro",(o,e)=>{RequestAdvanced=true;DialogResult=DialogResult.OK;Close();});advance.Name="BasicAdvanced";advance.Enabled=editable;bottom.Controls.Add(advance);
   bottom.Controls.Add(Theme.Button("Закрыть",(o,e)=>Close()));grid.Controls.Add(bottom);
  }
  static void Add(TableLayoutPanel p,string k,string v){p.Controls.Add(Theme.Label(k,10,true));var label=Theme.Label(v??"",11);label.MaximumSize=new Size(360,0);p.Controls.Add(label);}
 }
}
