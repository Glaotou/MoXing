using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Collections.Generic;
using System.Xml.Linq;
public static class AppPalettes{
 public const string 晨雾蓝="#F4F8FD|#FFFFFF|#E6F0FC|#1D4ED8|#17243A|#52647C|#1D4ED8|#93C5FD|#E7F0FB|#FFFFFF";
 public const string 深海蓝="#0F172A|#18243A|#263650|#60A5FA|#F1F5F9|#A8B7CC|#2563EB|#93C5FD|#172338|#2B4162";
 public static string Default(bool day){return day?晨雾蓝:深海蓝;}
 public static void Apply(Preferences p,string value){
  string[] c=(value??"").Split('|');if(c.Length!=10)return;
  Color[] colors=Array.ConvertAll(c,ColorTranslator.FromHtml);
  p.界面背景色=colors[0];p.卡片背景色=colors[1];p.控件背景色=colors[2];p.界面强调色=colors[3];p.界面文字色=colors[4];p.辅助文字色=colors[5];p.主按钮色=colors[6];p.按钮悬停色=colors[7];p.导航栏底色=colors[8];p.选中标签底色=colors[9];p.悬浮提示背景色=colors[1];p.悬浮提示文字色=colors[4];
 }
}
public class Preferences{
 public static readonly string[] 页眉页脚选项={"书名","章节","时间","页码","总页数","阅读进度","章节序号","章节总数","目前页数/当前章页数"};
 public static readonly string[] 字重选项={"细体","常规","中等","半粗","粗体","特粗"};
 public static readonly string[] 下划线选项={"无","单横线","双横线","短虚线","长虚线","大间隔虚线","点-短线","点-点-短线","波浪线"};
 [Category("\u5916\u89c2")]public bool FontOutline{get;set;}
 [Category("\u5916\u89c2")]public bool FontShadow{get;set;}
 [Category("\u5916\u89c2")]public double FontOutlineWidth{get;set;}
 [Category("\u5916\u89c2")]public double FontOutlineOpacity{get;set;}
 [Category("\u5916\u89c2")]public Color FontOutlineColor{get;set;}
 // Keep the persisted value in pixels, including when reading older integer values.
 public const int ShadowStepsPerPixel = 100;
 public const int ShadowMaxPixels = 3;
 public const int ShadowManualMaxPixels = 10000;
 double shadowOffset;
 [Category("外观")]public double FontShadowOffset{
  get{return shadowOffset;}
  set{
   double pixels=Double.IsNaN(value)?2:Math.Max(0,Math.Min(ShadowManualMaxPixels,value));
   shadowOffset=Math.Round(pixels*ShadowStepsPerPixel,MidpointRounding.AwayFromZero)/ShadowStepsPerPixel;
  }
 }
 [Category("\u5916\u89c2")]public double FontShadowOpacity{get;set;}
 [Category("\u5916\u89c2")]public Color FontShadowColor{get;set;}
 [Category("\u64cd\u4f5c")]public string MouseRevealButton{get;set;}
 [Browsable(false)]public string CustomTemplate1{get;set;}
 [Browsable(false)]public string CustomTemplate2{get;set;}
 [Browsable(false)]public string CustomTemplate3{get;set;}
 [Browsable(false)]public string CustomTemplate4{get;set;}
 [Browsable(false)]public string CustomTemplateName1{get;set;}
 [Browsable(false)]public string CustomTemplateName2{get;set;}
 [Browsable(false)]public string CustomTemplateName3{get;set;}
 [Browsable(false)]public string CustomTemplateName4{get;set;}
 [Browsable(false)]public string 快捷命令{get;set;}
 [Browsable(false)]public bool 快捷键版本{get;set;}
 [Category("样式")]public bool 日间模式{get;set;}
 [Browsable(false)]public bool 跟随系统主题{get;set;}
 [Category("样式")]public bool 自定义界面颜色{get;set;}
 [Category("样式")]public Color 界面背景色{get;set;}
 [Category("样式")]public Color 卡片背景色{get;set;}
 [Category("样式")]public Color 控件背景色{get;set;}
 [Category("样式")]public Color 界面强调色{get;set;}
 [Category("样式")]public Color 界面文字色{get;set;}
 [Category("样式")]public Color 辅助文字色{get;set;}
 [Browsable(false)]public Color 主按钮色{get;set;}
 [Category("样式")]public Color 按钮悬停色{get;set;}
 [Category("样式")]public Color 悬浮提示背景色{get;set;}
 [Category("样式")]public Color 悬浮提示文字色{get;set;}
  [Category("样式")]public Color 导航栏底色{get;set;}
 [Category("样式")]public Color 选中标签底色{get;set;}
 [Category("样式")]public Color 背景色{get;set;}
 [Category("样式")]public Color 文字色{get;set;}
 [Category("样式")]public Color 高亮色{get;set;}
 [Category("样式")]public Font 字体{get;set;}
 [Category("样式")]public double 宽度{get;set;}
 [Category("样式")]public double 行高{get;set;}
 [Category("样式")]public double 行间距{get;set;}
 [Category("排版")]public double 字矩{get;set;}
 [Category("排版")]public double 段矩{get;set;}
 [Category("排版")]public string 字重{get;set;}
 [Category("排版")]public string 下划线样式{get;set;}
 [Category("排版")]public double 下划线高度{get;set;}
 [Category("排版")]public Color 下划线颜色{get;set;}
 [Category("排版")]public double 下划线距离{get;set;}
 [Category("排版")]public double 下划线不透明度{get;set;}
 [Category("排版")]public bool 下划线跟随文字透明度{get;set;}
 [Category("排版")]public bool FontOutlineFollowText{get;set;}
 [Category("排版")]public bool FontShadowFollowText{get;set;}
 [Category("排版")]public double 下划线间隔{get;set;}
 [Category("排版")]public bool 显示页眉{get;set;}
 [Category("排版")]public bool 显示页脚{get;set;}
 [Category("排版")]public string 页眉左{get;set;}
 [Category("排版")]public string 页眉中{get;set;}
 [Category("排版")]public string 页眉右{get;set;}
 [Category("排版")]public string 页脚左{get;set;}
 [Category("排版")]public string 页脚中{get;set;}
 [Category("排版")]public string 页脚右{get;set;}
 [Browsable(false)]public string 页眉左样式{get;set;}
 [Browsable(false)]public string 页眉中样式{get;set;}
 [Browsable(false)]public string 页眉右样式{get;set;}
 [Browsable(false)]public string 页脚左样式{get;set;}
 [Browsable(false)]public string 页脚中样式{get;set;}
 [Browsable(false)]public string 页脚右样式{get;set;}
 [Browsable(false)]public string 页眉内容{get;set;}
 [Browsable(false)]public string 页脚内容{get;set;}
 [Browsable(false)]public string 页眉位置{get;set;}
 [Browsable(false)]public string 页脚位置{get;set;}
 [Browsable(false)]public int 页眉页脚版本{get;set;}
 [Browsable(false)]public string 字体文件{get;set;}
 [Browsable(false)]public float 字体点数{get;set;}
 [Browsable(false)]public int 阅读高度{get;set;}
 [Category("样式")]public double 文字不透明度{get;set;}
 [Category("样式")]public double 不透明度{get;set;}
 [Category("样式")]public bool 背景跟随文字透明度{get;set;}
 [Category("样式")]public double 圆角半径{get;set;}
 [Category("样式")]public bool 显示进度条{get;set;}
 [Category("样式")]public string 进度条位置{get;set;}
 [Category("样式")]public string 进度条方向{get;set;}
 [Category("样式")]public double 进度条高度{get;set;}
 [Category("样式")]public Color 进度条颜色{get;set;}
 [Category("样式")]public double 进度条不透明度{get;set;}
 [Category("样式")]public bool 进度条跟随文字透明度{get;set;}
 [Category("样式")]public bool 阅读边框{get;set;}
 [Category("样式")]public double 阅读边框高度{get;set;}
 [Category("样式")]public Color 阅读边框颜色{get;set;}
 [Category("样式")]public double 阅读边框不透明度{get;set;}
 [Category("样式")]public bool 阅读边框跟随文字透明度{get;set;}
 [Category("样式")]public bool 边框隐藏常显{get;set;}
 [Category("样式")]public double 上边距{get;set;}
 [Category("样式")]public double 下边距{get;set;}
 [Category("样式")]public double 左边距{get;set;}
 [Category("样式")]public double 右边距{get;set;}
 [Category("通用")]public bool 多行模式{get;set;}
 [Category("通用")]public int 显示行数{get;set;}
 [Browsable(false)]public int 末行可见像素{get;set;}
 [Browsable(false)]public bool 显示行号{get;set;}
 [Category("排版")]public int 首行缩进{get;set;}
 [Category("排版")]public string 隐藏常显模式{get;set;}
 [Category("排版")]public string 隐藏常显图片{get;set;}
 [Category("排版")]public string 隐藏常显图片区域{get;set;}
 [Category("排版")]public double 隐藏常显图片大小{get;set;}
 [Category("排版")]public string 隐藏常显图片裁剪{get;set;}
 [Category("排版")]public string 隐藏常显像素{get;set;}
 [Category("排版")]public double 隐藏常显像素粗细{get;set;}
 [Category("排版")]public Color 隐藏常显颜色{get;set;}
 [Category("排版")]public double 隐藏常显不透明度{get;set;}
 [Category("通用")]public bool 自动换行{get;set;}
 [Category("通用")]public bool 不留空行{get;set;}
 [Category("翻页与计时")]public double 透明度滚轮步长{get;set;}
 [Category("通用")]public bool 鼠标移出隐藏正文{get;set;}
 [Category("通用")]public string 鼠标移入按键{get;set;}
 [Category("通用")]public bool 双击隐藏窗口{get;set;}
 [Category("翻页与计时")]public TurnMode 翻页方式{get;set;}
 [Category("翻页与计时")]public int 每次翻行数{get;set;}
 [Category("翻页与计时")]public double 每次位移{get;set;}
 [Category("翻页与计时")]public TurnMode 自动翻页方式{get;set;}
 [Category("翻页与计时")]public int 自动每次翻行数{get;set;}
 [Category("翻页与计时")]public double 自动滚动距离{get;set;}
 [Category("翻页与计时")]public int 每行毫秒{get;set;}
 [Category("翻页与计时"),Description("关闭、当前窗口或全屏")]public WheelScope 滚轮控制{get;set;}
 [Category("翻页与计时"),Description("毫秒；0 关闭滚轮节流")]public int 滚轮间隔{get;set;}
 [Category("翻页与计时")]public Color 擦除线颜色{get;set;}
 [Category("翻页与计时")]public int 擦除线不透明度{get;set;}
 [Category("翻页与计时")]public bool 擦除线跟随文字透明度{get;set;}
 [Category("翻页与计时")]public int 自动隐藏{get;set;}
 [Category("翻页与计时")]public TimeUnit 隐藏单位{get;set;}
 [Category("翻页与计时")]public int 自动关闭{get;set;}
 [Category("翻页与计时")]public TimeUnit 关闭单位{get;set;}
 [Category("通用")]public bool 启动边线{get;set;}
 [Category("通用")]public int 边线高度{get;set;}
 [Category("通用")]public int 边线长度{get;set;}
 [Category("通用")]public int 循环间隔{get;set;}
 [Category("通用")]public Color 边线颜色一{get;set;}
 [Category("通用")]public Color 边线颜色二{get;set;}
 [Category("通用")]public int 边线时长{get;set;}
 [Browsable(false)]public int 变色频率{get;set;}
 [Browsable(false)]public int 边线版本{get;set;}
 [Category("通用"),Description("界面四周完全透明、仅保留鼠标感应的留白像素")]public double 四周留白{get;set;}
 [Category("通用")]public bool 留白同步调整{get;set;}
 [Category("通用")]public double 上留白{get;set;}
 [Category("通用")]public double 下留白{get;set;}
 [Category("通用")]public double 左留白{get;set;}
 [Category("通用")]public double 右留白{get;set;}
 [Category("阅读键")]public Keys 上一步{get;set;}
 [Category("阅读键")]public Keys 下一步{get;set;}
 [Category("阅读键")]public Keys 上一章{get;set;}
 [Category("阅读键")]public Keys 下一章{get;set;}
 [Category("功能键")]public Keys 上{get;set;}
 [Category("功能键")]public Keys 下{get;set;}
 [Category("功能键")]public Keys 左{get;set;}
 [Category("功能键")]public Keys 右{get;set;}
 [Category("功能键")]public string 老板键{get;set;}
 [Category("功能键")]public string 自动播放{get;set;}
 [Category("功能键")]public string 有声阅读{get;set;}
 [Category("功能键")]public string 下一页{get;set;}
 [Category("功能键")]public string 关键词{get;set;}
 [Category("功能键"),Description("-10 至 10")]public int 朗读速度{get;set;}
 [Category("朗读"),Description("留空时跟随系统默认语音")]public string 朗读语音{get;set;}
 [Category("朗读"),Description("0 至 100")]public int 朗读音量{get;set;}
 [Category("朗读"),Description("-50 至 50%")]public int 朗读音调{get;set;}
 [Category("朗读"),Description("0 至 30000 毫秒")]public int 朗读停顿{get;set;}
 [Category("高级功能")]public string 窗口标题{get;set;}
 [Category("高级功能")]public string 图标路径{get;set;}
 [Category("高级功能")]public bool 防截屏{get;set;}
 [Category("高级功能")]public bool 显示托盘图标{get;set;}
 [Category("高级功能")]public bool 托盘菜单打开文件{get;set;}
 [Category("高级功能")]public bool 托盘菜单我的书架{get;set;}
 [Category("高级功能")]public bool 托盘菜单章节目录{get;set;}
 [Category("高级功能")]public bool 托盘菜单添加书签{get;set;}
 [Category("高级功能")]public bool 托盘菜单书签管理{get;set;}
 [Category("高级功能")]public bool 托盘菜单跳转查找{get;set;}
 [Category("高级功能")]public bool 托盘菜单翻到下一页{get;set;}
 [Category("高级功能")]public bool 托盘菜单自动翻页{get;set;}
 [Category("高级功能")]public bool 托盘菜单上一步{get;set;}
 [Category("高级功能")]public bool 托盘菜单下一步{get;set;}
 [Category("高级功能")]public bool 托盘菜单上一章{get;set;}
 [Category("高级功能")]public bool 托盘菜单下一章{get;set;}
 [Category("高级功能")]public bool 托盘菜单显示窗口{get;set;}
 [Category("高级功能")]public bool 托盘菜单隐藏窗口{get;set;}
 [Category("高级功能")]public bool 托盘菜单隐藏显示{get;set;}
 [Category("高级功能")]public bool 托盘菜单窗口置顶{get;set;}
 [Category("高级功能")]public bool 托盘菜单窗口穿透{get;set;}
 [Category("高级功能")]public bool 托盘菜单窗口依附{get;set;}
 [Category("高级功能")]public bool 托盘菜单有声朗读{get;set;}
 [Category("高级功能")]public bool 托盘菜单打开设置{get;set;}
 [Category("高级功能")]public bool 托盘菜单边线提示{get;set;}
 [Category("高级功能")]public bool 托盘菜单退出{get;set;}
 [Browsable(false)]public int 托盘菜单版本{get;set;}
 [Browsable(false)]public string 折叠面板状态{get;set;}
 public Preferences(){
  折叠面板状态="";
  边框隐藏常显=false;隐藏常显模式="关闭";隐藏常显图片="";隐藏常显图片区域="0,0,1,1";隐藏常显图片大小=100;隐藏常显图片裁剪="0,0,1,1";隐藏常显像素="";隐藏常显像素粗细=1;隐藏常显颜色=Color.Red;隐藏常显不透明度=100;
  留白同步调整=true;上留白=下留白=左留白=右留白=16;
  进度条位置="下";进度条方向="从左到右";透明度滚轮步长=5;
 CustomTemplate1=CustomTemplate2=CustomTemplate3=CustomTemplate4="";CustomTemplateName1=CustomTemplateName2=CustomTemplateName3=CustomTemplateName4="";快捷命令="";快捷键版本=true;MouseRevealButton="Middle";跟随系统主题=true;日间模式=true;朗读语音="";朗读音量=100;朗读音调=0;朗读停顿=0;
 ResetTrayMenuDefaults(this);
 FontOutlineWidth=1;FontOutlineOpacity=65;FontOutlineColor=Color.Black;FontShadowOffset=2;FontShadowOpacity=45;FontShadowColor=Color.Black;
 翻页方式=TurnMode.整页;每次翻行数=1;每次位移=1;自动翻页方式=TurnMode.擦除;自动每次翻行数=1;自动滚动距离=1;每行毫秒=3000;滚轮控制=WheelScope.当前窗口;滚轮间隔=0;擦除线颜色=Color.FromArgb(91,155,255);擦除线不透明度=100;隐藏单位=关闭单位=TimeUnit.分;
 启动边线=true;边线高度=7;边线长度=50;循环间隔=200;边线颜色一=Color.Red;边线颜色二=Color.Blue;边线时长=3000;变色频率=2;边线版本=4;
  背景色=Color.FromArgb(244,248,253);文字色=Color.FromArgb(0,0,0);高亮色=Color.Red;字体=new Font("微软雅黑",16.2f);字体点数=16.2f;字重="常规";下划线样式="无";下划线高度=1;下划线颜色=Color.Black;下划线距离=2;下划线不透明度=100;下划线跟随文字透明度=true;下划线间隔=2;宽度=525;行高=40;行间距=4;字矩=0;段矩=0;显示页眉=false;显示页脚=false;页眉左="章节";页眉中="";页眉右="";页脚左="";页脚中="";页脚右="页码";页眉左样式="";页眉中样式="";页眉右样式="";页脚左样式="";页脚中样式="";页脚右样式="";页眉内容="章节";页脚内容="页码";页眉位置="左";页脚位置="右";页眉页脚版本=2;字体文件="";阅读高度=0;首行缩进=0;不透明度=100;文字不透明度=100;圆角半径=7;显示进度条=false;进度条高度=4;进度条颜色=Color.FromArgb(91,155,255);进度条不透明度=100;阅读边框=false;阅读边框高度=1;阅读边框颜色=Color.FromArgb(91,155,255);阅读边框不透明度=100;阅读边框跟随文字透明度=false;防截屏=false;显示托盘图标=true;上边距=0;下边距=0;左边距=0;右边距=0;显示行数=6;自动换行=true;鼠标移入按键="None";四周留白=16;上一步=Keys.A;下一步=Keys.D;上一章=Keys.Alt|Keys.A;下一章=Keys.Alt|Keys.D;上=Keys.W;下=Keys.S;左=Keys.A;右=Keys.D;老板键="Alt+S";自动播放="";有声阅读="";下一页="";关键词="";每行毫秒=3000;窗口标题="墨行单行阅读器";图标路径="";AppPalettes.Apply(this,AppPalettes.Default(日间模式));}
 public Preferences Copy(){return (Preferences)MemberwiseClone();}
 public static void ResetTrayMenuDefaults(Preferences p){
  p.托盘菜单打开文件=p.托盘菜单我的书架=p.托盘菜单章节目录=p.托盘菜单添加书签=p.托盘菜单书签管理=p.托盘菜单跳转查找=false;
  p.托盘菜单翻到下一页=p.托盘菜单自动翻页=p.托盘菜单上一步=p.托盘菜单下一步=p.托盘菜单上一章=p.托盘菜单下一章=false;
  p.托盘菜单显示窗口=p.托盘菜单隐藏窗口=false;
  p.托盘菜单隐藏显示=p.托盘菜单窗口置顶=p.托盘菜单窗口穿透=p.托盘菜单窗口依附=true;
  p.托盘菜单有声朗读=false;p.托盘菜单打开设置=p.托盘菜单边线提示=p.托盘菜单退出=true;p.托盘菜单版本=2;
 }
}
partial class Strip{
 Preferences opt=new Preferences();
 NotifyIcon tray;
 Icon appliedIcon;
 DateTime ignoreEscapeUntil;
 bool mouseAwayHidden,mouseOver,userAwayHidden;
 Point mouseLastPosition;
 bool mousePositionKnown;
 const int MouseMoveThreshold=4;
 int marginTop,marginBottom,marginLeft,marginRight,padTop,padBottom,padLeft,padRight;
 Rectangle? pendingBounds;
 int ContentWidth{get{int windowWidth=pendingBounds.HasValue?pendingBounds.Value.Width:Width;return Math.Max(1,windowWidth-Math.Max(0,marginLeft)-Math.Max(0,marginRight)-padLeft-padRight);}}
 string conflicts="";
 bool hotkeysSuspended;
 System.Threading.Timer mouseShortcutTimer;
 readonly Dictionary<Keys,bool> mouseShortcutState=new Dictionary<Keys,bool>();
 readonly Dictionary<int,string> hotkeyCommands=new Dictionary<int,string>();
 const int MouseShortcutFlag=0x10000000;
 const int MouseShortcutShift=20;
 const Keys ShortcutModifierMask=Keys.Control|Keys.Alt|Keys.Shift;
 static readonly Dictionary<string,string> CommandLabels=new Dictionary<string,string>{
  {"read-prev","上一步"},{"read-next","下一步"},{"read-prev-chapter","上一章"},{"read-next-chapter","下一章"},
  {"file-open","打开文件"},{"recent-local","我的书架"},{"chapters","章节目录"},
  {"bookmark-add","添加书签"},{"bookmark-manage","书签管理"},{"go-line","跳转行"},
  {"go-percent","跳转进度"},{"find-text","查找关键词"},{"find-prev","上一处"},
  {"find-next","下一处"},{"clear-highlight","清除高亮"},{"toggle-lines","单行/多行切换"},
  {"talk-toggle","有声朗读"},{"play-toggle","自动翻页"},{"window-topmost","窗口置顶"},
  {"window-pass","窗口穿透"},{"window-attach","窗口依附"},{"window-detach","取消窗口依附"},
  {"window-hide","隐藏/显示"},{"jump-find-open","跳转与查找"},{"settings-open","打开设置"},{"border-cue","边线提示"}
 };
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 static bool RevealKeyMatches(string required,Keys modifiers,Keys pressed){
 if(required=="Ctrl")return (modifiers&Keys.Control)!=0||pressed==Keys.ControlKey||pressed==Keys.LControlKey||pressed==Keys.RControlKey;
 if(required=="Shift")return (modifiers&Keys.Shift)!=0||pressed==Keys.ShiftKey||pressed==Keys.LShiftKey||pressed==Keys.RShiftKey;
 if(required=="Alt")return (modifiers&Keys.Alt)!=0||pressed==Keys.Menu||pressed==Keys.LMenu||pressed==Keys.RMenu;
 return true;
 }
  bool MouseRevealAllowed(Keys pressed=Keys.None){
  if(opt==null||opt.鼠标移入按键=="None")return true;
  if(opt.鼠标移入按键=="MouseButton"){
  int keyCode; if(!Int32.TryParse(opt.MouseRevealButton,out keyCode)){
   string name=opt.MouseRevealButton??"";
   keyCode=name=="Left"?1:name=="Right"?2:name=="Middle"?4:name=="XButton1"?5:name=="XButton2"?6:0;
  }
  // Read hardware state directly so reveal still works while the taskbar, rather
  // than this window, owns the foreground keyboard/mouse input queue.
  return keyCode>0&&keyCode<256&&(GetAsyncKeyState(keyCode)&0x8000)!=0;
  }
  Keys modifiers=Keys.None;
  if((GetAsyncKeyState(0x11)&0x8000)!=0)modifiers|=Keys.Control;
  if((GetAsyncKeyState(0x10)&0x8000)!=0)modifiers|=Keys.Shift;
  if((GetAsyncKeyState(0x12)&0x8000)!=0)modifiers|=Keys.Alt;
  return RevealKeyMatches(opt.鼠标移入按键,modifiers,pressed);
  }
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 bool TrackMouseMovement(Point position){
 bool moved=!mousePositionKnown||Math.Abs(position.X-mouseLastPosition.X)+Math.Abs(position.Y-mouseLastPosition.Y)>=MouseMoveThreshold;
 if(moved){mouseLastPosition=position;mousePositionKnown=true;}return moved;
 }
 void RevealMouse(Keys pressed=Keys.None){
 if(userAwayHidden||!mouseAwayHidden||!MouseRevealAllowed(pressed))return;
 mouseOver=true;mouseAwayHidden=false;Repaint();
 }
 void Toggle(){
 if(userAwayHidden||!Visible){RestoreReader();return;}
 HideReader();
 }
 void HideReader(){
 Stop();cue.Stop();userAwayHidden=true;attachUserHidden=true;
 if(Capture)Capture=false;
 if(HasPersistentHiddenVisual)Repaint();else Hide();
 }
 void RestoreReader(){
 if(attachTarget!=null&&attachAutoHidden)return;
 attachUserHidden=false;userAwayHidden=false;mouseAwayHidden=false;pass=false;
 if(!Visible)Show();Repaint();Activate();
 }
 void InitFeatures(){
 opt.背景色=BackColor;opt.文字色=ForeColor;opt.宽度=N("logicalWidth",525);opt.不透明度=N("alpha",100);
 foreach(PropertyDescriptor p in TypeDescriptor.GetProperties(opt)){var a=db.Attribute("option"+p.Name);if(a!=null)try{p.SetValue(opt,p.PropertyType==typeof(Keys)?ParseShortcut(a.Value):p.Converter.ConvertFromInvariantString(a.Value));}catch{}}
  int borderVersion=(int?)db.Attribute("option边线版本")??0;
  if(borderVersion==0){opt.边线高度=7;opt.边线长度=50;opt.循环间隔=200;opt.边线颜色一=Color.Red;opt.边线颜色二=Color.Blue;opt.边线版本=4;}
  else if(borderVersion<4){if(db.Attribute("option边线长度")==null||opt.边线长度==14)opt.边线长度=50;opt.边线版本=4;}
  if(db.Attribute("option字重")==null&&opt.字体.Bold)opt.字重="粗体";
  if(db.Attribute("option页眉页脚版本")==null&&db.Attribute("option页眉内容")!=null){
   opt.页眉左=opt.页眉中=opt.页眉右=opt.页脚左=opt.页脚中=opt.页脚右="";
   if(!String.IsNullOrWhiteSpace(opt.页眉内容)){if(opt.页眉位置=="中")opt.页眉中=opt.页眉内容;else if(opt.页眉位置=="右")opt.页眉右=opt.页眉内容;else opt.页眉左=opt.页眉内容;}
   if(!String.IsNullOrWhiteSpace(opt.页脚内容)){if(opt.页脚位置=="中")opt.页脚中=opt.页脚内容;else if(opt.页脚位置=="右")opt.页脚右=opt.页脚内容;else opt.页脚左=opt.页脚内容;}
   opt.页眉页脚版本=2;
  }
  if(db.Attribute("option快捷键版本")==null){opt.自动播放="";opt.有声阅读="";opt.下一页="";opt.关键词="";opt.快捷命令="";opt.快捷键版本=true;}
  if(((int?)db.Attribute("option托盘菜单版本")??0)<2)Preferences.ResetTrayMenuDefaults(opt);
  // The tray icon is session-only: every launch starts visible, while a manual
  // change during the current run remains untouched until the process exits.
  opt.显示托盘图标=true;
 if(db.Attribute("option自动隐藏")==null)opt.自动隐藏=N("option超时分钟",0);
 ResolveThemePreference(opt);
 NormalizeNewOptions(opt);
  EnsureConfiguredFont(opt);
 opt.显示行号=false;opt.首行缩进=Math.Max(0,Math.Min(5,opt.首行缩进));
 marginTop=(int)Math.Round(Math.Max(0,Math.Min(100,opt.上留白)));
 marginBottom=(int)Math.Round(Math.Max(0,Math.Min(100,opt.下留白)));
 marginLeft=(int)Math.Round(Math.Max(0,Math.Min(100,opt.左留白)));
 marginRight=(int)Math.Round(Math.Max(0,Math.Min(100,opt.右留白)));
 padTop=(int)Math.Round(Math.Max(0,Math.Min(200,opt.上边距)));padBottom=(int)Math.Round(Math.Max(0,Math.Min(200,opt.下边距)));
 padLeft=(int)Math.Round(Math.Max(0,Math.Min(200,opt.左边距)));padRight=(int)Math.Round(Math.Max(0,Math.Min(200,opt.右边距)));
 if(StartPosition==FormStartPosition.Manual){Left-=marginLeft+padLeft;Top-=marginTop+padTop;}
 tray=new NotifyIcon{Icon=SystemIcons.Application,Text="墨行 · 双击恢复，右键设置"};
 tray.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)ShowTrayMenu();};
 tray.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)RestoreReader();};
 MouseEnter+=delegate{mouseOver=true;};
 MouseLeave+=delegate{mouseOver=false;if(!Capture&&!editing)HideOnLeave();};

 InitTimers();
  KeyDown+=(s,e)=>{
  if((pickingHiddenPixels||selectingHiddenImageArea)&&e.KeyCode==Keys.Escape){FinishHiddenPixelPicking();e.SuppressKeyPress=true;e.Handled=true;return;}
  if(e.KeyCode==Keys.Escape&&e.Modifiers==Keys.None&&DateTime.UtcNow>=ignoreEscapeUntil)Toggle();
  else{string command=CommandForShortcut(opt,e.KeyData);if(command!=null){PerformCommand(command);e.SuppressKeyPress=true;e.Handled=true;}}};
 Apply();
 mouseShortcutTimer=new System.Threading.Timer(PollMouseShortcuts,null,60,15);
 Shown+=delegate{tray.Visible=opt.显示托盘图标;};
 }
 static bool IsMouseShortcut(Keys key){return ((int)key&MouseShortcutFlag)!=0;}
 static int ShortcutMouseMask(Keys key){return IsMouseShortcut(key)?(((int)key>>MouseShortcutShift)&31):0;}
 static Keys MakeMouseShortcut(Keys keyboardData,int mouseMask)
 {
  int modifiers=(int)keyboardData&(int)ShortcutModifierMask,keyCode=(int)keyboardData&0xFFFF;
  return (Keys)(MouseShortcutFlag|modifiers|((mouseMask&31)<<MouseShortcutShift)|keyCode);
 }
 static bool IsUnsupportedStandaloneMouseShortcut(Keys key)
 {
  if(!IsMouseShortcut(key))return false;
  int mouse=ShortcutMouseMask(key),modifiers=(int)key&(int)ShortcutModifierMask,keyCode=(int)key&0xFFFF;
  return mouse!=0&&keyCode==0&&modifiers==0&&(mouse==1||mouse==2);
 }
 static Keys ParseShortcut(string text)
 {
  if(String.IsNullOrWhiteSpace(text))return Keys.None;
  int raw;
  if(Int32.TryParse(text.Trim(),System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out raw)&&(raw&MouseShortcutFlag)!=0)return (Keys)raw;
  try{return (Keys)new KeysConverter().ConvertFromInvariantString(text);}catch{return Keys.None;}
 }
 static string FormatShortcut(Keys key)
 {
  if(key==Keys.None)return "";
  if(!IsMouseShortcut(key))return new KeysConverter().ConvertToString(key);
  var parts=new List<string>();
  if((key&Keys.Control)!=0)parts.Add("Ctrl");if((key&Keys.Alt)!=0)parts.Add("Alt");if((key&Keys.Shift)!=0)parts.Add("Shift");
  Keys code=(Keys)((int)key&0xFFFF);if(code!=Keys.None)parts.Add(new KeysConverter().ConvertToString(code));
  int mouse=ShortcutMouseMask(key);
  if((mouse&1)!=0)parts.Add("左键");if((mouse&2)!=0)parts.Add("右键");if((mouse&4)!=0)parts.Add("中键");
  if((mouse&8)!=0)parts.Add("侧键1");if((mouse&16)!=0)parts.Add("侧键2");
  return String.Join("+",parts.ToArray());
 }
 static string SerializeShortcut(Keys key)
 {
  return key==Keys.None?"":IsMouseShortcut(key)?((int)key).ToString(System.Globalization.CultureInfo.InvariantCulture):new KeysConverter().ConvertToString(key);
 }
 static Dictionary<string,Keys> ReadCommandShortcuts(Preferences p)
 {
  var result=new Dictionary<string,Keys>();
  if(p==null)return result;
  foreach(string item in (p.快捷命令??"").Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))
  {
   int split=item.IndexOf('=');if(split<=0)continue;
   string id=item.Substring(0,split);if(!CommandLabels.ContainsKey(id))continue;
   Keys key=ParseShortcut(item.Substring(split+1));if(key!=Keys.None)result[id]=key;
  }
  Keys hide=ParseShortcut(p.老板键);if(hide!=Keys.None)result["window-hide"]=hide;
  if(p.上一步!=Keys.None)result["read-prev"]=p.上一步;
  if(p.下一步!=Keys.None)result["read-next"]=p.下一步;
  if(p.上一章!=Keys.None)result["read-prev-chapter"]=p.上一章;
  if(p.下一章!=Keys.None)result["read-next-chapter"]=p.下一章;
  return result;
 }
 static void WriteCommandShortcuts(Preferences p,Dictionary<string,Keys> shortcuts)
 {
  p.快捷命令=String.Join(";",shortcuts.Where(x=>x.Key!="window-hide"&&x.Key!="read-prev"&&x.Key!="read-next"&&x.Key!="read-prev-chapter"&&x.Key!="read-next-chapter"&&x.Value!=Keys.None).OrderBy(x=>x.Key).Select(x=>x.Key+"="+SerializeShortcut(x.Value)).ToArray());
 }
 Keys CommandShortcut(Preferences p,string id)
 {
  Dictionary<string,Keys> shortcuts=ReadCommandShortcuts(p);Keys key;
  return shortcuts.TryGetValue(id,out key)?key:Keys.None;
 }
 string ShortcutText(Preferences p,string id){return FormatShortcut(CommandShortcut(p,id));}
 void SetCommandShortcut(Preferences p,string id,Keys key)
 {
  Dictionary<string,Keys> shortcuts=ReadCommandShortcuts(p);
  if(key==Keys.None)shortcuts.Remove(id);else shortcuts[id]=key;
  if(id=="window-hide")p.老板键=SerializeShortcut(key);
  else if(id=="read-prev")p.上一步=key;
  else if(id=="read-next")p.下一步=key;
  else if(id=="read-prev-chapter")p.上一章=key;
  else if(id=="read-next-chapter")p.下一章=key;
  WriteCommandShortcuts(p,shortcuts);
 }
 string ShortcutConflict(Preferences p,string id,Keys candidate)
 {
  if(candidate==Keys.None||(!IsMouseShortcut(candidate)&&(candidate&Keys.KeyCode)==Keys.None))return null;
  if(IsUnsupportedStandaloneMouseShortcut(candidate))return "不可单独使用左键或右键";
  Keys modifiers=candidate&ShortcutModifierMask;
  if(modifiers==Keys.None&&candidate==Keys.Escape)return "隐藏/显示";
  if(candidate==(Keys.Control|Keys.Alt|Keys.Q)&&id!="window-hide")return "隐藏/显示";
  foreach(var item in ReadCommandShortcuts(p))if(item.Key!=id&&item.Value==candidate)return CommandLabels.ContainsKey(item.Key)?CommandLabels[item.Key]:item.Key;
  return null;
 }
 string CommandForShortcut(Preferences p,Keys data)
 {
  foreach(var item in ReadCommandShortcuts(p))if(item.Value==data)return item.Key;
  return null;
 }
 int CurrentMouseMask()
 {
  int mask=0;
  if((GetAsyncKeyState(0x01)&0x8000)!=0)mask|=1;if((GetAsyncKeyState(0x02)&0x8000)!=0)mask|=2;
  if((GetAsyncKeyState(0x04)&0x8000)!=0)mask|=4;if((GetAsyncKeyState(0x05)&0x8000)!=0)mask|=8;if((GetAsyncKeyState(0x06)&0x8000)!=0)mask|=16;
  return mask;
 }
 Keys CurrentModifierKeys()
 {
  Keys modifiers=Keys.None;
  if((GetAsyncKeyState(0x11)&0x8000)!=0)modifiers|=Keys.Control;
  if((GetAsyncKeyState(0x10)&0x8000)!=0)modifiers|=Keys.Shift;
  if((GetAsyncKeyState(0x12)&0x8000)!=0)modifiers|=Keys.Alt;
  return modifiers;
 }
 bool MouseShortcutPressed(Keys shortcut)
 {
  if(!IsMouseShortcut(shortcut))return false;
  if(CurrentMouseMask()!=ShortcutMouseMask(shortcut))return false;
  if((CurrentModifierKeys()&ShortcutModifierMask)!=(shortcut&ShortcutModifierMask))return false;
  int keyCode=(int)shortcut&0xFFFF;
  return keyCode==0||(GetAsyncKeyState(keyCode)&0x8000)!=0;
 }
 void PollMouseShortcuts(object ignored)
 {
  var shortcuts=ReadCommandShortcuts(opt);
  foreach(Keys stale in mouseShortcutState.Keys.Where(key=>!shortcuts.ContainsValue(key)).ToArray())mouseShortcutState.Remove(stale);
  foreach(var item in shortcuts){
   if(!IsMouseShortcut(item.Value))continue;
   bool down=MouseShortcutPressed(item.Value),was;mouseShortcutState.TryGetValue(item.Value,out was);mouseShortcutState[item.Value]=down;
   if(!down||was||hotkeysSuspended||editing||IsDisposed||Disposing)continue;
   string id=item.Key;Keys expected=item.Value;
   try{BeginInvoke(new Action(delegate{
    if(IsDisposed||Disposing||hotkeysSuspended||editing)return;
    Keys current;if(ReadCommandShortcuts(opt).TryGetValue(id,out current)&&current==expected)PerformCommand(id);
   }));}catch{}
  }
 }
 void PerformCommand(string id)
 {
  if(userAwayHidden&&id!="window-hide")return;
  switch(id)
  {
   case "read-prev":Turn(-1);break;case "read-next":Turn(1);break;
   case "read-prev-chapter":PreviousChapter();break;case "read-next-chapter":NextChapter();break;
   case "file-open":Choose();break;case "recent-local":Recent();break;case "chapters":Chapters();break;
   case "bookmark-add":if(book!=null)AddBookmark();break;case "bookmark-manage":Manage();break;
   case "go-line":GoLine();break;case "go-percent":Percent();break;case "find-text":Find();break;
   case "find-prev":RepeatFind(true);break;case "find-next":RepeatFind(false);break;
   case "clear-highlight":highlight="";Repaint();break;case "toggle-lines":ToggleLines();break;
   case "talk-toggle":Talk();break;case "play-toggle":Play();break;
   case "window-topmost":TopMost=!TopMost;Save();break;case "window-pass":Pass();break;
   case "window-attach":PickAttachment();break;case "window-detach":if(attachTarget!=null)DetachAttach();break;
   case "window-hide":Toggle();break;case "jump-find-open":OpenJumpFind();break;
   case "settings-open":RequestSettings();break;case "border-cue":ShowBorderCue();break;
  }
 }
 static uint HotkeyModifiers(Keys key){return (uint)(((key&Keys.Alt)!=0?1:0)|((key&Keys.Control)!=0?2:0)|((key&Keys.Shift)!=0?4:0));}
 void ClearCommandHotkeys(){foreach(int id in hotkeyCommands.Keys.ToArray())UnregisterHotKey(Handle,id);hotkeyCommands.Clear();}
 void Bind(){
  ClearCommandHotkeys();conflicts="";if(hotkeysSuspended)return;
  var limited=new List<string>();
  foreach(var item in ReadCommandShortcuts(opt)){
   if(IsMouseShortcut(item.Value))continue;
   uint modifiers=HotkeyModifiers(item.Value);if(modifiers==0)continue;
   if(item.Key=="window-hide"&&item.Value==(Keys.Control|Keys.Alt|Keys.Q))continue;
   int id=100+hotkeyCommands.Count;
   if(RegisterHotKey(Handle,id,modifiers|0x4000,(uint)(item.Value&Keys.KeyCode)))hotkeyCommands[id]=item.Key;
   else limited.Add(FormatShortcut(item.Value));
  }
  if(limited.Count>0)conflicts="\n仅窗口内有效："+String.Join("、",limited);
 }
 void Shutdown(){
try{if(mouseShortcutTimer!=null)mouseShortcutTimer.Dispose();}catch(Exception ex){AppLog.Write("停止鼠标快捷键监听",ex);}
 try{if(attachTimer!=null)attachTimer.Stop();}catch(Exception ex){AppLog.Write("停止依附计时",ex);}
 try{if(idle!=null)idle.Stop();}catch(Exception ex){AppLog.Write("停止空闲计时",ex);}
 try{if(cue!=null)cue.Stop();}catch(Exception ex){AppLog.Write("停止启动提示",ex);}
 try{if(hover!=null)hover.Stop();}catch(Exception ex){AppLog.Write("停止悬停计时",ex);}
 try{if(tray!=null)tray.Dispose();}catch(Exception ex){AppLog.Write("关闭托盘",ex);}
 try{Stop();}catch(Exception ex){AppLog.Write("停止播放",ex);}
 try{if(voice!=null)voice.Dispose();}catch(Exception ex){AppLog.Write("关闭语音",ex);}
 }
 void SuspendGlobalHotkeys(){
 hotkeysSuspended=true;UnregisterHotKey(Handle,1);ClearCommandHotkeys();
 }
 void ResumeGlobalHotkeys(){
 hotkeysSuspended=false;hideKey=RegisterHotKey(Handle,1,0x4003,81);Bind();
 }
 static Icon DefaultAppIcon(){
 try{Icon item=Icon.ExtractAssociatedIcon(Application.ExecutablePath);if(item!=null)return item;}catch{}
 return new Icon(SystemIcons.Application,32,32);
 }
 [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
 [DllImport("user32.dll")]static extern bool GetWindowDisplayAffinity(IntPtr window,out uint affinity);
 bool captureRequested;
 void ApplyCaptureProtection(){
  if(!IsHandleCreated||IsDisposed||captureRequested==opt.防截屏)return;
  // 移除 WS_EX_LAYERED 会丢弃已经显示的画面。只有切换防截屏时才允许
  // 使用兼容路径，普通设置预览和缩放必须始终保留上一帧。
  captureRequested=opt.防截屏;
  uint affinity=captureRequested?0x11u:0u;
  if(SetWindowDisplayAffinity(Handle,affinity))return;
  int exStyle=GetWindowLong(Handle,-20);
  bool layered=(exStyle&0x80000)!=0;
  if(layered)SetWindowLong(Handle,-20,exStyle&~0x80000);
  try{
   if(!SetWindowDisplayAffinity(Handle,affinity)&&(!captureRequested||!SetWindowDisplayAffinity(Handle,1)))
    AppLog.Write("设置防截屏",new System.ComponentModel.Win32Exception());
  }finally{
   if(layered)SetWindowLong(Handle,-20,exStyle);
  }
 }
 bool CaptureProtectionActive(){
  uint affinity;return IsHandleCreated&&GetWindowDisplayAffinity(Handle,out affinity)&&affinity!=0;
 }
 static bool SystemPrefersDarkTheme(){
  try{
   using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){
    object value=key==null?null:key.GetValue("AppsUseLightTheme");
    if(value!=null)return Convert.ToInt32(value)==0;
   }
  }catch{}
  return false;
 }
 static bool ResolveThemePreference(Preferences p,bool? darkOverride=null){
  if(!p.跟随系统主题)return p.日间模式;
  bool day=!(darkOverride??SystemPrefersDarkTheme());
  if(p.日间模式!=day){
   p.日间模式=day;
   if(!p.自定义界面颜色)AppPalettes.Apply(p,AppPalettes.Default(day));
  }
  return day;
 }
 void SyncSystemTheme(bool? darkOverride=null){
  if(opt==null||IsDisposed||Disposing)return;
  if(settingsView!=null){settingsView.SyncSystemTheme(darkOverride);return;}
  if(!opt.跟随系统主题)return;
  bool before=opt.日间模式;
  ResolveThemePreference(opt,darkOverride);
  if(before!=opt.日间模式)ApplyPreferences(true);
 }
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
 static Icon LoadConfiguredIcon(string path)
 {
  string ext=Path.GetExtension(path??"").ToLowerInvariant();
  if(ext!=".png"&&ext!=".jpg"&&ext!=".jpeg")return new Icon(path);
  using(var source=Image.FromFile(path))
  using(var canvas=new Bitmap(64,64,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(canvas)){
    g.Clear(Color.Transparent);
    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.HighQuality;
    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
    double scale=Math.Min(64.0/source.Width,64.0/source.Height),w=source.Width*scale,h=source.Height*scale;
    g.DrawImage(source,new RectangleF((float)((64-w)/2),(float)((64-h)/2),(float)w,(float)h));
   }
   IntPtr handle=canvas.GetHicon();
   try{using(var temporary=Icon.FromHandle(handle))return (Icon)temporary.Clone();}
   finally{DestroyIcon(handle);}
  }
 }
 void StoreOptions(){
 foreach(PropertyDescriptor p in TypeDescriptor.GetProperties(opt))try{object value=p.GetValue(opt);db.SetAttributeValue("option"+p.Name,p.PropertyType==typeof(Keys)?SerializeShortcut((Keys)value):p.Converter.ConvertToInvariantString(value));}catch{if(p.Name!="字体")throw;}
 }
 void Apply(){ApplyPreferences(true);}
 void ApplyPreferences(bool persist){
 ReaderStyle.Ui.SetTheme(opt.日间模式,opt.自定义界面颜色,System.Windows.Media.Color.FromRgb(opt.界面背景色.R,opt.界面背景色.G,opt.界面背景色.B),System.Windows.Media.Color.FromRgb(opt.卡片背景色.R,opt.卡片背景色.G,opt.卡片背景色.B),System.Windows.Media.Color.FromRgb(opt.控件背景色.R,opt.控件背景色.G,opt.控件背景色.B),System.Windows.Media.Color.FromRgb(opt.界面强调色.R,opt.界面强调色.G,opt.界面强调色.B),System.Windows.Media.Color.FromRgb(opt.界面文字色.R,opt.界面文字色.G,opt.界面文字色.B),System.Windows.Media.Color.FromRgb(opt.辅助文字色.R,opt.辅助文字色.G,opt.辅助文字色.B),System.Windows.Media.Color.FromRgb(opt.主按钮色.R,opt.主按钮色.G,opt.主按钮色.B),System.Windows.Media.Color.FromRgb(opt.按钮悬停色.R,opt.按钮悬停色.G,opt.按钮悬停色.B),System.Windows.Media.Color.FromRgb(opt.导航栏底色.R,opt.导航栏底色.G,opt.导航栏底色.B),System.Windows.Media.Color.FromRgb(opt.选中标签底色.R,opt.选中标签底色.G,opt.选中标签底色.B),System.Windows.Media.Color.FromRgb(opt.界面文字色.R,opt.界面文字色.G,opt.界面文字色.B),System.Windows.Media.Color.FromRgb(opt.悬浮提示背景色.R,opt.悬浮提示背景色.G,opt.悬浮提示背景色.B),System.Windows.Media.Color.FromRgb(opt.悬浮提示文字色.R,opt.悬浮提示文字色.G,opt.悬浮提示文字色.B));
 if(opt.翻页方式!=TurnMode.像素位移)opt.末行可见像素=0;
 ShowInTaskbar=false;
 string title=String.IsNullOrWhiteSpace(opt.窗口标题)?"墨行单行阅读器":opt.窗口标题.Trim();Text=title;
 if(tray!=null){string tip=title.Replace("\r"," ").Replace("\n"," ");tray.Text=tip.Length>63?tip.Substring(0,63):tip;tray.Visible=opt.显示托盘图标;}
 Icon next=DefaultAppIcon();
 bool ownsNext=true;
 if(!String.IsNullOrWhiteSpace(opt.图标路径)&&File.Exists(opt.图标路径))try{next=LoadConfiguredIcon(opt.图标路径);}catch{}
 if(!ReferenceEquals(Icon,next)){
 var previous=appliedIcon;Icon=next;if(tray!=null)tray.Icon=next;
 if(previous!=null&&!ReferenceEquals(previous,next)&&!ReferenceEquals(previous,SystemIcons.Application))try{previous.Dispose();}catch{}
 appliedIcon=ownsNext?next:null;
 }
 if(opt.留白同步调整)opt.上留白=opt.下留白=opt.左留白=opt.右留白=opt.四周留白;
 else opt.四周留白=opt.上留白;
 int newMarginTop=(int)Math.Round(Math.Max(0,Math.Min(100,opt.上留白)));
 int newMarginBottom=(int)Math.Round(Math.Max(0,Math.Min(100,opt.下留白)));
 int newMarginLeft=(int)Math.Round(Math.Max(0,Math.Min(100,opt.左留白)));
 int newMarginRight=(int)Math.Round(Math.Max(0,Math.Min(100,opt.右留白)));
 int newTop=(int)Math.Round(Math.Max(0,Math.Min(200,opt.上边距))),newBottom=(int)Math.Round(Math.Max(0,Math.Min(200,opt.下边距)));
 int newLeft=(int)Math.Round(Math.Max(0,Math.Min(200,opt.左边距))),newRight=(int)Math.Round(Math.Max(0,Math.Min(200,opt.右边距)));
 // Include any space reserved by a side progress bar when keeping the text origin fixed.
 int oldOuterLeft=marginLeft+padLeft,oldOuterTop=marginTop+padTop;
 marginTop=newMarginTop;marginBottom=newMarginBottom;marginLeft=newMarginLeft;marginRight=newMarginRight;
 padTop=newTop;padLeft=newLeft;padRight=newRight;
 UpdateBottomPadding(newBottom);
 ReserveProgressPadding(newTop,newLeft,newRight);
 int deltaLeft=newMarginLeft+padLeft-oldOuterLeft,deltaTop=newMarginTop+padTop-oldOuterTop;
 Point targetLocation=new Point(Left-deltaLeft,Top-deltaTop);
 BackColor=opt.背景色;ForeColor=opt.文字色;Font=opt.字体;
 UpdateHiddenOverlayImage();
 int targetWidth=(int)Math.Round(opt.宽度*1.2)+padLeft+padRight+marginLeft+marginRight;
 ResetHistoryIfLayoutChanged(Math.Max(1,targetWidth-padLeft-padRight-marginLeft-marginRight));
 if(!Visible)Width=targetWidth;
 timer.Interval=Math.Max(1,opt.每行毫秒);
 if(editing||!opt.鼠标移出隐藏正文)mouseAwayHidden=false;
 else if(!mouseOver||!MouseRevealAllowed())mouseAwayHidden=true;
 else mouseAwayHidden=false;
 if(persist)StoreOptions();
 if(IsHandleCreated){
 if(!Visible)ApplyCaptureProtection();
 if(persist)Bind();
 LayoutWindow(targetLocation,targetWidth,delegate{SetPosition(pos,pixelOffset);});
 if(persist)Save();
 }
 UpdateWheelHook();
 }
 static bool HotkeysChanged(Preferences before,Preferences after){
 return before.老板键!=after.老板键||before.快捷命令!=after.快捷命令||before.上一步!=after.上一步||before.下一步!=after.下一步||before.上一章!=after.上一章||before.下一章!=after.下一章;
 }
 static void ValidatePreferences(Preferences p){
 if(String.IsNullOrWhiteSpace(p.窗口标题))throw new Exception("托盘标题不能为空。");
 p.窗口标题=p.窗口标题.Trim();p.图标路径=(p.图标路径??"").Trim();
 if(p.宽度<1)throw new Exception("正文宽度不能小于 1。");
 var shortcuts=ReadCommandShortcuts(p);var seen=new Dictionary<Keys,string>();
 foreach(var item in shortcuts){
  string name=CommandLabels.ContainsKey(item.Key)?CommandLabels[item.Key]:item.Key;
  if(item.Value==(Keys.Control|Keys.Alt|Keys.Q)&&item.Key!="window-hide")throw new Exception("快捷键“"+FormatShortcut(item.Value)+"”已用于隐藏/显示。");
  string other;if(seen.TryGetValue(item.Value,out other))throw new Exception("快捷键“"+seen[item.Value]+"”和“"+name+"”不能相同。");
  seen[item.Value]=name;
 }
 if(!String.IsNullOrEmpty(p.图标路径)){
 if(!File.Exists(p.图标路径))throw new Exception("找不到图标文件：\n"+p.图标路径);
 try{using(var test=LoadConfiguredIcon(p.图标路径)){}}catch{throw new Exception("无法从该文件加载图标：\n"+p.图标路径);}
 }
 }
}
