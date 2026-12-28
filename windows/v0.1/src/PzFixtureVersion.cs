using System;
using System.IO;
using System.Text;
namespace Rockmen {
// Minimal synthetic class metadata only, generated for tests; it is not a game class and never executed.
internal static class PzFixtureVersion{
 public static void Install41(string root){string p=Safe.Sub(root,@"zombie\core\Core.class");Directory.CreateDirectory(Path.GetDirectoryName(p));using(var m=new MemoryStream()){
 Action<int> u2=x=>{m.WriteByte((byte)(x>>8));m.WriteByte((byte)x);};
 Action<uint> u4=x=>{u2((int)(x>>16));u2((int)(x&65535));};
 Action<string> utf=x=>{var b=Encoding.UTF8.GetBytes(x);m.WriteByte(1);u2(b.Length);m.Write(b,0,b.Length);};
 Action<int,int> one=(tag,a)=>{m.WriteByte((byte)tag);u2(a);};Action<int,int,int> two=(tag,a,b)=>{m.WriteByte((byte)tag);u2(a);u2(b);};
 u4(0xCAFEBABE);u2(0);u2(52);u2(18);
 utf("zombie/core/GameVersion");one(7,1);utf("<init>");utf("(IIILjava/lang/String;)V");two(12,3,4);two(10,2,5);
 utf("zombie/core/Core");one(7,7);utf("gameVersion");utf("Lzombie/core/GameVersion;");two(12,9,10);two(9,8,11);utf("<clinit>");utf("()V");utf("Code");utf("SYNTHETIC");one(8,16);
 u2(0);u2(8);u2(8);u2(0);u2(0);u2(1);u2(8);u2(13);u2(14);u2(1);u2(15);
 byte[] code={0xBB,0,2,0x59,16,41,16,78,16,16,0x12,17,0xB7,0,6,0xB3,0,12,0xB1};u4((uint)(12+code.Length));u2(8);u2(0);u4((uint)code.Length);m.Write(code,0,code.Length);u2(0);u2(0);u2(0);
 File.WriteAllBytes(p,m.ToArray());}
 if(PzVersion.Detect(root)!="41.78.16")throw new IOException("Synthetic PZ version fixture not recognized.");
 }
}
}