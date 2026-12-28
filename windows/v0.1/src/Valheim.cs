using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
namespace Rockmen {
public sealed class Choice {
 public readonly string Id,Label;public string DisplayText{get{return Label;}}public Choice(string id,string label){Id=id;Label=label;}public override string ToString(){return Label;}
}
public static class ValheimModifiers {
 public static readonly Choice[] Presets={new Choice("normal","Обычно"),new Choice("easy","Легко"),new Choice("hard","Сложно"),new Choice("hardcore","Ужасно сложно"),new Choice("casual","Без забот"),new Choice("hammer","Молот"),new Choice("immersive","Погружение")};
 static Choice P(string id,string name){return new Choice(id,name);}
 public static readonly Choice[] Combat={P("","Как в пресете"),P("veryeasy","Очень легко"),P("easy","Легко"),P("hard","Сложно"),P("veryhard","Очень сложно")};
 public static readonly Choice[] Death={P("","Как в пресете"),P("casual","Без забот"),P("veryeasy","Очень легко"),P("easy","Легко"),P("hard","Сложно"),P("hardcore","Хардкор")};
 public static readonly Choice[] Resources={P("","Как в пресете"),P("muchless","Намного меньше"),P("less","Меньше"),P("more","Больше"),P("muchmore","Намного больше"),P("most","Максимум")};
 public static readonly Choice[] Raids={P("","Как в пресете"),P("none","Нет"),P("muchless","Намного реже"),P("less","Реже"),P("more","Чаще"),P("muchmore","Намного чаще")};
 public static readonly Choice[] Portals={P("","Как в пресете"),P("casual","Без забот"),P("hard","Ограничены"),P("veryhard","Очень ограничены")};
 static void Check(string v,Choice[] options){if(!options.Any(x=>x.Id==v))throw new InvalidOperationException("Неизвестный модификатор мира Valheim.");}
 public static string[] Args(ServerSettings s){
  if(!s.ValheimApplyModifiers)return new string[0];
  Check(s.ValheimPreset,Presets);Check(s.ValheimCombat,Combat);Check(s.ValheimDeath,Death);Check(s.ValheimResources,Resources);Check(s.ValheimRaids,Raids);Check(s.ValheimPortals,Portals);
  var a=new List<string>{"-resetmodifiers","-preset",s.ValheimPreset};
  var values=new Dictionary<string,string>{{"combat",s.ValheimCombat},{"deathpenalty",s.ValheimDeath},{"resources",s.ValheimResources},{"raids",s.ValheimRaids},{"portals",s.ValheimPortals}};
  foreach(var v in values)if(!String.IsNullOrEmpty(v.Value)){a.Add("-modifier");a.Add(v.Key);a.Add(v.Value);}
  foreach(var v in new Dictionary<string,bool>{{"nobuildcost",s.ValheimNoBuildCost},{"playerevents",s.ValheimPlayerEvents},{"passivemobs",s.ValheimPassiveMobs},{"nomap",s.ValheimNoMap}})
   if(v.Value){a.Add("-setkey");a.Add(v.Key);}
  return a.ToArray();
 }
}
public sealed class ChoiceBar:TableLayoutPanel {
 readonly Choice[] values;Label current;int index;
 public event EventHandler SelectedIndexChanged;
 public int SelectedIndex {get{return index;}set{int next=(value+values.Length)%values.Length;if(next<0)next=0;if(index==next&&current.Text!="")return;index=next;current.Text=L.T(values[index].Label);var ev=SelectedIndexChanged;if(ev!=null)ev(this,EventArgs.Empty);}}
 public Choice SelectedItem {get{return values[index];}set{int n=Array.FindIndex(values,x=>x.Id==value.Id);if(n>=0)SelectedIndex=n;}}
 public ChoiceBar(Choice[] list,string selected){
  values=list;ColumnCount=3;RowCount=1;Dock=DockStyle.Fill;Height=36;MinimumSize=new Size(220,36);BackColor=Theme.Card;
  ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,42));ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,42));
  var left=Theme.Button("‹",null);var right=Theme.Button("›",null);foreach(var b in new[]{left,right}){b.AutoSize=false;b.MinimumSize=new Size(36,34);b.Dock=DockStyle.Fill;b.Margin=new Padding(0);b.Padding=new Padding(0);}
  current=Theme.Label("",11,true);current.AutoSize=false;current.Dock=DockStyle.Fill;current.TextAlign=ContentAlignment.MiddleCenter;current.Margin=new Padding(0);
  Controls.Add(left,0,0);Controls.Add(current,1,0);Controls.Add(right,2,0);
  index=Array.FindIndex(values,x=>x.Id==selected);if(index<0)index=0;current.Text=L.T(values[index].Label);
  left.Click+=(a,b)=>SelectedIndex=index-1;right.Click+=(a,b)=>SelectedIndex=index+1;
 }
}
public sealed class ValheimWindow:Form {
 Instance i;ChoiceBar preset,combat,death,resources,raids,portals;CheckBox apply,nobuild,player,passive,nomap,fire;Label note;
 public ValheimWindow(Instance instance){
  i=instance;i.EnsureIdle();
  var f=DialogLayout.Frame(this,"Модификаторы мира","По умолчанию существующий мир сохраняет свои настройки. Изменения применяются к следующему запуску только по явному согласованию и после резервной копии. Используйте официальный пресет или его дополнительные модификаторы.",940,890);
  var grid=DialogLayout.Fields();f.Controls.Add(grid,0,2);
  apply=new CheckBox{Text="Применить новый набор модификаторов при следующем запуске",AutoSize=true,Checked=i.Settings.ValheimApplyModifiers};DialogLayout.Row(grid,"Изменение мира",apply);
  preset=Make(ValheimModifiers.Presets,i.Settings.ValheimPreset);DialogLayout.Row(grid,"Пресет сложности",preset);
  var presets=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true,MaximumSize=new Size(570,0)};
  foreach(var c in ValheimModifiers.Presets.Where(x=>x.Id!="normal")){var selected=c;var b=Theme.Button(c.Label,(o,e)=>{preset.SelectedItem=selected;apply.Checked=true;ResetSliders();});b.AutoSize=false;b.Size=new Size(145,36);b.MinimumSize=new Size(130,36);presets.Controls.Add(b);}
  DialogLayout.Row(grid,"Быстрые пресеты",presets);
  combat=Make(ValheimModifiers.Combat,i.Settings.ValheimCombat);DialogLayout.Row(grid,"Бой",combat);
  death=Make(ValheimModifiers.Death,i.Settings.ValheimDeath);DialogLayout.Row(grid,"Плата за смерть",death);
  resources=Make(ValheimModifiers.Resources,i.Settings.ValheimResources);DialogLayout.Row(grid,"Количество ресурсов",resources);
  raids=Make(ValheimModifiers.Raids,i.Settings.ValheimRaids);DialogLayout.Row(grid,"Частота набегов",raids);
  portals=Make(ValheimModifiers.Portals,i.Settings.ValheimPortals);DialogLayout.Row(grid,"Порталы",portals);
  nobuild=Box("Бесплатное строительство",i.Settings.ValheimNoBuildCost);player=Box("Набеги зависят от игрока",i.Settings.ValheimPlayerEvents);passive=Box("Пассивные враги",i.Settings.ValheimPassiveMobs);nomap=Box("Без карты",i.Settings.ValheimNoMap);
  fire=Box("Огнеопасно (CLI не подтверждён)",false);fire.Enabled=false;
  var switches=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false};
  foreach(var c in new[]{nobuild,player,fire,passive,nomap})switches.Controls.Add(c);
  DialogLayout.Row(grid,"Особые правила",switches);
  note=Theme.Label("Отметка добавляет подтверждённый ключ поверх пресета. Пустая отметка не отменяет встроенные правила выбранного пресета. Для точных переключателей начните с «Обычно».",10);note.MaximumSize=new Size(500,0);DialogLayout.Row(grid,"",note);
  foreach(var combo in new[]{preset,combat,death,resources,raids,portals})combo.SelectedIndexChanged+=(a,b)=>{apply.Checked=true;};
  foreach(var cb in new[]{nobuild,player,passive,nomap})cb.CheckedChanged+=(a,b)=>{apply.Checked=true;};
  var bottom=DialogLayout.Footer(f);bottom.Controls.Add(Theme.Button("Сохранить",Save,true));bottom.Controls.Add(Theme.Button("Сброс",(o,e)=>{preset.SelectedIndex=0;ResetSliders();apply.Checked=true;}));bottom.Controls.Add(Theme.Button("Отмена",(o,e)=>Close()));
 }
 static ChoiceBar Make(Choice[] values,string code){return new ChoiceBar(values,code);}
 static CheckBox Box(string label,bool value){return new CheckBox{Text=label,Checked=value,AutoSize=true,Margin=new Padding(0,4,0,4)};}
 static string Id(ChoiceBar c){return c.SelectedItem.Id;}
 void ResetSliders(){combat.SelectedIndex=death.SelectedIndex=resources.SelectedIndex=raids.SelectedIndex=portals.SelectedIndex=0;nobuild.Checked=player.Checked=passive.Checked=nomap.Checked=false;}
 void Save(object o,EventArgs e){
  try{
   if(apply.Checked&&!Theme.Confirm(this,"На следующем запуске существующие модификаторы мира будут явно сброшены и заменены выбранным пресетом/дополнениями. Перед запуском CoopHarbor сделает проверенную резервную копию. Продолжить?"))return;
   i.EnsureIdle();var s=i.Settings;s.ValheimApplyModifiers=apply.Checked;s.ValheimPreset=Id(preset);s.ValheimCombat=Id(combat);s.ValheimDeath=Id(death);s.ValheimResources=Id(resources);s.ValheimRaids=Id(raids);s.ValheimPortals=Id(portals);s.ValheimNoBuildCost=nobuild.Checked;s.ValheimPlayerEvents=player.Checked;s.ValheimPassiveMobs=passive.Checked;s.ValheimNoMap=nomap.Checked;
   ValheimModifiers.Args(s);Safe.Write(i.Config,s);DialogResult=DialogResult.OK;Close();
  }catch(Exception ex){Theme.Error(this,ex);}
 }
}
}