using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using System.Globalization;
using M=System.Windows.Media;
using W=System.Windows;

partial class Strip {
 sealed class ChromeStyle{
  public string Family;
  public float Points;
  public bool Bold,Italic;
  public Color Color;
 }
 ChromeStyle ReadChromeStyle(Preferences p,string encoded)
 {
  var style=new ChromeStyle{Family=p.字体.Name,Points=Math.Max(6,p.字体.SizeInPoints*0.72f),Bold=p.字体.Bold,Italic=p.字体.Italic,Color=p.文字色};
  if(String.IsNullOrWhiteSpace(encoded))return style;
  string[] parts=encoded.Split('|');if(parts.Length!=5)return style;
  float points;int argb;
  if(String.IsNullOrWhiteSpace(parts[0])||!Single.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out points)||
     !Int32.TryParse(parts[4],NumberStyles.Integer,CultureInfo.InvariantCulture,out argb))return style;
  style.Family=parts[0];style.Points=Math.Max(6,Math.Min(72,points));style.Bold=parts[2]=="1";style.Italic=parts[3]=="1";style.Color=Color.FromArgb(argb);
  return style;
 }
 string WriteChromeStyle(Font font,Color color)
 {
  return String.Join("|",font.FontFamily.Name,font.SizeInPoints.ToString("0.##",CultureInfo.InvariantCulture),font.Bold?"1":"0",font.Italic?"1":"0",color.ToArgb().ToString(CultureInfo.InvariantCulture));
 }
 [StructLayout(LayoutKind.Sequential)] struct Header {
 public int size,width,height; public ushort planes,bits;
 public int compression,bytes,x,y,used,important;
 }
 [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr dc,ref Header header,uint usage,out IntPtr bits,IntPtr section,uint offset);
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr window,IntPtr dest,ref Point at,ref Size size,IntPtr source,ref Point origin,int key,ref uint blend,int flags);
 protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x80000;return c;}}
 static M.SolidColorBrush Ink(Color c,double alpha){alpha=Math.Max(0,Math.Min(100,alpha));return new M.SolidColorBrush(M.Color.FromArgb((byte)Math.Round(alpha*2.55),c.R,c.G,c.B));}
 M.ImageSource hiddenOverlayImage,hiddenOverlayCroppedImage;string hiddenOverlayImagePath,hiddenOverlayCropKey;
 string hiddenPointsKey;List<W.Point> hiddenPointsCache;
 void UpdateHiddenOverlayImage()
 {
  string path=opt.隐藏常显模式=="自定义图片"?(opt.隐藏常显图片??""):"";
  if(String.Equals(path,hiddenOverlayImagePath,StringComparison.OrdinalIgnoreCase))return;
  hiddenOverlayImage=hiddenOverlayCroppedImage=null;hiddenOverlayImagePath=path;hiddenOverlayCropKey=null;
  if(path.Length==0||!File.Exists(path))return;
  try{
   var bitmap=new System.Windows.Media.Imaging.BitmapImage();bitmap.BeginInit();bitmap.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
   bitmap.UriSource=new Uri(path,UriKind.Absolute);bitmap.EndInit();bitmap.Freeze();hiddenOverlayImage=bitmap;
  }catch{hiddenOverlayImage=null;}
 }
 List<W.Point> HiddenOverlayPoints()
 {
  string key=opt.隐藏常显像素??"";
  if(key==hiddenPointsKey&&hiddenPointsCache!=null)return hiddenPointsCache;
  hiddenPointsKey=key;hiddenPointsCache=new List<W.Point>();
  foreach(string pair in key.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)){
   string[] part=pair.Split(',');double x,y;
   if(part.Length==2&&Double.TryParse(part[0],NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&Double.TryParse(part[1],NumberStyles.Float,CultureInfo.InvariantCulture,out y))
    hiddenPointsCache.Add(new W.Point(Math.Max(0,Math.Min(1,x)),Math.Max(0,Math.Min(1,y))));
  }
  return hiddenPointsCache;
 }
 W.Rect HiddenImageArea(int w,int h)
 {
  double x=0,y=0,rw=1,rh=1;string[] part=(opt.隐藏常显图片区域??"").Split(',');
  if(part.Length==4){Double.TryParse(part[0],NumberStyles.Float,CultureInfo.InvariantCulture,out x);Double.TryParse(part[1],NumberStyles.Float,CultureInfo.InvariantCulture,out y);Double.TryParse(part[2],NumberStyles.Float,CultureInfo.InvariantCulture,out rw);Double.TryParse(part[3],NumberStyles.Float,CultureInfo.InvariantCulture,out rh);}
  x=Math.Max(0,Math.Min(1,x));y=Math.Max(0,Math.Min(1,y));rw=Math.Max(0.001,Math.Min(1-x,rw));rh=Math.Max(0.001,Math.Min(1-y,rh));
  return new W.Rect(x*w,y*h,Math.Max(1,rw*w),Math.Max(1,rh*h));
 }
 void DrawHiddenOverlayImage(M.DrawingContext d,double opacity,int w,int h)
 {
  if(hiddenOverlayImage==null||opacity<=0)return;
  W.Rect area=HiddenImageArea(w,h);
  string cropKey=opt.隐藏常显图片裁剪??"0,0,1,1";
  double cx=0,cy=0,cw=1,ch=1;string[] crop=cropKey.Split(',');
  if(crop.Length==4){Double.TryParse(crop[0],NumberStyles.Float,CultureInfo.InvariantCulture,out cx);Double.TryParse(crop[1],NumberStyles.Float,CultureInfo.InvariantCulture,out cy);Double.TryParse(crop[2],NumberStyles.Float,CultureInfo.InvariantCulture,out cw);Double.TryParse(crop[3],NumberStyles.Float,CultureInfo.InvariantCulture,out ch);}
  cx=Math.Max(0,Math.Min(1,cx));cy=Math.Max(0,Math.Min(1,cy));cw=Math.Max(0.001,Math.Min(1-cx,cw));ch=Math.Max(0.001,Math.Min(1-cy,ch));
  if(hiddenOverlayCroppedImage==null||hiddenOverlayCropKey!=cropKey){
   var bitmap=hiddenOverlayImage as BitmapSource;
   if(bitmap==null)return;
   int x=(int)Math.Floor(bitmap.PixelWidth*cx),y=(int)Math.Floor(bitmap.PixelHeight*cy);
   int width=Math.Max(1,Math.Min(bitmap.PixelWidth-x,(int)Math.Ceiling(bitmap.PixelWidth*cw)));
   int height=Math.Max(1,Math.Min(bitmap.PixelHeight-y,(int)Math.Ceiling(bitmap.PixelHeight*ch)));
   var cropped=new CroppedBitmap(bitmap,new W.Int32Rect(x,y,width,height));cropped.Freeze();
   hiddenOverlayCroppedImage=cropped;hiddenOverlayCropKey=cropKey;
  }
  double baseScale=Math.Min(area.Width/Math.Max(1,hiddenOverlayCroppedImage.Width),area.Height/Math.Max(1,hiddenOverlayCroppedImage.Height));
  double scale=baseScale*Math.Max(1,Math.Min(200,opt.隐藏常显图片大小))/100.0;
  double iw=hiddenOverlayCroppedImage.Width*scale,ih=hiddenOverlayCroppedImage.Height*scale;
  d.PushClip(new M.RectangleGeometry(area));d.PushOpacity(opacity/100.0);
  d.DrawImage(hiddenOverlayCroppedImage,new W.Rect(area.X+(area.Width-iw)/2,area.Y+(area.Height-ih)/2,iw,ih));
  d.Pop();d.Pop();
 }
 bool HasHiddenOverlayArtwork
 {
  get{
   if(opt.隐藏常显模式=="自定义图片")return hiddenOverlayImage!=null;
   if(opt.隐藏常显模式=="主界面像素")return HiddenOverlayPoints().Count>0;
   return false;
  }
 }
 bool HasPersistentHiddenVisual{get{return (opt.阅读边框&&opt.边框隐藏常显)||HasHiddenOverlayArtwork;}}
 double OpacityValue(bool followsText,double independent){return Math.Max(0,Math.Min(100,followsText?opt.文字不透明度:independent));}
 M.FontFamily renderFontFamily;string renderFontKey;
 M.FontFamily RenderFamily()
 {
  string key=Font.Name+"|"+(opt.字体文件??"");
  if(renderFontFamily==null||renderFontKey!=key)
  {
   renderFontFamily=null;
   if(!String.IsNullOrEmpty(opt.字体文件)&&File.Exists(opt.字体文件))try{renderFontFamily=new M.FontFamily(new Uri(Path.GetDirectoryName(opt.字体文件)+Path.DirectorySeparatorChar),"./#"+Font.Name);}catch{}
   if(renderFontFamily==null)renderFontFamily=new M.FontFamily(Font.Name);
   renderFontKey=key;
  }
  return renderFontFamily;
 }
 W.FontWeight RenderWeight(){switch(opt.字重){case "细体":return W.FontWeights.Light;case "中等":return W.FontWeights.Medium;case "半粗":return W.FontWeights.SemiBold;case "粗体":return W.FontWeights.Bold;case "特粗":return W.FontWeights.ExtraBold;default:return W.FontWeights.Normal;}}
 M.Typeface LineFace(){return new M.Typeface(RenderFamily(),Font.Italic?W.FontStyles.Italic:W.FontStyles.Normal,RenderWeight(),W.FontStretches.Normal);}
 M.FormattedText TypeText(string s,double pixels,double alpha){return new M.FormattedText(s,CultureInfo.CurrentCulture,W.FlowDirection.LeftToRight,LineFace(),Math.Max(1,pixels),Ink(opt.文字色,alpha),1.0);}
 M.FormattedText TypeLine(string s){return TypeText(s,Font.SizeInPoints*96/72,opt.文字不透明度);}
 M.FormattedText ChromeText(string s){return TypeText(s,Math.Max(10,Font.SizeInPoints*96/72*0.72),Math.Max(55,opt.文字不透明度));}
 M.FormattedText ChromeText(string s,string encoded){
  if(String.IsNullOrWhiteSpace(encoded))return ChromeText(s);
  var style=ReadChromeStyle(opt,encoded);
  M.FontFamily family;
  try{family=new M.FontFamily(style.Family);}catch{family=RenderFamily();}
  var face=new M.Typeface(family,style.Italic?W.FontStyles.Italic:W.FontStyles.Normal,style.Bold?W.FontWeights.Bold:W.FontWeights.Normal,W.FontStretches.Normal);
  return new M.FormattedText(s,CultureInfo.CurrentCulture,W.FlowDirection.LeftToRight,face,Math.Max(8,style.Points*96/72),Ink(style.Color,Math.Max(55,opt.文字不透明度)),1.0);
 }
 double LineWidth(string s)
 {
  if(opt.字矩==0)return TypeLine(s).WidthIncludingTrailingWhitespace;
  int[] offsets=StringInfo.ParseCombiningCharacters(s??"");
  if(offsets.Length==0)return 0;
  double width=0;
  for(int i=0;i<offsets.Length;i++)
  {
   int end=i+1<offsets.Length?offsets[i+1]:s.Length;
   width+=TypeLine(s.Substring(offsets[i],end-offsets[i])).WidthIncludingTrailingWhitespace;
   if(i+1<offsets.Length)width+=opt.字矩;
  }
  return Math.Max(0,width);
 }
 int Fit(int start,int limit){return FitText(body,start,limit);}
 int FitText(string text,int start,int limit){
 if(limit<=start)return start;
 int chars=Math.Max(1,Math.Min(limit-start,ContentWidth));
 if(start+chars<limit&&char.IsHighSurrogate(text[start+chars-1]))chars++;
 var part=text.Substring(start,chars);
 var offsets=StringInfo.ParseCombiningCharacters(part);
 int units=offsets.Length,lo=0,probe=Math.Min(units,8),high=units,available=Math.Max(0,ContentWidth-10-Gutter);
 Func<int,bool> fits=delegate(int count){
  int length=count==units?part.Length:offsets[count];
  return LineWidth(part.Substring(0,length))<=available;
 };
 // Most rows contain only a few dozen glyphs. Exponential probing avoids
 // shaping hundreds of unnecessary characters on every backward-page lookup.
 while(probe<units&&fits(probe)){lo=probe;probe=Math.Min(units,probe*2);}
 if(fits(probe))lo=probe;
 else{
  high=probe-1;
  while(lo<high){int mid=(lo+high+1)/2;if(fits(mid))lo=mid;else high=mid-1;}
 }
 lo=Math.Max(1,lo);
 int stop=start+(lo==offsets.Length?part.Length:offsets[lo]);
 if(stop<limit&&lo>1&&"，。；：！？、）》】”’…,.!?".IndexOf(text[stop])>=0)stop=start+offsets[lo-1];
 return stop;}
 bool PieceHighlighted(string s,int start,int length)
 {
  if(highlight.Length==0)return false;
  int from=Math.Max(0,start-highlight.Length+1);
  for(int k=from;k<start+length&&k+highlight.Length<=s.Length;k++)
   if(k<start+length&&k+highlight.Length>start&&String.Compare(s,k,highlight,0,highlight.Length,StringComparison.OrdinalIgnoreCase)==0)return true;
  return false;
 }
 void DrawSpacedEffects(M.DrawingContext d,string s,int[] offsets,double x,double y)
 {
  if(opt.FontShadow)
  {
   M.Brush shadow=Ink(opt.FontShadowColor,OpacityValue(opt.FontShadowFollowText,opt.FontShadowOpacity));
   double px=x+opt.FontShadowOffset,py=y+opt.FontShadowOffset;
   for(int i=0;i<offsets.Length;i++)
   {
    int end=i+1<offsets.Length?offsets[i+1]:s.Length;string piece=s.Substring(offsets[i],end-offsets[i]);
    M.FormattedText t=TypeLine(piece);t.SetForegroundBrush(shadow);d.DrawText(t,new W.Point(px,py));
    px+=t.WidthIncludingTrailingWhitespace+(i+1<offsets.Length?opt.字矩:0);
   }
  }
  if(opt.FontOutline)
  {
   M.Brush penBrush=Ink(opt.FontOutlineColor,OpacityValue(opt.FontOutlineFollowText,opt.FontOutlineOpacity));
   M.Pen pen=new M.Pen(penBrush,Math.Max(0.01,Math.Min(8,opt.FontOutlineWidth)));
   double px=x;
   for(int i=0;i<offsets.Length;i++)
   {
    int end=i+1<offsets.Length?offsets[i+1]:s.Length;string piece=s.Substring(offsets[i],end-offsets[i]);
    M.FormattedText t=TypeLine(piece);d.DrawGeometry(null,pen,t.BuildGeometry(new W.Point(px,y)));
    px+=t.WidthIncludingTrailingWhitespace+(i+1<offsets.Length?opt.字矩:0);
   }
  }
 }
 double DrawGlyphs(M.DrawingContext d,string s,M.FormattedText line,int[] offsets,double x,double y,M.Brush accent)
 {
  if(offsets==null){
   if(highlight.Length>0)for(int k=0;(k=s.IndexOf(highlight,k,StringComparison.OrdinalIgnoreCase))>=0;k+=highlight.Length)line.SetForegroundBrush(accent,k,highlight.Length);
   d.DrawText(line,new W.Point(x,y));
   return line.WidthIncludingTrailingWhitespace;
  }
  double mainX=x;
  for(int i=0;i<offsets.Length;i++)
  {
   int end=i+1<offsets.Length?offsets[i+1]:s.Length;string piece=s.Substring(offsets[i],end-offsets[i]);
   M.FormattedText t=TypeLine(piece);if(PieceHighlighted(s,offsets[i],end-offsets[i]))t.SetForegroundBrush(accent);
   d.DrawText(t,new W.Point(mainX,y));
   mainX+=t.WidthIncludingTrailingWhitespace+(i+1<offsets.Length?opt.字矩:0);
  }
  return mainX-x;
 }
 bool HasUnderline{get{return !String.IsNullOrEmpty(opt.下划线样式)&&opt.下划线样式!="无";}}
 double UnderlineThickness{get{return Math.Max(1,Math.Min(1000,opt.下划线高度));}}
 double UnderlineDistance{get{return Math.Max(0,Math.Min(10000,opt.下划线距离));}}
 double UnderlineAlpha{get{return OpacityValue(opt.下划线跟随文字透明度,opt.下划线不透明度);}}
 double UnderlineGap{get{return Math.Max(0,Math.Min(1000,opt.下划线间隔));}}
 // 高度只控制线宽，波浪振幅与波长不再随“下划线高度”变化。
 double WaveAmplitude{get{return 2;}}
 double WaveLength{get{return 10+UnderlineGap;}}
 double UnderlineDepth{get{
  if(opt.下划线样式=="双横线")return 2*UnderlineThickness+2;
  return UnderlineThickness+(opt.下划线样式=="波浪线"?WaveAmplitude:0);
 }}
 // 留出固定的装饰空间，滚动中不随末行出现或消失改变窗口尺寸。
 int underlineSpace,underlineFooterGap;
 void UpdateBottomPadding(int requested){
  padBottom=requested;
  underlineSpace=underlineFooterGap=0;
  int corner=0;
  if(HasUnderline){
   underlineSpace=(int)Math.Ceiling(UnderlineDistance+UnderlineDepth);
   corner=(int)Math.Ceiling(Math.Max(0,Math.Min(40,opt.圆角半径)-Math.Min(padLeft,padRight)-5));
   // 有页脚时，正文下划线在页脚上方，页脚自己的下划线仍使用下边距。
   if(HasFooterContent)underlineFooterGap=underlineSpace+corner;
  }
  int progress=ProgressLayoutExtent();
  if(opt.进度条位置!="下")progress=0;
  int required=Math.Max(requested,progress);
  if(HasUnderline){
   int underlineNeed=underlineSpace+(progress>0?Math.Max(corner,progress):corner);
   required=Math.Max(requested,underlineNeed);
  }
  padBottom=underlineFooterGap+required;
 }
 int ProgressLayoutExtent(){
  if(!opt.显示进度条||OpacityValue(opt.进度条跟随文字透明度,opt.进度条不透明度)<=0)return 0;
  // 与绘制时的粗细上限一致，额外留出 4 px，进度条不会压住正文或页眉页脚。
  return (int)Math.Ceiling(Math.Max(1,Math.Min(200,opt.进度条高度)))+4;
 }
 void ReserveProgressPadding(int requestedTop,int requestedLeft,int requestedRight){
  int extent=ProgressLayoutExtent();
  if(extent<=0)return;
  if(opt.进度条位置=="上")padTop=Math.Max(requestedTop,extent);
  else if(opt.进度条位置=="左")padLeft=Math.Max(requestedLeft,extent);
  else if(opt.进度条位置=="右")padRight=Math.Max(requestedRight,extent);
 }
 void DrawUnderline(M.DrawingContext d,double x,double y,M.FormattedText measure,double width,double bottom=Double.PositiveInfinity)
 {
  if(!HasUnderline||width<=0)return;
  string style=opt.下划线样式;
  M.Brush ink=Ink(opt.下划线颜色,UnderlineAlpha);
  double thickness=UnderlineThickness;
  double top=Math.Min(Math.Round(y+measure.Baseline+UnderlineDistance),Math.Floor(bottom-UnderlineDepth));
  double firstCenter=top+thickness/2.0,end=x+width;
  if(style=="双横线"){
   double secondCenter=top+thickness+2+thickness/2.0;
   d.DrawLine(new M.Pen(ink,thickness),new W.Point(x,firstCenter),new W.Point(end,firstCenter));
   d.DrawLine(new M.Pen(ink,thickness),new W.Point(x,secondCenter),new W.Point(end,secondCenter));
   return;
  }
  if(style=="波浪线"){
   double amplitude=WaveAmplitude;
   double wavelength=WaveLength;
   var wave=new M.StreamGeometry();
   using(var geometry=wave.Open()){
    geometry.BeginFigure(new W.Point(x,firstCenter),false,false);
    for(double px=x+1;px<=end;px+=1)
     geometry.LineTo(new W.Point(px,firstCenter+amplitude*Math.Sin((px-x)/wavelength*Math.PI*2)),true,false);
   }
   d.DrawGeometry(null,new M.Pen(ink,thickness){LineJoin=M.PenLineJoin.Round,StartLineCap=M.PenLineCap.Round,EndLineCap=M.PenLineCap.Round},wave);
   return;
  }
  var pen=new M.Pen(ink,thickness){DashCap=M.PenLineCap.Flat};
  double unit=Math.Max(0.01,thickness),gap=UnderlineGap/unit;
  if(style=="短虚线")pen.DashStyle=new M.DashStyle(new double[]{2/unit,gap},0);
  else if(style=="长虚线")pen.DashStyle=new M.DashStyle(new double[]{7/unit,gap},0);
  else if(style=="大间隔虚线")pen.DashStyle=new M.DashStyle(new double[]{12/unit,Math.Max(6,UnderlineGap*3)/unit},0);
  else if(style=="点-短线")pen.DashStyle=new M.DashStyle(new double[]{1/unit,gap,4/unit,gap},0);
  else if(style=="点-点-短线")pen.DashStyle=new M.DashStyle(new double[]{1/unit,gap,1/unit,gap,4/unit,gap},0);
  d.DrawLine(pen,new W.Point(x,firstCenter),new W.Point(end,firstCenter));
 }
 // 字体行框含空白，末行只差一像素时检查裁剪线下实际存在的字形墨迹。
 // 复用同一组字形，逐字排版、字体回退和小数滚动均与正文一致。
 byte[] glyphScan=new byte[0];
 bool GlyphsCutAtBottom(M.DrawingGroup glyphs,W.Rect clip)
 {
  W.Rect bounds=glyphs.Bounds;
  if(bounds.IsEmpty||bounds.Bottom+1<=clip.Bottom)return false;
  if(bounds.Top>=clip.Bottom)return true;
  double left=Math.Max(clip.Left,Math.Floor(bounds.Left)-1);
  int w=(int)(Math.Min(clip.Right,Math.Ceiling(bounds.Right)+1)-left);
  if(w<=0)return false;
  int h=(int)Math.Ceiling(bounds.Bottom-clip.Bottom)+1;
  var visual=new M.DrawingVisual();
  SetPageTextOptions(visual);
  using(var dc=visual.RenderOpen()){
   dc.PushTransform(new M.TranslateTransform(-left,-clip.Bottom));
   dc.DrawDrawing(glyphs);
   dc.Pop();
  }
  var strip=new RenderTargetBitmap(w,h,96,96,M.PixelFormats.Pbgra32);
  strip.Render(visual);
  int bytes=w*h*4;
  if(glyphScan.Length<bytes)glyphScan=new byte[bytes];
  strip.CopyPixels(glyphScan,w*4,0);
  for(int i=3;i<bytes;i+=4)if(glyphScan[i]!=0)return true;
  return false;
 }
 void DrawBodyLine(M.DrawingContext d,string s,M.FormattedText t,double x,double y,M.Brush accent,W.Rect textClip)
 {
  if(s.Length==0)return;
  int[] offsets=opt.字矩==0?null:StringInfo.ParseCombiningCharacters(s);
  M.DrawingGroup glyphs=null;
  double width=0;
  bool cut=false;
  if((HasUnderline||opt.FontShadow||opt.FontOutline)&&y+t.Height*1.5>=textClip.Bottom){
   glyphs=new M.DrawingGroup();
   using(var dc=glyphs.Open())width=DrawGlyphs(dc,s,t,offsets,x,y,accent);
   cut=GlyphsCutAtBottom(glyphs,textClip);
  }
  if(cut)d.PushClip(new M.RectangleGeometry(new W.Rect(0,0,textClip.Right+padRight,textClip.Bottom)));
  if(offsets!=null)DrawSpacedEffects(d,s,offsets,x,y);
  else{
   if(opt.FontShadow){
    var shadow=TypeLine(s);
    shadow.SetForegroundBrush(Ink(opt.FontShadowColor,OpacityValue(opt.FontShadowFollowText,opt.FontShadowOpacity)));
    double offset=opt.FontShadowOffset;
    d.DrawText(shadow,new W.Point(x+offset,y+offset));
   }
   if(opt.FontOutline){var outline=t.BuildGeometry(new W.Point(x,y));d.DrawGeometry(null,new M.Pen(Ink(opt.FontOutlineColor,OpacityValue(opt.FontOutlineFollowText,opt.FontOutlineOpacity)),Math.Max(0.01,Math.Min(8,opt.FontOutlineWidth))),outline);}
  }
  if(cut)d.Pop();
  d.PushClip(new M.RectangleGeometry(textClip));
  if(glyphs!=null)d.DrawDrawing(glyphs);
  else width=DrawGlyphs(d,s,t,offsets,x,y,accent);
  d.Pop();
  if(!cut&&HasUnderline)DrawUnderline(d,x,y,t,width,textClip.Bottom+underlineSpace);
 }
 int pageCacheVersion=-1,pageCacheBodyLength,pageCacheHeight,pageCacheWidth,pageCacheFontSize;
 double pageCacheStep,pageCacheGap,pageCacheCharGap;
 string pageCacheFont="";bool pageCacheWrap,pageCacheContinuous;int pageCacheIndent,cachedTotalPages=1,cachedCurrentPage=1;
 readonly System.Collections.Generic.List<int> pageStarts=new System.Collections.Generic.List<int>();
 int pageLayoutGeneration;double cachedRowsPerChar=0.000001;
 void UpdateCurrentPage(){cachedCurrentPage=body.Length==0?1:Math.Max(1,Math.Min(cachedTotalPages,1+(int)Math.Floor((double)cachedTotalPages*Math.Max(0,Math.Min(pos,body.Length))/body.Length)));}
 static double EstimatedGlyphUnits(char c)
 {
  if(c=='\r'||c=='\n')return 0;
  if(c=='\t')return 2.0;
  if(c<=0x7f)return char.IsWhiteSpace(c)?0.35:(char.IsUpper(c)?0.62:0.56);
  if(c>=0x2e80)return 1.0;
  return 0.72;
 }
 void EnsurePageStats()
 {
  int fontSize=(int)Math.Round(Font.SizeInPoints*100);
  string fontKey=Font.Name+"|"+(Font.Bold?"B":"")+(Font.Italic?"I":"")+"|"+(opt.字体文件??"");
  if(pageCacheVersion==bodyVersion&&pageCacheBodyLength==body.Length&&pageCacheHeight==BodyTextHeight&&pageCacheStep==Step&&pageCacheGap==opt.段矩&&pageCacheCharGap==opt.字矩&&pageCacheWidth==ContentWidth&&pageCacheFont==fontKey&&pageCacheFontSize==fontSize&&pageCacheContinuous==opt.不留空行&&pageCacheWrap==opt.自动换行&&pageCacheIndent==opt.首行缩进){UpdateCurrentPage();return;}
  double em=Math.Max(1,Font.SizeInPoints*96/72),effective=Math.Max(1,em+opt.字矩);
  double capacity=Math.Max(1,(ContentWidth-10-Gutter)/effective);
  double averageUnits=1;int samples=0;double sampledUnits=0;int stride=Math.Max(1,body.Length/4096);
  for(int i=0;i<body.Length&&samples<4096;i+=stride){char c=body[i];if(c=='\r'||c=='\n')continue;sampledUnits+=EstimatedGlyphUnits(c);samples++;}
  if(samples>0)averageUnits=Math.Max(0.25,sampledUnits/samples);
  long sampleChars=0;double sampleRows=0;int paragraphCount=Math.Max(1,starts.Count),paragraphStride=Math.Max(1,paragraphCount/256);
  for(int si=0;si<starts.Count;si+=paragraphStride){int start=starts[si],limit=si+1<starts.Count?starts[si+1]-1:body.Length,length=Math.Max(0,limit-start);sampleChars+=length;sampleRows+=Math.Max(1,Math.Ceiling(length*averageUnits/capacity));}
  double rowsPerChar=sampleChars>0?sampleRows/sampleChars:Math.Max(0.000001,averageUnits/capacity);if(opt.不留空行){rowsPerChar=Math.Max(0.000001,averageUnits/capacity);paragraphCount=1;}cachedRowsPerChar=rowsPerChar;
  double totalRows=Math.Max(1,Math.Ceiling(body.Length*rowsPerChar));int viewport=BodyTextHeight;
  if(ParagraphAdvance==Step)cachedTotalPages=Math.Max(1,(int)Math.Ceiling(totalRows/Math.Max(1,viewport/Step)));
  else cachedTotalPages=Math.Max(1,(int)Math.Ceiling((totalRows*Step+Math.Max(0,paragraphCount-1)*(ParagraphAdvance-Step))/Math.Max(Step,viewport-Step*0.5)));
  pageLayoutGeneration++;
  UpdateCurrentPage();
  pageCacheVersion=bodyVersion;pageCacheBodyLength=body.Length;pageCacheHeight=BodyTextHeight;pageCacheStep=Step;pageCacheGap=opt.段矩;pageCacheCharGap=opt.字矩;pageCacheWidth=ContentWidth;pageCacheFont=fontKey;pageCacheFontSize=fontSize;pageCacheWrap=opt.自动换行;pageCacheContinuous=opt.不留空行;pageCacheIndent=opt.首行缩进;
 }
 void BuildPageStarts(int start,int end,System.Collections.Generic.List<int> output)
 {
  output.Clear();
  if(start>=end){output.Add(start);return;}
  int p=start;
  while(p<end)
  {
   output.Add(p);
   int current=p,rowTop=0;
   while(true)
   {
    int next=LayoutRow(current,false);
    if(next<=current||next>=end){p=end;break;}
    int advance=IsParagraphStart(next)?ParagraphAdvance:Step;
    if(rowTop+advance+Step>BodyTextHeight){p=next;break;}
    rowTop+=advance;current=next;
   }
  }
 }
 int chapterCacheGeneration=-1,chapterCacheStart=-1,chapterCacheEnd=-1;
 readonly System.Collections.Generic.List<int> chapterPageStarts=new System.Collections.Generic.List<int>();
 void EnsureChapterPages(int start,int end)
 {
  EnsurePageStats();
  if(chapterCacheGeneration==pageLayoutGeneration&&chapterCacheStart==start&&chapterCacheEnd==end)return;
  BuildPageStarts(start,end,chapterPageStarts);chapterCacheGeneration=pageLayoutGeneration;chapterCacheStart=start;chapterCacheEnd=end;
 }
 string CurrentChapterPageText()
 {
  EnsurePageStats();
  ChapterHeading[] chapters=ChapterMatches();int start=0,end=body.Length;
  if(chapters.Length==0)return cachedCurrentPage+"/"+cachedTotalPages;
  for(int i=0;i<chapters.Length;i++)
  {
   if(chapters[i].Index<=pos)start=chapters[i].Index;
   else{end=chapters[i].Index;break;}
  }
  EnsureChapterPages(start,end);
  int low=0,high=chapterPageStarts.Count;while(low<high){int mid=(low+high)/2;if(chapterPageStarts[mid]<=pos)low=mid+1;else high=mid;}
  return Math.Max(1,Math.Min(chapterPageStarts.Count,low))+"/"+chapterPageStarts.Count;
 }
 string BookTitle()
 {
  if(book==null)return "";
  string title=(string)book.Attribute("title");if(!String.IsNullOrWhiteSpace(title))return title.Trim();
  string file=(string)book.Attribute("file")??"";
  return Path.GetFileNameWithoutExtension(file);
 }
 string ChapterName(ChapterHeading[] chapters,int current)
 {
  if(chapters.Length==0)return "正文";
  if(current<0)return "卷首";
  return chapters[current].Value.Trim(' ','　','#');
 }
 string ChromeValue(string option)
 {
  switch(option)
  {
   case "书名":return BookTitle();
   case "章节":{ChapterHeading[] chapters=ChapterMatches();int current=-1;for(int i=0;i<chapters.Length;i++){if(chapters[i].Index<=pos)current=i;else break;}return ChapterName(chapters,current);}
   case "时间":return DateTime.Now.ToString("HH:mm");
   case "页码":EnsurePageStats();return cachedCurrentPage.ToString();case "总页数":EnsurePageStats();return cachedTotalPages.ToString();
   case "阅读进度":return body.Length==0?"0.0%":(100.0*pos/body.Length).ToString("0.0")+"%";
   case "章节序号":{ChapterHeading[] chapters=ChapterMatches();int current=-1;for(int i=0;i<chapters.Length;i++){if(chapters[i].Index<=pos)current=i;else break;}return current<0?"0":(current+1).ToString();}
   case "章节总数":return ChapterMatches().Length.ToString();
   case "目前页数/当前章页数":return CurrentChapterPageText();
   default:return "";
  }
 }
 double ChromePositionX(string position,double x,double textW,double width)
 {
  if(position=="中")return x+(textW-width)/2;
  if(position=="右")return Math.Max(x+5,x+textW-width-5);
  return x+5;
 }
 void DrawChromeItem(M.DrawingContext d,string option,string encodedStyle,string position,double x,int textW,double bandTop,int bandHeight)
 {
  if(String.IsNullOrEmpty(option))return;
  string value=ChromeValue(option);if(value.Length==0)return;
  M.FormattedText t=ChromeText(value,encodedStyle);
  if(t.Width>textW){t.MaxTextWidth=Math.Max(8,textW);t.MaxLineCount=1;t.Trimming=W.TextTrimming.CharacterEllipsis;}
  double tx=ChromePositionX(position,x,textW,t.Width);
  W.Point at=new W.Point(tx,bandTop+(bandHeight-t.Height)/2);
  if(opt.FontShadow){
   M.FormattedText shadow=ChromeText(value,encodedStyle);
   if(shadow.Width>textW){shadow.MaxTextWidth=Math.Max(8,textW);shadow.MaxLineCount=1;shadow.Trimming=W.TextTrimming.CharacterEllipsis;}
   shadow.SetForegroundBrush(Ink(opt.FontShadowColor,OpacityValue(opt.FontShadowFollowText,opt.FontShadowOpacity)));
   d.DrawText(shadow,new W.Point(at.X+opt.FontShadowOffset,at.Y+opt.FontShadowOffset));
  }
  if(opt.FontOutline){
   M.Pen pen=new M.Pen(Ink(opt.FontOutlineColor,OpacityValue(opt.FontOutlineFollowText,opt.FontOutlineOpacity)),Math.Max(0.01,Math.Min(8,opt.FontOutlineWidth)));
   d.DrawGeometry(null,pen,t.BuildGeometry(at));
  }
  d.DrawText(t,at);
  DrawUnderline(d,at.X,at.Y,t,t.Width);
 }
 void DrawChrome(M.DrawingContext d,int textW,int panelTop,int panelBottom,int x)
 {
  if(HasHeaderContent)
  {
   DrawChromeItem(d,opt.页眉左,opt.页眉左样式,"左",x,textW,panelTop,HeaderBand);
   DrawChromeItem(d,opt.页眉中,opt.页眉中样式,"中",x,textW,panelTop,HeaderBand);
   DrawChromeItem(d,opt.页眉右,opt.页眉右样式,"右",x,textW,panelTop,HeaderBand);
  }
  if(HasFooterContent)
  {
   double top=panelBottom-FooterBand;
   DrawChromeItem(d,opt.页脚左,opt.页脚左样式,"左",x,textW,top,FooterBand);
   DrawChromeItem(d,opt.页脚中,opt.页脚中样式,"中",x,textW,top,FooterBand);
   DrawChromeItem(d,opt.页脚右,opt.页脚右样式,"右",x,textW,top,FooterBand);
  }
 }
 static void SetPageTextOptions(M.DrawingVisual visual){
 // 分层窗口的背景带 Alpha。ClearType 会按子像素生成彩色/黑色掩码，
 // 字距非零逐字绘制时尤其容易在字形间露出矩形黑块；统一使用灰度抗锯齿。
 M.TextOptions.SetTextFormattingMode(visual,M.TextFormattingMode.Display);
 M.TextOptions.SetTextRenderingMode(visual,M.TextRenderingMode.Grayscale);
 M.TextOptions.SetTextHintingMode(visual,M.TextHintingMode.Fixed);
 }
 RenderTargetBitmap PaintPage(int w,int h){
 var visual=new M.DrawingVisual();
 SetPageTextOptions(visual);
 var accent=Ink(opt.高亮色,opt.文字不透明度);
 using(var d=visual.RenderOpen()){
 bool hidden=ContentHidden;
 bool persistentHidden=hidden&&HasPersistentHiddenVisual;
 // The outer ring uses one near-white alpha step: invisible for mouse hit testing,
 // without introducing a black premultiplied edge around the panel.
 var clear=new M.SolidColorBrush(M.Color.FromArgb(1,255,255,255));
 if(!hidden||persistentHidden)d.DrawRectangle(clear,null,new W.Rect(0,0,w,h));
 int ml=Math.Max(0,marginLeft),mt=Math.Max(0,marginTop),mr=Math.Max(0,marginRight),mb=Math.Max(0,marginBottom);
 int panelW=Math.Max(1,w-ml-mr),panelH=Math.Max(1,h-mt-mb);
 int textW=Math.Max(1,panelW-padLeft-padRight),textH=Math.Max(1,panelH-padTop-padBottom);
 int headerH=HeaderBand,footerH=FooterBand,bodyTop=mt+padTop+headerH,bodyH=BodyTextHeight;
 double backgroundAlpha=OpacityValue(opt.背景跟随文字透明度,opt.不透明度);
 var bg=backgroundAlpha<=0?clear:Ink(opt.背景色,backgroundAlpha);
 double radius=Math.Max(0,Math.Min(opt.圆角半径,Math.Min(panelW,panelH)/2.0));
 if(!hidden)d.DrawGeometry(bg,null,new M.RectangleGeometry(new W.Rect(ml,mt,panelW,panelH),radius,radius));
 if(persistentHidden){
  double overlayAlpha=Math.Max(0,Math.Min(100,opt.隐藏常显不透明度));
  if(opt.隐藏常显模式=="自定义图片"&&hiddenOverlayImage!=null){
   DrawHiddenOverlayImage(d,overlayAlpha,w,h);
  }else if(opt.隐藏常显模式=="主界面像素"){
   M.Brush pixelBrush=Ink(opt.隐藏常显颜色,overlayAlpha);
   double pixelSize=Math.Max(1,Math.Min(20,opt.隐藏常显像素粗细));
   foreach(W.Point point in HiddenOverlayPoints())d.DrawRectangle(pixelBrush,null,new W.Rect(point.X*w-(pixelSize-1)/2,point.Y*h-(pixelSize-1)/2,pixelSize,pixelSize));
  }
  if(opt.阅读边框&&opt.边框隐藏常显){
   double hiddenBorderAlpha=OpacityValue(opt.阅读边框跟随文字透明度,opt.阅读边框不透明度);
   if(hiddenBorderAlpha>0)DrawFrame(d,ml,mt,panelW,panelH,radius,Math.Max(0,opt.阅读边框高度),opt.阅读边框颜色,hiddenBorderAlpha);
  }
 }
 if(!hidden){
 if(opt.阅读边框){
  double borderAlpha=OpacityValue(opt.阅读边框跟随文字透明度,opt.阅读边框不透明度);
  if(borderAlpha>0)DrawFrame(d,ml,mt,panelW,panelH,radius,Math.Max(0,opt.阅读边框高度),opt.阅读边框颜色,borderAlpha);
 }
 DrawChrome(d,textW,mt+padTop,mt+panelH-padBottom+underlineFooterGap,ml+padLeft+Gutter+1);
 var textClip=new W.Rect(ml+padLeft,bodyTop,textW,bodyH);
 // Base glyphs stay inside textClip. Decorative layers may use the adjacent
 // content-margin space but never paint over an enabled header or footer.
 int effectTop=bodyTop-(headerH>0?0:padTop);
 int effectBottom=bodyTop+bodyH+(footerH>0?underlineFooterGap:padBottom);
 var effectClip=new W.Rect(ml,effectTop,panelW,Math.Max(1,effectBottom-effectTop));
 d.PushClip(new M.RectangleGeometry(effectClip,radius,radius));
 if(IsHorizontalScroll){
  double y=bodyTop+(bodyH-TypeLine(" ").Height)/2,startX=ml+padLeft+Gutter+5;
  for(int i=0;i<rows.Count;i++){
   string s=rows[i];var measure=TypeLine(s);
   double x=startX+i*HorizontalScrollDistance-pixelOffset;
   if(x+measure.Width<startX||x>startX+textW)continue;
   DrawBodyLine(d,s,measure,x,y,accent,textClip);
  }
 }else{
  for(int i=0;i<rows.Count&&i<rowOffsets.Count&&rowOffsets[i]-pixelOffset<bodyH;i++){
   string s=rows[i];var t=TypeLine(s);double y=bodyTop+rowOffsets[i]-pixelOffset+(Step-t.Height)/2;
   if(Gutter>0&&rowIds[i]>=0){var n=TypeLine((rowIds[i]+1).ToString());n.SetForegroundBrush(accent);d.DrawText(n,new W.Point(ml+padLeft+4,y));}
   var textPoint=new W.Point(ml+padLeft+Gutter+5,y);
   DrawBodyLine(d,s,t,textPoint.X,y,accent,textClip);
  }
 }
 d.Pop();
 double wipe=WipeProgress();
 int wipeLeft=ml+padLeft,wipeRight=wipeLeft+textW;
 if(wipeOldPage!=null&&wipe<1){
  if(WipeHorizontal){
   double wipeX=wipeLeft+textW*wipe,overlayW=Math.Max(0,wipeRight-wipeX);
   if(overlayW>0){d.PushClip(new M.RectangleGeometry(new W.Rect(wipeX,bodyTop,overlayW,bodyH)));d.DrawImage(wipeOldPage,new W.Rect(0,0,w,h));d.Pop();}
  }else{
   double wipeY=bodyTop+bodyH*wipe,overlayH=Math.Max(0,bodyTop+bodyH-wipeY);
   if(overlayH>0){d.PushClip(new M.RectangleGeometry(new W.Rect(wipeLeft,wipeY,textW,overlayH)));d.DrawImage(wipeOldPage,new W.Rect(0,0,w,h));d.Pop();}
  }
 }
 if(wipeOldPage!=null){
  var wipePen=new M.Pen(Ink(opt.擦除线颜色,OpacityValue(opt.擦除线跟随文字透明度,opt.擦除线不透明度)),2);
  if(WipeHorizontal){double wipeX=wipeLeft+textW*wipe;d.DrawLine(wipePen,new W.Point(wipeX,bodyTop),new W.Point(wipeX,bodyTop+bodyH));}
  else{double wipeY=bodyTop+bodyH*wipe;d.DrawLine(wipePen,new W.Point(wipeLeft,wipeY),new W.Point(wipeRight,wipeY));}
 }
 double progressAlpha=OpacityValue(opt.进度条跟随文字透明度,opt.进度条不透明度);
 if(opt.显示进度条&&progressAlpha>0){
  bool vertical=opt.进度条位置=="左"||opt.进度条位置=="右";
  bool reverse=opt.进度条方向=="从右到左"||opt.进度条方向=="从下到上";
  double thickness=Math.Max(1,Math.Min(opt.进度条高度,Math.Max(1,(vertical?panelW:panelH)-4)));
  double left=vertical?(opt.进度条位置=="左"?ml+2:ml+panelW-thickness-2):ml+padLeft+5;
  double top=vertical?mt+2:(opt.进度条位置=="上"?mt+2:mt+panelH-thickness-2);
  double width=vertical?thickness:Math.Max(1,textW-10),height=vertical?Math.Max(1,panelH-4):thickness;
  double progress=body.Length<=1?1:Math.Max(0,Math.Min(1,pos/(double)(body.Length-1)));
  double alpha=progressAlpha;
  d.DrawRoundedRectangle(Ink(opt.进度条颜色,alpha*0.22),null,new W.Rect(left,top,width,height),thickness/2,thickness/2);
  double filled=(vertical?height:width)*progress;
  if(filled>0){
   var fill=vertical?new W.Rect(left,top+(reverse?height-filled:0),width,filled):new W.Rect(left+(reverse?width-filled:0),top,filled,height);
   d.DrawRoundedRectangle(Ink(opt.进度条颜色,alpha),null,fill,thickness/2,thickness/2);
  }
 }
 }
 if(!hidden&&pickingHiddenPixels){
  M.Brush pickBrush=Ink(opt.隐藏常显颜色,opt.隐藏常显不透明度);
  double pixelSize=Math.Max(1,Math.Min(20,opt.隐藏常显像素粗细));
  foreach(W.Point point in HiddenOverlayPoints())d.DrawRectangle(pickBrush,null,new W.Rect(point.X*w-(pixelSize-1)/2,point.Y*h-(pixelSize-1)/2,pixelSize,pixelSize));
 }
 if(!hidden&&selectingHiddenImageArea){
  DrawHiddenOverlayImage(d,100,w,h);
  W.Rect area=HiddenImageArea(w,h);
  d.DrawRectangle(null,new M.Pen(Ink(opt.高亮色,100),1.5),new W.Rect(area.X+0.75,area.Y+0.75,Math.Max(1,area.Width-1.5),Math.Max(1,area.Height-1.5)));
 }
 if(!userAwayHidden){
 if(previewOuter)DrawFrame(d,0,0,w,h,0,1,Color.Red);
 if(previewPanel)DrawFrame(d,ml,mt,panelW,panelH,radius,1,Color.Red);
 else if(cue.Enabled)DrawRunningFrame(d,ml,mt,panelW,panelH,radius,opt.边线高度,opt.边线长度,opt.边线颜色一,opt.边线颜色二,CuePhase);
 }
 }
 var result=new RenderTargetBitmap(w,h,96,96,M.PixelFormats.Pbgra32);result.Render(visual);return result;}
 static void DrawFrame(M.DrawingContext d,int left,int top,int w,int h,double radius,double thickness,Color color,double opacity=100){
 double size=Math.Min(thickness,Math.Min(w,h)/2.0),r=Math.Max(0,radius-size/2);
 d.DrawRoundedRectangle(null,new M.Pen(Ink(color,opacity),size),new W.Rect(left+size/2,top+size/2,w-size,h-size),r,r);
 }
 static void DrawRunningFrame(M.DrawingContext d,int left,int top,int w,int h,double radius,int thickness,int segmentLength,Color first,Color second,double phase){
 double size=Math.Max(1,Math.Min(thickness,Math.Min(w,h)/2.0)),r=Math.Max(0,radius-size/2);
 var rect=new W.Rect(left+size/2,top+size/2,w-size,h-size);
 d.DrawRoundedRectangle(null,new M.Pen(Ink(second,100),size),rect,r,r);
 double dash=Math.Max(0.5,segmentLength/size);
 var moving=new M.Pen(Ink(first,100),size){DashStyle=new M.DashStyle(new double[]{dash,dash},phase),DashCap=M.PenLineCap.Flat};
 d.DrawRoundedRectangle(null,moving,rect,r,r);
 }
 // 重排时只让排版读取目标边界，原生窗口保持上一帧，直到新位图准备好。
 void LayoutWindow(Point location,int width,Action layout){
  var previous=pendingBounds;
  pendingBounds=new Rectangle(location,new Size(width,TextHeight+padTop+padBottom+marginTop+marginBottom));
  try{layout();}finally{pendingBounds=previous;}
 }
 void Repaint(){
 if(!IsHandleCreated||!Visible||IsDisposed||rows.Count==0||suppressRepaint)return;
 int w=ContentWidth+padLeft+padRight+Math.Max(0,marginLeft)+Math.Max(0,marginRight);
 SyncPointer();
 int h=pendingBounds.HasValue?pendingBounds.Value.Height:TextHeight+padTop+padBottom+marginTop+marginBottom;
 Point pt=pendingBounds.HasValue?pendingBounds.Value.Location:Location;
 var page=PaintPage(w,h);var header=new Header{size=40,width=w,height=-h,planes=1,bits=32};
 IntPtr bits,dc=CreateCompatibleDC(IntPtr.Zero),bmp=CreateDIBSection(dc,ref header,0,out bits,IntPtr.Zero,0);
 if(bmp==IntPtr.Zero){DeleteDC(dc);return;}
 IntPtr prior=SelectObject(dc,bmp);
 try{page.CopyPixels(W.Int32Rect.Empty,bits,w*h*4,w*4);Point origin=Point.Empty;Size size=new Size(w,h);uint blend=0x01ff0000;
 ApplyCaptureProtection();
 if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pt,ref size,dc,ref origin,0,ref blend,2))throw new System.ComponentModel.Win32Exception();
 // 只回读原生边界，不能再用 SetBoundsCore 缩小一像素后放大。
 if(Location!=pt||Size!=size)UpdateBounds();
 }
 finally{SelectObject(dc,prior);DeleteObject(bmp);DeleteDC(dc);}
 }
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);UpdateWheelHook();if(Visible&&opt!=null)Repaint();else{cue.Stop();hover.Stop();}}
 void RepeatFind(bool back){
 if(highlight.Length==0){Find(back);return;}
 int i=back?(pos==0?-1:body.LastIndexOf(highlight,pos-1,StringComparison.OrdinalIgnoreCase)):body.IndexOf(highlight,pos+1,StringComparison.OrdinalIgnoreCase);
 if(i<0)i=back?body.LastIndexOf(highlight,StringComparison.OrdinalIgnoreCase):body.IndexOf(highlight,StringComparison.OrdinalIgnoreCase);
 if(i>=0)Jump(i);}
}

