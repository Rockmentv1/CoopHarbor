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
    try{Rockmen.UpdateHandoff.Commit(handoff,root,appearance.Theme,appearance.Layout);}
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
      Require(defaults.Theme==(WindowsDark()?"Dark":"Light")&&defaults.Layout=="List","Wrong installer default appearance.");
      var rendered=new HashSet<string>();
      for(int game=0;game<Appearance.Games.Length;game++)for(int th=0;th<Appearance.Themes.Length;th++)
       for(int la=0;la<Appearance.Layouts.Length;la++) {
        previewForm.ShowPageForQA(1);previewForm.SetPreview(game,th,la);previewForm.Refresh();Application.DoEvents();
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
     foreach(bool darkTheme in new[]{false,true}){
      string suffix=darkTheme?"Dark":"Light";
      using(var l=new LanguageDialog("ru")){l.ClientSize=new Size(560,260);l.StartPosition=FormStartPosition.Manual;l.Location=new Point(-16000,-16000);l.ShowInTaskbar=false;ApplyInstallerTheme(l,darkTheme);l.Show();Application.DoEvents();using(var bmp=new Bitmap(l.Width,l.Height)){l.DrawToBitmap(bmp,new Rectangle(0,0,l.Width,l.Height));bmp.Save(Child(Path.Combine(root,"installer-previews"),"step1-"+suffix+".png"),ImageFormat.Png);}l.Close();}
      using(var f=new SetupForm(false,null,darkTheme)){f.PrepareHeadlessCapture();Require(f.SelectedAppearance().Theme==suffix,"system palette default mismatch");for(int pg=0;pg<3;pg++){f.ShowPageForQA(pg);using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Child(Path.Combine(root,"installer-previews"),"step"+(pg+2)+"-"+suffix+".png"),ImageFormat.Png);}}}
     }
     Require(L.InvalidRows==0&&L.Count>=100,"Invalid or incomplete localization catalog");
     foreach(string lang in L.Codes) {
      L.Use(lang);
      using(var l=new LanguageDialog(lang)){Require(l.SelectedCode==lang,"Language chooser wrong selection");}
      using(var localForm=new SetupForm(false)) {
       localForm.PrepareHeadlessCapture();
       Require(localForm.SelectedAppearance().Theme==(WindowsDark()?"Dark":"Light")&&localForm.SelectedAppearance().Layout=="List","Localized default appearance changed");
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
      updateForm.PrepareHeadlessCapture();updateForm.QaSetFolder(newApp);updateForm.ShowPageForQA(2);
      Require(!updateForm.QaReuseChecked&&updateForm.QaInstallEnabled,"Update handoff must be off by default.");
      updateForm.QaUseOldData(true);
      var chosen=updateForm.SelectedAppearance();
      Require(updateForm.QaInstallEnabled&&chosen.Theme==(WindowsDark()?"Dark":"Light")&&chosen.Layout=="List","Validated update handoff does not reflect retained appearance.");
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
    } catch(Exception e) {try{string failed=Path.GetFullPath(args[1]);if(Path.GetFileName(failed).StartsWith("rockmen-setup-fixture-",StringComparison.Ordinal)&&Directory.Exists(failed))File.WriteAllText(Path.Combine(failed,"QA-failure.txt"),e.GetType().Name+": "+e.Message,Utf8);}catch{}return 9;}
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
   if(!uninstall)using(var chooser=new LanguageDialog(L.Current)){chooser.Text="CoopHarbor · 1 / 4";chooser.ClientSize=new Size(560,260);ApplyInstallerTheme(chooser,WindowsDark());if(chooser.ShowDialog()!=DialogResult.OK)return 0;L.Use(chooser.SelectedCode);}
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

  static bool WindowsDark(){try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){return key!=null&&Convert.ToInt32(key.GetValue("AppsUseLightTheme",1))==0;}}catch{return false;}}
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
  static void ApplyInstallerTheme(Control c,bool dark){
   Color bg=dark?Color.FromArgb(22,31,45):Color.FromArgb(244,247,252),fg=dark?Color.FromArgb(237,242,250):Color.FromArgb(31,43,61),input=dark?Color.FromArgb(35,47,64):Color.White,accent=dark?Color.FromArgb(58,105,167):Color.FromArgb(41,88,158);
   c.BackColor=bg;c.ForeColor=fg;
   if(c is TextBox||c is ComboBox||c is PictureBox)c.BackColor=input;
   var combo=c as ComboBox;if(combo!=null){combo.DrawMode=DrawMode.OwnerDrawFixed;combo.ItemHeight=32;combo.DrawItem+=(sender,e)=>{if(e.Index<0)return;bool selected=(e.State&DrawItemState.Selected)!=0;Color fill=selected?accent:input;using(var brush=new SolidBrush(fill))e.Graphics.FillRectangle(brush,e.Bounds);TextRenderer.DrawText(e.Graphics,Convert.ToString(combo.Items[e.Index]),combo.Font,e.Bounds,selected?Color.White:fg,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis);};}
   var b=c as ButtonBase;if(b!=null){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=dark?Color.FromArgb(77,99,128):Color.FromArgb(181,194,214);b.FlatAppearance.MouseOverBackColor=dark?Color.FromArgb(52,70,94):Color.FromArgb(219,232,248);b.FlatAppearance.MouseDownBackColor=accent;b.FlatAppearance.CheckedBackColor=accent;if(c is Button){b.BackColor=accent;b.ForeColor=Color.White;}}
   var link=c as LinkLabel;if(link!=null){link.LinkColor=dark?Color.FromArgb(125,179,255):Color.FromArgb(30,75,150);link.ActiveLinkColor=link.LinkColor;}
   foreach(Control child in c.Controls)ApplyInstallerTheme(child,dark);
   var f=c as Form;if(f!=null){Action color=()=>{try{int val=dark?1:0;DwmSetWindowAttribute(f.Handle,20,ref val,4);}catch{}};if(f.IsHandleCreated)color();else f.HandleCreated+=(a,b2)=>color();}
  }
  static string FindPriorInstall(){
   try{using(var all=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall")){if(all==null)return null;string best=null;Version bestV=new Version(0,0),target=Rockmen.UpdateHandoff.VersionOf(ReleaseInfo.Version);foreach(string k in all.GetSubKeyNames()){
    if(!k.StartsWith("CoopHarbor.Offline.",StringComparison.Ordinal)||k==ProductId)continue;
    try{using(var entry=all.OpenSubKey(k)){if(entry==null||!Eq(entry.GetValue("Publisher") as string,ReleaseInfo.Publisher))continue;string path=entry.GetValue("InstallLocation") as string,ver=entry.GetValue("DisplayVersion") as string;Version v=Rockmen.UpdateHandoff.VersionOf(ver);if(v>=target||v<=bestV||String.IsNullOrEmpty(path))continue;Rockmen.UpdateHandoff.UpgradeArguments(path,ver);best=path;bestV=v;}}catch{}
   }return best;}}catch{return null;}
  }
  sealed class SetupForm:Form {
   readonly Label status; readonly Button go, launch,browse;
   readonly CheckBox shortcut; readonly TextBox folder;
   readonly ComboBox gamePicker,themePicker,layoutPicker;
   readonly Label previewCaption;
   readonly AppearancePreview preview;
   readonly bool removing;
   string installedRoot=null;
   string upgradeSource;
   Panel[] pages; Label stepTitle; Button next,back; int step; readonly bool dark;
   RadioButton reuseOldData,declineOldData;
   TextBox handoffInfo;
#if RELEASE_QA
   bool headlessCapture;
   protected override bool ShowWithoutActivation {get{return headlessCapture;}}
   internal void PrepareHeadlessCapture(){
    headlessCapture=true;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
    Location=new Point(-16000,-16000);Show();Application.DoEvents();
   }
#endif
   public SetupForm(bool uninstall,string upgradeFrom=null,bool? previewDark=null) {
    dark=previewDark??WindowsDark();removing=uninstall;upgradeSource=uninstall?null:(upgradeFrom??FindPriorInstall());
    Text=uninstall?L.T("Удаление CoopHarbor"):L.T("Установка CoopHarbor ")+ReleaseInfo.Version;L.ApplyDirection(this);
    StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
    ClientSize=uninstall?new Size(600,335):new Size(1120,760);Font=new Font("Segoe UI",12f);
    try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
    Controls.Add(new Label{Text=uninstall?"Удаление CoopHarbor":"CoopHarbor "+ReleaseInfo.Version,AutoSize=true,Location=new Point(28,16),Font=new Font("Segoe UI Semibold",25f)});
    Controls.Add(new Label{Text=L.T("Разработчик: ")+ReleaseInfo.Publisher+" · MIT",AutoSize=true,Location=new Point(31,68),Font=new Font("Segoe UI",11f)});
    status=new Label{Location=uninstall?new Point(30,204):new Point(29,685),Size=uninstall?new Size(540,54):new Size(510,55),Text=uninstall?"Удаляются только файлы, добавленные Rockmen.":"Без прав администратора. Серверы и игры не скачиваются.",Font=new Font("Segoe UI",10f)};Controls.Add(status);
    go=new Button{Text=uninstall?"Удалить":"Установить",Location=uninstall?new Point(30,270):new Point(835,684),Size=new Size(240,55),Font=new Font("Segoe UI Semibold",15f)};go.Click+=OnInstallClick;Controls.Add(go);
    launch=new Button{Text="Открыть CoopHarbor",Location=new Point(770,684),Size=new Size(305,55),Visible=false,Font=new Font("Segoe UI Semibold",15f)};launch.Click+=(s,e)=>{try{if(installedRoot!=null)Process.Start(new ProcessStartInfo(Child(installedRoot,ReleaseInfo.AppName)){WorkingDirectory=installedRoot,UseShellExecute=true});}catch(Exception x){status.Text=L.Message(x.Message);}};Controls.Add(launch);
    var close=new Button{Text="Закрыть",Location=uninstall?new Point(423,270):new Point(550,684),Size=new Size(126,55)};close.Click+=(s,e)=>Close();Controls.Add(close);CancelButton=close;
    string initial=SuggestedRoot();
#if MAINTENANCE
    initial=Path.GetDirectoryName(Application.ExecutablePath);
#endif
    folder=new TextBox{Text=initial,ReadOnly=uninstall,RightToLeft=RightToLeft.No,Location=uninstall?new Point(30,133):new Point(0,106),Size=uninstall?new Size(515,32):new Size(860,40),Font=new Font("Segoe UI",15f)};
    browse=new Button{Text="Обзор…",Location=new Point(875,100),Size=new Size(172,49),Visible=!uninstall};browse.Click+=(s,e)=>{using(var d=new FolderBrowserDialog()){d.Description=L.T("Выберите каталог, внутри которого создать папку ")+InstallFolderName+".";if(Directory.Exists(folder.Text))d.SelectedPath=folder.Text;if(d.ShowDialog(this)==DialogResult.OK)folder.Text=Eq(Path.GetFileName(d.SelectedPath),InstallFolderName)?d.SelectedPath:Path.Combine(d.SelectedPath,InstallFolderName);}};
    shortcut=new CheckBox{Text="Добавить ярлык в меню «Пуск»",Checked=true,AutoSize=true,Location=new Point(0,175),Visible=!uninstall};
    if(uninstall){Controls.Add(new Label{Text="Из папки:",Location=new Point(30,101),AutoSize=true});Controls.Add(folder);ApplyInstallerTheme(this,dark);L.ApplyLabels(this);return;}
#if !MAINTENANCE
    var license=new LinkLabel{Text="Лицензия MIT",Location=new Point(925,35),Size=new Size(160,34)};license.Click+=(s,e)=>{try{using(var dlg=new Form{Text=L.T("Лицензия MIT"),StartPosition=FormStartPosition.CenterParent,Size=new Size(650,520)}){dlg.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=Utf8.GetString(Resource("RockmenPayload.License",ReleaseInfo.LicenseHash,65536))});ApplyInstallerTheme(dlg,dark);dlg.ShowDialog(this);}}catch(Exception x){status.Text=L.Message(x.Message);}};Controls.Add(license);
#endif
    stepTitle=new Label{Location=new Point(30,103),Size=new Size(1060,46),Font=new Font("Segoe UI Semibold",22f)};Controls.Add(stepTitle);
    pages=new Panel[3];for(int i=0;i<pages.Length;i++){pages[i]=new Panel{Location=new Point(30,161),Size=new Size(1060,504),Visible=false};Controls.Add(pages[i]);}

    pages[0].Controls.Add(new Label{Text="Без прав администратора. Серверы и игры не скачиваются.",Location=new Point(0,9),Size=new Size(1020,55)});pages[0].Controls.Add(folder);pages[0].Controls.Add(browse);pages[0].Controls.Add(shortcut);

    themePicker=Picker(pages[1],"Цветовая тема",Appearance.ThemeLabels,0,81);layoutPicker=Picker(pages[1],"Как показывать игры",Appearance.LayoutLabels,0,166);gamePicker=Picker(pages[1],"Посмотреть оформление игры",Appearance.GameLabels,0,251);
    pages[1].Controls.Add(new Label{Text="Тему и вид можно менять после установки.",Location=new Point(0,300),Size=new Size(290,85)});
    previewCaption=new Label{Location=new Point(316,42),Size=new Size(742,29),Font=new Font("Segoe UI Semibold",12f)};pages[1].Controls.Add(previewCaption);
    preview=new AppearancePreview{Location=new Point(316,77),Size=new Size(742,418)};pages[1].Controls.Add(preview);
    themePicker.SelectedIndexChanged+=(a,b)=>RefreshPreview();layoutPicker.SelectedIndexChanged+=(a,b)=>RefreshPreview();gamePicker.SelectedIndexChanged+=(a,b)=>RefreshPreview();themePicker.SelectedIndex=dark?1:0;layoutPicker.SelectedIndex=1;gamePicker.SelectedIndex=0;RefreshPreview();

    pages[2].Controls.Add(new Label{Text="Миры не копируются и не удаляются.",Location=new Point(0,10),Size=new Size(1030,48)});
    reuseOldData=new RadioButton{Appearance=System.Windows.Forms.Appearance.Button,Text=L.T("Да, использовать данные"),TextAlign=ContentAlignment.MiddleCenter,Location=new Point(0,120),Size=new Size(510,125),Font=new Font("Segoe UI Semibold",22f),Enabled=upgradeSource!=null};
    declineOldData=new RadioButton{Appearance=System.Windows.Forms.Appearance.Button,Text=L.T("Нет, новая установка"),TextAlign=ContentAlignment.MiddleCenter,Location=new Point(540,120),Size=new Size(510,125),Font=new Font("Segoe UI Semibold",22f),Checked=true};pages[2].Controls.Add(reuseOldData);pages[2].Controls.Add(declineOldData);
    handoffInfo=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,Location=new Point(0,270),Size=new Size(1050,200),Font=new Font("Segoe UI",13f)};pages[2].Controls.Add(handoffInfo);
    reuseOldData.CheckedChanged+=(s,e)=>RefreshHandoffUI();declineOldData.CheckedChanged+=(s,e)=>RefreshHandoffUI();folder.TextChanged+=(s,e)=>RefreshHandoffUI();
    back=new Button{Text="Назад",Location=new Point(682,684),Size=new Size(144,55),Font=new Font("Segoe UI Semibold",14f)};back.Click+=(s,e)=>ShowPage(step-1);Controls.Add(back);
    next=new Button{Text="Далее",Location=new Point(835,684),Size=new Size(240,55),Font=new Font("Segoe UI Semibold",15f)};next.Click+=(s,e)=>{try{if(step==0){string root=InstallRoot(folder.Text);Require(!Directory.Exists(root)||Directory.GetFileSystemEntries(root).Length==0||OwnMarker(root),"Папка установки занята другой версией или файлами. Ничего не перезаписано.");}ShowPage(step+1);}catch(Exception x){status.Text=L.Message(x.Message);}};Controls.Add(next);
#if !MAINTENANCE
    if(upgradeSource==null){var find=new Button{Text="Выбрать старую версию…",Location=new Point(0,474),Size=new Size(350,30)};find.Click+=(s,e)=>{using(var d=new FolderBrowserDialog()){if(d.ShowDialog(this)!=DialogResult.OK)return;try{var v=Rockmen.UpdateHandoff.Prepare(d.SelectedPath,InstallRoot(folder.Text),ReleaseInfo.Version);upgradeSource=d.SelectedPath;reuseOldData.Enabled=true;reuseOldData.Checked=true;RefreshHandoffUI();}catch(Exception x){handoffInfo.Text=L.Message(x.Message);}}};pages[2].Controls.Add(find);}
#endif
    L.ApplyLabels(this);ApplyInstallerTheme(this,dark);ShowPage(0);RefreshHandoffUI();
   }
   void ShowPage(int p){if(pages==null||p<0||p>=pages.Length||installedRoot!=null)return;step=p;for(int i=0;i<pages.Length;i++)pages[i].Visible=i==p;string[] captions={"Папка установки приложения","Как будет выглядеть приложение","Использовать данные старой версии"};stepTitle.Text=(p+2)+" / 4  ·  "+L.T(captions[p]);next.Visible=p<2;back.Visible=p>0;go.Visible=p==2;status.Text=L.T("Без прав администратора. Серверы и игры не скачиваются.");if(p==2)RefreshHandoffUI();}
   ComboBox Picker(Panel page,string label,string[] items,int x,int y){page.Controls.Add(new Label{Text=label,Location=new Point(x,y-31),AutoSize=true,Font=new Font("Segoe UI Semibold",13f)});var picker=new ComboBox{Location=new Point(x,y),Size=new Size(295,36),DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=label,Font=new Font("Segoe UI",14f)};picker.Items.AddRange(L.Many(items));page.Controls.Add(picker);return picker;}
   internal Appearance SelectedAppearance(){
    return new Appearance(Appearance.Themes[themePicker.SelectedIndex],Appearance.Layouts[layoutPicker.SelectedIndex]);
   }
   internal string CurrentPreviewKey{get{return preview.CurrentKey;}}
#if RELEASE_QA
   internal void ShowPageForQA(int page){ShowPage(page);Application.DoEvents();}
   internal void QaSetFolder(string root){folder.Text=root;}
   internal void QaUseOldData(bool enabled){if(enabled)reuseOldData.Checked=true;else declineOldData.Checked=true;RefreshHandoffUI();}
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

   void RefreshHandoffUI(){
    if(reuseOldData==null||handoffInfo==null)return;
    if(!reuseOldData.Checked){go.Enabled=true;handoffInfo.Text=upgradeSource==null?L.T("Старая версия не найдена. Можно выбрать её папку вручную."):L.T("Старая версия: ")+upgradeSource+"\r\n"+L.T("Данные не подключаются автоматически.");return;}
    try{var plan=Rockmen.UpdateHandoff.Prepare(upgradeSource,InstallRoot(folder.Text),ReleaseInfo.Version);handoffInfo.Text=L.T("Каталог данных: ")+(String.IsNullOrEmpty(plan.Root)?L.T("не указан в старых настройках"):plan.Root)+"\r\n"+L.T("Старая версия: ")+upgradeSource+"\r\n"+L.T("Миры не копируются и не удаляются.");go.Enabled=true;}catch(Exception x){go.Enabled=false;handoffInfo.Text=L.T("Нельзя подключить старые данные: ")+L.Message(x.Message);}
   }

   void OnInstallClick(object s,EventArgs e) {
    go.Enabled=false;
    try {
#if MAINTENANCE
     status.Text=Uninstall(folder.Text);
#else
     Rockmen.UpdateHandoff.Plan handoff=null;
     if(!removing&&reuseOldData!=null&&reuseOldData.Checked){
      handoff=Rockmen.UpdateHandoff.Prepare(upgradeSource,InstallRoot(folder.Text),ReleaseInfo.Version);

     }
     status.Text=removing?Uninstall(folder.Text):Install(folder.Text,shortcut.Checked,SelectedAppearance(),handoff);
     if(!removing){installedRoot=InstallRoot(folder.Text);launch.Visible=true;go.Visible=false;
      browse.Enabled=false;shortcut.Enabled=false;gamePicker.Enabled=false;themePicker.Enabled=false;layoutPicker.Enabled=false;if(reuseOldData!=null)reuseOldData.Enabled=false;if(declineOldData!=null)declineOldData.Enabled=false;if(back!=null)back.Enabled=false;}
     folder.ReadOnly=true;
#endif
    } catch(Exception x){status.Text=L.Message(x.Message);go.Enabled=true;}
   }
  }
 }
}