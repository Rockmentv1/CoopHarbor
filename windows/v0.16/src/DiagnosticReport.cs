using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

namespace Rockmen {
 // The report is built from an allow-list, not from redacting free-form logs.
 // No process command line, log contents, messages, stack traces, IDs, names, paths or machine data.
 internal static class DiagnosticReport {
  internal const string Version="0.16";
  internal const string IssuePage="https://github.com/Rockmentv1/CoopHarbor/issues/new";
  internal static readonly string[] Sectors=("admin.ui backup.after-stop backup.import-ui backup.schedule backup.ui console.selection console.skip console.source console.view host.admin-input host.console-input host.console-output host.log-file host.manual-input host.modifier-settings host.native-tail host.observe host.output-callback host.priority host.readiness host.redaction host.state host.stop-request host.launch host.exit host.exit-before-ready host.native-failure host.native-eos-ticket host.native-eos-init host.native-pz-dictionary host.native-pz-fluid host.stop-timeout install install.reuse runtime.launch runtime.operation runtime.recovery backup.manual backup.restore backup.import install.repair-ui install.ui install.update-ui install.steamcmd install.bootstrap install.metadata install.receipt mods.ui runtime.start-ui runtime.stop-ui settings.ui settings.diagnostic ui.appearance ui.callback ui.help ui.mode ui.navigation ui.progress ui.status ui.status.safe ui.storage ui.theme ui.wizard ui.work-begin ui.work-end ui.unhandled process.unhandled unknown test.one test.two test.journal test.other update").Split(' ');
  static readonly string[] Kinds={"fault","recovered","exit","native-failure","install-failure","unhandled"};
  static readonly string[] Games={"valheim","asa","7dtd","pz","none"};
  static readonly string[] Classes={"none","io","access","invalid-operation","argument","timeout","network","format","crypto","process","cancelled","other"};
  static readonly Lazy<DiagnosticSink> Current=new Lazy<DiagnosticSink>(()=>new DiagnosticSink(Safe.Sub(Engine.AppDir,"diagnostics-v0.16")));
  internal static string Allowed(string value,string[] set,string fallback){return set.Contains(value,StringComparer.Ordinal)?value:fallback;}
  internal static string Sector(string key){if(key!=null&&key.StartsWith("console.source.",StringComparison.Ordinal))return "console.source";return Allowed(key,Sectors,"unknown");}
  internal static string NativeSector(string reason){
   if(reason!=null){if(reason.Contains("NoLoginTicket"))return "host.native-eos-ticket";if(reason.Contains("WorldDictionaryException"))return "host.native-pz-dictionary";if(reason.Contains("Fluid not found"))return "host.native-pz-fluid";if(reason.Contains("EOS"))return "host.native-eos-init";}
   return "host.native-failure";
  }
  internal static string ExceptionClass(Exception e){
   if(e==null)return "none";
   if(e is UnauthorizedAccessException||e is System.Security.SecurityException)return "access";
   if(e is IOException)return "io";
   if(e is TimeoutException)return "timeout";
   if(e is System.Net.WebException||e is System.Net.Sockets.SocketException)return "network";
   if(e is System.ComponentModel.Win32Exception)return "process";
   if(e is System.Security.Cryptography.CryptographicException)return "crypto";
   if(e is FormatException||e is System.Xml.XmlException)return "format";
   if(e is OperationCanceledException)return "cancelled";
   if(e is ArgumentException)return "argument";
   if(e is InvalidOperationException||e is NotSupportedException)return "invalid-operation";
   return "other";
  }
  internal static string Make(string kind,string sector,string game,Exception e,int? code=null){
   return String.Join("\t",new[]{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture),Allowed(kind,Kinds,"fault"),Sector(sector),Allowed(game,Games,"none"),ExceptionClass(e),e==null?"-":unchecked((uint)e.HResult).ToString("X8",CultureInfo.InvariantCulture),code.HasValue?code.Value.ToString(CultureInfo.InvariantCulture):"-"});
  }
  internal static string Validate(string row){
   if(String.IsNullOrEmpty(row)||row.Length>240)return null;
   string[] p=row.Split('\t');DateTime t;uint hr;int code;
   if(p.Length!=7||!DateTime.TryParseExact(p[0],"yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out t)||!Kinds.Contains(p[1])||!Sectors.Contains(p[2])||!Games.Contains(p[3])||!Classes.Contains(p[4])||(p[5]!="-"&&(p[5].Length!=8||!UInt32.TryParse(p[5],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out hr)))||(p[6]!="-"&&!Int32.TryParse(p[6],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out code)))return null;
   return String.Join("\t",p);
  }
  internal static void Record(string kind,string sector,string game=null,Exception e=null,int? code=null){
   try{Current.Value.Enqueue(Make(kind,sector,game,e,code));}catch{/* reporting never propagates to server or UI */}
  }
  internal static void FlushCritical(string kind,string sector,string game=null,Exception e=null,int? code=null){
   try{Current.Value.WriteNow(Make(kind,sector,game,e,code));}catch{}
  }
  internal static string Preview(){try{return Current.Value.Preview();}catch{return DiagnosticSink.Header+"\r\nLocal diagnostics unavailable. Nothing was sent.\r\n";}}
  internal static bool Clear(){try{return Current.Value.Clear();}catch{return false;}}
 }

 internal sealed class DiagnosticSink {
  internal const int Limit=131072;const int MaxEvents=256;
  internal const string Header="CoopHarbor v0.16 · privacy-safe diagnostics v1\r\nLocal report only; no automatic sending. Contains UTC, fixed event/sector/game categories, exception category/HRESULT, numeric exit code. No raw messages, logs, paths, names, IPs, credentials or profile metadata.\r\nUTC\tevent\tsector\tgame\texception\tHRESULT\texit-code";
  readonly string dir,live,previous,mutexName;readonly object gate=new object();readonly Queue<string> queue=new Queue<string>();bool draining;int generation;
  internal DiagnosticSink(string directory){
   dir=Path.GetFullPath(directory);live=Safe.Sub(dir,"events.tsv");previous=Safe.Sub(dir,"events.previous.tsv");
   using(var sha=SHA256.Create()){mutexName="Local\\CoopHarborDiagnostics-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(dir.ToUpperInvariant()))).Replace("-","").Substring(0,24);}
  }
  internal void Enqueue(string record){
   lock(gate){if(queue.Count>=64)queue.Dequeue();queue.Enqueue(record);if(draining)return;draining=true;
    try{if(!ThreadPool.QueueUserWorkItem(_=>Drain()))draining=false;}catch{draining=false;queue.Clear();}
   }
  }
  void Drain(){try{while(true){string line;int stamp;lock(gate){if(queue.Count==0){draining=false;return;}line=queue.Dequeue();stamp=generation;}WriteNow(line,()=>stamp==Volatile.Read(ref generation));}}catch{lock(gate){queue.Clear();draining=false;}}}
  bool WithLock(Action action){
   try{using(var mutex=new Mutex(false,mutexName)){bool owned=false;try{try{owned=mutex.WaitOne(120);}catch(AbandonedMutexException){owned=true;}if(!owned)return false;action();return true;}finally{if(owned)mutex.ReleaseMutex();}}}catch{return false;}
  }
  internal bool WriteNow(string record){return WriteNow(record,null);}
  bool WriteNow(string record,Func<bool> current){
   record=DiagnosticReport.Validate(record);if(record==null)return false;
   return WithLock(()=>{
    if(current!=null&&!current())return;Safe.GuardExisting(dir);Directory.CreateDirectory(dir);Safe.GuardExisting(dir);Safe.GuardExisting(live);Safe.GuardExisting(previous);
    if(File.Exists(live)&&new FileInfo(live).Length+Encoding.UTF8.GetByteCount(record)+2>Limit){if(File.Exists(previous))File.Delete(previous);File.Move(live,previous);}
    File.AppendAllText(live,record+"\r\n",new UTF8Encoding(false));
   });
  }
  void Read(string path,List<string> rows){
   Safe.GuardExisting(path);if(!File.Exists(path))return;
   var info=new FileInfo(path);if(info.Length>Limit+256)return; // never ingest unbounded or external logs
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(f.Length>Limit+256)return;byte[] bytes=new byte[(int)f.Length];int at=0,n;
    while(at<bytes.Length&&(n=f.Read(bytes,at,bytes.Length-at))>0)at+=n;
    if(at!=bytes.Length||f.ReadByte()!=-1)return;
    string content;try{content=new UTF8Encoding(false,true).GetString(bytes);}catch(DecoderFallbackException){return;}
    foreach(var line in content.Split('\n')){string clean=DiagnosticReport.Validate(line.TrimEnd('\r'));if(clean!=null){rows.Add(clean);if(rows.Count>MaxEvents)rows.RemoveAt(0);}}
   }
  }
  internal string Preview(){
   var rows=new List<string>();bool ok=WithLock(()=>{if(File.Exists(dir))throw new IOException();Read(previous,rows);Read(live,rows);});
   return Header+"\r\n"+(!ok?"Local diagnostics currently unavailable. Try again.":rows.Count==0?"No recorded errors.":String.Join("\r\n",rows))+"\r\n";
  }
  internal bool Clear(){
   lock(gate){generation++;queue.Clear();}
   return WithLock(()=>{Safe.GuardExisting(live);Safe.GuardExisting(previous);if(File.Exists(live))File.Delete(live);if(File.Exists(previous))File.Delete(previous);});
  }
  internal static void Export(string file,string reviewed,bool zip){
   // Export a fresh file only. The data is the reviewed, validated snapshot, never a folder archive.
   Safe.GuardExisting(file);if(File.Exists(file)||Directory.Exists(file))throw new IOException("Выберите новое имя отчёта.");
   if(!reviewed.StartsWith(Header+"\r\n",StringComparison.Ordinal))throw new InvalidDataException("Неверный формат отчёта.");
   string[] rows=reviewed.Split(new[]{"\r\n"},StringSplitOptions.None);var valid=rows.Skip(3).Where(x=>DiagnosticReport.Validate(x)!=null).Take(MaxEvents).ToArray();
   string data=Header+"\r\n"+(valid.Length==0?"No recorded exportable errors.":String.Join("\r\n",valid))+"\r\n";
   string temp=Safe.Sub(Path.GetDirectoryName(Path.GetFullPath(file)),".coopharbor-report-"+Guid.NewGuid().ToString("N")+".tmp");bool created=false;
   try{
    Safe.GuardExisting(temp);using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     created=true;
     if(zip){using(var a=new ZipArchive(f,ZipArchiveMode.Create,true)){var entry=a.CreateEntry("coopharbor-diagnostics.txt",CompressionLevel.Optimal);using(var w=new StreamWriter(entry.Open(),new UTF8Encoding(false)))w.Write(data);}}
     else{byte[] bytes=new UTF8Encoding(false).GetBytes(data);f.Write(bytes,0,bytes.Length);}f.Flush(true);
    }
    Safe.GuardExisting(file);File.Move(temp,file);created=false;
   }finally{if(created)try{Safe.GuardExisting(temp);File.Delete(temp);}catch{}}
  }
 }
 internal sealed class DiagnosticWindow : Form {
  readonly RichTextBox report;readonly CheckBox consent;readonly Button issue,exportText,exportZip;string reviewed;
  internal DiagnosticWindow(){
   Theme.Base(this);Text="CoopHarbor · Диагностика";ClientSize=new Size(780,570);MinimumSize=new Size(630,450);
   var p=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=4};p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(p);
   var intro=Theme.Label("Ошибки собираются локально. Отчёт не включает IP-адреса, пароли, пути, имена миров/игроков или сырые журналы. Перед передачей проверьте содержимое ниже.",11);intro.MaximumSize=new Size(700,0);p.Controls.Add(intro,0,0);
   report=new RichTextBox{Dock=DockStyle.Fill,ReadOnly=true,Font=new Font("Consolas",10),WordWrap=false,DetectUrls=false};report.Name="DiagnosticPreview";p.Controls.Add(report,0,1);
   consent=new CheckBox{Text="Я просмотрел отчёт и сам решаю, кому его передать",AutoSize=true,Name="DiagnosticConsent",Margin=new Padding(3,10,3,7)};p.Controls.Add(consent,0,2);
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};p.Controls.Add(buttons,0,3);
   var refresh=Theme.Button("Обновить",(s,e)=>RefreshReport());refresh.Name="DiagnosticRefresh";buttons.Controls.Add(refresh);
   exportText=Theme.Button("Экспорт TXT",(s,e)=>Export(false));exportText.Name="DiagnosticExportText";buttons.Controls.Add(exportText);
   exportZip=Theme.Button("Экспорт ZIP",(s,e)=>Export(true));exportZip.Name="DiagnosticExportZip";buttons.Controls.Add(exportZip);
   issue=Theme.Button("Открыть GitHub Issues",(s,e)=>OpenIssue());issue.Name="DiagnosticIssue";buttons.Controls.Add(issue);
   buttons.Controls.Add(Theme.Button("Очистить локально",(s,e)=>{if(Theme.Confirm(this,"Удалить только локальные записи диагностики CoopHarbor?")){if(!DiagnosticReport.Clear())MessageBox.Show(this,"Не удалось очистить журнал. Повторите позже.","CoopHarbor");RefreshReport();}}));
   buttons.Controls.Add(Theme.Button("Закрыть",(s,e)=>Close()));consent.CheckedChanged+=(s,e)=>UpdateButtons();RefreshReport();
  }
  void RefreshReport(){reviewed=DiagnosticReport.Preview();report.Text=reviewed;consent.Checked=false;UpdateButtons();}
  void UpdateButtons(){exportText.Enabled=exportZip.Enabled=issue.Enabled=consent.Checked;}
  void Export(bool zip){if(!consent.Checked)return;try{using(var d=new SaveFileDialog{Filter=zip?"ZIP (*.zip)|*.zip":"Text (*.txt)|*.txt",FileName="coopharbor-diagnostics-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+ (zip?".zip":".txt"),OverwritePrompt=true}){if(d.ShowDialog(this)!=DialogResult.OK)return;DiagnosticSink.Export(d.FileName,reviewed,zip);MessageBox.Show(this,"Отчёт сохранён. Ничего не отправлено.","CoopHarbor");}}catch(Exception e){MessageBox.Show(this,"Не удалось сохранить файл. Выберите новое доступное имя.","CoopHarbor");DiagnosticReport.Record("fault","settings.diagnostic",null,e);}}
  void OpenIssue(){if(!consent.Checked)return;if(!Theme.Confirm(this,"Открыть предполагаемую страницу Issues (репозиторий может быть ещё недоступен)? Автоматическая отправка не выполняется; приложите экспорт вручную только если хотите передать его разработчику."))return;try{Process.Start(DiagnosticReport.IssuePage);}catch(Exception e){DiagnosticReport.Record("fault","settings.diagnostic",null,e);MessageBox.Show(this,"Не удалось открыть браузер.","CoopHarbor");}}
 }
}
