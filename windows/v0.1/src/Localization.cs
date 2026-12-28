using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

namespace Rockmen {
 // UI-only resources. Keep profile keys, commands, raw logs, file names and paths invariant.
 internal static class L {
  internal const string FileName="language-v01.txt";
  internal static readonly string[] Codes={"ru","en","zh-Hans","es","hi","ar","fr","pt","ja","de"};
  internal static readonly string[] Names={"Русский","English","简体中文","Español","हिन्दी","العربية","Français","Português","日本語","Deutsch"};
  internal static string Current {get;private set;}
  static readonly Dictionary<string,string[]> Catalog=new Dictionary<string,string[]>(StringComparer.Ordinal);
  static L() {
   Current="ru";
   foreach(var name in Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(x=>x.StartsWith("CoopHarbor.Locale.",StringComparison.Ordinal)).OrderBy(x=>x,StringComparer.Ordinal)) {
    try {using(var fs=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
    using(var reader=new StreamReader(fs,new UTF8Encoding(false,true),true)) {
     string line;while((line=reader.ReadLine())!=null) {
      if(line.Length==0||line[0]=='#')continue;
      var row=line.Split('\t'); if(row.Length!=Codes.Length||row.Any(String.IsNullOrWhiteSpace)){InvalidRows++;continue;}
      for(int i=0;i<row.Length;i++)row[i]=row[i].Replace("\\n","\n").Replace("\\r","\r");
      if(!Catalog.ContainsKey(row[0]))Catalog.Add(row[0],row);
     }
    }}catch(Exception ex){if(ex is IOException||ex is DecoderFallbackException||ex is ArgumentException)InvalidRows++;else throw;}
   }
  }
  internal static int Count {get{return Catalog.Count;}} internal static int InvalidRows {get;private set;}
  internal static bool Valid(string code){return Array.IndexOf(Codes,code)>=0;}
  internal static void Use(string code){Current=Valid(code)?code:"en";}
  internal static string SystemCode(){
   var culture=CultureInfo.CurrentUICulture;
   var code=culture.TwoLetterISOLanguageName;
   return code=="zh"?"zh-Hans":Valid(code)?code:"en";
  }
  internal static string T(string text) {
   if(String.IsNullOrEmpty(text)||Current=="ru")return text;
   string[] row;
   return Catalog.TryGetValue(text,out row)?row[Array.IndexOf(Codes,Current)]:text;
  }
  internal static string F(string template,params object[] values){try{return String.Format(CultureInfo.CurrentUICulture,T(template),values);}catch(FormatException){return String.Format(CultureInfo.InvariantCulture,template,values);}}
  internal static string[] Many(string[] texts){return texts.Select(T).ToArray();}
  // Display a localized error prefix; preserve the unknown remainder verbatim (path, native detail).
  internal static string Message(string text) {
   if(String.IsNullOrEmpty(text)||Current=="ru")return text;
   string[] row;if(Catalog.TryGetValue(text,out row))return row[Array.IndexOf(Codes,Current)];
   var prefix=Catalog.Keys.Where(k=>k.Length>=8&&(k.EndsWith(": ",StringComparison.Ordinal)||k.EndsWith(" ",StringComparison.Ordinal))&&text.StartsWith(k,StringComparison.Ordinal)).OrderByDescending(k=>k.Length).FirstOrDefault();
   return prefix==null?text:T(prefix)+text.Substring(prefix.Length);
  }
  internal static bool Arabic {get{return Current=="ar";}}
  internal static void ApplyLabels(Control control) {
   if(Current=="ru")return;
   if(Arabic&&(control is TextBoxBase||control is NumericUpDown||control is ComboBox||control.Name=="PlayerPasswordStatus"||control.Name=="ConnectionLocal"||control.Name=="ConnectionLan"||control.Name=="ProfileHeader"))control.RightToLeft=RightToLeft.No;
   if(control.Name!="ProfileHeader"&&(control is Label||control is ButtonBase||control is GroupBox||control is TabPage||control is Form)) {
    string next=T(control.Text);
    if(next!=control.Text)control.Text=next;
   }
   if(!String.IsNullOrEmpty(control.AccessibleName))control.AccessibleName=T(control.AccessibleName);
   if(!String.IsNullOrEmpty(control.AccessibleDescription))control.AccessibleDescription=T(control.AccessibleDescription);
   var view=control as ListView;
   if(view!=null)foreach(ColumnHeader col in view.Columns)col.Text=T(col.Text);
   var grid=control as DataGridView;
   if(grid!=null)foreach(DataGridViewColumn col in grid.Columns)col.HeaderText=T(col.HeaderText);
   foreach(Control child in control.Controls)ApplyLabels(child);
  }
  internal static void ApplyDirection(Form form) {
   if(!Arabic)return;
   form.RightToLeft=RightToLeft.Yes;form.RightToLeftLayout=true;
  }
  internal static string Read(string root) {
   try {
    var dir=new DirectoryInfo(root);if(!dir.Exists)return null;for(var d=dir;d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)return null;var path=Path.Combine(root,FileName);var attrs=File.GetAttributes(path);
    if((attrs&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)return null;
    using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
     if(f.Length<1||f.Length>32)return null;
     using(var r=new StreamReader(f,new UTF8Encoding(false,true),true)) {
      var value=r.ReadToEnd().Trim();return Valid(value)?value:null;
     }
    }
   } catch{return null;}
  }
  internal static bool Save(string root,string code,bool replace) {
   if(!Valid(code))throw new ArgumentException("Unsupported language.");
   var dir=new DirectoryInfo(root);if(!dir.Exists)throw new IOException("Missing application folder.");
   for(var d=dir;d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked folders are not supported.");
   string path=Path.Combine(root,FileName),tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   bool created=false;
   try {
    using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){created=true;byte[] b=new UTF8Encoding(false).GetBytes(code+"\n");f.Write(b,0,b.Length);f.Flush(true);}
    if(File.Exists(path)) {
     if(!replace)return false;
     if(Read(root)==null)throw new IOException("Existing language preference is invalid; preserved.");
     File.Replace(tmp,path,null);created=false;
    } else {File.Move(tmp,path);created=false;}
    return true;
   } finally {if(created)try{File.Delete(tmp);}catch{}}
  }
 }
 internal sealed class LanguageDialog:Form {
  readonly ComboBox selector;
  internal string SelectedCode{get{return L.Codes[selector.SelectedIndex];}}
  internal LanguageDialog(string preferred) {
   Text="CoopHarbor — Language";StartPosition=FormStartPosition.CenterScreen;
   ClientSize=new Size(430,210);MinimumSize=new Size(430,210);MaximizeBox=false;MinimizeBox=false;FormBorderStyle=FormBorderStyle.FixedDialog;
   Font=new Font("Segoe UI",11);
   var p=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),RowCount=3,ColumnCount=1};
   p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(p);
   var label=new Label{Text="Select language / Выберите язык",AutoSize=true,Font=new Font("Segoe UI",14,FontStyle.Bold)};p.Controls.Add(label);
   selector=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(0,20,0,0),Font=new Font("Segoe UI",12)};selector.Items.AddRange(L.Names);selector.SelectedIndex=Math.Max(0,Array.IndexOf(L.Codes,preferred));p.Controls.Add(selector);
   var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,FlowDirection=FlowDirection.RightToLeft};p.Controls.Add(flow);
   var ok=new Button{Text="Continue",AutoSize=true,MinimumSize=new Size(100,33),DialogResult=DialogResult.OK};
   var cancel=new Button{Text="Cancel",AutoSize=true,MinimumSize=new Size(100,33),DialogResult=DialogResult.Cancel};
   flow.Controls.Add(ok);flow.Controls.Add(cancel);AcceptButton=ok;CancelButton=cancel;
   Action update=()=>{string prior=L.Current;L.Use(SelectedCode);label.Text=L.T("Выберите язык");ok.Text=L.T("Продолжить");cancel.Text=L.T("Отмена");L.Use(prior);};
   selector.SelectedIndexChanged+=(a,b)=>update();update();
  }
 }
}
