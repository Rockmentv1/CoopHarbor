using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using Microsoft.Win32.SafeHandles;
namespace Rockmen {
public sealed class FileTailCursor {
 readonly string path;readonly int initialLimit;long position;string identity;bool initialized;Decoder decoder=new UTF8Encoding(false,false).GetDecoder();string pending="";
 public FileTailCursor(string p,int startBytes=18000){path=p;initialLimit=Math.Max(1024,startBytes);}
 [StructLayout(LayoutKind.Sequential)]struct FileIdentity {public uint Attributes;public System.Runtime.InteropServices.ComTypes.FILETIME Creation,Access,Write;public uint Volume,LengthHigh,LengthLow,Links,IndexHigh,IndexLow;}
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetFileInformationByHandle(SafeFileHandle h,out FileIdentity info);
 static string Identity(FileStream f){FileIdentity i;if(GetFileInformationByHandle(f.SafeFileHandle,out i))return i.Volume+":"+i.IndexHigh+":"+i.IndexLow+":"+i.Creation.dwHighDateTime+":"+i.Creation.dwLowDateTime;return "";}
 byte[] checkpoint=new byte[0];long checkpointOffset;
 void SaveCheckpoint(FileStream f){int n=(int)Math.Min(position,64);checkpoint=new byte[n];checkpointOffset=position-n;if(n>0){long p=f.Position;f.Seek(checkpointOffset,SeekOrigin.Begin);int got=f.Read(checkpoint,0,n);if(got!=n)checkpoint=new byte[0];f.Seek(p,SeekOrigin.Begin);}}
 bool CheckPrefix(FileStream f){if(checkpoint.Length==0)return true;if(f.Length<checkpointOffset+checkpoint.Length)return false;f.Seek(checkpointOffset,SeekOrigin.Begin);var b=new byte[checkpoint.Length];int n=f.Read(b,0,b.Length);return n==b.Length&&b.SequenceEqual(checkpoint);}
 public string Read(int maxBytes=16384,bool reportIo=false){
  if(!File.Exists(path))return "";
  try{
   Safe.GuardExisting(path);
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    string now=Identity(f);long len=f.Length;bool replaced=initialized&&(len<position||(identity.Length>0&&now.Length>0&&identity!=now)||!CheckPrefix(f));string marker="";
    if(!initialized||replaced){
     initialized=true;identity=now;decoder=new UTF8Encoding(false,false).GetDecoder();pending="";position=Math.Max(0,len-initialLimit);checkpoint=new byte[0];
     if(replaced)marker="[Журнал обновлён или заменён]\r\n";
     if(position>0){f.Seek(position,SeekOrigin.Begin);int count=0,x;while(position<len&&count<4096&&(x=f.ReadByte())>=0){position++;count++;if(x==10)break;}}
    }
    if(len<=position){SaveCheckpoint(f);return marker;}
    // Bounded per-tick bytes. If lag exceeds 512 KiB, skip oldest unread backlog and explain.
    if(len-position>524288){position=Math.Max(0,len-initialLimit);pending="";decoder=new UTF8Encoding(false,false).GetDecoder();f.Seek(position,SeekOrigin.Begin);int b,c=0;while(position<len&&c<4096&&(b=f.ReadByte())>=0){position++;c++;if(b==10)break;}marker+="[Большой журнал: показан свежий хвост]\r\n";}
    f.Seek(position,SeekOrigin.Begin);int toRead=(int)Math.Min(Math.Max(1024,maxBytes),len-position);if(toRead<=0){SaveCheckpoint(f);return marker;}byte[] bytes=new byte[toRead];int n=f.Read(bytes,0,toRead);position+=n;
    var chars=new char[n+8];int countChars=decoder.GetChars(bytes,0,n,chars,0,false);string s=pending+new String(chars,0,countChars);if(s.Length>0&&s[0]=='\uFEFF')s=s.Substring(1);
    int last=s.LastIndexOf('\n');string complete=last<0?"":s.Substring(0,last+1);pending=last<0?s:s.Substring(last+1);
    if(pending.Length>16384){complete+="[Слишком длинная строка журнала сокращена]\r\n";pending="";}
    SaveCheckpoint(f);return marker+complete;
   }
  }catch(IOException){if(reportIo)throw;return "";}catch(UnauthorizedAccessException){if(reportIo)throw;return "";}
 }
 public void SkipToEnd(){
  try{if(!File.Exists(path))return;Safe.GuardExisting(path);using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){initialized=true;identity=Identity(f);position=f.Length;pending="";decoder=new UTF8Encoding(false,false).GetDecoder();SaveCheckpoint(f);}}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
public sealed class StableLogBatch {
 readonly object gate=new object();readonly Queue<string> lines=new Queue<string>();int chars,dropped;
 public void Offer(string s){if(String.IsNullOrEmpty(s))return;lock(gate){if(s.Length>20000)s=s.Substring(s.Length-20000);lines.Enqueue(s);chars+=s.Length;while(chars>128000||lines.Count>1000){chars-=lines.Dequeue().Length;dropped++;}}}
 public string Pull(int limit=32000){lock(gate){if(lines.Count==0&&dropped==0)return "";var b=new StringBuilder();if(dropped>0){b.Append("[Пропущено устаревших сообщений: ").Append(dropped).Append("]\r\n");dropped=0;}while(lines.Count>0&&b.Length<limit){var s=lines.Dequeue();chars-=s.Length;b.Append(s);}return b.ToString();}}
 public void Reset(){lock(gate){lines.Clear();chars=0;dropped=0;}}
}
public static class StableRichEdit {
 const int WM_SETREDRAW=0x000B,EM_GETSCROLLPOS=0x04DD,EM_SETSCROLLPOS=0x04DE,SB_VERT=1,SIF_ALL=0x17;
 [StructLayout(LayoutKind.Sequential)]struct NativePoint{public int X,Y;}
 [StructLayout(LayoutKind.Sequential)]struct ScrollInfo{public uint cbSize,fMask;public int min,max;public uint page;public int pos,track;}
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,ref NativePoint p);
 [DllImport("user32.dll")]static extern bool GetScrollInfo(IntPtr h,int bar,ref ScrollInfo si);
 static bool IsAtBottom(RichTextBox box){if(!box.IsHandleCreated)return true;var si=new ScrollInfo{cbSize=(uint)Marshal.SizeOf(typeof(ScrollInfo)),fMask=SIF_ALL};return !GetScrollInfo(box.Handle,SB_VERT,ref si)||si.pos+(long)si.page>=si.max-2;}
 public static Point ScrollPoint(RichTextBox box){var p=new NativePoint();if(box.IsHandleCreated)SendMessage(box.Handle,EM_GETSCROLLPOS,IntPtr.Zero,ref p);return new Point(p.X,p.Y);}
 static void SetScroll(RichTextBox box,Point p){var n=new NativePoint{X=p.X,Y=p.Y};if(box.IsHandleCreated)SendMessage(box.Handle,EM_SETSCROLLPOS,IntPtr.Zero,ref n);}
 public static void RestoreScroll(RichTextBox box,Point p){SetScroll(box,p);}
 public static bool Append(RichTextBox box,string text,int cap=250000){
  if(box==null||box.IsDisposed||box.Disposing||String.IsNullOrEmpty(text))return false;
  int oldLen=box.TextLength,oldStart=box.SelectionStart,oldCount=box.SelectionLength;Point scroll=ScrollPoint(box);
  bool follow=oldCount==0&&IsAtBottom(box);
  // A paused or reading user retains selected text and scroll. If the in-memory
  // cap is reached while reading, retain the viewport and stop appending; the
  // original full files remain on disk. A deliberate refresh-at-end can trim.
  if(oldLen>=cap&&!follow)return false;
  bool redraw=box.IsHandleCreated&&box.Visible;
  if(redraw)SendMessage(box.Handle,WM_SETREDRAW,IntPtr.Zero,IntPtr.Zero);
  try{
   box.AppendText(text);
   if(follow&&box.TextLength>cap){
    int remove=box.TextLength-(cap-40000);string current=box.Text;int end=current.IndexOf('\n',Math.Min(remove,current.Length-1));if(end<0)end=Math.Min(remove,current.Length-1);box.Select(0,end+1);box.SelectedText="";
   }
   if(follow){box.Select(box.TextLength,0);box.ScrollToCaret();}
   else {box.Select(Math.Min(oldStart,box.TextLength),Math.Min(oldCount,Math.Max(0,box.TextLength-oldStart)));SetScroll(box,scroll);}
  }finally{if(redraw&&box.IsHandleCreated){SendMessage(box.Handle,WM_SETREDRAW,new IntPtr(1),IntPtr.Zero);box.Invalidate();}}
  return true;
 }
}
// Custom solid bar: no native marquee, easing, glow or animation.
public sealed class SolidProgress:Control{
 int fraction=-1;
 public SolidProgress(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Height=12;TabStop=false;}
 public int Fraction {get{return fraction;}set{int n=Math.Max(-1,Math.Min(1000,value));if(n==fraction)return;fraction=n;Invalidate();}}
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){using(var b=new SolidBrush(Theme.Border))e.Graphics.FillRectangle(b,ClientRectangle);if(fraction>=0&&ClientSize.Width>0)using(var b=new SolidBrush(Theme.Accent))e.Graphics.FillRectangle(b,0,0,(int)((long)ClientSize.Width*fraction/1000),ClientSize.Height);}
}
}
