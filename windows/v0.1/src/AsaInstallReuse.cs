using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
namespace Rockmen {
public static class AsaInstallReuse {
 static string Relative(string root,string p){return p.Substring(root.TrimEnd('\\').Length+1);}
 static bool IsSaved(string rel){return rel.Equals(@"ShooterGame\Saved",StringComparison.OrdinalIgnoreCase)||rel.StartsWith(@"ShooterGame\Saved\",StringComparison.OrdinalIgnoreCase);}
 static HashSet<string> StockModFiles(string install){var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);string manifest=Safe.Sub(install,"Manifest_NonUFSFiles_Win64.txt");if(!File.Exists(manifest))return set;if(new FileInfo(manifest).Length>2*1024*1024)throw new IOException("Слишком большой штатный список NonUFS.");foreach(string line in File.ReadLines(manifest)){string rel=line.Split('\t')[0].Replace('/','\\');if(!rel.StartsWith(@"Engine\",StringComparison.OrdinalIgnoreCase)&&!rel.StartsWith(@"ShooterGame\",StringComparison.OrdinalIgnoreCase))continue;if(!rel.Split('\\').Any(x=>x.Equals("Mods",StringComparison.OrdinalIgnoreCase)||x.Equals("ModsUserData",StringComparison.OrdinalIgnoreCase)))continue;Safe.Sub(install,rel);set.Add(rel);}return set;}
 static bool Include(string rel,HashSet<string> stock){if(IsSaved(rel))return false;if(rel.StartsWith(@"steamapps\",StringComparison.OrdinalIgnoreCase))return rel.Equals(@"steamapps\appmanifest_2430930.acf",StringComparison.OrdinalIgnoreCase);if(rel.Split('\\').Any(x=>x.Equals("Mods",StringComparison.OrdinalIgnoreCase)||x.Equals("ModsUserData",StringComparison.OrdinalIgnoreCase)))return stock.Contains(rel);return true;}
 static void Eligible(Instance a,Instance b){
  if(a.Settings.GameKey!="asa"||b.Settings.GameKey!="asa"||String.Equals(a.Root,b.Root,StringComparison.OrdinalIgnoreCase)||Engine.OwnerRoot(a)!=Engine.OwnerRoot(b))throw new InvalidOperationException("Нужны два управляемых экземпляра ASA в одном каталоге.");
  a.EnsureIdle();b.EnsureIdle();
  if(a.Run!=null||!a.Installed||a.Operation==null||!(a.Operation.Detail??"").StartsWith("SteamCMD подтвердил AppID 2430930",StringComparison.Ordinal))throw new InvalidOperationException("Подходит только свежая установка SteamCMD этого менеджера, которую ещё не запускали.");
  if(Directory.Exists(a.GameDataRoot)&&Safe.Tree(a.GameDataRoot).Any())throw new InvalidOperationException("В исходнике уже есть данные игры. Выберите чистую установку, ничего не копируем из действующих миров.");
  if(b.Run!=null||b.Installed||Directory.EnumerateFileSystemEntries(b.Install).Any())throw new InvalidOperationException("Назначение должно быть новым пустым сервером. Не перезаписываем недокачанные или существующие файлы.");
  if(Adoption.ProcessMayUse(a.Install,a.Settings.Game)||Adoption.ProcessMayUse(b.Install,b.Settings.Game))throw new InvalidOperationException("В этих папках возможно работает игра.");
 }
 public static List<Instance> Candidates(Instance target,IEnumerable<Instance> all){var list=new List<Instance>();foreach(var i in all.Where(p=>p.Settings.GameKey=="asa"&&p.Root!=target.Root&&p.Run==null&&p.Operation!=null&&(p.Operation.Detail??"").StartsWith("SteamCMD подтвердил AppID 2430930",StringComparison.Ordinal)&&p.Installed)){try{if(Engine.OwnerRoot(i)==Engine.OwnerRoot(target))list.Add(i);}catch{}}return list;}
 public static void Copy(Instance source,Instance target,Action<string> log,Action<SteamProgress> progress){
  var sorted=new[]{source,target}.OrderBy(x=>x.Root,StringComparer.OrdinalIgnoreCase).ToArray();using(var p=RuntimeBridge.Acquire(sorted[0]))using(var q=RuntimeBridge.Acquire(sorted[1])){
  var a=new Instance(source.Root);var b=new Instance(target.Root);Eligible(a,b);string cfg=Safe.Hash(a.Config),dstCfg=Safe.Hash(b.Config);string path=Safe.Sub(a.Install,@"steamapps\appmanifest_2430930.acf");string manifest=Safe.Hash(path);
  var stockMods=StockModFiles(a.Install);var entries=Safe.Tree(a.Install).Select(x=>new FileInfo(x)).Where(x=>Include(Relative(a.Install,x.FullName),stockMods)).OrderBy(x=>x.FullName,StringComparer.OrdinalIgnoreCase).ToList();
  long total=0;foreach(var f in entries)checked{total+=f.Length;}Safe.Space(b.Root,checked(total+10L*1073741824L));string stage=Safe.Sub(b.Root,"seed-"+Guid.NewGuid().ToString("N").Substring(0,12));foreach(var entry in entries){string rel=Relative(a.Install,entry.FullName);Safe.PlanPath(stage,rel);Safe.PlanPath(b.Install,rel);}Directory.CreateDirectory(stage);
  long bytes=0,last=0;var receipts=new List<EntryHash>();var sw=Stopwatch.StartNew();foreach(var f in entries){string dest=Safe.Sub(stage,Relative(a.Install,f.FullName));Directory.CreateDirectory(Path.GetDirectoryName(dest));var copy=VerifiedFiles.Copy(f.FullName,dest);copy.Path=Relative(a.Install,f.FullName).Replace('\\','/');receipts.Add(copy);checked{bytes+=copy.Length;}if(progress!=null&&(bytes-last>=128*1024*1024||bytes==total)){last=bytes;double rate=bytes/Math.Max(1,sw.Elapsed.TotalSeconds);progress(new SteamProgress{Kind="local-copy",Phase="Копирование и проверка локальных файлов",Current=bytes,Total=total,Fraction=(double)bytes/Math.Max(1,total),Rate=rate,Eta=(total-bytes)/rate,Raw="Ничего не скачивается из сети"});}}
  Eligible(a,b);if(Safe.Hash(a.Config)!=cfg||Safe.Hash(b.Config)!=dstCfg||Safe.Hash(path)!=manifest)throw new IOException("Исходник или профиль изменился. Частичная копия сохранена отдельно; назначения не меняли.");
  var receipt=SteamReceipt.Check(stage,b.Settings.Game);if(!receipt.Complete||receipt.Build!=SteamReceipt.Check(a.Install,a.Settings.Game).Build)throw new IOException("Копия не подтвердила ту же установку Steam. Не запускаем.");
  string old=Safe.Sub(b.Root,"empty-"+Guid.NewGuid().ToString("N").Substring(0,12));Directory.Move(b.Install,old);Directory.Move(stage,b.Install);Safe.Write(Safe.Sub(b.Root,"seed-hashes-"+Guid.NewGuid().ToString("N").Substring(0,12)+".xml"),receipts);Engine.SaveOp(b,new InstallState(),"Installed","Локальная проверенная копия чистой установки SteamCMD · "+receipt.Detail);
  log("Скопировано "+entries.Count+" файлов, "+Safe.Size(total)+". Сохранения, настройки профиля, пользовательский список модов и пароли не переносились. Повторной загрузки не было. Версию клиента проверьте отдельно.");
  }
 }
 public static string Tests(string root){
  string home=Safe.Sub(root,"seed-"+Guid.NewGuid().ToString("N").Substring(0,8));string dir=Safe.Sub(home,"instances");Directory.CreateDirectory(dir);File.WriteAllText(Engine.DataRootOwner(home),"ROCKMEN-ROOT-V5");
  var a=FeatureSmoke.Fixture(dir,"asa","source");var b=FeatureSmoke.Fixture(dir,"asa","target"); // clear only the exact synthetic files created here
  // The target fixture tree is moved aside unchanged to a separate synthetic folder.
  string empty=Safe.Sub(b.Root,"empty-test-server");Directory.Move(b.Install,empty);Directory.CreateDirectory(b.Install);Safe.Write(b.OperationPath,new InstallState{Phase="Failed"});
  Safe.Write(a.OperationPath,new InstallState{Phase="Installed",Detail="SteamCMD подтвердил AppID 2430930 · fixture"});
  string sourceCfg=Safe.Hash(a.Config),targetCfg=Safe.Hash(b.Config);string unsafeMod=Safe.Sub(a.Install,@"Mods\MustNotCopy.dat"),stockMod=Safe.Sub(a.Install,@"ShooterGame\Mods\Packaged.dat");Directory.CreateDirectory(Path.GetDirectoryName(unsafeMod));Directory.CreateDirectory(Path.GetDirectoryName(stockMod));File.WriteAllText(unsafeMod,"synthetic user content");File.WriteAllText(stockMod,"synthetic stock content");File.WriteAllText(Safe.Sub(a.Install,"Manifest_NonUFSFiles_Win64.txt"),"ShooterGame/Mods/Packaged.dat\t2026-01-01T00:00:00Z\r\n");
  Copy(a,b,x=>{},null);if(!new Instance(b.Root).Installed||Safe.Hash(a.Config)!=sourceCfg||Safe.Hash(b.Config)!=targetCfg||File.Exists(Safe.Sub(b.Install,"instance.xml"))||File.Exists(Safe.Sub(b.Install,@"Mods\MustNotCopy.dat"))||!File.Exists(Safe.Sub(b.Install,@"ShooterGame\Mods\Packaged.dat")))throw new Exception("local seed persistence");
  bool refused=false;try{Copy(a,b,x=>{},null);}catch(InvalidOperationException){refused=true;}if(!refused)throw new Exception("overwrite accepted");
  return "PASS: clean local verified copy, no profile/settings changes, nonempty target refused, no network.";
 }
}
}