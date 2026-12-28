using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Rockmen {
 // One non-activating owned window, clipped to our own client area.
 // A native Window Region (not a painted approximation) makes exposed controls clickable.
 internal sealed class HelpSpotlight : Form {
  readonly Form host;
  readonly HelpGuide guide;
  readonly Func<bool> reducedMotion;
  readonly Timer refresh;
  Control subject;
  ComboBox combo;
  bool popupOpen,disposing,layingOut;
  Rectangle lastCanvas,lastSubject,lastGuide;
  bool lastReduced;int arrowOffset;readonly System.Diagnostics.Stopwatch motionClock=new System.Diagnostics.Stopwatch();
  [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint arg,out int result,uint flags);
  static bool SystemMotion(){try{int enabled;return SystemParametersInfo(0x1042,0,out enabled,0)&&enabled!=0;}catch{return false;}}
  internal HelpSpotlight(Form host,HelpGuide guide,Func<bool> reducedMotion){
   this.host=host;this.guide=guide;this.reducedMotion=reducedMotion;
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
   BackColor=Color.FromArgb(46,48,50);Opacity=.63;DoubleBuffered=true;
   AccessibleName="Затемнение контекстной помощи";
   host.Activated+=Changed;host.Deactivate+=Deactivated;host.LocationChanged+=Changed;
   host.SizeChanged+=Changed;host.VisibleChanged+=Changed;host.EnabledChanged+=Changed;
   host.FormClosed+=HostClosed;
   refresh=new Timer{Interval=120};refresh.Tick+=Changed;refresh.Start();
  }
  protected override bool ShowWithoutActivation {get{return true;}}
  protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
  protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=(IntPtr)3;return;} base.WndProc(ref m);}
  void Changed(object sender,EventArgs e){guide.Guard(UpdateGeometry);}
  void Deactivated(object sender,EventArgs e){Suspend();}
  void HostClosed(object sender,FormClosedEventArgs e){Dispose();}
  void Dropdown(object sender,EventArgs e){popupOpen=true;Suspend();}
  void DropdownClosed(object sender,EventArgs e){popupOpen=false;Changed(sender,e);}
  internal void SetTarget(Control target){
   if(combo!=null){combo.DropDown-=Dropdown;combo.DropDownClosed-=DropdownClosed;}
   subject=target;combo=subject as ComboBox;popupOpen=combo!=null&&combo.DroppedDown;
   if(combo!=null){combo.DropDown+=Dropdown;combo.DropDownClosed+=DropdownClosed;}
   motionClock.Restart();refresh.Interval=30;UpdateGeometry();
  }
  internal static Rectangle Exposed(Control c,Form owner){
   if(c==null||owner==null||c.IsDisposed||!c.Visible||!c.IsHandleCreated||c.FindForm()!=owner)return Rectangle.Empty;
   Rectangle r=c.RectangleToScreen(c.ClientRectangle);
   for(Control p=c.Parent;p!=null;p=p.Parent){
    if(!p.Visible||p.IsDisposed||!p.IsHandleCreated)return Rectangle.Empty;
    r=Rectangle.Intersect(r,p.RectangleToScreen(p.ClientRectangle));
    if(r.Width<=0||r.Height<=0)return Rectangle.Empty;
    if(p==owner)break;
   }
   return r;
  }
  internal static Rectangle Relative(Rectangle clip,Rectangle canvas){
   clip=Rectangle.Intersect(clip,canvas);if(clip.Width<=0||clip.Height<=0)return Rectangle.Empty;
   clip.Offset(-canvas.X,-canvas.Y);return clip;
  }
  internal static Region MakeRegion(Size size,Rectangle target,Rectangle controls){
   var region=new Region(new Rectangle(Point.Empty,size));
   if(!target.IsEmpty)region.Exclude(target);
   if(!controls.IsEmpty)region.Exclude(controls);
   return region;
  }
  void Suspend(){motionClock.Stop();refresh.Interval=120;arrowOffset=0;Hide();}
  internal void UpdateGeometry(){
   if(layingOut||disposing||IsDisposed)return;
   layingOut=true;
   try{
    if(host.IsDisposed||!host.Visible||!host.Enabled||!host.ContainsFocus||host.WindowState==FormWindowState.Minimized||popupOpen||guide.Mode!="guide"){Suspend();return;}
    Rectangle canvas=host.RectangleToScreen(host.ClientRectangle);
    if(canvas.Width<=0||canvas.Height<=0||!Screen.AllScreens.Any(s=>s.Bounds.IntersectsWith(canvas))){Suspend();return;}
    Rectangle target=Relative(Exposed(subject,host),canvas),panel=Relative(Exposed(guide,host),canvas);
    // If target or navigation is clipped away, fail open so the user can scroll or resize.
    if(target.IsEmpty||panel.IsEmpty){Suspend();return;}
    bool quiet=reducedMotion==null||reducedMotion()||!SystemMotion();
    if(canvas!=lastCanvas||target!=lastSubject||panel!=lastGuide||quiet!=lastReduced||Region==null){
     // No continuous painting or flashing: update only when actual geometry changes.
     Bounds=canvas;
     var old=Region;Region=MakeRegion(canvas.Size,target,panel);if(old!=null)old.Dispose();
     lastCanvas=canvas;lastSubject=target;lastGuide=panel;lastReduced=quiet;
     arrowOffset=0;Invalidate();
    }
    if(!Visible)Show(host);
    // One 250ms easing per step, constant brightness, then static.
    double t=Math.Min(1.0,motionClock.Elapsed.TotalMilliseconds/250.0);
    int motion=ArrowShift(motionClock.Elapsed.TotalMilliseconds,!quiet&&motionClock.IsRunning);
    if(quiet||t>=1){motionClock.Stop();refresh.Interval=120;}
    if(motion!=arrowOffset){arrowOffset=motion;Invalidate(ArrowArea());}
   }finally{layingOut=false;}
  }
  internal static int ArrowShift(double milliseconds,bool allowed){double t=Math.Max(0,Math.Min(1.0,milliseconds/250.0));return allowed?(int)Math.Round(10.0*(1.0-t)*(1.0-t)):0;}
  Rectangle ArrowArea(){int x=lastSubject.Left+lastSubject.Width/2;return new Rectangle(x-12,lastSubject.Top>=30?lastSubject.Top-30:lastSubject.Bottom,24,30);}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   if(lastSubject.IsEmpty)return;
   using(var pen=new Pen(Color.FromArgb(245,248,241),3)){
    Rectangle r=lastSubject;r.Inflate(2,2);e.Graphics.DrawRectangle(pen,r);
   }
   // Quiet/reduced-motion is static; optional motion moves a constant-color arrow by ten pixels once.
   int x=lastSubject.Left+lastSubject.Width/2,y=lastSubject.Top;
   Point[] arrow=y>=30?new[]{new Point(x,y-2-arrowOffset),new Point(x-8,y-14-arrowOffset),new Point(x+8,y-14-arrowOffset)}:
    new[]{new Point(x,lastSubject.Bottom+2+arrowOffset),new Point(x-8,lastSubject.Bottom+14+arrowOffset),new Point(x+8,lastSubject.Bottom+14+arrowOffset)};
   using(var brush=new SolidBrush(Color.FromArgb(245,248,241)))e.Graphics.FillPolygon(brush,arrow);
  }
  protected override void Dispose(bool disposing){
   if(disposing&&!this.disposing){
    this.disposing=true;refresh.Stop();refresh.Tick-=Changed;refresh.Dispose();
    if(combo!=null){combo.DropDown-=Dropdown;combo.DropDownClosed-=DropdownClosed;combo=null;}
    host.Activated-=Changed;host.Deactivate-=Deactivated;host.LocationChanged-=Changed;
    host.SizeChanged-=Changed;host.VisibleChanged-=Changed;host.EnabledChanged-=Changed;
    host.FormClosed-=HostClosed;
   }
   base.Dispose(disposing);
  }
 }
}
