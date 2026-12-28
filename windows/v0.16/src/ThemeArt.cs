using System;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Rockmen {
 // Distinct subdued themes with one static official screenshot per game.
 public sealed class GamePalette {
  public Color BG,Card,Side,Ink,Muted,Accent,Primary,Border,Warm;
  static string style="Harbor",mode="Light";
  static Color H(string hex){return ColorTranslator.FromHtml("#"+hex);}
  static Color Tint(Color original,Color tint,double fraction){return Color.FromArgb((int)Math.Round(original.R*(1-fraction)+tint.R*fraction),(int)Math.Round(original.G*(1-fraction)+tint.G*fraction),(int)Math.Round(original.B*(1-fraction)+tint.B*fraction));}
  static GamePalette P(string bg,string card,string side,string ink,string muted,string accent,string primary,string border,string warm){return new GamePalette{BG=H(bg),Card=H(card),Side=H(side),Ink=H(ink),Muted=H(muted),Accent=H(accent),Primary=H(primary),Border=H(border),Warm=H(warm)};}
  internal static void Configure(string s,string t){if(!AppearanceSettings.Styles.Contains(s)||!AppearanceSettings.Themes.Contains(t))throw new ArgumentException("Неверная палитра.");style=s;mode=t;}
  public static bool ReduceMotion {get;set;}
  public static bool Dark {get{return mode=="Dark";}}
  public static GamePalette For(string game){return Build(style,mode,game);}
  internal static GamePalette Build(string s,string t,string game){
   bool dark=t=="Dark";GamePalette p;
   p=dark?P("151F2B","212E3D","1B2735","EDF3FA","BBC8D6","9CC5FF","375E95","33465B","E7C7A3"):P("F0F3F7","FFFFFF","E4EAF1","263243","48596B","315B8F","254D7C","D1DCE9","81562C");
   Color tint;
   switch((game??"").ToLowerInvariant()){
    case "valheim": tint=H("739866");break;
    case "asa": tint=H("4F9B8B");break;
    case "7dtd": tint=H("C27949");break;
    case "pz": tint=H("8E80C5");break;
    default:return p;
   }
   p.BG=Tint(p.BG,tint,.025);p.Card=Tint(p.Card,tint,.018);p.Side=Tint(p.Side,tint,.032);p.Border=Tint(p.Border,tint,.12);
   return p;
  }
 }

 public sealed class ThemeArt : Panel {
  string gameKey="";
  bool imageEnabled=true; bool postcard; public bool Postcard {get {return postcard;} set {if(postcard==value)return;postcard=value;LoadPicture();RefreshArt();}}
  Image picture;
  public string GameKey {
   get{return gameKey;}
   set{string v=(value??"").ToLowerInvariant();if(v!="valheim"&&v!="asa"&&v!="7dtd"&&v!="pz")v="";if(v==gameKey)return;gameKey=v;LoadPicture();RefreshArt();}
  }
  // No slideshow, transition, flashing, timer, video, animation or network activity.
  public bool ImageEnabled {
   get{return imageEnabled;}
   set{if(value==imageEnabled)return;imageEnabled=value;LoadPicture();RefreshArt();}
  }
  public bool ImageLoaded {get{return picture!=null;}}
  public ThemeArt(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);
   Height=210;TabStop=false;BackColor=GamePalette.For("").Card;
  }
  internal void RefreshAppearance(){RefreshArt();}
  void RefreshArt(){
   BackColor=GamePalette.For(imageEnabled&&!postcard?gameKey:"").Card;
   // Refresh child surfaces only when an actual game or image setting changes.
   Invalidate(true);
  }
  internal static bool AssetAvailable(string game){using(var sample=VisualLibrary.Read(game,game=="pz"?"panorama":"hero"))return sample!=null;}
  void LoadPicture(){
   if(picture!=null){picture.Dispose();picture=null;}
   if(!imageEnabled||gameKey.Length==0)return;
   picture=VisualLibrary.Read(gameKey,postcard?"scene":(gameKey=="pz"?"panorama":"hero"));
  }
  protected override void OnPaintBackground(PaintEventArgs e){
   // Transparent child labels and panels ask the parent to paint its background.
   int w=ClientSize.Width,h=ClientSize.Height;if(w<1||h<1)return;
   Graphics g=e.Graphics;var palette=GamePalette.For(imageEnabled&&!postcard?gameKey:"");
   using(var baseBrush=new SolidBrush(palette.Card))g.FillRectangle(baseBrush,ClientRectangle);
   if(picture==null||!imageEnabled)return;
   var state=g.Save();
   try{
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    if(postcard){
     // The complete screenshot fits this frame: no text overlay and no clipped subject.
     int split=(int)Math.Round(w*.52);
     Rectangle cell=new Rectangle(split+9,9,Math.Max(1,w-split-18),Math.Max(1,h-18));
     float scale=Math.Min((float)cell.Width/picture.Width,(float)cell.Height/picture.Height);
     int dw=Math.Max(1,(int)Math.Round(picture.Width*scale)),dh=Math.Max(1,(int)Math.Round(picture.Height*scale));
     Rectangle photo=new Rectangle(cell.X+(cell.Width-dw)/2,cell.Y+(cell.Height-dh)/2,dw,dh);
     using(var separator=new Pen(palette.Border,1))g.DrawLine(separator,split,12,split,h-12);
     g.DrawImage(picture,photo,new Rectangle(0,0,picture.Width,picture.Height),GraphicsUnit.Pixel);
    }else{
     float cw=picture.Width,ch=picture.Height;
     if(cw/ch>(float)w/h)cw=ch*(float)w/h;else ch=cw*h/w;
     float anchorX=gameKey=="asa"?.62f:.5f,anchorY=gameKey=="valheim"?.66f:gameKey=="7dtd"?.56f:.50f;
     g.DrawImage(picture,new Rectangle(0,0,w,h),(picture.Width-cw)*anchorX,(picture.Height-ch)*anchorY,cw,ch,GraphicsUnit.Pixel);
     using(var veil=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.Black,Color.Transparent,LinearGradientMode.Horizontal)){
      Color sh=GamePalette.Dark?Color.FromArgb(8,13,16):palette.Card;
      veil.InterpolationColors=new ColorBlend(5){Colors=new[]{Color.FromArgb(250,sh),Color.FromArgb(246,sh),Color.FromArgb(224,sh),Color.FromArgb(55,sh),Color.FromArgb(8,sh)},Positions=new[]{0f,.26f,.49f,.65f,1f}};
      g.FillRectangle(veil,0,0,w,h);
     }
    }
   }finally{g.Restore(state);}
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   if(ClientSize.Width<1||ClientSize.Height<1)return;
   var palette=GamePalette.For(imageEnabled&&!postcard?gameKey:"");
   using(var p=new Pen(palette.Border,1))e.Graphics.DrawRectangle(p,0,0,ClientSize.Width-1,ClientSize.Height-1);
  }
  protected override void Dispose(bool disposing){
   if(disposing&&picture!=null){picture.Dispose();picture=null;}
   base.Dispose(disposing);
  }
 }
}
