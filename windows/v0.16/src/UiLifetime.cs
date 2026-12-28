using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
namespace Rockmen {
sealed class UiLifetime {
 readonly Form form;
 volatile bool closing;
 public bool Busy;
 public UiLifetime(Form f){
  form=f;
  f.FormClosing+=(s,e)=>{if(Busy){e.Cancel=true;return;}closing=true;};
  f.FormClosed+=(s,e)=>closing=true;
  f.Disposed+=(s,e)=>closing=true;
 }
 public bool Alive(Control c=null){return !closing&&!form.IsDisposed&&!form.Disposing&&(c==null||!c.IsDisposed&&!c.Disposing);}
}
public static class LifecycleSmoke {
 public static int Run(){
  string path=Safe.Sub(Engine.AppDir,@"v0.16\tests\lifecycle-"+Guid.NewGuid().ToString("N").Substring(0,8)+".txt");
  Exception failure=null;int sent=0;Thread worker=null;var done=new ManualResetEvent(false);
  ThreadExceptionEventHandler caught=(s,e)=>{failure=e.Exception;};
  Application.ThreadException+=caught;
  try{
   using(var window=new MainWindow(true))using(var closeTimer=new System.Windows.Forms.Timer{Interval=120}){
    closeTimer.Tick+=(s,e)=>{closeTimer.Stop();window.Close();};
    worker=new Thread(()=>{try{for(int n=0;n<100;n++){window.SmokeLogBurst(n);Interlocked.Increment(ref sent);Thread.Sleep(9);}}catch(Exception e){failure=e;}finally{done.Set();}}){IsBackground=true};
    window.Shown+=(s,e)=>{worker.Start();closeTimer.Start();};
    window.ShowDialog();
    // Ensure the original disposed window receives late attempts while another
    // real UI message loop is pumping past the old 2300 ms refresh tick.
    using(var second=new Form{Text="CoopHarbor lifecycle smoke",Width=250,Height=100,StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-32000,-32000),ShowInTaskbar=false})using(var pump=new System.Windows.Forms.Timer{Interval=2900}){
     pump.Tick+=(s,e)=>{pump.Stop();second.Close();};second.Shown+=(s,e)=>pump.Start();second.ShowDialog();
    }
   }
   if(worker==null||!done.WaitOne(3000)||sent!=100)throw new IOException("Synthetic background log burst incomplete.");
   if(failure!=null)throw new IOException("Late UI callback raised an error.",failure);
   Safe.TextWrite(path,"PASS: 100 callback attempts; closing/disposal while worker posted logs and progress; message loop continued beyond old refresh interval. No game or SteamCMD process. No ObjectDisposedException.");return 0;
  }catch(Exception e){Safe.TextWrite(path,"FAIL: "+e);return 1;}
  finally{Application.ThreadException-=caught;done.Dispose();}
 }
}
}
