using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace Rockmen {
public static class QaBoundary {
 const string Marker="ROCKMEN-QA-V07";
 public static bool IsQaRoot(string p){try{return File.Exists(Safe.Sub(p,"rockmen-qa.marker"))&&File.ReadAllText(Safe.Sub(p,"rockmen-qa.marker"))==Marker;}catch{return false;}}
 public static string Validate(string root){root=Safe.DataRoot(root);if(!String.Equals(Path.GetFileName(root),"RockmenQA-v07",StringComparison.OrdinalIgnoreCase)||!IsQaRoot(root)||!File.Exists(Engine.DataRootOwner(root))||File.ReadAllText(Engine.DataRootOwner(root))!="ROCKMEN-ROOT-V5")throw new InvalidOperationException("Нужен отдельный каталог RockmenQA-v07 с проверенными двумя маркерами. Не выбирайте действующие игровые данные.");
  var issues=new List<string>();var instances=Engine.List(root,issues);if(issues.Count!=0)throw new IOException("Обнаружен неподтверждённый тестовый профиль.");foreach(var i in instances)CheckProfile(i);
  return root;
 }
 public static void CheckProfile(Instance i){if(i.Legacy||!i.Settings.Id.StartsWith("qa-",StringComparison.OrdinalIgnoreCase)||!String.IsNullOrEmpty(i.Settings.IndependentBackupRoot)||i.Settings.ClientExportEnabled)throw new InvalidOperationException("В изолированном тесте допускаются только qa- экземпляры, без клиентского экспорта и внешней копии.");}
}
}