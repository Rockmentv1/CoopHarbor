using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using Rockmen;

[assembly: AssemblyTitle("CoopHarbor")]
[assembly: AssemblyDescription("Локальная установка и обслуживание CoopHarbor")]
[assembly: AssemblyProduct("CoopHarbor")]
[assembly: AssemblyCompany(RockmenSetup.ReleaseInfo.Publisher)]
[assembly: AssemblyCopyright(RockmenSetup.ReleaseInfo.Copyright)]
[assembly: AssemblyVersion(RockmenSetup.ReleaseInfo.AssemblyVersion)]
[assembly: AssemblyFileVersion(RockmenSetup.ReleaseInfo.AssemblyVersion)]

namespace RockmenSetup {
 internal static class Setup {
  const string ProductId = "CoopHarbor.Offline." + ReleaseInfo.Version;
  const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + ProductId;
  const string MaintenanceName = "CoopHarbor-Maintenance.exe";
  const string IconName = "rockmen.ico";
  const string LicenseName = "LICENSE.txt";
  static string ConfigName { get { return ReleaseInfo.AppName+".config"; } }
  const string MarkerName = "rockmen-install.marker";
  const string AppearanceName = "appearance-v01.txt";
  sealed class Appearance {
   internal static readonly string[] Themes={"Light","Dark"};
   internal static readonly string[] ThemeLabels={"Светлая","Тёмная"};
   internal static readonly string[] Layouts={"Tiles","List","Focus"};
   internal static readonly string[] LayoutLabels={"Четыре плитки","Список игр","Одна игра"};
   internal static readonly string[] Games={"valheim","asa","7dtd","pz"};
   internal static readonly string[] GameLabels={"Valheim","ARK: Survival Ascended","7 Days to Die","Project Zomboid"};
   internal readonly string Theme,Layout;
   internal Appearance(string theme,string layout) {
    Require(Array.IndexOf(Themes,theme)>=0&&Array.IndexOf(Layouts,layout)>=0,"Недопустимый вариант оформления.");
    Theme=theme;Layout=layout;
   }
   internal byte[] Bytes(){return Utf8.GetBytes("Theme="+Theme+"\nLayout="+Layout+"\n");}
   internal string PreviewKey(string game) {
    Require(Array.IndexOf(Games,game)>=0,"Неизвестная игра.");
    return game+"-"+Theme+"-"+Layout;
   }
  }
  const string DisplayName = "CoopHarbor " + ReleaseInfo.Version;
  const string InstallFolderName = "CoopHarbor-v" + ReleaseInfo.Version;
  const string LinkName = DisplayName + ".lnk";
  static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
  static string SuggestedRoot() {
   using(var k=Registry.CurrentUser.OpenSubKey(UninstallKey)) {
    if(k!=null&&Eq(k.GetValue("Publisher") as string,ReleaseInfo.Publisher)) {
     string saved=k.GetValue("InstallLocation") as string;
     if(!String.IsNullOrEmpty(saved))return saved;
    }
   }
   foreach(string drive in new[]{@"D:\",@"E:\",@"F:\"}) {
    try{var d=new DriveInfo(drive);if(d.IsReady&&d.DriveType==DriveType.Fixed)return Path.Combine(drive,"Apps",InstallFolderName);}catch{}
   }
   return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",InstallFolderName);
  }
  static string InstallRoot(string path) {
   Require(!String.IsNullOrWhiteSpace(path)&&path.Length>3&&path[1]==':'&&(path[2]=='\\'||path[2]=='/'),
    "Выберите папку на локальном диске.");
   string full=Path.GetFullPath(path).TrimEnd('\\');
   Require(full.Length>3&&full.Length<210,"Папка установки не может быть корнем диска или чрезмерно длинной.");
   string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
   Require(String.IsNullOrEmpty(windows)|| !(Eq(full,windows)||full.StartsWith(windows+"\\",StringComparison.OrdinalIgnoreCase)),
    "Не используйте системную папку Windows.");
   CheckChain(full);return full;
  }
  static string MenuLink() {return Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), LinkName));}
  static string Quote(string s) {return "\"" + s + "\"";}

  static byte[] Marker() {
   return Utf8.GetBytes("ROCKMEN-OFFLINE-INSTALL-V1\n" + ReleaseInfo.Version + "\n" +
    ReleaseInfo.AppName + "\n" + ReleaseInfo.AppHash + "\n" + ReleaseInfo.IconHash + "\n" +
    ReleaseInfo.ConfigHash + "\n" + ReleaseInfo.LicenseHash + "\n");
  }
  static string Hash(byte[] bytes) {using(SHA256 algorithm=SHA256.Create()) return BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-", "");}
  static string Hash(string path) {
   using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
   using(var algorithm=SHA256.Create()) return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "");
  }
  static bool Eq(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  static void Require(bool good,string message) {if(!good)throw new InvalidOperationException(message);}
  static bool Attr(string path, out FileAttributes flags) {
   try {flags=File.GetAttributes(path);return true;}
   catch(FileNotFoundException){flags=0;return false;}
   catch(DirectoryNotFoundException){flags=0;return false;}
  }
  static void CheckChain(string dir) {
   string path=Path.GetFullPath(dir);
   string drive=Path.GetPathRoot(path);
   Require(!String.IsNullOrEmpty(drive)&&drive.Length==3&&drive[1]==':'&&new DriveInfo(drive).DriveType==DriveType.Fixed,
    "Установщик работает только на локальном фиксированном диске.");
   for(var d=new DirectoryInfo(path);d!=null;d=d.Parent) {
    FileAttributes a;
    if(Attr(d.FullName,out a))Require((a&FileAttributes.ReparsePoint)==0&&(a&FileAttributes.Directory)!=0,
     "Папка установки или меню находится через ссылку либо не является каталогом.");
   }
  }
  static string Child(string dir,string name) {
   Require(!String.IsNullOrEmpty(name)&&name==Path.GetFileName(name)&&name!="."&&name!=".."&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0,
    "Некорректное имя файла пакета.");
   string path=Path.Combine(dir,name);
   FileAttributes a;
   if(Attr(path,out a))Require((a&(FileAttributes.ReparsePoint|FileAttributes.Directory))==0,"Файл установки не должен быть ссылкой или каталогом: "+name);
   return path;
  }
  static bool OwnMarker(string dir) {
   string path=Child(dir,MarkerName);
   return File.Exists(path)&&new FileInfo(path).Length==Marker().Length&&Eq(Hash(path),Hash(Marker()));
  }
  static void PutNew(string path,byte[] buffer) {
   string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   bool owned=false;
   try {
    using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
     owned=true;f.Write(buffer,0,buffer.Length);f.Flush(true);
    }
    File.Move(temp,path);owned=false;
   } finally {if(owned)try{File.Delete(temp);}catch{}}

  }
  static bool RemoveExact(string dir,string name,string expected) {
   string path=Child(dir,name);
   if(!File.Exists(path))return true;
   if(!Eq(Hash(path),expected))return false;
   File.Delete(path); return true;
  }
  static bool SameTarget(string a,string b) {
   try{return Eq(Path.GetFullPath(a),Path.GetFullPath(b));}catch{return false;}
  }
  static object Invoke(object instance,string method,BindingFlags action,params object[] args) {
   return instance.GetType().InvokeMember(method,action,null,instance,args,CultureInfo.InvariantCulture);
  }
  static bool Shortcut(string link,string app,string icon,bool remove) {
   string dir=Path.GetDirectoryName(link);CheckChain(dir);
   link=Child(dir,Path.GetFileName(link));
   if(remove&&!File.Exists(link))return true;
   if(!remove)Directory.CreateDirectory(dir);
   object shell=null,lnk=null;
   try {
    Type t=Type.GetTypeFromProgID("WScript.Shell",true);
    shell=Activator.CreateInstance(t);
    lnk=Invoke(shell,"CreateShortcut",BindingFlags.InvokeMethod,link);
    if(File.Exists(link)) {
     string target=Invoke(lnk,"TargetPath",BindingFlags.GetProperty) as string;
     if(!SameTarget(target,app)) {if(remove)return false; throw new InvalidOperationException("Существующий ярлык CoopHarbor указывает в другое место. Он сохранён.");}
     if(remove)File.Delete(link);
     return true;
    }
    Invoke(lnk,"TargetPath",BindingFlags.SetProperty,app);
    Invoke(lnk,"WorkingDirectory",BindingFlags.SetProperty,Path.GetDirectoryName(app));
    Invoke(lnk,"IconLocation",BindingFlags.SetProperty,icon+",0");
    Invoke(lnk,"Description",BindingFlags.SetProperty,"CoopHarbor · "+ReleaseInfo.Publisher);
    Invoke(lnk,"Save",BindingFlags.InvokeMethod);
    return true;
   } finally {
    if(lnk!=null&&Marshal.IsComObject(lnk))Marshal.FinalReleaseComObject(lnk);
    if(shell!=null&&Marshal.IsComObject(shell))Marshal.FinalReleaseComObject(shell);
   }
  }
  static void RegistryCheck(string root) {
   using(var k=Registry.CurrentUser.OpenSubKey(UninstallKey)) {
    if(k!=null)Require(SameTarget(k.GetValue("InstallLocation") as string,root)&&
     Eq(k.GetValue("Publisher") as string,ReleaseInfo.Publisher),"Существующая запись CoopHarbor принадлежит другой установке.");
   }
  }
  static void Register(string root) {
   RegistryCheck(root);
   using(var k=Registry.CurrentUser.CreateSubKey(UninstallKey)) {
    k.SetValue("DisplayName",DisplayName);k.SetValue("DisplayVersion",ReleaseInfo.Version);
    k.SetValue("Publisher",ReleaseInfo.Publisher);k.SetValue("InstallLocation",root);
    k.SetValue("DisplayIcon",Quote(Child(root,ReleaseInfo.AppName))+",0");
    k.SetValue("UninstallString",Quote(Child(root,MaintenanceName))+" --uninstall");
    var bytes=new FileInfo(Child(root,ReleaseInfo.AppName)).Length;
    k.SetValue("EstimatedSize",Math.Max(1,(int)Math.Ceiling(bytes/1024.0)),RegistryValueKind.DWord);
    k.SetValue("NoModify",1,RegistryValueKind.DWord);k.SetValue("NoRepair",1,RegistryValueKind.DWord);
   }
  }

#if !MAINTENANCE
  sealed class Entry {
   public string Name,Expected; public byte[] Bytes;
   public Entry(string name,string expected,byte[] bytes){Name=name;Expected=expected;Bytes=bytes;}
  }
  static byte[] Resource(string name,string expected,int maxLength) {
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) {
    Require(s!=null&&s.Length>0&&s.Length<=maxLength,"В пакете не найден встроенный файл "+name);
    using(var buffer=new MemoryStream()) {
     s.CopyTo(buffer); byte[] bytes=buffer.ToArray();
     Require(Eq(Hash(bytes),expected),"Файл пакета не прошёл проверку целостности: "+name);
     return bytes;
    }
   }
  }
  static List<Entry> VerifyBundle() {
   return new List<Entry>{
    new Entry(ReleaseInfo.AppName,ReleaseInfo.AppHash,Resource("RockmenPayload.App",ReleaseInfo.AppHash,32*1024*1024)),
    new Entry(IconName,ReleaseInfo.IconHash,Resource("RockmenPayload.Icon",ReleaseInfo.IconHash,1024*1024)),
    new Entry(ConfigName,ReleaseInfo.ConfigHash,Resource("RockmenPayload.Config",ReleaseInfo.ConfigHash,65536)),
    new Entry(LicenseName,ReleaseInfo.LicenseHash,Resource("RockmenPayload.License",ReleaseInfo.LicenseHash,65536)),
    new Entry(MaintenanceName,ReleaseInfo.MaintenanceHash,Resource("RockmenPayload.Maintenance",ReleaseInfo.MaintenanceHash,1024*1024)),
    new Entry(MarkerName,Hash(Marker()),Marker())
   };
  }
  static void InstallFiles(string root, List<Entry> bundle) {
   CheckChain(root);
   if(Directory.Exists(root)) {
    Require(OwnMarker(root)||Directory.GetFileSystemEntries(root).Length==0,
     "Папка установки занята другой версией или файлами. Ничего не перезаписано.");
   }
   foreach(Entry e in bundle) {
    string f=Child(root,e.Name);
    Require(!File.Exists(f)||Eq(Hash(f),e.Expected),"Файл уже изменён, поэтому сохранён: "+e.Name);
   }
   Directory.CreateDirectory(root);
   CheckChain(root);
   var created=new List<Entry>();
   try {
    foreach(Entry e in bundle){
     string f=Child(root,e.Name);
     if(!File.Exists(f)){
      PutNew(f,e.Bytes);created.Add(e);
     }
     Require(Eq(Hash(f),e.Expected),"Не удалось подтвердить записанный файл: "+e.Name);
    }
   } catch {
    foreach(Entry e in created)try{RemoveExact(root,e.Name,e.Expected);}catch{}
    throw;
   }
  }
  // Preferences are user-owned, intentionally excluded from package ownership
  // and uninstall. A repair must not replace an existing preference file.
  static bool SaveAppearanceIfNew(string root,Appearance style) {
   Require(style!=null,"Выберите оформление приложения.");
   CheckChain(root);
   Require(OwnMarker(root),"Подтверждённая установка не найдена.");
   string path=Child(root,AppearanceName);
   if(File.Exists(path))return false;
   byte[] bytes=style.Bytes();
   PutNew(path,bytes);
   Require(Eq(Hash(path),Hash(bytes)),"Не удалось проверить сохранённые настройки оформления.");
   return true;
  }
  static string Install(string path,bool shortcut,Appearance appearance,Rockmen.UpdateHandoff.Plan handoff) {
   string root=InstallRoot(path);
   List<Entry> bundle=VerifyBundle();
   RegistryCheck(root); InstallFiles(root,bundle);
   try {Register(root);}catch(Exception e){
    throw new InvalidOperationException("Файлы программы установлены, но запись Windows создать не удалось. Повторите установку: "+e.Message);
   }
   try{L.Save(root,L.Current,false);}catch(Exception e){throw new InvalidOperationException("Could not save language preference: "+e.Message);}
   bool appearanceSaved;
   try{appearanceSaved=SaveAppearanceIfNew(root,appearance);}
   catch(Exception e){throw new InvalidOperationException("Файлы программы установлены, но оформление сохранить не удалось. Повторите установку: "+e.Message);}
   string appearanceNote=L.T(appearanceSaved?" Оформление сохранено.":" Существующее оформление сохранено без изменений.");
   if(handoff!=null) {
    try{Rockmen.UpdateHandoff.Commit(handoff,root);}
    catch(Exception e){throw new InvalidOperationException("Файлы программы установлены, но подключить старый каталог данных не удалось. Старая установка и миры не удалены. "+e.Message);}
    appearanceNote+=L.T(String.IsNullOrEmpty(handoff.Root)?" Сохранены настройки прежней версии; каталог данных не указан.":" Подключён прежний каталог данных.");
   }
   if(shortcut) {
    try{Shortcut(MenuLink(),Child(root,ReleaseInfo.AppName),Child(root,IconName),false);}
    catch(Exception e){return L.T("CoopHarbor установлен.")+appearanceNote+L.T(" Ярлык не создан: ")+e.Message;}
   }
   return L.T("CoopHarbor установлен.")+appearanceNote+L.T(" Игры и серверные данные не изменялись.");
  }
#endif

  static string Uninstall(string path) {
   string root=InstallRoot(path); RegistryCheck(root);
   string app=Child(root,ReleaseInfo.AppName);
   string icon=Child(root,IconName);
#if MAINTENANCE
   bool removeMaintenance=false;
#else
   bool removeMaintenance=true;
#endif
   return RemoveOwned(root,()=>Shortcut(MenuLink(),app,icon,true),()=>Registry.CurrentUser.DeleteSubKey(UninstallKey,false),removeMaintenance);
  }
  static string RemoveOwned(string root,Func<bool> shortcutCleanup,Action deregister,bool removeMaintenance) {
   CheckChain(root);
   Require(OwnMarker(root),"Подтверждённая установка этой версии CoopHarbor не найдена. Ничего не удалено.");
   var owned=new Dictionary<string,string>{
    {ReleaseInfo.AppName,ReleaseInfo.AppHash},{IconName,ReleaseInfo.IconHash},
    {ConfigName,ReleaseInfo.ConfigHash},{LicenseName,ReleaseInfo.LicenseHash}
   };
   foreach(var file in owned){
    string target=Child(root,file.Key);
    Require(!File.Exists(target)||Eq(Hash(target),file.Value),"Файл CoopHarbor изменён и сохранён. Удаление не начато: "+file.Key);
   }
   bool ownShortcut=true; bool maintRetained=true;
   // Optional shortcut cleanup follows the verified payload removals. Keep the
   // ownership marker and Windows entry on failure so a halted job can be retried.
   try {
    foreach(var file in owned)Require(RemoveExact(root,file.Key,file.Value),"Файл изменился во время удаления: "+file.Key);
    ownShortcut=shortcutCleanup();
#if !MAINTENANCE
    if(removeMaintenance)maintRetained=!RemoveExact(root,MaintenanceName,ReleaseInfo.MaintenanceHash);
#endif
    deregister();
    Require(RemoveExact(root,MarkerName,Hash(Marker())),"Файл подтверждения установки был изменён.");
   } catch(Exception e) {
    throw new InvalidOperationException("Удаление остановилось. Возможно, часть файлов уже удалена; данные сохранены. Повторите из утилиты обслуживания. "+e.Message);
   }
   string note=L.T("Программа удалена; сохранения, серверы и настройки сохранены.");
   if(!ownShortcut)note+=L.T(" Чужой ярлык оставлен.");
   if(maintRetained)note+=L.T(" Файл CoopHarbor-Maintenance.exe оставлен.");
   return note;
  }
  [STAThread] public static int Main(string[] args) {
   bool uninstall=Array.Exists(args,x=>x=="--uninstall");
#if !MAINTENANCE
   #if RELEASE_QA
   if(args.Length==2&&args[0]=="--qa-files") {
    try {
     string root=Path.GetFullPath(args[1]);
     Require(Path.GetFileName(root).StartsWith("rockmen-setup-fixture-",StringComparison.Ordinal)
      && !Directory.Exists(root) && Directory.Exists(Path.GetDirectoryName(root)), "Fixture path is not a new test directory.");
     Require(!Eq(ProductId,"Rockmen.Offline") && !Eq(LinkName,"Rockmen.lnk") && !Eq(InstallFolderName,"Rockmen"),"Previous major install uses the same identity.");
     var bundle=VerifyBundle(); InstallFiles(root,bundle); InstallFiles(root,bundle);
     var selected=new Appearance("Dark","Focus");
     Require(SaveAppearanceIfNew(root,selected),"First install should save appearance.");
     string appearancePath=Child(root,AppearanceName);
     Require(Eq(Hash(appearancePath),Hash(Utf8.GetBytes("Theme=Dark\nLayout=Focus\n"))),"Appearance contract mismatch.");
     Require(!SaveAppearanceIfNew(root,new Appearance("Light","Tiles"))
       &&Eq(Hash(appearancePath),Hash(selected.Bytes())),"Repair changed user appearance.");
     bool invalidRejected=false;try{new Appearance("bad","Tiles");}catch(InvalidOperationException){invalidRejected=true;}
     Require(invalidRejected,"Invalid appearance was accepted.");
     byte[] edited=Utf8.GetBytes("user modified settings\n");
     File.WriteAllBytes(appearancePath,edited);
     Require(!SaveAppearanceIfNew(root,new Appearance("Dark","List"))
       &&Eq(Hash(appearancePath),Hash(edited)),"Edited appearance overwritten.");
     Application.EnableVisualStyles();
     Application.SetCompatibleTextRenderingDefault(false);
     using(var previewForm=new SetupForm(false)) {
      var screenshotFolder=Path.Combine(root,"installer-previews");
      Directory.CreateDirectory(screenshotFolder);CheckChain(screenshotFolder);
      previewForm.PrepareHeadlessCapture();
      var defaults=previewForm.SelectedAppearance();
      Require(defaults.Theme=="Light"&&defaults.Layout=="List","Wrong installer default appearance.");
      var rendered=new HashSet<string>();
      for(int game=0;game<Appearance.Games.Length;game++)for(int th=0;th<Appearance.Themes.Length;th++)
       for(int la=0;la<Appearance.Layouts.Length;la++) {
        previewForm.SetPreview(game,th,la);previewForm.Refresh();Application.DoEvents();
        var actualAppearance=previewForm.SelectedAppearance();
        string key=actualAppearance.PreviewKey(Appearance.Games[game]);
        Require(actualAppearance.Theme==Appearance.Themes[th]&&actualAppearance.Layout==Appearance.Layouts[la],
         "Preview selection did not match persisted values.");
        Require(previewForm.CurrentPreviewKey==key&&rendered.Add(key),"Incorrect or repeated actual screenshot.");
        string png=Child(screenshotFolder,key+".png");
        using(var bitmap=new Bitmap(previewForm.Width,previewForm.Height)){
         previewForm.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));
         bitmap.Save(png,ImageFormat.Png);
        }
       }
     }
     Require(L.InvalidRows==0&&L.Count>=100,"Invalid or incomplete localization catalog");
     foreach(string lang in L.Codes) {
      L.Use(lang);
      using(var l=new LanguageDialog(lang)){Require(l.SelectedCode==lang,"Language chooser wrong selection");}
      using(var localForm=new SetupForm(false)) {
       localForm.PrepareHeadlessCapture();
       Require(localForm.SelectedAppearance().Theme=="Light"&&localForm.SelectedAppearance().Layout=="List","Localized default appearance changed");
       Require(localForm.QaInstallCaption==L.T("Установить")&&localForm.RightToLeftLayout==(lang=="ar"),"Localized installer caption or RTL wrong");
       string png=Child(Path.Combine(root,"installer-previews"),"language-"+lang+".png");
       using(var bitmap=new Bitmap(localForm.Width,localForm.Height)){localForm.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(png,ImageFormat.Png);}
      }
      Require(L.Save(root,lang,true)&&L.Read(root)==lang,"Installer language persistence failed");
      Require(!L.Save(root,"en",false)&&L.Read(root)==lang,"Repair overwrote language preference");
     }
     L.Use("ru");
     var oldApp=Child(root,"handoff-old");var oldData=Child(root,"handoff-data");var newApp=Child(root,"handoff-new");
     Directory.CreateDirectory(oldApp);Directory.CreateDirectory(oldData);Directory.CreateDirectory(Child(oldData,"instances"));
     byte[] oldExe=Utf8.GetBytes("old-app-not-executable");
     PutNew(Child(oldApp,"CoopHarbor-v0.0.9.exe"),oldExe);
     PutNew(Child(oldApp,MarkerName),Utf8.GetBytes("ROCKMEN-OFFLINE-INSTALL-V1\n0.0.9\nCoopHarbor-v0.0.9.exe\n"+Hash(oldExe)+"\n"+new string('0',64)+"\n"+new string('0',64)+"\n"+new string('0',64)+"\n"));
     PutNew(Child(oldData,"rockmen-root.marker"),Utf8.GetBytes("ROCKMEN-ROOT-V5"));
     PutNew(Child(oldData,"world.keep"),Utf8.GetBytes("synthetic original world"));
     byte[] oldOptions=Utf8.GetBytes("<AppOptions><Root>"+System.Security.SecurityElement.Escape(oldData)+"</Root><AppearanceTheme>Dark</AppearanceTheme><AppearanceLayout>Focus</AppearanceLayout><QuietMode>true</QuietMode><Password>NOT-EXPORTED</Password></AppOptions>");
     string oldOptionsPath=Child(oldApp,"options-v0.0.9.xml");PutNew(oldOptionsPath,oldOptions);
     using(var updateForm=new SetupForm(false,oldApp)){
      updateForm.PrepareHeadlessCapture();updateForm.QaSetFolder(newApp);
      Require(!updateForm.QaReuseChecked&&updateForm.QaInstallEnabled,"Update handoff must be off by default.");
      updateForm.QaUseOldData(true);
      var chosen=updateForm.SelectedAppearance();
      Require(updateForm.QaInstallEnabled&&chosen.Theme=="Dark"&&chosen.Layout=="Focus","Validated update handoff does not reflect retained appearance.");
      string updatePng=Child(Path.Combine(root,"installer-previews"),"update-handoff.png");
      using(var bitmap=new Bitmap(updateForm.Width,updateForm.Height)){
       updateForm.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(updatePng,ImageFormat.Png);
      }
      updateForm.QaSetFolder(oldApp);Require(!updateForm.QaInstallEnabled,"Unsafe update target was accepted.");
      updateForm.QaUseOldData(false);Require(updateForm.QaInstallEnabled,"Explicitly declining handoff does not unlock normal install.");
     }
     var updatePlan=Rockmen.UpdateHandoff.Prepare(oldApp,newApp,ReleaseInfo.Version);
     Require(Eq(updatePlan.Root,oldData)&&updatePlan.Theme=="Dark"&&updatePlan.Layout=="Focus","Handoff plan does not preserve validated safe values.");
     InstallFiles(newApp,bundle);
     SaveAppearanceIfNew(newApp,new Appearance(updatePlan.Theme,updatePlan.Layout));
     Rockmen.UpdateHandoff.Commit(updatePlan,newApp);
     string newOptions=Child(newApp,"options-v"+ReleaseInfo.Version+".xml");
     var optionsDoc=new System.Xml.XmlDocument{XmlResolver=null};optionsDoc.Load(newOptions);
     Require(optionsDoc.DocumentElement["Root"].InnerText==oldData&&!File.ReadAllText(newOptions).Contains("NOT-EXPORTED")&&Eq(Hash(oldOptionsPath),Hash(oldOptions)),"Handoff root/secret/source preservation failed.");
     bool refusedExisting=false;try{Rockmen.UpdateHandoff.Prepare(oldApp,newApp,ReleaseInfo.Version);}catch(Exception){refusedExisting=true;}
     Require(refusedExisting,"Handoff accepted existing target options.");
     string optionsHash=Hash(newOptions);
     RemoveOwned(newApp,()=>true,()=>{},false);
     Require(Eq(Hash(newOptions),optionsHash)&&File.Exists(Child(oldData,"world.keep"))&&Eq(Hash(oldOptionsPath),Hash(oldOptions)),"Handoff uninstall touched user options or old data.");
     string foreign=Path.Combine(root,"prior-version");
     Directory.CreateDirectory(foreign);
     byte[] foreignMarker=Utf8.GetBytes("ROCKMEN-OFFLINE-INSTALL-V1\n0.7\nRockmen-v0.7.exe\n");
     PutNew(Child(foreign,MarkerName),foreignMarker);
     string priorApp=Child(foreign,"Rockmen-v0.7.exe");
     PutNew(priorApp,new byte[]{77,23,19});
     bool foreignInstallBlocked=false,foreignUninstallBlocked=false;
     try {InstallFiles(foreign,bundle);}catch(InvalidOperationException){foreignInstallBlocked=true;}
     try {RemoveOwned(foreign,()=>true,()=>{},false);}catch(InvalidOperationException){foreignUninstallBlocked=true;}
     Require(foreignInstallBlocked && foreignUninstallBlocked
        && Eq(Hash(Child(foreign,MarkerName)),Hash(foreignMarker)) && Eq(Hash(priorApp),Hash(new byte[]{77,23,19})),
        "An earlier installation was overwritten or its uninstall was accepted.");
     Require(OwnMarker(root), "Installed marker was not found.");
     Require(Eq(Hash(Child(root,ConfigName)),ReleaseInfo.ConfigHash)
      && Eq(Hash(Child(root,LicenseName)),ReleaseInfo.LicenseHash),"Auxiliary payload hash mismatch.");
     Require(RemoveExact(root,ConfigName,ReleaseInfo.ConfigHash)
      && RemoveExact(root,LicenseName,ReleaseInfo.LicenseHash),"Auxiliary owned-only removal failed.");
     InstallFiles(root,bundle);
     Require(Eq(Hash(Child(root,ConfigName)),ReleaseInfo.ConfigHash)
      && Eq(Hash(Child(root,LicenseName)),ReleaseInfo.LicenseHash),"Auxiliary repair failed.");
     string extra=Child(root,"user-options.keep");PutNew(extra,new byte[]{77,23});
     var first=Child(root,ReleaseInfo.AppName); string appSha=Hash(first);
     Require(RemoveExact(root,ReleaseInfo.AppName,ReleaseInfo.AppHash),"Failed to remove owned fixture executable.");
     Require(!File.Exists(first)&&Eq(appSha,ReleaseInfo.AppHash)&&File.Exists(extra),"Fixture removal modified unknown data or original content.");
     PutNew(first,new byte[]{66});bool blocked=false;
     try {InstallFiles(root,bundle);}catch(InvalidOperationException){blocked=true;}
     Require(blocked&&File.ReadAllBytes(first)[0]==66,"Unexpected overwrite in fixture.");
     Require(RemoveExact(root,ReleaseInfo.AppName,Hash(new byte[]{66})),"Cannot remove synthetic modified fixture.");
     InstallFiles(root,bundle);
     bool deregistered=false,partial=false;
     try {RemoveOwned(root,()=>{throw new IOException("Synthetic shortcut failure.");},()=>{deregistered=true;},false);}
     catch(InvalidOperationException){partial=true;}
     Require(partial&&OwnMarker(root)&&!deregistered&&File.Exists(extra)&&!File.Exists(first),
      "Uninstall retry ownership lost after shortcut failure.");
     string note=RemoveOwned(root,()=>false,()=>{deregistered=true;},false);
     Require(deregistered&&!OwnMarker(root)&&File.Exists(extra)&&File.Exists(Child(root,MaintenanceName))
       &&File.Exists(appearancePath)&&Eq(Hash(appearancePath),Hash(edited))&&L.Read(root)=="de"
       && note.Contains("Чужой ярлык оставлен")&&note.Contains("CoopHarbor-Maintenance.exe оставлен"),
      "Uninstall retry or maintenance/foreign shortcut preservation failed.");
     return 0;
    } catch {return 9;}
   }
#endif
   if(Array.Exists(args,x=>x=="--verify-bundle")) {
    try{VerifyBundle();VerifyPreviews();return 0;}catch{return 8;}
   }
#endif
#if MAINTENANCE
   uninstall=true;
#endif
   Application.EnableVisualStyles();
   Application.SetCompatibleTextRenderingDefault(false);
   string upgradeFrom=null;
#if !MAINTENANCE
   if(Array.Exists(args,x=>x=="--upgrade-from")){
    if(uninstall||args.Length!=2||args[0]!="--upgrade-from"||String.IsNullOrWhiteSpace(args[1])||args[1].Length>250||Array.Exists(args[1].ToCharArray(),Char.IsControl))return 2;
    upgradeFrom=args[1];
   }
#endif
   L.Use((upgradeFrom==null?null:L.Read(upgradeFrom))??L.Read(Path.GetDirectoryName(Application.ExecutablePath))??L.SystemCode());
   if(!uninstall)using(var chooser=new LanguageDialog(L.Current)){if(chooser.ShowDialog()!=DialogResult.OK)return 0;L.Use(chooser.SelectedCode);}
   Application.Run(new SetupForm(uninstall,upgradeFrom));
   return 0;
  }
#if !MAINTENANCE
  static Bitmap LoadPreview(string key) {
   string hash;
   Require(ReleaseInfo.PreviewHashes.TryGetValue(key,out hash),"Снимок интерфейса не найден: "+key);
   byte[] bytes=Resource("RockmenPreview."+key,hash,8*1024*1024);
   using(var stream=new MemoryStream(bytes))
   using(var image=Image.FromStream(stream,true,true)) {
    Require(image.RawFormat.Guid==ImageFormat.Png.Guid&&image.Width>=800&&image.Height>=450&&image.Width<=4096&&image.Height<=2160,"Неверный размер снимка: "+key);
    return new Bitmap(image);
   }
  }
  static void VerifyPreviews() {
   Require(ReleaseInfo.PreviewHashes.Count==24,"Не все снимки интерфейса включены в установщик.");
   foreach(string game in Appearance.Games) foreach(string theme in Appearance.Themes)
    foreach(string layout in Appearance.Layouts) using(var bmp=LoadPreview(new Appearance(theme,layout).PreviewKey(game))){}
  }
#endif

  sealed class AppearancePreview:PictureBox {
   internal string CurrentKey {get;private set;}
   internal AppearancePreview(){
    SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
    AccessibleName="Снимок настоящего интерфейса CoopHarbor";
    SizeMode=PictureBoxSizeMode.Zoom;BackColor=Color.FromArgb(224,228,229);
    Cursor=Cursors.Hand;BorderStyle=BorderStyle.FixedSingle;
    Click+=(sender,args)=>ShowFullSize();
   }
   internal void Select(Appearance a,string game){
#if !MAINTENANCE
    string key=a.PreviewKey(game);
    if(CurrentKey==key)return;
    Bitmap next=LoadPreview(key);Image previous=Image;
    Image=next;CurrentKey=key;if(previous!=null)previous.Dispose();
#else
    CurrentKey=a.PreviewKey(game);
#endif
   }
   void ShowFullSize(){
    if(Image==null)return;
    using(var form=new Form{Text=L.T("CoopHarbor — снимок интерфейса"),StartPosition=FormStartPosition.CenterParent,Size=new Size(Math.Min(Screen.PrimaryScreen.WorkingArea.Width-48,Image.Width+22),Math.Min(Screen.PrimaryScreen.WorkingArea.Height-48,Image.Height+44)),KeyPreview=true})
    using(var box=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Image=new Bitmap(Image),BackColor=Color.FromArgb(30,34,36)}){
     box.Click+=(sender,args)=>form.Close();form.KeyDown+=(sender,args)=>{if(args.KeyCode==Keys.Escape)form.Close();};
     form.Controls.Add(box);form.ShowDialog(this);var image=box.Image;box.Image=null;image.Dispose();
    }
   }
   protected override void Dispose(bool disposing){if(disposing&&Image!=null){var image=Image;Image=null;image.Dispose();}base.Dispose(disposing);}
  }

  sealed class SetupForm:Form {
   readonly Label status; readonly Button go, launch,browse;
   readonly CheckBox shortcut; readonly TextBox folder;
   readonly ComboBox gamePicker,themePicker,layoutPicker;
   readonly Label previewCaption;
   readonly AppearancePreview preview;
   readonly bool removing;
   string installedRoot=null;
   readonly string upgradeSource;
   CheckBox reuseOldData;
   TextBox handoffInfo;
#if RELEASE_QA
   bool headlessCapture;
   protected override bool ShowWithoutActivation {get{return headlessCapture;}}
   internal void PrepareHeadlessCapture(){
    headlessCapture=true;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
    Location=new Point(-16000,-16000);Show();Application.DoEvents();
   }
#endif
   public SetupForm(bool uninstall,string upgradeFrom=null) {
    upgradeSource=uninstall?null:upgradeFrom;
    removing=uninstall;
    Text=uninstall?L.T("Удаление CoopHarbor"):L.T("Установка CoopHarbor ")+ReleaseInfo.Version;L.ApplyDirection(this);
    StartPosition=FormStartPosition.CenterScreen;
    FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
    ClientSize=uninstall?new Size(560,310):new Size(1120,760);
    Font=new Font("Segoe UI",10f);
    BackColor=Color.FromArgb(242,239,231);
    ForeColor=Color.FromArgb(29,36,35);
    try {Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
    var title=new Label{Text=uninstall?"Удаление CoopHarbor":"CoopHarbor "+ReleaseInfo.Version,AutoSize=true,
     Font=new Font("Segoe UI Semibold",24f),Location=new Point(24,18)};
    Controls.Add(title);
    Controls.Add(new Label{Text=L.T("Разработчик: ")+ReleaseInfo.Publisher+" · MIT",AutoSize=true,Location=new Point(26,69)});
#if !MAINTENANCE
    if(!uninstall) {
     var licenseLink=new LinkLabel{Text="Лицензия MIT",AutoSize=true,Location=new Point(1004,28)};
     licenseLink.Click+=(s,e)=>{try{
      using(var dlg=new Form{Text=L.T("Лицензия MIT"),StartPosition=FormStartPosition.CenterParent,Size=new Size(650,520)}) {
       dlg.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=Utf8.GetString(Resource("RockmenPayload.License",ReleaseInfo.LicenseHash,65536))});
       dlg.ShowDialog(this);
      }
     }catch(Exception x){status.Text=L.Message(x.Message);}};
     Controls.Add(licenseLink);
    }
#endif
    var location=new Label{Text=uninstall?"Из папки:":"1. Папка установки приложения",Location=new Point(26,100),AutoSize=true,Font=new Font("Segoe UI",10f,FontStyle.Bold)};Controls.Add(location);
    string initial=SuggestedRoot();
#if MAINTENANCE
    initial=Path.GetDirectoryName(Application.ExecutablePath);
#endif
    folder=new TextBox{Text=initial,RightToLeft=RightToLeft.No,Location=new Point(26,123),Size=uninstall?new Size(388,26):new Size(952,26),ReadOnly=uninstall};
    Controls.Add(folder);
    browse=new Button{Text="Обзор…",Location=uninstall?new Point(426,121):new Point(990,121),Size=new Size(104,29),
     UseVisualStyleBackColor=true,Visible=!uninstall};Controls.Add(browse);
    browse.Click+=(s,e)=>{using(var dialog=new FolderBrowserDialog()){
     dialog.Description=L.T("Выберите каталог, внутри которого создать папку ")+InstallFolderName+".";
     if(Directory.Exists(folder.Text))dialog.SelectedPath=folder.Text;
     if(dialog.ShowDialog(this)==DialogResult.OK)
      folder.Text=Eq(Path.GetFileName(dialog.SelectedPath),InstallFolderName)?dialog.SelectedPath:Path.Combine(dialog.SelectedPath,InstallFolderName);
    }};
    shortcut=new CheckBox{Text="Добавить ярлык в меню «Пуск»",Checked=true,Visible=!uninstall,AutoSize=true,Location=new Point(26,155)};
    Controls.Add(shortcut);
    if(!uninstall){
     Controls.Add(new Label{Text="2. Как будет выглядеть приложение",Location=new Point(26,197),Font=new Font("Segoe UI Semibold",13f),AutoSize=true});
     themePicker=Picker("Цветовая тема",Appearance.ThemeLabels,26,252);
     layoutPicker=Picker("Как показывать игры",Appearance.LayoutLabels,26,320);
     Controls.Add(new Label{Location=new Point(26,367),Size=new Size(292,60),
      Text="Тему и вид можно менять после установки. Настройки существующей версии сохраняются.",ForeColor=Color.FromArgb(69,83,78)});
     gamePicker=Picker("Посмотреть оформление игры",Appearance.GameLabels,26,459);
     Controls.Add(new Label{Location=new Point(26,499),Size=new Size(292,65),
      Text="Выберите любую игру для просмотра. Это не меняет выбранные параметры установки и не запускает игру.",ForeColor=Color.FromArgb(69,83,78)});
     Controls.Add(new Label{Text="Настоящий интерфейс приложения",Location=new Point(344,182),Font=new Font("Segoe UI Semibold",12f),AutoSize=true});
     previewCaption=new Label{Location=new Point(344,209),Size=new Size(750,28),ForeColor=Color.FromArgb(69,83,78)};
     Controls.Add(previewCaption);
     preview=new AppearancePreview{Location=new Point(344,242),Size=new Size(750,416)};
     Controls.Add(preview);
     Controls.Add(new Label{Text="Нейтральное оформление; снимок увеличивается по клику. Данные сервера демонстрационные.",Location=new Point(344,670),Size=new Size(750,25),ForeColor=Color.FromArgb(69,83,78)});
     themePicker.SelectedIndexChanged+=(a,b)=>RefreshPreview();
     layoutPicker.SelectedIndexChanged+=(a,b)=>RefreshPreview();
     gamePicker.SelectedIndexChanged+=(a,b)=>RefreshPreview();
     themePicker.SelectedIndex=0;layoutPicker.SelectedIndex=1;gamePicker.SelectedIndex=0;
     RefreshPreview();
    }
    status=new Label{Text=uninstall?"Удаляются только файлы, добавленные Rockmen.": "Без прав администратора. Серверы и игры не скачиваются.",
     Location=uninstall?new Point(26,187):new Point(26,700),Size=uninstall?new Size(506,65):new Size(655,50)};
    Controls.Add(status);
    go=new Button{Text=uninstall?"Удалить":"Установить",Size=new Size(145,36),Location=uninstall?new Point(26,255):new Point(710,710),UseVisualStyleBackColor=true};
    go.Click+=OnInstallClick;Controls.Add(go);
    launch=new Button{Text="Открыть CoopHarbor",Size=new Size(245,36),Location=uninstall?new Point(177,255):new Point(710,710),Visible=false,UseVisualStyleBackColor=true};
    launch.Click+=(s,e)=>{try{if(installedRoot!=null)Process.Start(new ProcessStartInfo(Child(installedRoot,ReleaseInfo.AppName)){WorkingDirectory=installedRoot,UseShellExecute=true});}catch(Exception x){status.Text=L.Message(x.Message);}};Controls.Add(launch);
    var close=new Button{Text="Закрыть",Size=new Size(104,36),Location=uninstall?new Point(426,255):new Point(990,710),UseVisualStyleBackColor=true};
    close.Click+=(s,e)=>Close();Controls.Add(close);
#if !MAINTENANCE
    if(upgradeSource!=null){
     reuseOldData=new CheckBox{Text="Использовать данные старой версии",Checked=false,Location=new Point(26,568),Size=new Size(305,26)};
     handoffInfo=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Location=new Point(26,598),Size=new Size(305,98),WordWrap=true};
     Controls.Add(reuseOldData);Controls.Add(handoffInfo);
     reuseOldData.CheckedChanged+=(s,e)=>RefreshHandoffUI();
     folder.TextChanged+=(s,e)=>{if(reuseOldData.Checked)RefreshHandoffUI();};
     RefreshHandoffUI();
    }
#endif
    CancelButton=close;L.ApplyLabels(this);
   }
   ComboBox Picker(string label,string[] items,int x,int y){
    Controls.Add(new Label{Text=label,Location=new Point(x,y-20),AutoSize=true});
    var picker=new ComboBox{Location=new Point(x,y),Size=new Size(305,29),DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=label};
    picker.Items.AddRange(L.Many(items));Controls.Add(picker);return picker;
   }
   internal Appearance SelectedAppearance(){
    return new Appearance(Appearance.Themes[themePicker.SelectedIndex],Appearance.Layouts[layoutPicker.SelectedIndex]);
   }
   internal string CurrentPreviewKey{get{return preview.CurrentKey;}}
#if RELEASE_QA
   internal void QaSetFolder(string root){folder.Text=root;}
   internal void QaUseOldData(bool enabled){reuseOldData.Checked=enabled;RefreshHandoffUI();}
   internal bool QaReuseChecked{get{return reuseOldData.Checked;}}
   internal bool QaInstallEnabled{get{return go.Enabled;}} internal string QaInstallCaption{get{return go.Text;}}
#endif
   internal void SetPreview(int game,int theme,int layout){
    gamePicker.SelectedIndex=game;themePicker.SelectedIndex=theme;layoutPicker.SelectedIndex=layout;
    RefreshPreview();
   }
   void RefreshPreview(){
    if(preview==null||gamePicker.SelectedIndex<0||themePicker.SelectedIndex<0||layoutPicker.SelectedIndex<0)return;
    var selected=SelectedAppearance();
    previewCaption.Text=Appearance.GameLabels[gamePicker.SelectedIndex]+"  /  "+L.T(Appearance.ThemeLabels[themePicker.SelectedIndex])+"  /  "+L.T(Appearance.LayoutLabels[layoutPicker.SelectedIndex]);
    preview.Select(selected,Appearance.Games[gamePicker.SelectedIndex]);
   }
#if !MAINTENANCE
   void RefreshHandoffUI(){
    if(reuseOldData==null)return;
    if(!reuseOldData.Checked){
     go.Enabled=true;themePicker.Enabled=true;layoutPicker.Enabled=true;
     handoffInfo.Text=L.T("Старая версия: ")+upgradeSource+"\r\n"+L.T("Данные не подключаются автоматически.");
     return;
    }
    themePicker.Enabled=false;layoutPicker.Enabled=false;
    try{
     var plan=Rockmen.UpdateHandoff.Prepare(upgradeSource,InstallRoot(folder.Text),ReleaseInfo.Version);
     int th=Array.IndexOf(Appearance.Themes,plan.Theme),la=Array.IndexOf(Appearance.Layouts,plan.Layout);
     Require(th>=0&&la>=0,"Старые настройки оформления недопустимы.");
     themePicker.SelectedIndex=th;layoutPicker.SelectedIndex=la;
     handoffInfo.Text=L.T("Каталог данных: ")+(String.IsNullOrEmpty(plan.Root)?L.T("не указан в старых настройках"):plan.Root)+"\r\n"+L.T("Старая версия: ")+upgradeSource+"\r\n"+L.T("Миры не копируются и не удаляются. Оформление будет сохранено.");
     go.Enabled=true;
    } catch(Exception x){go.Enabled=false;handoffInfo.Text=L.T("Нельзя подключить старые данные: ")+L.Message(x.Message);}
   }
#endif
   void OnInstallClick(object s,EventArgs e) {
    go.Enabled=false;
    try {
#if MAINTENANCE
     status.Text=Uninstall(folder.Text);
#else
     Rockmen.UpdateHandoff.Plan handoff=null;
     if(!removing&&reuseOldData!=null&&reuseOldData.Checked){
      handoff=Rockmen.UpdateHandoff.Prepare(upgradeSource,InstallRoot(folder.Text),ReleaseInfo.Version);
      Require(Eq(handoff.Theme,SelectedAppearance().Theme)&&Eq(handoff.Layout,SelectedAppearance().Layout),"Старые настройки изменились. Снимите и снова установите флажок переноса.");
     }
     status.Text=removing?Uninstall(folder.Text):Install(folder.Text,shortcut.Checked,SelectedAppearance(),handoff);
     if(!removing){installedRoot=InstallRoot(folder.Text);launch.Visible=true;go.Visible=false;
      browse.Enabled=false;shortcut.Enabled=false;gamePicker.Enabled=false;themePicker.Enabled=false;layoutPicker.Enabled=false;if(reuseOldData!=null)reuseOldData.Enabled=false;}
     folder.ReadOnly=true;
#endif
    } catch(Exception x){status.Text=L.Message(x.Message);go.Enabled=true;}
   }
  }
 }
}