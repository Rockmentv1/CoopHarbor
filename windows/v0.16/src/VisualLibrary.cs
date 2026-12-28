using System;using System.IO;using System.Linq;using System.Drawing;using System.Drawing.Imaging;using System.Collections.Generic;
namespace Rockmen {
 // Read only a fixed game's local Steam library artwork. No credentials, uploads or downloads.
 internal static class VisualLibrary {
  internal static bool NeutralSmoke {get;set;}
  static readonly Lazy<string[]> roots=new Lazy<string[]>(()=>SteamCatalog.SteamRoots().Take(8).ToArray());
  public static string Initials(string k){return k=="asa"?"A":k=="7dtd"?"7":k=="pz"?"Z":"V";}
  static bool Normal(string p){try{if(String.IsNullOrEmpty(p)||!File.Exists(p)||p.StartsWith(@"\\"))return false;Safe.GuardExisting(p);long sz=new FileInfo(p).Length;return sz>=64&&sz<=12582912;}catch{return false;}}
  static Bitmap Decode(string p,bool icon){
   if(!Normal(p))return null;
   try{using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){if((icon&&f.Length>524288)||f.ReadByte()!=255||f.ReadByte()!=216)return null;f.Position=0;using(var src=Image.FromStream(f,true,true)){if(src.RawFormat.Guid!=ImageFormat.Jpeg.Guid||src.Width<16||src.Height<16||src.Width>4096||src.Height>2160)return null;if(icon&&(src.Width!=src.Height||src.Width>256))return null;if(!icon&&(src.Width<320||src.Height<100))return null;return new Bitmap(src);}}}catch{return null;}
  }
  public static Bitmap Read(string k,string role){
   if(NeutralSmoke)return null;
   if((k!="valheim"&&k!="pz"&&k!="7dtd"&&k!="asa")||(role!="icon"&&role!="scene"&&role!="hero"&&role!="panorama"))return null;
   bool icon=role=="icon";Bitmap pic=null;
   foreach(string s in roots.Value){
    try{
     if(!Path.IsPathRooted(s)||s.StartsWith(@"\\"))continue;
     string loc=Path.Combine(s,"appcache","librarycache",SteamCatalog.IDs(k)[0]);if(!Directory.Exists(loc))continue;Safe.GuardExisting(loc);
     if(icon){
      foreach(var f in Directory.EnumerateFiles(loc,"*.jpg",SearchOption.TopDirectoryOnly).Take(64)){string stem=Path.GetFileNameWithoutExtension(f);if(stem.Length==40&&stem.All(Uri.IsHexDigit)){pic=Decode(f,true);if(pic!=null)return pic;}}
     }else{
      pic=Decode(Path.Combine(loc,"library_hero.jpg"),false);if(pic!=null)return pic;
      foreach(var sub in Directory.EnumerateDirectories(loc).Take(32)){string leaf=Path.GetFileName(sub);if(leaf.Length!=40||!leaf.All(Uri.IsHexDigit))continue;
       pic=Decode(Path.Combine(sub,"library_hero.jpg"),false);if(pic!=null)return pic;}
     }
    }catch{}
   }
   return null;
  }
 }
}
