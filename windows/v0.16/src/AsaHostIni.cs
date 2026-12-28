using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Rockmen {
// This adapter is called by the ASA host only after its runtime ownership/ticket
// and launch-plan checks. It is not a generic writer for the professional editor.
public static class AsaHostIni {
 public static void Apply(Instance i) {
  if(i==null||i.Settings.GameKey!="asa")throw new InvalidOperationException("Подготовка INI доступна только профилю ARK.");
  Safe.GuardExisting(i.Root);Safe.Validate(i.Settings);
  NativeIni.SyncAsaHost(i);
 }
 public static void Tests(string sandboxRoot) {NativeIni.HostIniTests(sandboxRoot);}
}
public static partial class NativeIni {
 sealed class HostField {
  public string Section,Name,Value;
  public int Index=-1;
  public HostField(string section,string name,string value){Section=section;Name=name;Value=value;}
 }
 static HostField[] HostFields(Instance i) {
  // Ports and player limits are owned by the launch plan; do not inject extra
  // INI keys. Keep the existing host's RCON safety policy.
  return new[]{new HostField("ServerSettings","ServerPassword",i.Settings.Password),
   new HostField("ServerSettings","ServerAdminPassword",i.Settings.Admin),
   new HostField("ServerSettings","RCONEnabled","False"),
   new HostField("SessionSettings","SessionName",i.Settings.Name)};
 }
 static InvalidOperationException HostAmbiguous(string location){
  // Location is always a known section or enum key, never data from the INI.
  return new InvalidOperationException("Неоднозначная запись конфигурации ARK: "+location+". Исправьте дубликаты с сохранением исходника. Запуск отменён.");
 }
 static void FindHostFields(Doc d,HostField[] fields){
  string section="";var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  for(int n=0;n<d.Lines.Count;n++){
   string raw=d.Lines[n].V,h,k,v;
   if(Header(raw,out h)){
    section=h;
    if(fields.Any(x=>Eq(x.Section,section))&&!seen.Add(section))
     throw HostAmbiguous(fields.First(x=>Eq(x.Section,section)).Section);
    continue;
   }
   string trim=raw.TrimStart();
   // An ambiguous/malformed header could change the scope of following keys.
   // Do not guess its interpretation or revive a secret in the wrong section.
   if(trim.StartsWith("[",StringComparison.Ordinal))throw HostAmbiguous("заголовок INI");
   if(!Key(raw,out k,out v))continue;
   var unprefixed=k.TrimStart('+','.','-','!');
   var f=fields.FirstOrDefault(x=>Eq(x.Section,section)&&Eq(x.Name,unprefixed));
   if(f==null)continue;
   // Unreal's + . - ! operations are not safely interchangeable with the
   // host's scalar values. Reject them rather than clearing or overriding.
   if(!Eq(k,f.Name)||f.Index>=0)throw HostAmbiguous(f.Section+" / "+f.Name);
   f.Index=n;
  }
 }
 static bool HostMatches(HostField f,string old){
  return String.Equals(old.Trim(),f.Value.Trim(),Eq(f.Name,"RCONEnabled")?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal);
 }
 static void PatchHostFields(Doc d,HostField[] fields){
  FindHostFields(d,fields); // finish checking all fields before modifying any
  foreach(var f in fields.Where(x=>x.Index>=0)){
   var l=d.Lines[f.Index];int eq=l.V.IndexOf('=')+1;string tail=l.V.Substring(eq);
   if(HostMatches(f,tail))continue;
   int lo=0,hi=tail.Length;
   while(lo<hi&&Char.IsWhiteSpace(tail[lo]))lo++;
   while(hi>lo&&Char.IsWhiteSpace(tail[hi-1]))hi--;
   // Preserve the key's spelling, all surrounding whitespace and the exact
   // old line terminator. All unrelated/duplicate mod lines remain untouched.
   l.V=l.V.Substring(0,eq)+tail.Substring(0,lo)+f.Value+tail.Substring(hi);
  }
  // Existing encoder/section insertion algorithm handles the four fields only.
  foreach(var f in fields.Where(x=>x.Index<0))
   Apply(d,new IniOption{File=AsaCatalog.Gus,Section=f.Section,Key=f.Name,Value=f.Value});
 }
 static string HostStreamHash(Stream s){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(s));}
 static void CommitHostIni(Instance i,Doc d) {
  byte[] bytes=d.Bytes();string expected=Hash(bytes);
  if(d.Stamp==expected){ // same native values; do not rewrite or create history
   if(new Doc(d.Path).Stamp!=d.Stamp)throw new IOException("GameUserSettings.ini изменился во время подготовки. Запуск отменён.");
   return;
  }
  string path=PathFor(i,AsaCatalog.Gus);
  if(!String.Equals(path,d.Path,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Недопустимый путь INI.");
  string dir=Path.GetDirectoryName(path),hist=Safe.Sub(i.Root,"config-history");
  Safe.GuardExisting(path);
  if(new Doc(path).Stamp!=d.Stamp)throw new IOException("GameUserSettings.ini изменился до сохранения. Запуск отменён.");
  Directory.CreateDirectory(dir);Safe.GuardExisting(dir);
  string token=Guid.NewGuid().ToString("N").Substring(0,16);string temp=Safe.Sub(dir,".rmh-"+token+".tmp");
  try{
   using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){fs.Write(bytes,0,bytes.Length);fs.Flush(true);}
   Safe.GuardExisting(path);Safe.GuardExisting(temp);
   if(new Doc(temp).Stamp!=expected)throw new IOException("Проверка подготовленного INI не прошла.");
   if(d.Stamp=="-"){
    if(File.Exists(path))throw new IOException("INI появился другим процессом. Запуск отменён.");
    File.Move(temp,path); // never overwrite a newly created file
   }else{
    Directory.CreateDirectory(hist);Safe.GuardExisting(hist);
    string backup=Safe.Sub(hist,"GameUserSettings.host-"+token+".bak");
    // Prevent any in-place write between final read and replacement. Allow the
    // atomic NTFS replacement, verify the exact displaced bytes after commit.
    using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
     if(HostStreamHash(fs)!=d.Stamp||new Doc(path).Stamp!=d.Stamp)throw new IOException("GameUserSettings.ini изменился перед атомарной записью. Запуск отменён.");
     File.Replace(temp,path,backup,false);
    }
    Safe.GuardExisting(backup);
    if(new Doc(backup).Stamp!=d.Stamp)throw new IOException("Конфликт одновременной замены INI. Обе версии сохранены в профиле и config-history; запуск отменён.");
   }
   Safe.GuardExisting(path);
   if(new Doc(path).Stamp!=expected)throw new IOException("Обнаружена внешняя правка INI после записи. Запуск отменён.");
  }finally{if(File.Exists(temp)){Safe.GuardExisting(temp);File.Delete(temp);}}
 }
 internal static void SyncAsaHost(Instance i){
  var d=new Doc(PathFor(i,AsaCatalog.Gus));PatchHostFields(d,HostFields(i));CommitHostIni(i,d);
 }
 internal static void HostIniTests(string sandboxRoot){
  string root=Safe.Sub(sandboxRoot,"host-ini-"+Guid.NewGuid().ToString("N").Substring(0,16).Substring(0,8));Directory.CreateDirectory(root);
  var i=FeatureSmoke.Fixture(root,"asa","asahost");string path=PathFor(i,AsaCatalog.Gus),game=PathFor(i,AsaCatalog.Game);
  Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(game,"[Mod.Info]\r\nWhatever=Unchanged");
  string gameBefore=Safe.Hash(game);
  string old="[ServerSettings]\r\n; comment one\n  serverpassword =   PREVIOUS   \r\nServerAdminPassword=PREVADMIN\nRCONEnabled=True\r\nUnknownFuture=кошка\nRepeat=1\r\nRepeat=2\n[Mod.Info]\r\nServerPassword=modOwnValue\nRepeat=unchanged\n[SESSIONSETTINGS]\r\nSessionName = OldName\r\n; EOF";
  string wanted=old.Replace("PREVIOUS",i.Settings.Password).Replace("PREVADMIN",i.Settings.Admin).Replace("RCONEnabled=True","RCONEnabled=False").Replace("OldName",i.Settings.Name);
  string hist=Safe.Sub(i.Root,"config-history");
  Action<bool,string> must=(b,tag)=>{if(!b)throw new Exception("ASA host INI: "+tag);};
  Func<int> history=()=>Directory.Exists(hist)?Directory.GetFiles(hist,"GameUserSettings.host-*.bak").Length:0;
  Action<string,Encoding> put=(value,enc)=>File.WriteAllText(path,value,enc);
  Func<string,Encoding,byte[]> encbytes=(value,enc)=>enc.GetPreamble().Concat(enc.GetBytes(value)).ToArray();
  foreach(var enc in new Encoding[]{new UTF8Encoding(true),new UTF8Encoding(false),new UnicodeEncoding(false,true,true),new UnicodeEncoding(true,true,true)}){
   put(old,enc);int count=history();byte[] before=File.ReadAllBytes(path);
   AsaHostIni.Apply(i);
   must(File.ReadAllBytes(path).SequenceEqual(encbytes(wanted,enc)),"keep original codec/BOM, spacing, mixed EOL, mod keys and unknown duplicate rows");
   must(history()==count+1&&Directory.GetFiles(hist,"GameUserSettings.host-*.bak").Any(x=>File.ReadAllBytes(x).SequenceEqual(before)),"exact backup of changed native INI");
   string h=Safe.Hash(path);DateTime stamp=File.GetLastWriteTimeUtc(path);AsaHostIni.Apply(i);
   must(h==Safe.Hash(path)&&stamp==File.GetLastWriteTimeUtc(path)&&history()==count+1,"byte/time/history stable no-op");
  }
  string[] bad={old.Replace("UnknownFuture=кошка","SERVERPASSWORD=conflicting"),old.Replace("UnknownFuture=кошка","+ServerAdminPassword=conflicting"),old+"\r\n[serversettings]\nOther=1",old+"\n[SessionSettings] ; unsupported header\nOther=1"};
  foreach(var b in bad){put(b,new UTF8Encoding(true));int count=history();string h=Safe.Hash(path);bool refused=false;try{AsaHostIni.Apply(i);}catch(InvalidOperationException){refused=true;}must(refused&&h==Safe.Hash(path)&&count==history(),"ambiguous host key or section rejected before mutation");}
  File.WriteAllBytes(path,new byte[]{0xC0,0xC2,0xFF});string badHash=Safe.Hash(path);bool invalid=false;try{AsaHostIni.Apply(i);}catch(IOException){invalid=true;}
  must(invalid&&Safe.Hash(path)==badHash,"unknown encoding preserved");
  put(old,new UTF8Encoding(true));var stale=new Doc(path);PatchHostFields(stale,HostFields(i));File.AppendAllText(path,"\r\n; external update");string ext=Safe.Hash(path);int hc=history();bool conflict=false;
  try{CommitHostIni(i,stale);}catch(IOException){conflict=true;}
  must(conflict&&Safe.Hash(path)==ext&&history()==hc,"external edit rejected before replacement");
  File.Delete(path);hc=history();AsaHostIni.Apply(i);
  var created=new Doc(path);var fields=HostFields(i);FindHostFields(created,fields);
  must(fields.All(x=>x.Index>=0)&&created.Lines.Count(x=>x.V.Contains("="))==4&&history()==hc,"new INI has exactly four owned keys");
  must(Safe.Hash(game)==gameBefore,"Game.ini untouched");
  // Old profiles may be launched by the verified runtime with its backup.
  // This narrow prepare path is not a user-facing migration/edit operation.
  i.Settings.Schema=4;Safe.Write(i.Config,i.Settings);i=new Instance(i.Root);
  put(old,new UTF8Encoding(true));AsaHostIni.Apply(i);
  must(File.ReadAllBytes(path).SequenceEqual(encbytes(wanted,new UTF8Encoding(true)))&&new Instance(i.Root).Settings.Schema==4,"legacy verified host preserves compatibility without upgrading profile");
 }
}
}
