using System;
using System.Text;
using System.Text.RegularExpressions;
namespace Rockmen {
internal static class WorldNameDraft{
 static readonly string[] Ru={"a","b","v","g","d","e","zh","z","i","y","k","l","m","n","o","p","r","s","t","u","f","kh","ts","ch","sh","sch","","y","","e","yu","ya"};
 internal static string FromDisplay(string text,string game){
  string clean=(text??"").Trim();if(Safe.WorldId(game,clean))return clean;
  var b=new StringBuilder();foreach(char original in clean){char c=Char.ToLowerInvariant(original);if(c=='ё'){b.Append("e");continue;}if(c>='а'&&c<='я'){b.Append(Ru[c-'а']);continue;}if(original>='A'&&original<='Z'||original>='a'&&original<='z'||original>='0'&&original<='9'||original=='_'||original=='-')b.Append(original);else if(b.Length>0&&b[b.Length-1]!='-')b.Append('-');}
  string s=b.ToString().Trim('-','_');if(s.Length>40)s=s.Substring(0,40).TrimEnd('-','_');if(s.Length==0)s="World";if(!Safe.Slug(s))s="World-"+s;if(s.Length>40)s=s.Substring(0,40);return Safe.Slug(s)?s:"World";
 }
 internal static string Error(string game,string name,string world,string pass,string admin,bool license,string root){
  if(String.IsNullOrWhiteSpace(name)||name.Length>64||name.IndexOfAny(new[]{'"','=','[',']','?','&','\\'})>=0||Regex.IsMatch(name,@"[\p{Cc}]"))return "Введите название до 64 символов без кавычек, скобок и специальных команд.";
  if(!Safe.WorldId(game,world))return game=="7dtd"?"Введите безопасное имя мира без специальных символов.":"Имя файла мира: 1–40 латинских букв, цифр, - или _. Можно создать автоматически.";
  if(!Regex.IsMatch(pass??"",@"\A[A-Za-z0-9_-]{5,64}\z")||game=="valheim"&&name.IndexOf(pass,StringComparison.OrdinalIgnoreCase)>=0)return "Пароль входа: минимум 5 латинских букв, цифр, - или _. Не включайте его в имя Valheim сервера.";
  if((game=="asa"||game=="pz")&&(!Regex.IsMatch(admin??"",@"\A[A-Za-z0-9_-]{12,64}\z")||admin==pass))return "Пароль администратора должен быть отдельным, минимум 12 символов.";
  if(game=="asa"&&!license)return "Прочитайте и отметьте условия личного хостинга ARK.";
  if(!Regex.IsMatch(root??"",@"\A[A-Za-z]:\\[A-Za-z0-9._\\-]+\z")||root.Length>112)return "Выберите отдельную короткую папку на локальном диске латинскими буквами, до 112 символов.";
  foreach(var seg in root.Substring(3).Split('\\')){if(seg.Length==0||seg.Length>80||seg=="."||seg==".."||seg.EndsWith(".")||Regex.IsMatch(seg,@"\A(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\..*)?\z",RegexOptions.IgnoreCase))return "Укажите безопасное имя папки без системных имён, точек в конце и переходов ../.";}
  return "";
 }
}
}