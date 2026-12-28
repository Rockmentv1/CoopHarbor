using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
namespace Rockmen {
internal static class SevenNativeStop {
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc cb,IntPtr l);
 [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,EnumProc cb,IntPtr l);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [StructLayout(LayoutKind.Sequential)]struct Rect{public int L,T,R,B;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll",SetLastError=true)]static extern bool PostMessage(IntPtr w,uint m,IntPtr wp,IntPtr lp);
 static string Title(IntPtr h){var s=new StringBuilder(512);GetWindowText(h,s,s.Capacity);return s.ToString();}
 static string Class(IntPtr h){var s=new StringBuilder(128);GetClassName(h,s,s.Capacity);return s.ToString();}
 static bool Owned(IntPtr h,int id){uint p;return h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out p)!=0&&p==(uint)id;}
 static bool Exact(Process p,string path,long ticks){try{return !p.HasExited&&p.StartTime.ToUniversalTime().Ticks==ticks&&String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 static List<IntPtr> Windows(int pid,IntPtr parent){var a=new List<IntPtr>();EnumProc cb=(h,l)=>{if(Owned(h,pid)&&IsWindowVisible(h))a.Add(h);return true;};if(parent==IntPtr.Zero)EnumWindows(cb,IntPtr.Zero);else EnumChildWindows(parent,cb,IntPtr.Zero);return a;}
 internal static bool IsTerminalTitle(string title){return !String.IsNullOrEmpty(title)&&title.EndsWith(" - 7 Days to Die Dedicated Server Console",StringComparison.Ordinal);}
 internal static bool IsConfirmButton(string title,string cls){return title=="Yes"&&cls=="Mono.WinForms.0.40";}
 internal static bool Request(Instance i,Process p,Action<string> write){
  try{
   int pid=p.Id;long ticks=p.StartTime.ToUniversalTime().Ticks;if(!Exact(p,i.Exe,ticks))return false;
   var terminals=Windows(pid,IntPtr.Zero).Where(h=>IsTerminalTitle(Title(h))).ToArray();
   if(terminals.Length!=1||p.MainWindowHandle!=terminals[0]||!IsWindowEnabled(terminals[0]))return false;
   if(!p.CloseMainWindow())return false;
   DateTime end=DateTime.UtcNow.AddSeconds(5);
   while(DateTime.UtcNow<end){
    if(p.HasExited)return true;if(!Exact(p,i.Exe,ticks))return false;
    var dialogs=Windows(pid,IntPtr.Zero).Where(h=>Title(h)=="Shutdown"&&IsWindowEnabled(h)).ToArray();
    if(dialogs.Length==1&&!IsWindowEnabled(terminals[0])){
     var buttons=Windows(pid,dialogs[0]).Where(h=>GetParent(h)==dialogs[0]&&IsWindowEnabled(h)).ToArray();
     var yes=buttons.Where(h=>IsConfirmButton(Title(h),Class(h))).ToArray();
     if(yes.Length!=1||buttons.Count(h=>Title(h)=="No"&&Class(h)=="Mono.WinForms.0.40")!=1)return false;
     Rect r;IntPtr b=yes[0];if(!Owned(b,pid)||!GetWindowRect(b,out r)||r.R-r.L<10||r.B-r.T<10||!Exact(p,i.Exe,ticks)||Title(dialogs[0])!="Shutdown")return false;
     // Exact same native affirmative dialog verified in real 7DTD V3.5.0. No global
     // keyboard/focus, remote console, Telnet, forced kill, or firewall changes.
     int x=(r.R-r.L)/2,y=(r.B-r.T)/2;if(x>32767||y>32767)return false;IntPtr xy=new IntPtr((y<<16)|x);
     if(!PostMessage(b,0x201,new IntPtr(1),xy)||!PostMessage(b,0x202,IntPtr.Zero,xy))return false;
     write("Отправлено штатное подтверждение Shutdown в собственное окно 7DTD. Ожидаем сохранение и выход.");return true;
    }
    Thread.Sleep(150);
   }
   return false;
  }catch{return false;}
 }
}
}
