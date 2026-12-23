using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace DarkWheel;
internal sealed class Art {
 public BitmapSource[] Frames=Array.Empty<BitmapSource>();
 public int[] Delays=Array.Empty<int>();
 public static Art Load(string file){
  var art=new Art();if(string.IsNullOrWhiteSpace(file)||!File.Exists(file))return art;
  try{if(new FileInfo(file).Length>8*1024*1024)return art;
   if(Path.GetExtension(file).Equals(".gif",StringComparison.OrdinalIgnoreCase)){
    using var gif=System.Drawing.Image.FromFile(file);
    if(gif.Width>768||gif.Height>768)return art;
    var dim=new System.Drawing.Imaging.FrameDimension(gif.FrameDimensionsList[0]);int count=Math.Min(40,gif.GetFrameCount(dim));var frames=new List<BitmapSource>();var delays=new List<int>();byte[] raw=Array.Empty<byte>();try{raw=gif.GetPropertyItem(0x5100)?.Value??Array.Empty<byte>();}catch{}
    for(int i=0;i<count;i++){gif.SelectActiveFrame(dim,i);double ratio=Math.Min(1,96.0/Math.Max(gif.Width,gif.Height));using var thumb=new System.Drawing.Bitmap(Math.Max(1,(int)(gif.Width*ratio)),Math.Max(1,(int)(gif.Height*ratio)),System.Drawing.Imaging.PixelFormat.Format32bppArgb);using(var g=System.Drawing.Graphics.FromImage(thumb)){g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(gif,0,0,thumb.Width,thumb.Height);}using var ms=new MemoryStream();thumb.Save(ms,System.Drawing.Imaging.ImageFormat.Png);ms.Position=0;var f=new BitmapImage();f.BeginInit();f.StreamSource=ms;f.CacheOption=BitmapCacheOption.OnLoad;f.EndInit();f.Freeze();frames.Add(f);int delay=raw.Length>=(i+1)*4?(int)Math.Clamp((long)BitConverter.ToInt32(raw,i*4)*10,50,1000):100;delays.Add(delay);}
    art.Frames=frames.ToArray();art.Delays=delays.ToArray();
   }else{
    using var fs=File.OpenRead(file);var d=BitmapDecoder.Create(fs,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand);var f=d.Frames[0];if(f.PixelWidth>4096||f.PixelHeight>4096)return art;double ratio=Math.Min(1,96.0/Math.Max(f.PixelWidth,f.PixelHeight));var scaled=new TransformedBitmap(f,new ScaleTransform(ratio,ratio));var thumb=new WriteableBitmap(scaled);thumb.Freeze();art.Frames=new BitmapSource[]{thumb};art.Delays=new[]{100};
   }
  }catch{}return art;
 }
 public BitmapSource? At(double ms,bool animated){if(Frames.Length==0)return null;if(!animated||Frames.Length==1)return Frames[0];var total=Delays.Sum();ms%=total;for(int i=0;i<Frames.Length;i++){if(ms<Delays[i])return Frames[i];ms-=Delays[i];}return Frames[0];}
}
internal sealed class WheelView:FrameworkElement {
 public Config Config=Config.Defaults();
 public Profile Profile=>Config.Current;
 public int Selected=-1;
 public string? VolumeText,CenterHint;
 public double Reveal=1, SelectionProgress=1;public int PreviousSelected=-1;public double[]? Highlights;public bool LiveMotion;public BitmapSource? TransitionSnapshot;public double TransitionProgress=1;
 public Dictionary<string,Art> Arts=new(StringComparer.OrdinalIgnoreCase);
 public double Milliseconds;
 public void Cache(){var needed=Config.Profiles.SelectMany(p=>p.Slots).Select(s=>s.Image).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(120);Arts=needed.ToDictionary(x=>x,Art.Load,StringComparer.OrdinalIgnoreCase);}
 static Brush B(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
 static Brush Mix(string hex,Color next,double progress){var a=(Color)ColorConverter.ConvertFromString(hex);byte Blend(byte x,byte y)=>(byte)Math.Round(x+(y-x)*Math.Clamp(progress,0,1));return new SolidColorBrush(Color.FromArgb(255,Blend(a.R,next.R),Blend(a.G,next.G),Blend(a.B,next.B)));}
 static Point P(double radius,double angle){var p=WheelMath.At(260,radius,angle);return new Point(p.x,p.y);}
 static Geometry Wedge(double inner,double outer,double start,double end){
  var g=new StreamGeometry();using(var c=g.Open()){c.BeginFigure(P(outer,start),true,true);c.ArcTo(P(outer,end),new Size(outer,outer),0,end-start>180,SweepDirection.Clockwise,true,false);c.LineTo(P(inner,end),true,false);c.ArcTo(P(inner,start),new Size(inner,inner),0,end-start>180,SweepDirection.Counterclockwise,true,false);}g.Freeze();return g;
 }
 static void Txt(DrawingContext dc,string text,Point center,double size,Brush brush,double max=180,FontWeight? weight=null,string family="Segoe UI"){
  var f=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(new FontFamily(family),FontStyles.Normal,weight??FontWeights.Normal,FontStretches.Normal),size,brush,1){MaxTextWidth=max,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis,TextAlignment=TextAlignment.Center};dc.DrawText(f,new Point(center.X-max/2,center.Y-f.Height/2));
 }
 static void Diamond(DrawingContext dc,Point p,double s,Brush fill,Pen? pen=null){var g=new StreamGeometry();using(var c=g.Open()){c.BeginFigure(new Point(p.X,p.Y-s),true,true);c.LineTo(new Point(p.X+s*.6,p.Y),true,false);c.LineTo(new Point(p.X,p.Y+s),true,false);c.LineTo(new Point(p.X-s*.6,p.Y),true,false);}dc.DrawGeometry(fill,pen,g);}
 static void Icon(DrawingContext dc,ActionKind kind,Point p,Brush ink){
  dc.PushTransform(new TranslateTransform(p.X,p.Y));
  var pen=new Pen(ink,1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
  void L(double x,double y,double x2,double y2)=>dc.DrawLine(pen,new Point(x,y),new Point(x2,y2));
  void G(string path,bool fill=false)=>dc.DrawGeometry(fill?ink:null,fill?null:pen,Geometry.Parse(path));
  switch(kind){
   case ActionKind.Steam:G("M -12,3 Q -11,-9 -5,-9 L 5,-9 Q 11,-9 12,3 Q 13,9 8,8 L 3,3 -3,3 -8,8 Q -13,9 -12,3 Z");L(-9,-2,-3,-2);L(-6,-5,-6,1);dc.DrawEllipse(ink,null,new Point(5,-3),1.4,1.4);dc.DrawEllipse(ink,null,new Point(8,0),1.4,1.4);break;
   case ActionKind.Discord:G("M -11,-8 L 11,-8 11,7 1,7 -5,12 -5,7 -11,7 Z");dc.DrawEllipse(ink,null,new Point(-5,0),1.6,1.6);dc.DrawEllipse(ink,null,new Point(0,0),1.6,1.6);dc.DrawEllipse(ink,null,new Point(5,0),1.6,1.6);break;
   case ActionKind.Next:G("M -9,-9 L 4,0 -9,9 Z",true);L(8,-9,8,9);break;
   case ActionKind.Previous:G("M 9,-9 L -4,0 9,9 Z",true);L(-8,-9,-8,9);break;
   case ActionKind.PlayPause:G("M -11,-9 L 0,0 -11,9 Z",true);L(5,-9,5,9);L(10,-9,10,9);break;
   case ActionKind.VolumeUp: case ActionKind.VolumeDown: case ActionKind.OutputMute:
    G("M -12,-4 L -7,-4 -1,-9 -1,9 -7,4 -12,4 Z");L(4,0,12,0);if(kind==ActionKind.VolumeUp)L(8,-4,8,4);if(kind==ActionKind.OutputMute){L(4,-4,12,4);L(4,4,12,-4);}break;
   case ActionKind.MicMute:
    dc.DrawRoundedRectangle(null,pen,new Rect(-4,-12,8,16),4,4);G("M -8,-1 Q -8,9 0,9 Q 8,9 8,-1");L(0,9,0,13);L(-5,13,5,13);L(-12,-11,12,11);break;
   case ActionKind.Settings:
    dc.DrawEllipse(null,pen,new Point(0,0),7,7);dc.DrawEllipse(null,pen,new Point(0,0),2.5,2.5);for(int i=0;i<8;i++){double a=i*Math.PI/4;L(7*Math.Cos(a),7*Math.Sin(a),11*Math.Cos(a),11*Math.Sin(a));}break;
   case ActionKind.Profile:L(-11,-5,9,-5);G("M 4,-10 L 9,-5 4,0");L(11,5,-9,5);G("M -4,0 L -9,5 -4,10");break;
   case ActionKind.Link:case ActionKind.Launch:G("M -10,-3 L -10,10 3,10 3,5");G("M -3,-10 L 10,-10 10,3");L(10,-10,-4,4);break;
   default:Diamond(dc,new Point(0,0),5,ink);break;
  }dc.Pop();
 }
 static void Orbital(DrawingContext dc,Brush accent,double ms){
  for(int i=0;i<2;i++){double a=(ms/65.0+180*i)%360;var arc=new StreamGeometry();using(var c=arc.Open()){c.BeginFigure(P(240,a-11),false,false);c.ArcTo(P(240,a+11),new Size(240,240),0,false,SweepDirection.Clockwise,true,false);}dc.PushOpacity(.55);dc.DrawGeometry(null,new Pen(accent,1.3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},arc);Diamond(dc,P(240,a+11),3,accent);dc.Pop();}
 }
 static Color Lerp(Color a,Color b,double f){f=Math.Clamp(f,0,1);byte M(byte x,byte y)=>(byte)Math.Round(x+(y-x)*f);return Color.FromRgb(M(a.R,b.R),M(a.G,b.G),M(a.B,b.B));}
 void AnimatedIcon(DrawingContext dc,ActionKind kind,Point center,Brush ink,Brush accent,bool active,int index){
  if(!LiveMotion||Config.IconEffect==IconEffect.Off){Icon(dc,kind,center,ink);return;}
  Color baseColor=((SolidColorBrush)ink).Color;Color accentColor=((SolidColorBrush)accent).Color;
  double phase=Milliseconds/1000+index*.17;
  if(Config.IconEffect==IconEffect.Glow){
   double strength=.085+.065*(1+Math.Sin(phase*Math.PI*2/4.5))*.5;
   var glow=new SolidColorBrush(active?Lerp(baseColor,accentColor,.2):accentColor);
   dc.PushOpacity(strength);dc.PushTransform(new ScaleTransform(1.20,1.20,center.X,center.Y));Icon(dc,kind,center,glow);dc.Pop();dc.Pop();
   dc.PushOpacity(strength*.9);dc.PushTransform(new ScaleTransform(1.10,1.10,center.X,center.Y));Icon(dc,kind,center,glow);dc.Pop();dc.Pop();
   Icon(dc,kind,center,ink);return;
  }
  if(Config.IconEffect==IconEffect.Sheen){
   var low=active?Lerp(baseColor,accentColor,.18):Lerp(baseColor,Color.FromRgb(105,106,110),.23);
   var high=active?Lerp(baseColor,accentColor,.42):Lerp(accentColor,Colors.White,.18);
   double p=(phase/3.8)%1.0*1.5-.25;
   var grad=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(-15,-15),EndPoint=new Point(15,15)};
   grad.GradientStops.Add(new GradientStop(low,0));grad.GradientStops.Add(new GradientStop(low,Math.Clamp(p-.25,0,1)));grad.GradientStops.Add(new GradientStop(high,Math.Clamp(p,0,1)));grad.GradientStops.Add(new GradientStop(low,Math.Clamp(p+.25,0,1)));grad.GradientStops.Add(new GradientStop(low,1));
   Icon(dc,kind,center,grad);return;
  }
  double a=phase*Math.PI*2/10.0;double middle=active?48:205,amp=active?22:31;
  byte R(double offset)=>(byte)Math.Clamp(Math.Round(middle+amp*Math.Sin(a+offset)),0,255);
  var rgb=Color.FromRgb(R(0),R(2*Math.PI/3),R(4*Math.PI/3));
  Icon(dc,kind,center,new SolidColorBrush(rgb));
 }
 static void Flourish(DrawingContext dc,Brush ink){
  var pen=new Pen(ink,0.9);
  foreach(var angle in new[]{0,90,180,270}){
   dc.PushTransform(new RotateTransform(angle,260,260));
   dc.DrawGeometry(null,pen,Geometry.Parse("M 236,19 Q 246,27 252,18 Q 260,10 268,18 Q 274,27 284,19 M 246,15 Q 250,23 260,20 Q 270,23 274,15"));
   Diamond(dc,new Point(260,13),5,ink);
   dc.Pop();
  }
  foreach(var angle in new[]{0,180}){dc.PushTransform(new RotateTransform(angle,260,260));dc.DrawGeometry(null,pen,Geometry.Parse("M 231,320 Q 244,313 250,320 Q 260,330 270,320 Q 276,313 289,320 M 248,325 Q 260,332 272,325"));Diamond(dc,new Point(260,326),2.5,ink);dc.Pop();}
 }
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);if(ActualWidth<=0||ActualHeight<=0)return;double s=Math.Min(ActualWidth,ActualHeight)/520;double opening=Config.Motion?Math.Clamp(Reveal,0,1):1;s*=0.94+0.06*opening;dc.PushOpacity(0.25+0.75*opening);
  dc.PushTransform(new TranslateTransform((ActualWidth-520*s)/2,(ActualHeight-520*s)/2));dc.PushTransform(new ScaleTransform(s,s));
  var accent=B(Config.Accent);var pale=B("#F2F2F2");var dim=B("#999999");var dark=B("#0F0F11");var line=new Pen(B("#515155"),1);
  dc.DrawEllipse(B("#CF08080A"),null,new Point(260,260),254,254);
  dc.DrawEllipse(null,new Pen(B("#757579"),1),new Point(260,260),250,250);
  dc.DrawEllipse(null,new Pen(B("#38383B"),1),new Point(260,260),244,244);
  if(Config.Gothic){
   for(int a=0;a<360;a+=15){var a1=P(247,a);var a2=P(a%45==0?239:242,a);dc.DrawLine(new Pen(a%45==0?accent:dim,a%45==0?1.5:.6),a1,a2);}
   foreach(int a in new[]{0,90,180,270})Diamond(dc,P(249,a),5,accent);
  }
  int n=Profile.Slots.Count;double step=360.0/n;for(int i=0;i<n;i++){
   double a=i*step;double highlight=Highlights!=null&&Highlights.Length==n?Highlights[i]:i==Selected?SelectionProgress:i==PreviousSelected?1-SelectionProgress:0;if(!Config.Motion)highlight=i==Selected?1:0;bool active=highlight>=0.58;var shape=Wedge(101,237,a-step/2+1.4,a+step/2-1.4);
   dc.DrawGeometry(Mix(i%2==0?"#18181B":"#202023",((SolidColorBrush)accent).Color,highlight),active?new Pen(pale,1.3):line,shape);
   var slot=Profile.Slots[i];Point pt=P(170,a);Brush ink=active?dark:pale;
   BitmapSource? image=null;if(!string.IsNullOrWhiteSpace(slot.Image)&&Arts.TryGetValue(slot.Image,out var art))image=art.At(Milliseconds,Config.Animate);
   if(image!=null){double w=54,h=54;double factor=Math.Min(w/image.PixelWidth,h/image.PixelHeight);w=image.PixelWidth*factor;h=image.PixelHeight*factor;var r=new Rect(pt.X-w/2,pt.Y-12-h/2,w,h);dc.PushClip(new RectangleGeometry(r,5,5));dc.DrawImage(image,r);dc.Pop();dc.DrawRoundedRectangle(null,new Pen(active?dark:dim,0.8),r,5,5);}
   else AnimatedIcon(dc,slot.Kind,new Point(pt.X,pt.Y-9),ink,accent,active,i);
   Txt(dc,slot.Label,new Point(pt.X,pt.Y+24),13,ink,n>=7?103:124,FontWeights.SemiBold);
   Point tick=P(232,a);Diamond(dc,tick,2.4,active?dark:dim);
  }
  dc.DrawEllipse(B("#111113"),new Pen(B("#68686C"),1),new Point(260,260),95,95);dc.DrawEllipse(null,new Pen(B("#333336"),1),new Point(260,260),89,89);
  if(Config.Gothic){foreach(int a in new[]{45,135,225,315})Diamond(dc,P(86,a),3,accent);}
  if(Config.Gothic)Flourish(dc,dim); if(Config.Motion&&LiveMotion&&Config.Gothic)Orbital(dc,accent,Milliseconds); double breathe=Config.Motion&&LiveMotion?6.5+0.65*Math.Sin(Milliseconds/480.0):7;Diamond(dc,new Point(260,221),breathe,accent);
  Txt(dc,"DARKWHEEL",new Point(260,246),17,pale,180,FontWeights.SemiBold,"Georgia");
  Txt(dc,VolumeText??(Selected>=0?Profile.Slots[Selected].Label:Profile.Name),new Point(260,273),12,accent,170,FontWeights.SemiBold);
  Txt(dc,CenterHint??(VolumeText!=null?Lang.T("Hold to adjust","Удерживай для регулировки"):Selected>=0?Lang.T("Release to execute","Отпусти для запуска"):Lang.T("Move to select","Двигай мышь")),new Point(260,294),11,dim,172);
  dc.Pop();dc.Pop();dc.Pop();if(TransitionSnapshot!=null&&TransitionProgress<1){double oldScale=1-0.045*TransitionProgress;double w=ActualWidth*oldScale,h=ActualHeight*oldScale;dc.PushOpacity(1-TransitionProgress);dc.DrawImage(TransitionSnapshot,new Rect((ActualWidth-w)/2,(ActualHeight-h)/2,w,h));dc.Pop();}
 }
 internal BitmapSource? CaptureFrame(){if(ActualWidth<1||ActualHeight<1)return null;try{var b=new RenderTargetBitmap((int)Math.Ceiling(ActualWidth),(int)Math.Ceiling(ActualHeight),96,96,PixelFormats.Pbgra32);b.Render(this);b.Freeze();return b;}catch{return null;}}
 internal void RenderPng(string file,int size=650){Measure(new Size(size,size));Arrange(new Rect(0,0,size,size));UpdateLayout();var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(this);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using var fs=File.Create(file);png.Save(fs);}
}








