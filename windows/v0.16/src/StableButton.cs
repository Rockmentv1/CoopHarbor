using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace Rockmen {
// Preserve actual Button focus, command, keyboard and accessibility semantics.
// Paint a static disabled state as readable muted text instead of the native
// dark-on-dark disabled rendering; no hover animation or timed color change.
sealed class StableButton:Button {
 public StableButton(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
 }
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){
  int w=ClientSize.Width,h=ClientSize.Height;if(w<=0||h<=0)return;
  Color bg=Enabled?BackColor:Theme.Card,ink=Enabled?ForeColor:Theme.Muted;
  using(var b=new SolidBrush(bg))e.Graphics.FillRectangle(b,ClientRectangle);
  using(var p=new Pen(Enabled?FlatAppearance.BorderColor:Theme.Border,1)){if(!Enabled)p.DashStyle=DashStyle.Dot;e.Graphics.DrawRectangle(p,0,0,w-1,h-1);}
  var r=new Rectangle(Math.Max(2,Padding.Left),Math.Max(1,Padding.Top),Math.Max(1,w-Padding.Horizontal),Math.Max(1,h-Padding.Vertical));
  TextRenderer.DrawText(e.Graphics,Text,Font,r,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
  if(Enabled&&Focused&&ShowFocusCues&&w>8&&h>8){using(var p=new Pen(Theme.Accent,1)){p.DashStyle=DashStyle.Dot;e.Graphics.DrawRectangle(p,3,3,w-7,h-7);}}
 }
}
}
