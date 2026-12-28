using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Rockmen {
 // Shared by updater and installer. Never moves or writes a game root. Only settings on this allowlist cross versions.
 internal static class UpdateHandoff {
  internal sealed class Plan {
   internal string Root,Theme,Layout;
   internal string Source,Destination,Target,Xml;
  }
  static readonly Regex Ver=new Regex(@"^(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})(?:\.(0|[1-9][0-9]{0,3}))?\z");
  static readonly Regex Segment=new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,79}\z");
  static readonly Regex Reserved=new Regex(@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\..*)?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly string[] Flags={"PostcardStyle","ShowGameImages","LiveConsole","QuietMode","ReducedMotion","AdvancedMode"};
  static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
  static void Must(bool b,string msg){if(!b)throw new InvalidDataException(msg);}
  static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  static bool Inside(string dir,string x){return Eq(dir,x)||x.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
  internal static Version VersionOf(string x){Must(Ver.IsMatch(x??""),"Неверный номер версии.");var v=new Version(x);return new Version(v.Major,v.Minor,Math.Max(0,v.Build));}
  static string Clean(string raw){
   Must(!String.IsNullOrEmpty(raw)&&raw.Length<=245&&Regex.IsMatch(raw,@"^[A-Za-z]:\\")&&!raw.Skip(2).Any(c=>c<32||"\"<>|:*?/".Contains(c)),"Нужна обычная папка на локальном диске.");
   raw=raw.TrimEnd('\\');Must(raw.Length>3&&raw.Substring(3).Split('\\').All(x=>x.Length>0&&x!=".."&&x!="."&&!x.EndsWith(".")&&!x.EndsWith(" ")&&!Reserved.IsMatch(x)),"Недопустимый путь папки.");
   string full=Path.GetFullPath(raw);Must(Eq(full,raw)&&new DriveInfo(Path.GetPathRoot(full)).DriveType==DriveType.Fixed,"Нужен локальный жёсткий диск.");
   for(string p=full;p!=null;p=Path.GetDirectoryName(p)){try{Must((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Ссылки и точки подключения не поддерживаются.");}catch(FileNotFoundException){}catch(DirectoryNotFoundException){}}
   return full;
  }
  static string Child(string dir,string name){return Clean(Path.Combine(dir,name));}
  static byte[] Read(string path,int cap){
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){Must(f.Length>0&&f.Length<=cap,"Файл переноса неожиданного размера.");
    byte[] b=new byte[(int)f.Length];int pos=0,n;while(pos<b.Length&&(n=f.Read(b,pos,b.Length-pos))>0)pos+=n;
    Must(pos==b.Length&&f.ReadByte()==-1,"Не удалось полностью прочитать данные переноса.");return b;
   }
  }
  static string ManagedVersion(string dir){
   dir=Clean(dir);string[] a=Utf8.GetString(Read(Child(dir,"rockmen-install.marker"),2048)).Replace("\r\n","\n").TrimEnd('\n').Split('\n');
   Must(a.Length==7&&a[0]=="ROCKMEN-OFFLINE-INSTALL-V1"&&Ver.IsMatch(a[1])&&a[2]=="CoopHarbor-v"+a[1]+".exe"&&a.Skip(3).All(x=>Regex.IsMatch(x,@"^[a-fA-F0-9]{64}\z")),"Не распознана установка CoopHarbor.");
   using(var f=new FileStream(Child(dir,a[2]),FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){Must(f.Length>0&&f.Length<=32*1024*1024,"Не распознана программа CoopHarbor.");
    using(var sha=SHA256.Create()){Must(Eq(a[3],BitConverter.ToString(sha.ComputeHash(f)).Replace("-","")),"Программа не совпадает с маркером установленной версии.");}}
   return a[1];
  }
  internal static string UpgradeArguments(string dir,string runningVersion){
   dir=Clean(dir);Must(VersionOf(ManagedVersion(dir))==VersionOf(runningVersion),"Открыта не установленная версия CoopHarbor.");
   // Only an already validated installation directory, no user options, passwords, URLs or game data.
   return "--upgrade-from \""+dir+"\"";
  }
  static string ConfirmRoot(string raw,string src,string dst){
   if(String.IsNullOrEmpty(raw))return "";
   string root=Clean(raw);Must(root.Length<=150&&root.Substring(3).Split('\\').All(x=>Segment.IsMatch(x)),"Неверная папка серверов.");
   string top=root.Substring(3).Split('\\')[0];Must(!new[]{"Windows","Users","ProgramData","Program Files","Program Files (x86)","Recovery","System Volume Information","$Recycle.Bin"}.Contains(top,StringComparer.OrdinalIgnoreCase),"Не используйте системную папку.");
   Must(!Inside(src,root)&&!Inside(root,src)&&!Inside(dst,root)&&!Inside(root,dst),"Игровая папка и папка программы должны быть раздельны.");
   Must(Utf8.GetString(Read(Child(root,"rockmen-root.marker"),64)).TrimStart('\uFEFF')=="ROCKMEN-ROOT-V5"&&Directory.Exists(Child(root,"instances")),"Папка серверов не подтверждена. Исходные данные не изменены.");return root;
  }
  static string Serialize(Dictionary<string,string> safe){
   var sb=new StringBuilder();using(var w=XmlWriter.Create(sb,new XmlWriterSettings{OmitXmlDeclaration=true})){
    w.WriteStartElement("AppOptions");foreach(string k in new[]{"Root","AppearanceStyle","AppearanceTheme","AppearanceLayout"}.Concat(Flags))if(safe.ContainsKey(k))w.WriteElementString(k,safe[k]);w.WriteEndElement();
   }return sb.ToString();
  }
  static Dictionary<string,string> Decode(byte[] xml){
   var d=new XmlDocument{XmlResolver=null};
   using(var m=new MemoryStream(xml,false))using(var xr=XmlReader.Create(m,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=65536})){d.Load(xr);}
   Must(d.DocumentElement!=null&&d.DocumentElement.Name=="AppOptions"&&d.DocumentElement.NamespaceURI=="","Неподдерживаемый формат настроек.");
   var v=new Dictionary<string,string>(StringComparer.Ordinal);
   foreach(XmlNode n in d.DocumentElement.ChildNodes){
    if(n.NodeType!=XmlNodeType.Element||n.NamespaceURI!=""||(!Flags.Contains(n.Name)&&!new[]{"Root","AppearanceTheme","AppearanceLayout"}.Contains(n.Name)))continue;
    Must(!v.ContainsKey(n.Name)&&n.Attributes.Count==0&&n.ChildNodes.Cast<XmlNode>().All(c=>c.NodeType==XmlNodeType.Text||c.NodeType==XmlNodeType.Whitespace),"Недопустимое или повторяющееся поле в настройках.");
    string val=n.InnerText;
    if(Flags.Contains(n.Name)){Must(val=="true"||val=="false","Некорректный переключатель в настройках.");}
    if(n.Name=="AppearanceTheme")Must(new[]{"Light","Dark"}.Contains(val),"Некорректная тема.");
    if(n.Name=="AppearanceLayout")Must(new[]{"Tiles","List","Focus"}.Contains(val),"Некорректный вид.");
    v.Add(n.Name,val);
   }return v;
  }
  static void Fresh(string dest){
   if(!Directory.Exists(dest))return;
   Must(!Directory.EnumerateFiles(dest,"options-v*.xml",SearchOption.TopDirectoryOnly).Any(),"В новой папке уже есть настройки. Выберите пустую папку; замены не будет.");
  }
  internal static Plan Prepare(string oldAppDir,string newInstallRoot,string targetVersion){
   string src=Clean(oldAppDir),dst=Clean(newInstallRoot);
   Must(!Inside(src,dst)&&!Inside(dst,src),"Нужна отдельная папка новой версии.");Fresh(dst);
   string v=ManagedVersion(src);Must(VersionOf(v)<VersionOf(targetVersion),"Источник должен быть более старой установленной версией.");
   // Select the effective old prefs, just as the app falls back to older versions in the same folder.
   var candidates=Directory.EnumerateFiles(src,"options-v*.xml",SearchOption.TopDirectoryOnly).Select(Path.GetFileName)
    .Where(x=>x.StartsWith("options-v",StringComparison.Ordinal)&&x.EndsWith(".xml",StringComparison.Ordinal)&&x.Length>13)
    .Select(x=>x.Substring(9,x.Length-13)).Where(x=>Ver.IsMatch(x)&&VersionOf(x)<=VersionOf(v)).OrderByDescending(VersionOf).ToArray();
   Must(candidates.Length>0,"В старой установке ещё нет сохранённых настроек.");string name="options-v"+candidates[0]+".xml";
   var values=Decode(Read(Child(src,name),65536));string root,theme,layout;values.TryGetValue("Root",out root);values.TryGetValue("AppearanceTheme",out theme);values.TryGetValue("AppearanceLayout",out layout);
   values["Root"]=ConfirmRoot(root,src,dst);values["AppearanceStyle"]="Harbor";if(theme==null)values["AppearanceTheme"]=theme="Light";if(layout==null)values["AppearanceLayout"]=layout="List";
   return new Plan{Source=src,Destination=dst,Target=targetVersion,Root=values["Root"],Theme=theme,Layout=layout,Xml=Serialize(values)};
  }
  internal static void Commit(Plan p,string newInstallRoot){Commit(p,newInstallRoot,null,null);}
  internal static void Commit(Plan p,string newInstallRoot,string themeOverride,string layoutOverride){
   Must(p!=null&&Eq(Clean(newInstallRoot),p.Destination),"Изменена папка назначения.");
   var now=Prepare(p.Source,p.Destination,p.Target);Must(now.Xml==p.Xml,"Настройки изменились после предпросмотра; повторите перенос.");
   Must(ManagedVersion(p.Destination)==p.Target,"Новая программа ещё не установлена или отличается от маркера.");
   var values=Decode(Utf8.GetBytes(now.Xml));values["AppearanceStyle"]="Harbor";
   if(themeOverride!=null){Must(new[]{"Light","Dark"}.Contains(themeOverride),"Некорректная тема.");values["AppearanceTheme"]=themeOverride;}
   if(layoutOverride!=null){Must(new[]{"Tiles","List","Focus"}.Contains(layoutOverride),"Некорректный вид.");values["AppearanceLayout"]=layoutOverride;}
   byte[] output=Utf8.GetBytes(Serialize(values));string final=Child(p.Destination,"options-v"+p.Target+".xml"),temp=Child(p.Destination,".settings-"+Guid.NewGuid().ToString("N")+".tmp");bool owned=false;
   try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){owned=true;f.Write(output,0,output.Length);f.Flush(true);}Fresh(p.Destination);Clean(final);File.Move(temp,final);owned=false;}
   finally{if(owned)try{File.Delete(temp);}catch{}}
  }
 }
}
