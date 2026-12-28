using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace Rockmen {
// Read metadata only; never load the game's Java classes or launch the server.
public static class PzVersion {
 public static Version Parse(string v){Version n;if(!Regex.IsMatch(v??"",@"^(41|42)(?:\.[0-9]{1,3}){0,2}$")||!Version.TryParse(v.Contains(".")?v:v+".0",out n))throw new InvalidOperationException("Неизвестная версия PZ. Нужна точная версия B41/B42.");return new Version(n.Major,n.Minor,Math.Max(0,n.Build));}
 static int U2(BinaryReader b){return b.ReadByte()*256+b.ReadByte();}
 static uint U4(BinaryReader b){return (uint)(U2(b)*65536L+U2(b));}
 static void Skip(BinaryReader b,long n){if(n<0||b.BaseStream.Position+n>b.BaseStream.Length)throw new InvalidDataException("Повреждён заголовок класса.");b.BaseStream.Position+=n;}
 sealed class CP {public int Tag,A,B,N;public string S;}
 static string Name(CP[] cp,int i){return i>0&&i<cp.Length&&cp[i]!=null?cp[i].S:null;}
 static bool Ref(CP[] cp,int p,string klass,string name,string sig,int tag){if(p<=0||p>=cp.Length||cp[p]==null||cp[p].Tag!=tag)return false;var e=cp[p];var c=cp[e.A];var t=cp[e.B];return c.Tag==7&&t.Tag==12&&Name(cp,c.A)==klass&&Name(cp,t.A)==name&&Name(cp,t.B)==sig;}
 static int Operand(byte[] a,ref int p){int k=a[p++];if(k>=2&&k<=8)return k-3;if(k==16)return (sbyte)a[p++];if(k==17){int v=(short)(a[p]*256+a[p+1]);p+=2;return v;}throw new InvalidDataException();}
 static int Idx(byte[] a,ref int p){int v=a[p]*256+a[p+1];p+=2;return v;}
 static string ScanCode(CP[] cp,byte[] a){
  // Locate the literal 3-integer GameVersion constructor followed by assignment to gameVersion.
  for(int at=0;at<Math.Min(a.Length-16,180);at++){try{
   int p=at;if(a[p++]!=0xbb)continue;int cls=Idx(a,ref p);if(cp[cls].Tag!=7||Name(cp,cp[cls].A)!="zombie/core/GameVersion"||a[p++]!=0x59)continue;
   int x=Operand(a,ref p),y=Operand(a,ref p),z=Operand(a,ref p);int op=a[p++];if(op==0x12)p++;else if(op==0x13)p+=2;else continue;
   if(a[p++]!=0xb7||!Ref(cp,Idx(a,ref p),"zombie/core/GameVersion","<init>","(IIILjava/lang/String;)V",10)||a[p++]!=0xb3||!Ref(cp,Idx(a,ref p),"zombie/core/Core","gameVersion","Lzombie/core/GameVersion;",9))continue;
   if((x==41||x==42)&&y>=0&&y<1000&&z>=0&&z<1000)return x+"."+y+"."+z;
  }catch(Exception e){if(e is OutOfMemoryException)throw;}}return "";
 }
 public static string FromClass(Stream stream){try{
  using(var b=new BinaryReader(stream,Encoding.UTF8,true)){
   if(U4(b)!=0xCAFEBABE)return "";U2(b);U2(b);int count=U2(b);var cp=new CP[count];for(int j=1;j<count;j++){
    var c=new CP();cp[j]=c;c.Tag=b.ReadByte();switch(c.Tag){case 1:var bytes=b.ReadBytes(U2(b));c.S=Encoding.UTF8.GetString(bytes);break;case 3:case 4:c.N=(int)U4(b);break;case 5:case 6:Skip(b,8);j++;break;case 7:case 8:case 16:case 19:case 20:c.A=U2(b);break;case 9:case 10:case 11:case 12:case 17:case 18:c.A=U2(b);c.B=U2(b);break;case 15:Skip(b,3);break;default:return "";}
   }Skip(b,6);Skip(b,U2(b)*2);int fields=U2(b);for(int j=0;j<fields;j++){Skip(b,6);int ac=U2(b);for(int k=0;k<ac;k++){U2(b);Skip(b,U4(b));}}
   int methods=U2(b);for(int j=0;j<methods;j++){U2(b);string n=Name(cp,U2(b));U2(b);int ac=U2(b);for(int k=0;k<ac;k++){string an=Name(cp,U2(b));long len=U4(b),end=b.BaseStream.Position+len;if(n=="<clinit>"&&an=="Code"){Skip(b,4);uint code=U4(b);if(code>1000000||code>len)return "";return ScanCode(cp,b.ReadBytes((int)code));}Skip(b,end-b.BaseStream.Position);}}
  }}catch(Exception e){if(e is OutOfMemoryException)throw;}return "";
 }
 public static string Detect(string root){
  try{
   foreach(string relative in new[]{@"zombie\core\Core.class",@"java\zombie\core\Core.class"}){string p=Safe.Sub(root,relative);if(File.Exists(p)&&new FileInfo(p).Length<2000000)using(var f=File.OpenRead(p))return FromClass(f);}
   foreach(string relative in new[]{"projectzomboid.jar",@"java\projectzomboid.jar"}){string p=Safe.Sub(root,relative);if(!File.Exists(p))continue;using(var z=ZipFile.OpenRead(p)){var e=z.GetEntry("zombie/core/Core.class");if(e==null||e.Length>2000000)continue;using(var s=e.Open())using(var m=new MemoryStream()){s.CopyTo(m);m.Position=0;return FromClass(m);}}}
  }catch(Exception e){if(e is OutOfMemoryException)throw;}return "";
 }
 public static string Require(Instance i){string v=Detect(i.Install);if(v=="")throw new InvalidOperationException("Точная версия выделенного сервера ещё не определена. Сначала установите сервер; ветка клиента не используется вместо сервера.");return v;}
}
}
