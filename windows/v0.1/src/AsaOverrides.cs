using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Drawing;
namespace Rockmen {
public static class AsaOverrides {
 public static readonly string[] Kinds={"Размер стака предмета","Стоимость изготовления","Замена вида существа","Показатель за уровень"};
 public static readonly string[] Scopes={"Player","DinoWild","DinoTamed","DinoTamed_Add","DinoTamed_Affinity"};
 static string Class(string v){v=(v??"").Trim();if(!Regex.IsMatch(v,@"\A[A-Za-z][A-Za-z0-9_]{0,180}_C\z"))throw new ArgumentException("Введите внутреннее имя класса, оканчивающееся на _C.");return v;}
 static string Num(string v,bool integer){decimal n;if(!Regex.IsMatch(v??"",@"\A[0-9]{1,9}([.][0-9]{1,5})?\z")||!decimal.TryParse(v,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||n<=0||integer&&n!=decimal.Truncate(n))throw new ArgumentException(integer?"Нужно целое число больше нуля.":"Нужно положительное число. Десятичный разделитель: точка.");return n.ToString("0.#####",CultureInfo.InvariantCulture);}
 public static KeyValuePair<string,string> Build(int kind,string target,string details,bool option,string scope,int index){
  string key,val;target=(target??"").Trim();details=(details??"").Trim();string b=option?"True":"False";
  switch(kind){case 0:key="ConfigOverrideItemMaxQuantity";val="(ItemClassString=\""+Class(target)+"\",Quantity=(MaxItemQuantity="+Num(details,true)+",bIgnoreMultiplier="+b+"))";break;
  case 1:key="ConfigOverrideItemCraftingCosts";var items=new List<string>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var line in Regex.Split(details,@"\r?\n")){string[] row=line.Trim().Split(':');if(row.Length!=2)throw new ArgumentException("Каждый ресурс на отдельной строке: Класс_C:Количество");string cls=Class(row[0]);if(!seen.Add(cls))throw new ArgumentException("Один ресурс указан дважды.");items.Add("(ResourceItemTypeString=\""+cls+"\",BaseResourceRequirement="+Num(row[1].Trim(),false)+",bCraftingRequireExactResourceType="+b+")");}if(items.Count>32)throw new ArgumentException("Не более 32 ресурсов на рецепт.");val="(ItemClassString=\""+Class(target)+"\",BaseCraftingResourceRequirements=("+String.Join(",",items)+"))";break;
  case 2:key="NPCReplacements";val="(FromClassName=\""+Class(target)+"\",ToClassName=\""+Class(details)+"\")";if(String.Equals(target,details,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Выберите два разных класса.");break;
  case 3:if(!Scopes.Contains(scope)||index<0||index>11)throw new ArgumentException("Проверьте тип и номер характеристики (0–11).");key="PerLevelStatsMultiplier_"+scope+"["+index+"]";val=Num(details,false);break;
  default:throw new ArgumentException("Выберите тип правила.");}
  return new KeyValuePair<string,string>(key,val);
 }
 public static void Tests(){var x=Build(0,"PrimalItemResource_Wood_C","100",true,"",0);if(!x.Value.Contains("MaxItemQuantity=100,bIgnoreMultiplier=True"))throw new Exception("stack");if(!Build(1,"PrimalItem_X_C","PrimalItemResource_Wood_C:2\nPrimalItemResource_Fiber_C:1.5",false,"",0).Value.Contains("BaseResourceRequirement=1.5"))throw new Exception("cost");if(Build(3,"","2.25",false,"Player",1).Key!="PerLevelStatsMultiplier_Player[1]")throw new Exception("stat");foreach(Action bad in new Action[]{()=>Build(0,"X_C\r\nBad=1","5",false,"",0),()=>Build(1,"Target_C","A_C:1\nA_C:2",true,"",0),()=>Build(2,"A_C","",false,"",0),()=>Build(3,"","1",true,"bad",0)}){bool denied=false;try{bad();}catch(ArgumentException){denied=true;}if(!denied)throw new Exception("unsafe rule");}}
}
public sealed class AsaOverridesWindow:Form {
 readonly Instance inst;ComboBox kind,scope;TextBox target,details,preview;NumericUpDown index;CheckBox opt;Label help,status;Button save;
 public AsaOverridesWindow(Instance i){inst=i;var frame=DialogLayout.Frame(this,"Правила Game.ini","Добавьте собственное правило. Существующий Game.ini сохраняется в истории. Открытие окна не меняет ни одного файла.",900,755);
 var fields=DialogLayout.Fields();frame.Controls.Add(fields,0,2);
 kind=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};kind.Items.AddRange(AsaOverrides.Kinds);DialogLayout.Row(fields,"Какое правило добавить?",kind);
 help=Theme.Label("",10);help.MaximumSize=new Size(525,0);DialogLayout.Row(fields,"Пример",help);
 target=Theme.Box("");DialogLayout.Row(fields,"Класс предмета / существа",target);details=Theme.Box("");details.Multiline=true;details.Height=72;details.ScrollBars=ScrollBars.Vertical;DialogLayout.Row(fields,"Значение / список ресурсов",details);
 scope=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};scope.Items.AddRange(AsaOverrides.Scopes);scope.SelectedIndex=0;DialogLayout.Row(fields,"Кого изменять",scope);
 index=new NumericUpDown{Minimum=0,Maximum=11,Dock=DockStyle.Fill};DialogLayout.Row(fields,"Индекс характеристики",index);
 opt=new CheckBox{AutoSize=true};DialogLayout.Row(fields,"Дополнительно",opt);preview=DialogLayout.Area("",true);preview.Height=68;DialogLayout.Row(fields,"Что попадёт в Game.ini",preview);
 var foot=DialogLayout.Footer(frame);save=Theme.Button("Добавить правило",Save,true);foot.Controls.Add(save);foot.Controls.Add(Theme.Button("Закрыть",(o,e)=>Close()));status=Theme.Label("",9);foot.Controls.Add(status);
 kind.SelectedIndexChanged+=(o,e)=>{target.Clear();details.Clear();opt.Checked=false;UpdateForm();};target.TextChanged+=(o,e)=>UpdateForm();details.TextChanged+=(o,e)=>UpdateForm();opt.CheckedChanged+=(o,e)=>UpdateForm();scope.SelectedIndexChanged+=(o,e)=>UpdateForm();index.ValueChanged+=(o,e)=>UpdateForm();kind.SelectedIndex=0;
 }
 void UpdateForm(){int k=kind.SelectedIndex;if(k<0)return;target.Enabled=k!=3;scope.Enabled=k==3;index.Enabled=k==3;opt.Enabled=k==0||k==1;opt.Text=k==0?"Игнорировать общий множитель стака":k==1?"Нужен точно указанный ресурс":"Не применяется";
 help.Text=new[]{"Класс: PrimalItemResource_Wood_C. Значение: 100.","Класс изделия и ресурсы, по одному на строку: PrimalItemResource_Wood_C:2","Исходный класс: Dodo_Character_BP_C. Значение: класс существа для замены. Уже живущих существ не удаляем.","Индекс из данных игры, например 0 = здоровье. Значение: множитель, например 1.5."}[k];
 try{var rule=AsaOverrides.Build(k,target.Text,details.Text,opt.Checked,(string)scope.SelectedItem,(int)index.Value);preview.Text=rule.Key+"="+rule.Value;save.Enabled=true;status.Text="";}catch(ArgumentException ex){preview.Text=ex.Message;save.Enabled=false;}}
 void Save(object o,EventArgs e){try{var rule=AsaOverrides.Build(kind.SelectedIndex,target.Text,details.Text,opt.Checked,(string)scope.SelectedItem,(int)index.Value);if(!Theme.Confirm(this,"Добавить правило в Game.ini остановленного сервера?\n\n"+rule.Key+"="+rule.Value))return;AsaCatalogEdit.AddRule(inst,rule.Key,rule.Value);DialogResult=DialogResult.OK;Close();}catch(Exception ex){Theme.Error(this,ex);}}
}
}