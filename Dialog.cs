using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ReaderStyle;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using Keys = System.Windows.Forms.Keys;

partial class Strip
{
    SettingsView settingsView;
    bool settingsQueued;
    void RequestSettings()
    {
        if (settingsView != null) { settingsView.Dialog.Activate(); return; }
        if (settingsQueued || !Enabled || IsDisposed || Disposing) return;
        settingsQueued=true;
        BeginInvoke(new Action(delegate{
            settingsQueued=false;
            if(!IsDisposed && !Disposing && Enabled && !editing) Settings();
        }));
    }

    void Settings()
    {
        if(editing || IsDisposed || Disposing)return;
        bool playing=timer.Enabled, talking=reading;
        Action pending=null;
        bool playbackChanged=false;
        Stop();
        double oldPixel=pixelOffset;
        Preferences original=opt.Copy(), draft=original.Copy();
        bool restoreHidden=!Visible||userAwayHidden;
        SuspendGlobalHotkeys();
        bool accepted=false;
        try
        {
            // Settings is a modal editing workspace: keep the reader painted and
            // visible behind it even when hover-hide or manual hide was active.
            editing=true;
            mouseAwayHidden=false;
            if(!Visible)Show();
            Repaint();
            UpdateWheelHook();
            idle.Stop();
            cue.Stop();
            settingsView=new SettingsView(this,draft,playing,talking);
            SettingsView view=settingsView;
            ShowSettingsWindow(view.Dialog);
            accepted=true;
            draft=settingsView.Draft;
            pending=settingsView.Pending;
            playbackChanged=settingsView.PlaybackChanged;
        }
        finally
        {
            settingsView=null;
            ignoreEscapeUntil = DateTime.UtcNow.AddMilliseconds(350);
            try
            {
                previewOuter = previewPanel = editing = false;
                opt = draft;
                mouseOver=Bounds.Contains(Forms.Control.MousePosition);
                if (opt.翻页方式 == original.翻页方式) pixelOffset = oldPixel;
                ApplyPreferences(true);
                if(restoreHidden){if(Capture)Capture=false;if(HasPersistentHiddenVisual)Repaint();else Hide();}
            }
            finally
            {
                ResumeGlobalHotkeys();
                UpdateDeadlines();
            }
        }

        if (accepted && conflicts.Length > 0 && HotkeysChanged(original, opt))
            Forms.MessageBox.Show(this,
                "设置已保存。\n以下快捷键已被其他程序占用，仅在墨行窗口内有效：" + conflicts,
                "快捷键提示", Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Information);
        if(pending!=null)
        {
            pending();
            return;
        }
        if(!playbackChanged){
            if(playing) Play();
            else if(talking) Talk();
        }
    }
    static void ShowSettingsWindow(Window dialog)
    {
        var frame=new System.Windows.Threading.DispatcherFrame();
        dialog.Closed+=delegate{frame.Continue=false;};
        dialog.Show();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }


    sealed partial class SettingsView
    {
        readonly Strip reader;
        public Preferences Draft;
        public readonly ReaderPanel Dialog;
        public readonly Segmented Tabs, Theme;
        public Action Pending;
        bool playActive, talkActive;
        public readonly Dictionary<string,FrameworkElement> Fields=new Dictionary<string,FrameworkElement>();
        readonly List<StackPanel> pages=new List<StackPanel>();
        readonly Forms.Timer borderDelay = new Forms.Timer { Interval=750 };
        readonly PropertyDescriptorCollection props=TypeDescriptor.GetProperties(typeof(Preferences));
        readonly Dictionary<string,Grid> rows=new Dictionary<string,Grid>();
        readonly Dictionary<string,MiniSlider> sliderBars=new Dictionary<string,MiniSlider>();
        readonly Dictionary<string,TextBlock> shortcutHints=new Dictionary<string,TextBlock>();
        readonly Dictionary<string,KeyCap> shortcutCaps=new Dictionary<string,KeyCap>();
        public bool PlaybackChanged;
        readonly StackPanel host=new StackPanel();
        TextBlock liveStatus,shortcutCaptureHint;KeyCap shortcutCaptureCap;
        string shortcutCaptureId;
        int shortcutMouseMask,keyRowMouseMask;
        bool preserveReadingHeight=true;
        string previewHiddenImageKey;
        readonly HashSet<string> collapsedGroups=new HashSet<string>();
        readonly Dictionary<string,double> minimums=new Dictionary<string,double>();
        readonly Dictionary<string,int> maximums=new Dictionary<string,int>();
        readonly Dictionary<string, int[]> limits = new Dictionary<string, int[]>
        {
            { "FontOutlineWidth", new[] { 1, 8 } },
            { "FontOutlineOpacity", new[] { 0, 100 } },
            { "FontShadowOpacity", new[] { 0, 100 } },
            { "不透明度", new[] { 0, 100 } },
            { "文字不透明度", new[] { 1, 100 } },
            { "宽度", new[] { 1, Math.Max(1600, (int)(Forms.Screen.PrimaryScreen.Bounds.Width / 1.2)) } },
            { "行高", new[] { 10, 300 } },
            { "行间距", new[] { -20, 100 } },
            { "字矩", new[] { -20, 100 } },
            { "段矩", new[] { -20, 100 } },
            { "下划线高度", new[] { 1, 10 } },
            { "下划线距离", new[] { 0, 20 } },
            { "下划线不透明度", new[] { 0, 100 } },
            { "下划线间隔", new[] { 0, 20 } },
            { "首行缩进", new[] { 0, 5 } },
            { "显示行数", new[] { 1, 50 } },
            { "透明度滚轮步长", new[] { 1, 100 } },
            { "边线高度", new[] { 1, 12 } },
            { "边线长度", new[] { 4, 100 } },
            { "循环间隔", new[] { 20, 2000 } },
            { "边线时长", new[] { 100, 60000 } },
            { "每次翻行数", new[] { 1, 50 } },
            { "每次位移", new[] { 0, 50 } },
            { "自动每次翻行数", new[] { 1, 50 } },
            { "自动滚动距离", new[] { 0, 50 } },
            { "滚轮间隔", new[] { 0, 5000 } },
            { "四周留白", new[] { 0, 100 } },
            { "上留白", new[] { 0, 100 } },{ "下留白", new[] { 0, 100 } },{ "左留白", new[] { 0, 100 } },{ "右留白", new[] { 0, 100 } },
            { "圆角半径", new[] { 0, 40 } },
            { "每行毫秒", new[] { 0, 10000 } },
            { "擦除线不透明度", new[] { 0, 100 } },
            { "朗读速度", new[] { -10, 10 } },
            { "朗读音量", new[] { 0, 100 } },
            { "朗读音调", new[] { -50, 50 } },
            { "朗读停顿", new[] { 0, 5000 } },
            { "进度条高度", new[] { 1, 30 } },
            { "进度条不透明度", new[] { 0, 100 } },
            { "阅读边框高度", new[] { 1, 12 } },
            { "阅读边框不透明度", new[] { 0, 100 } }
            ,{ "隐藏常显不透明度", new[] { 0, 100 } }
            ,{ "隐藏常显像素粗细", new[] { 1, 20 } }
            ,{ "隐藏常显图片大小", new[] { 1, 200 } }
        };
        // Short feature hints live on hover; pages no longer repeat long help paragraphs.
        static readonly Dictionary<string,string> FieldHints=new Dictionary<string,string>{
            {"文字色","正文与页眉页脚的基础文字颜色。"},{"背景色","阅读面板的背景颜色。"},{"高亮色","搜索命中文字的颜色。"},
            {"文字不透明度","正文与装饰文字的不透明度，也是各“跟随文字透明度”的基准值。"},{"不透明度","阅读面板背景的独立不透明度；可勾选跟随文字透明度。"},{"圆角半径","阅读面板四角的圆角大小。"},
            {"字体","选择系统字体，或导入字体文件。"},{"字体点数","正文字号。"},{"字重","正文字形粗细。"},
            {"行高","一行文字占用的高度。"},{"行间距","相邻文字行之间的额外间距。"},{"字矩","相邻字符的额外间距。"},{"段矩","相邻段落之间的额外间距。"},
            {"首行缩进","每段首行缩进的宽度。"},{"自动换行","文字到达页面宽度后自动折到下一行。"},{"不留空行","显示时去掉段间换行并连续折行；与自动换行互斥。"},
            {"下划线样式","下划线的线条样式；选择“无”即关闭下划线。"},{"下划线高度","下划线的线条粗细。"},{"下划线间隔","虚线间隔或波浪长度。"},
            {"下划线颜色","下划线的颜色。"},{"下划线不透明度","下划线的独立不透明度。"},{"下划线距离","下划线到文字基线的距离。"},
            {"FontOutline","开启或关闭全部文字描边。"},{"FontOutlineWidth","描边线条宽度，最小 0.01 px。"},{"FontOutlineOpacity","描边的独立不透明度；可跟随文字透明度。"},{"FontOutlineColor","描边颜色。"},
            {"FontShadow","开启或关闭全部文字阴影。"},{"FontShadowOffset","阴影相对文字的偏移，最小 0.01 px。"},{"FontShadowOpacity","阴影的独立不透明度；可跟随文字透明度。"},{"FontShadowColor","阴影颜色。"},
            {"上边距","正文上方的文字效果留白。"},{"下边距","正文下方的文字效果留白。"},{"左边距","正文左侧的文字效果留白。"},{"右边距","正文右侧的文字效果留白。"},
            {"隐藏常显模式","主界面隐藏后常显的内容：关闭、自定义图片或主界面像素。"},{"隐藏常显图片","自定义图片路径；主界面隐藏后按所选区域和大小显示。"},{"隐藏常显图片区域","图片显示区域的左、上、宽、高百分比；可在主界面框选并逐项微调。"},{"隐藏常显图片大小","图片在所选显示区域内的缩放大小，范围1%至200%。"},{"隐藏常显像素","从主界面按住左键拖动，像画线一样选择需要常显的像素。"},{"隐藏常显像素粗细","主界面像素常显时的方块粗细，范围1至20 px。"},{"隐藏常显颜色","主界面像素常显时统一使用的颜色。"},{"隐藏常显不透明度","隐藏后自定义图片或主界面像素的不透明度。"},
            {"宽度","阅读面板中正文的排版宽度。"},{"显示行数","正文显示高度；最低为一行。"},{"四周留白","同步模式下统一设置四边透明感应留白。"},{"上留白","正文面板上方的透明感应留白。"},{"下留白","正文面板下方的透明感应留白。"},{"左留白","正文面板左侧的透明感应留白。"},{"右留白","正文面板右侧的透明感应留白。"},
            {"阅读边框","开启或关闭正文区域的背景边框线。"},{"阅读边框高度","背景边框线的线条粗细。"},{"阅读边框颜色","背景边框线的颜色。"},{"阅读边框不透明度","背景边框线的独立不透明度；可跟随文字透明度。"},{"边框隐藏常显","主界面隐藏后仍保留并显示背景边框线。"},
            {"显示进度条","开启或关闭阅读进度条。"},{"进度条位置","进度条贴近面板的上、下、左或右侧。"},{"进度条方向","进度条从起点向终点增长的方向。"},
            {"进度条高度","进度条的线条粗细。"},{"进度条颜色","进度条颜色。"},{"进度条不透明度","进度条的独立不透明度；可跟随文字透明度。"},
            {"显示页眉","开启或关闭页眉。"},{"显示页脚","开启或关闭页脚。"},
            {"页眉左","页眉左侧内容；长按可设置该槽位样式。"},{"页眉中","页眉中间内容；长按可设置该槽位样式。"},{"页眉右","页眉右侧内容；长按可设置该槽位样式。"},
            {"页脚左","页脚左侧内容；长按可设置该槽位样式。"},{"页脚中","页脚中间内容；长按可设置该槽位样式。"},{"页脚右","页脚右侧内容；长按可设置该槽位样式。"},
            {"启动边线","启动时播放圆角边框提示。"},{"边线高度","启动边线的线条粗细。"},{"边线长度","每段亮线的长度。"},{"循环间隔","亮线循环移动的间隔。"},{"边线时长","启动边线的总显示时间。"},{"边线颜色一","第一段亮线颜色。"},{"边线颜色二","第二段亮线颜色。"},
            {"上一步","点击后按下新快捷键；Backspace/Delete 清除，Esc 取消。"},{"下一步","点击后按下新快捷键；Backspace/Delete 清除，Esc 取消。"},{"上一章","点击后按下新快捷键；Backspace/Delete 清除，Esc 取消。"},{"下一章","点击后按下新快捷键；Backspace/Delete 清除，Esc 取消。"},
            {"老板键","隐藏或显示阅读器的全局快捷键。"},{"翻页方式","鼠标滚轮和阅读键的手动翻页方式。"},{"每次翻行数","手动按行翻动时每次前进行数。"},{"每次位移","手动滚动时每次移动的像素数。"},
            {"自动翻页方式","自动翻页采用的翻动方式。"},{"自动每次翻行数","自动按行翻动时每次前进行数。"},{"自动滚动距离","自动滚动时每次移动的像素数。"},{"每行毫秒","自动翻页间隔；越小越快。"},
            {"擦除线颜色","翻页擦除线的颜色。"},{"擦除线不透明度","翻页擦除线的独立不透明度；可跟随文字透明度。"},{"滚轮控制","滚轮监听范围；全屏模式可控制其他窗口上方的阅读器。"},{"滚轮间隔","连续滚轮的节流间隔；0 为不节流。"},{"透明度滚轮步长","Ctrl+滚轮每格调整背景不透明度的百分比。"},
            {"鼠标移出隐藏正文","鼠标离开后隐藏正文，移入时恢复。"},{"鼠标移入按键","移入时直接显示，或按住指定键再显示。"},{"MouseRevealButton","移入显示使用的自定义鼠标键。"},{"双击隐藏窗口","双击正文隐藏阅读器。"},
            {"自动隐藏","未翻页达到该时长后隐藏；0 为关闭。"},{"隐藏单位","自动隐藏的计时单位。"},{"自动关闭","未翻页达到该时长后保存并退出；0 为关闭。"},{"关闭单位","自动关闭的计时单位。"},
            {"显示托盘图标","显示或隐藏系统托盘图标。"},{"窗口标题","阅读器与托盘图标的标题。"},{"图标路径","自定义程序与托盘图标；留空使用默认图标。"},
            {"防截屏","阻止常见截图和录屏捕获阅读窗口。"},{"朗读语音","朗读使用系统默认语音或指定已安装语音。"},{"朗读速度","语音速度。"},{"朗读音量","语音音量。"},{"朗读音调","语音音调。"},{"朗读停顿","句间停顿时间。"},
            {"自定义界面颜色","启用下方模板与配色方案。"},{"界面背景色","设置面板和菜单的页面背景。"},{"卡片背景色","设置卡片的背景颜色。"},{"控件背景色","输入框和普通按钮的背景颜色。"},
            {"界面强调色","高亮、焦点和选中状态的颜色。"},{"界面文字色","设置界面的主要文字颜色。"},{"辅助文字色","标签和说明文字颜色。"},{"按钮悬停色","按钮悬停时的叠加色。"},
            {"悬浮提示背景色","所有悬浮提示的背景颜色。"},{"悬浮提示文字色","所有悬浮提示的文字颜色。"},{"导航栏底色","设置导航栏的背景颜色。"},{"选中标签底色","当前导航标签的背景颜色。"}
        };
        static readonly Dictionary<string,string> GroupHints=new Dictionary<string,string>{
            {"文字","字体、字号、行距与段落排版。"},{"下划线","下划线的样式、粗细、间隔、颜色、透明度和位置。"},{"字体描边","文字描边的开关、宽度、不透明度和颜色。"},{"字体阴影","文字阴影的开关、偏移、不透明度和颜色。"},{"内容边距（像素）","给文字特效留出空间；输入框上滚轮每次调整 1 px。"},
            {"正文区域","正文尺寸、背景边框，以及隐藏后常显、内容边距、进度条和启动边线提示。"},{"隐藏后常显","主界面隐藏后保持显示的边框线、自定义图片或主界面像素。"},{"进度条","可放在四边并按正反方向增长，自动避开正文。"},{"页眉与页脚","六个槽位可独立显示内容；长按槽位设置字体样式。"},
            {"启动边线提示","启动时沿面板边框循环播放的两色亮线。"},{"阅读键","点击键帽后按新快捷键；清除或取消见悬浮提示。"},{"全局","两列显示全局按钮；长按任意按钮设置快捷键。"},
            {"翻页与自动翻页","手动与自动参数分别保存；数字越小翻动越快。"},{"鼠标移出隐藏窗口","移入显示、移出隐藏和双击行为。"},{"未翻页计时隐藏","自动隐藏与自动关闭独立计时，0 为关闭。"},
            {"托盘","设置托盘图标、标题和右键菜单项目。"},{"隐私","阻止截图或录屏获取阅读窗口。"},{"自定义朗读配置","本地系统语音、语速、音量、音调和停顿。"},
            {"日志","导出运行日志以排查问题。"},{"系统","关于程序或恢复默认设置。"},{"自定义界面","启用后可选择模板并微调界面颜色。"},{"日间模板","点击一次应用整套日间配色。"},{"黑夜模板","点击一次应用整套黑夜配色。"},
            {"界面与按钮","页面、卡片、控件、文字和提示气泡配色。"},{"导航与标签","导航栏与当前标签的配色。"},{"我的配色","点击空位保存配色，点击已有项应用；右键覆盖，长按重命名。"}
        };
        sealed class FoldHeader : TextBlock
        {
            readonly Action<FoldHeader> toggled;
            public bool Expanded{get;private set;}
            public FoldHeader(string title,bool expanded,Action<FoldHeader> onToggle){
                Text=title;Foreground=Ui.FgDim;FontSize=11.5;FontFamily=Ui.UiFont;
                VerticalAlignment=VerticalAlignment.Center;Margin=new Thickness(4,11,4,6);
                Background=Brushes.Transparent;Cursor=Cursors.Hand;Focusable=true;
                Expanded=expanded;toggled=onToggle;UpdateArrow();
                System.Windows.Automation.AutomationProperties.SetName(this,title);
            }
            void UpdateArrow(){
                var arrow=new StreamGeometry();
                using(var path=arrow.Open()){
                    if(Expanded){
                        path.BeginFigure(new Point(1,2.5),false,false);
                        path.LineTo(new Point(4,5.5),true,false);path.LineTo(new Point(7,2.5),true,false);
                    }else{
                        path.BeginFigure(new Point(2.5,1),false,false);
                        path.LineTo(new Point(5.5,4),true,false);path.LineTo(new Point(2.5,7),true,false);
                    }
                }
                var drawing=new GeometryDrawing(null,new Pen(Ui.FgDim,1.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},arrow);
                var group=new DrawingGroup();group.Children.Add(drawing);
                Background=new DrawingBrush(group){Viewbox=new Rect(0,0,8,8),ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.None,AlignmentX=AlignmentX.Right,AlignmentY=AlignmentY.Center};
            }
            public void Toggle(){Expanded=!Expanded;toggled(this);UpdateArrow();}
            protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){base.OnMouseLeftButtonUp(e);Toggle();e.Handled=true;}
            protected override void OnKeyDown(KeyEventArgs e){
                if(e.Key==Key.Space||e.Key==Key.Enter){Toggle();e.Handled=true;return;}
                base.OnKeyDown(e);
            }
        }
        sealed class BuiltInPalette
        {
            public readonly string Name,Value;
            public readonly bool Day;
            public BuiltInPalette(string name,bool day,string value){Name=name;Day=day;Value=value;}
        }
        // 每套均覆盖页面、卡片、控件、强调、正文、辅助文字、主按钮、悬停、
        // 导航栏与选中标签十项配色；日间与黑夜分别采用适合该环境的对比度。
        static readonly BuiltInPalette[] DayPalettes={
            new BuiltInPalette("晨雾蓝",true,AppPalettes.晨雾蓝),
            new BuiltInPalette("暖纸棕",true,"#F8F2E8|#FFFDF7|#F0E4D2|#A04A24|#30221A|#6C594B|#9A3F1F|#E7C6A8|#F1E6D5|#FFFDF7"),
            new BuiltInPalette("青瓷绿",true,"#F1F7F3|#FFFFFF|#DDECE3|#0D6E66|#17312B|#48645D|#0F766E|#A7D8C3|#E1EFE7|#FFFFFF"),
            new BuiltInPalette("雾霭灰",true,"#F2F5F8|#FFFFFF|#E2E8F0|#475569|#1E293B|#526276|#334155|#AFC0D2|#E8EEF5|#FFFFFF")
        };
        static readonly BuiltInPalette[] NightPalettes={
            new BuiltInPalette("深海蓝",false,AppPalettes.深海蓝),
            new BuiltInPalette("琥珀夜",false,"#1B1612|#271F19|#392E25|#F59E0B|#FBF4EA|#D0BEAA|#B45309|#FCD34D|#281F19|#45362A"),
            new BuiltInPalette("墨松绿",false,"#101B18|#172621|#23382F|#34D399|#EFF8F4|#A8C1B7|#047857|#6EE7B7|#16251F|#294438"),
            new BuiltInPalette("夜幕灰",false,"#15181D|#1E232A|#2B323C|#94A3B8|#F1F5F9|#B1BCCB|#475569|#CBD5E1|#1D2229|#333D49")
        };


        public SettingsView(Strip owner,Preferences data,bool playing,bool talking)
        {
            reader=owner;
            Draft=data;
            previewHiddenImageKey=HiddenImagePreviewKey(Draft);
            foreach(string title in (Draft.折叠面板状态??"").Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries))collapsedGroups.Add(title);
            playActive=playing;
            talkActive=talking;
            Dialog=new ReaderPanel(owner,"墨行设置",468,false);
            Theme=new Segmented(false,"系统","日间","黑夜"){Width=170,Margin=new Thickness(0,0,9,0)};
            Theme.UseNavigationText=true;
            Theme.Changed+=i=>{
                Draft.自定义界面颜色=false;
                if(i==0){Draft.跟随系统主题=true;ResolveThemePreference(Draft);}
                else{Draft.跟随系统主题=false;Draft.日间模式=i==1;AppPalettes.Apply(Draft,AppPalettes.Default(Draft.日间模式));}
                Refresh();Preview();if(Tabs.Selected==1)Dialog.Scroll.ScrollToTop();
            };
            var exit=Ui.Button("退出","保存设置并退出墨行",ExitReader);
            System.Windows.Automation.AutomationProperties.SetName(exit,"退出");
            DockPanel.SetDock(exit,System.Windows.Controls.Dock.Right);
            Dialog.Header.Children.Insert(1,exit);
            DockPanel.SetDock(Theme,System.Windows.Controls.Dock.Right);
            Dialog.Header.Children.Insert(2,Theme);
            liveStatus=Ui.Label("实时生效 · 自动保存",Ui.FgFaint,11.5);
            liveStatus.Margin=new Thickness(14,0,0,0);
            Ui.Tip(liveStatus,"所有修改都会立即预览并保存；长按任意功能按钮可设置快捷键");
            Dialog.Header.LastChildFill=false;
            Dialog.Header.Children.Add(liveStatus);
            Tabs=new Segmented(true,"\u64cd\u4f5c","\u5916\u89c2","\u9ad8\u7ea7");
            Tabs.UseNavigationText=true;
            DockPanel.SetDock(Tabs,System.Windows.Controls.Dock.Top);
            Dialog.Body.Children.Add(Tabs);
            Dialog.Body.Children.Add(Dialog.Scroll);
            Dialog.Scroll.Content=host;
            Dialog.Scroll.MaxHeight=Math.Min(575,Math.Max(135,Dialog.MaxHeight-178));
            Tabs.Changed+=i=>SelectPage(i);
            borderDelay.Tick+=delegate{if(Forms.Control.MouseButtons==Forms.MouseButtons.None)ClearBorder();};
            Dialog.Closed+=delegate{borderDelay.Dispose();};
            Dialog.PreviewKeyDown+=ShortcutCaptureKey;
            Dialog.PreviewMouseDown+=ShortcutCaptureMouseDown;
            Dialog.PreviewMouseUp+=ShortcutCaptureMouseUp;
            ResolveThemePreference(Draft);
            ApplyDraftTheme();
            Build();
        }

        static double Luminance(Color c)
        {
            Func<byte,double> channel=delegate(byte b){double x=b/255.0;return x<=0.04045?x/12.92:Math.Pow((x+0.055)/1.055,2.4);};
            return 0.2126*channel(c.R)+0.7152*channel(c.G)+0.0722*channel(c.B);
        }
        static double Contrast(Color a,Color b)
        {
            double x=Luminance(a),y=Luminance(b);
            return (Math.Max(x,y)+0.05)/(Math.Min(x,y)+0.05);
        }
        static Drawing.Color ReadableColor(Drawing.Color current,params Drawing.Color[] backgrounds)
        {
            bool readable=true;
            foreach(var bg in backgrounds)if(Contrast(Color.FromRgb(current.R,current.G,current.B),Color.FromRgb(bg.R,bg.G,bg.B))<4.5)readable=false;
            if(readable)return current;
            double black=double.MaxValue,white=double.MaxValue;
            foreach(var bg in backgrounds)
            {
                var c=Color.FromRgb(bg.R,bg.G,bg.B);
                black=Math.Min(black,Contrast(Colors.Black,c));
                white=Math.Min(white,Contrast(Colors.White,c));
            }
            return black>=white?Drawing.Color.Black:Drawing.Color.White;
        }
        void EnsureThemeContrast()
        {
            if(!Draft.\u81ea\u5b9a\u4e49\u754c\u9762\u989c\u8272)return;
            Draft.\u754c\u9762\u6587\u5b57\u8272=ReadableColor(Draft.\u754c\u9762\u6587\u5b57\u8272,Draft.\u754c\u9762\u80cc\u666f\u8272,Draft.\u5361\u7247\u80cc\u666f\u8272,Draft.\u63a7\u4ef6\u80cc\u666f\u8272,Draft.\u5bfc\u822a\u680f\u5e95\u8272,Draft.\u9009\u4e2d\u6807\u7b7e\u5e95\u8272);
            Draft.\u8f85\u52a9\u6587\u5b57\u8272=ReadableColor(Draft.\u8f85\u52a9\u6587\u5b57\u8272,Draft.\u754c\u9762\u80cc\u666f\u8272,Draft.\u5361\u7247\u80cc\u666f\u8272,Draft.\u63a7\u4ef6\u80cc\u666f\u8272,Draft.\u5bfc\u822a\u680f\u5e95\u8272,Draft.\u9009\u4e2d\u6807\u7b7e\u5e95\u8272);
        }
        void ApplyDraftTheme()
        {
            Ui.SetTheme(Draft.\u65e5\u95f4\u6a21\u5f0f,Draft.\u81ea\u5b9a\u4e49\u754c\u9762\u989c\u8272,
                Color.FromRgb(Draft.\u754c\u9762\u80cc\u666f\u8272.R,Draft.\u754c\u9762\u80cc\u666f\u8272.G,Draft.\u754c\u9762\u80cc\u666f\u8272.B),Color.FromRgb(Draft.\u5361\u7247\u80cc\u666f\u8272.R,Draft.\u5361\u7247\u80cc\u666f\u8272.G,Draft.\u5361\u7247\u80cc\u666f\u8272.B),
                Color.FromRgb(Draft.\u63a7\u4ef6\u80cc\u666f\u8272.R,Draft.\u63a7\u4ef6\u80cc\u666f\u8272.G,Draft.\u63a7\u4ef6\u80cc\u666f\u8272.B),Color.FromRgb(Draft.\u754c\u9762\u5f3a\u8c03\u8272.R,Draft.\u754c\u9762\u5f3a\u8c03\u8272.G,Draft.\u754c\u9762\u5f3a\u8c03\u8272.B),
                Color.FromRgb(Draft.\u754c\u9762\u6587\u5b57\u8272.R,Draft.\u754c\u9762\u6587\u5b57\u8272.G,Draft.\u754c\u9762\u6587\u5b57\u8272.B),Color.FromRgb(Draft.\u8f85\u52a9\u6587\u5b57\u8272.R,Draft.\u8f85\u52a9\u6587\u5b57\u8272.G,Draft.\u8f85\u52a9\u6587\u5b57\u8272.B),
                Color.FromRgb(Draft.\u4e3b\u6309\u94ae\u8272.R,Draft.\u4e3b\u6309\u94ae\u8272.G,Draft.\u4e3b\u6309\u94ae\u8272.B),Color.FromRgb(Draft.\u6309\u94ae\u60ac\u505c\u8272.R,Draft.\u6309\u94ae\u60ac\u505c\u8272.G,Draft.\u6309\u94ae\u60ac\u505c\u8272.B),
                Color.FromRgb(Draft.\u5bfc\u822a\u680f\u5e95\u8272.R,Draft.\u5bfc\u822a\u680f\u5e95\u8272.G,Draft.\u5bfc\u822a\u680f\u5e95\u8272.B),Color.FromRgb(Draft.\u9009\u4e2d\u6807\u7b7e\u5e95\u8272.R,Draft.\u9009\u4e2d\u6807\u7b7e\u5e95\u8272.G,Draft.\u9009\u4e2d\u6807\u7b7e\u5e95\u8272.B),Color.FromRgb(Draft.\u754c\u9762\u6587\u5b57\u8272.R,Draft.\u754c\u9762\u6587\u5b57\u8272.G,Draft.\u754c\u9762\u6587\u5b57\u8272.B),
                Color.FromRgb(Draft.悬浮提示背景色.R,Draft.悬浮提示背景色.G,Draft.悬浮提示背景色.B),Color.FromRgb(Draft.悬浮提示文字色.R,Draft.悬浮提示文字色.G,Draft.悬浮提示文字色.B));
        }

        public void SyncSystemTheme(bool? darkOverride=null)
        {
            if(!Draft.跟随系统主题)return;
            bool before=Draft.日间模式;
            ResolveThemePreference(Draft,darkOverride);
            Theme.Selected=Draft.自定义界面颜色?-1:0;
            if(before!=Draft.日间模式){Refresh();Preview();}
        }
        void Preview()
        {
            if(Draft.留白同步调整)Draft.上留白=Draft.下留白=Draft.左留白=Draft.右留白=Draft.四周留白;
            else Draft.四周留白=Draft.上留白;
            SyncWhitespaceControls();
            if(preserveReadingHeight&&Draft.阅读高度<=0&&(Draft.行高!=reader.opt.行高||Draft.行间距!=reader.opt.行间距))Draft.阅读高度=reader.TextHeight;
            reader.opt=Draft;ApplyDraftTheme();reader.ApplyPreferences(true);
            string imageKey=HiddenImagePreviewKey(Draft);
            if(imageKey!=previewHiddenImageKey&&Draft.隐藏常显模式=="自定义图片"&&File.Exists(Draft.隐藏常显图片??""))reader.PreviewHiddenOverlay(1200);
            previewHiddenImageKey=imageKey;
        }
        static string HiddenImagePreviewKey(Preferences p){return (p.隐藏常显模式??"")+"|"+(p.隐藏常显图片??"")+"|"+(p.隐藏常显图片区域??"")+"|"+(p.隐藏常显图片大小.ToString("0.####",CultureInfo.InvariantCulture))+"|"+(p.隐藏常显图片裁剪??"");}
        void SyncWhitespaceControls()
        {
            string[] keys={"四周留白","上留白","下留白","左留白","右留白"};
            foreach(string key in keys){
                double value=Convert.ToDouble(props[key].GetValue(Draft),CultureInfo.InvariantCulture);
                MiniSlider bar;if(sliderBars.TryGetValue(key,out bar))bar.Value=Math.Max(bar.Minimum,Math.Min(bar.Maximum,value));
                FrameworkElement field;if(Fields.TryGetValue(key,out field)){
                    TextBox input=field as TextBox;
                    if(input!=null){string text=value.ToString("0.00",CultureInfo.InvariantCulture);if(input.Text!=text)input.Text=text;}
                }
            }
        }
        public void ClearBorder()
        {
            borderDelay.Stop();
            reader.previewPanel=reader.previewOuter=false;
            reader.Repaint();
        }
        void MarkBorder(string key)
        {
            if(key!="四周留白"&&!key.EndsWith("边距")&&!key.EndsWith("留白"))return;
            reader.previewOuter=key=="四周留白"||key.EndsWith("留白");reader.previewPanel=!reader.previewOuter;
            borderDelay.Stop();borderDelay.Start();
        }
        public void SelectPage(int index)
        {
            ClearBorder();
            Tabs.Selected=index;
            for(int i=0;i<pages.Count;i++)pages[i].Visibility=i==index?Visibility.Visible:Visibility.Collapsed;
            Dialog.Scroll.ScrollToTop();
        }
        StackPanel Page()
        {
            var page=new StackPanel();
            pages.Add(page);host.Children.Add(page);return page;
        }
        void Group(StackPanel page,string title,params UIElement[] children)
        {
            Border card=ReaderPanel.Card(children);string hint;
            FoldHeader caption=new FoldHeader(title,!collapsedGroups.Contains(title),delegate(FoldHeader header){
                if(header.Expanded)collapsedGroups.Remove(title);else collapsedGroups.Add(title);
                Draft.折叠面板状态=String.Join("|",collapsedGroups.OrderBy(x=>x,StringComparer.Ordinal).ToArray());
                card.Visibility=header.Expanded?Visibility.Visible:Visibility.Collapsed;
            });
            if(GroupHints.TryGetValue(title,out hint))Ui.Tip(caption,hint);
            page.Children.Add(caption);
            card.Visibility=caption.Expanded?Visibility.Visible:Visibility.Collapsed;
            if(hint!=null)Ui.Tip(card,hint);
            page.Children.Add(card);
        }
        void FlatGroup(StackPanel page,string title,params UIElement[] children)
        {
            TextBlock caption=ReaderPanel.Caption(title);string hint;
            if(GroupHints.TryGetValue(title,out hint))Ui.Tip(caption,hint);
            page.Children.Add(caption);
            Border card=ReaderPanel.Card(children);if(hint!=null)Ui.Tip(card,hint);
            page.Children.Add(card);
        }
        static Border Divider(){return new Border{Height=1,Background=Ui.Line,Opacity=0.72,Margin=new Thickness(4,10,4,5)};}
        Grid FieldRow(string key,string label,FrameworkElement input)
        {
            var row=ReaderPanel.Row(label,input);
            string hint;if(FieldHints.TryGetValue(key,out hint))Ui.Tip(row,hint);
            rows[key]=row;
            return row;
        }
        void Enable(string key,bool enabled)
        {
            rows[key].IsEnabled=enabled; rows[key].Opacity=enabled?1:0.4;
        }
        void Refresh()
        {
            Enable("显示行数",true);
            bool singleMargin=Draft.留白同步调整;
            foreach(string key in new[]{"上留白","下留白","左留白","右留白"})Enable(key,!singleMargin);
            MiniSlider marginBar;if(sliderBars.TryGetValue("四周留白",out marginBar)){marginBar.IsEnabled=singleMargin;marginBar.Opacity=singleMargin?1:0.4;}
            FrameworkElement marginInput;if(Fields.TryGetValue("四周留白",out marginInput)){
                marginInput.IsEnabled=singleMargin;marginInput.Opacity=singleMargin?1:0.4;
                FrameworkElement well=marginInput.Parent as FrameworkElement;if(well!=null){well.IsEnabled=singleMargin;well.Opacity=singleMargin?1:0.4;}
            }
            foreach(string key in new[]{"页眉左","页眉中","页眉右"})Enable(key,Draft.显示页眉);
            foreach(string key in new[]{"页脚左","页脚中","页脚右"})Enable(key,Draft.显示页脚);
            Enable("每次翻行数",Draft.翻页方式==TurnMode.按行);
            Enable("每次位移",Draft.翻页方式==TurnMode.像素位移);
            Enable("自动每次翻行数",Draft.自动翻页方式==TurnMode.按行);
            Enable("自动滚动距离",Draft.自动翻页方式==TurnMode.像素位移);
            foreach(string key in new[]{"进度条高度","进度条颜色","进度条不透明度","进度条位置","进度条方向"})Enable(key,Draft.显示进度条);
            bool erase=Draft.翻页方式==TurnMode.擦除||Draft.自动翻页方式==TurnMode.擦除;
            Enable("擦除线颜色",erase);
            Enable("擦除线不透明度",erase);
            foreach(string key in new[]{"边线高度","边线长度","循环间隔","边线颜色一","边线颜色二","边线时长"})Enable(key,Draft.启动边线);
            bool underline=!String.IsNullOrEmpty(Draft.下划线样式)&&Draft.下划线样式!="无";
            foreach(string key in new[]{"下划线高度","下划线间隔","下划线颜色","下划线不透明度","下划线距离"})Enable(key,underline);
            foreach(string key in new[]{"阅读边框高度","阅读边框颜色","阅读边框不透明度","边框隐藏常显"})Enable(key,Draft.阅读边框);
            Enable("隐藏常显图片",Draft.隐藏常显模式=="自定义图片");
            Enable("隐藏常显图片区域",Draft.隐藏常显模式=="自定义图片");
            Enable("隐藏常显图片大小",Draft.隐藏常显模式=="自定义图片");
            Enable("隐藏常显像素",Draft.隐藏常显模式=="主界面像素");
            Enable("隐藏常显颜色",Draft.隐藏常显模式=="主界面像素");
            Enable("隐藏常显像素粗细",Draft.隐藏常显模式=="主界面像素");
            Enable("隐藏常显不透明度",Draft.隐藏常显模式!="关闭");
            Enable("鼠标移入按键",Draft.鼠标移出隐藏正文);
            Enable("MouseRevealButton",Draft.鼠标移出隐藏正文&&Draft.鼠标移入按键=="MouseButton");
            Enable("滚轮间隔",Draft.滚轮控制!=WheelScope.关闭);
            foreach(string key in new[]{"FontOutlineWidth","FontOutlineOpacity","FontOutlineColor"})Enable(key,Draft.FontOutline);
            foreach(string key in new[]{"FontShadowOffset","FontShadowOpacity","FontShadowColor"})Enable(key,Draft.FontShadow);
            Enable("段矩",!Draft.不留空行);
            Enable("首行缩进",!Draft.不留空行);
            foreach(string key in rows.Keys.Where(k=>k.StartsWith("托盘菜单",StringComparison.Ordinal)).ToArray())Enable(key,Draft.显示托盘图标);
        }

        void ExitReader()
        {
            Pending=delegate{reader.BeginInvoke(new Action(delegate{if(!reader.IsDisposed)reader.Close();}));};
            Dialog.Close();
        }

        void Build()
        {
            host.Children.Clear();pages.Clear();Fields.Clear();rows.Clear();sliderBars.Clear();shortcutHints.Clear();shortcutCaps.Clear();
            Fields["CustomTemplate1"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplate2"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplate3"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplate4"]=new Border{Visibility=Visibility.Collapsed};
            Fields["CustomTemplateName1"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplateName2"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplateName3"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplateName4"]=new Border{Visibility=Visibility.Collapsed};
            foreach(string legacy in new[]{"上","下","左","右","自动播放","有声阅读","下一页","关键词","多行模式","快捷命令","快捷键版本","跟随系统主题","主按钮色","变色频率","边线版本","页眉内容","页脚内容","页眉位置","页脚位置","页眉页脚版本","页眉左样式","页眉中样式","页眉右样式","页脚左样式","页脚中样式","页脚右样式","字体文件","字体点数","阅读高度","托盘菜单版本","折叠面板状态"})Fields[legacy]=new Border{Visibility=Visibility.Collapsed};
            minimums.Clear();maximums.Clear();
            Theme.Selected=Draft.\u81ea\u5b9a\u4e49\u754c\u9762\u989c\u8272?-1:(Draft.\u8ddf\u968f\u7cfb\u7edf\u4e3b\u9898?0:(Draft.\u65e5\u95f4\u6a21\u5f0f?1:2));
            Fields["日间模式"]=Theme;
            Actions.Clear();
            Actions.Add("退出",ExitReader);
            var control=Page();
            ReadPage(control);
            var look=Page();
            Group(look,"\u989c\u8272",Palette("\u6587\u5b57\u8272","\u6587\u5b57","#FFFFFF #E8E6E0 #C0C4C8 #8A9099 #3B3228 #000000 #F9E2AF #A6E3A1"),Palette("\u80cc\u666f\u8272","\u80cc\u666f","#000000 #1E1F22 #2B2D31 #0F1B2D #3B3228 #FFFFFF #F5F1E6 #C7EDCC"),Palette("\u9ad8\u4eae\u8272","\u9ad8\u4eae","#FF0000 #FF947F #F9E2AF #A6E3A1 #74C7EC #5B9BFF #CBA6F7 #F5C2E7"),Slider("\u6587\u5b57\u4e0d\u900f\u660e\u5ea6","\u6587\u5b57\u4e0d\u900f\u660e\u5ea6","%"),Slider("\u4e0d\u900f\u660e\u5ea6","\u80cc\u666f\u4e0d\u900f\u660e\u5ea6","%","背景跟随文字透明度","跟随文字透明度"),Slider("\u5706\u89d2\u534a\u5f84","\u5706\u89d2\u534a\u5f84","px"));
            var weights=Preferences.字重选项;
            Grid fontSizeRow;
            var fontRow=FontRow(out fontSizeRow);
            var textSections=new StackPanel();
            Group(textSections,"下划线",
                DropdownChoice("下划线样式","下划线样式",Preferences.下划线选项,Math.Max(0,Array.IndexOf(Preferences.下划线选项,Draft.下划线样式)),i=>Draft.下划线样式=Preferences.下划线选项[i]),
                Slider("下划线高度","下划线高度","px"),Slider("下划线间隔","字符间隔","px"),
                Palette("下划线颜色","下划线颜色","#000000 #FFFFFF #EF4444 #F97316 #EAB308 #22C55E #3B82F6 #8B5CF6"),
                Slider("下划线不透明度","下划线不透明度","%","下划线跟随文字透明度","跟随文字透明度"),Slider("下划线距离","距文字","px"));
            Group(textSections,"字体描边",
                Switch("FontOutline","字体描边"),Slider("FontOutlineWidth","描边宽度","px"),Slider("FontOutlineOpacity","描边不透明度","%","FontOutlineFollowText","跟随文字透明度"),
                Palette("FontOutlineColor","描边颜色","#000000 #FFFFFF #374151 #EF4444 #3B82F6 #10B981"));
            Group(textSections,"字体阴影",
                Switch("FontShadow","字体阴影"),ShadowOffsetRow(),Slider("FontShadowOpacity","阴影不透明度","%","FontShadowFollowText","跟随文字透明度"),
                Palette("FontShadowColor","阴影颜色","#000000 #FFFFFF #374151 #EF4444 #3B82F6 #10B981"));
            Group(look,"文字",fontRow,fontSizeRow,DropdownChoice("字重","字重",weights,Math.Max(0,Array.IndexOf(weights,Draft.字重)),i=>Draft.字重=weights[i]),Slider("行高","行高","px"),Slider("行间距","行间距","px"),Slider("字矩","字矩","px"),Slider("段矩","段矩","px"),Slider("首行缩进","首行缩进","字宽"),
                Switch("自动换行","自动换行"),Switch("不留空行","不留空行"),textSections);
            var pads=new UniformGrid{Rows=1};
            foreach(string side in new[]{"上","下","左","右"})
            {
                string key=side+"边距";
                var input=Number(key,0,200,null); input.Width=58;
                pads.Children.Add(ReaderPanel.Row(side,input,21));
            }
            var readingSections=new StackPanel();
            Group(readingSections,"隐藏后常显",HiddenOverlayRows());
            Group(readingSections,"内容边距（像素）",pads);
            var outerMargins=new StackPanel();
            outerMargins.Children.Add(Slider("四周留白","四周透明留白","px","留白同步调整","同步调整"));
            foreach(string direction in new[]{"上","下","左","右"})outerMargins.Children.Add(Slider(direction+"留白",direction+"留白","px"));
            Group(look,"正文区域",Slider("宽度","正文宽度",""),
                Slider("显示行数","正文高度","行"),outerMargins,
                Switch("阅读边框","背景边框线"),Slider("阅读边框高度","边框高度","px"),
                Palette("阅读边框颜色","边框颜色","#5B9BFF #FFFFFF #000000 #EF4444 #F97316 #22C55E #8B5CF6"),
                Slider("阅读边框不透明度","不透明度","%","阅读边框跟随文字透明度","跟随文字透明度"),
                readingSections);
            string[] progressPositions={"上","下","左","右"};
            string[] progressDirections=Draft.进度条位置=="左"||Draft.进度条位置=="右"?new[]{"从上到下","从下到上"}:new[]{"从左到右","从右到左"};
            Group(readingSections,"进度条",Switch("显示进度条","显示进度条"),
                DropdownChoice("进度条位置","进度条位置",progressPositions,Array.IndexOf(progressPositions,Draft.进度条位置),i=>{
                    double offset=Dialog.Scroll.VerticalOffset;
                    Draft.进度条位置=progressPositions[i];NormalizeNewOptions(Draft);
                    Build();SelectPage(1);Dialog.Scroll.ScrollToVerticalOffset(offset);
                }),
                DropdownChoice("进度条方向","朝向方向",progressDirections,Array.IndexOf(progressDirections,Draft.进度条方向),i=>Draft.进度条方向=progressDirections[i]),
                Slider("进度条高度","进度条粗细","px"),
                Palette("进度条颜色","进度条颜色","#5B9BFF #FFFFFF #000000 #FF4D4F #22C55E #F59E0B #A855F7"),Slider("进度条不透明度","不透明度","%","进度条跟随文字透明度","跟随文字透明度"));
            var slotOptions=new[]{"不显示"}.Concat(Preferences.页眉页脚选项).ToArray();
            Func<string,int> slotIndex=value=>String.IsNullOrEmpty(value)?0:Math.Max(1,Array.IndexOf(Preferences.页眉页脚选项,value)+1);
            Group(look,"页眉与页脚",
                Switch("显示页眉","显示页眉"),
                DropdownChoice("页眉左","页眉 · 左",slotOptions,slotIndex(Draft.页眉左),ChromeOptionUpdate("页眉左","页眉 · 左"),delegate{EditChromeStyle("页眉左样式");}),
                DropdownChoice("页眉中","页眉 · 中",slotOptions,slotIndex(Draft.页眉中),ChromeOptionUpdate("页眉中","页眉 · 中"),delegate{EditChromeStyle("页眉中样式");}),
                DropdownChoice("页眉右","页眉 · 右",slotOptions,slotIndex(Draft.页眉右),ChromeOptionUpdate("页眉右","页眉 · 右"),delegate{EditChromeStyle("页眉右样式");}),
                Switch("显示页脚","显示页脚"),
                DropdownChoice("页脚左","页脚 · 左",slotOptions,slotIndex(Draft.页脚左),ChromeOptionUpdate("页脚左","页脚 · 左"),delegate{EditChromeStyle("页脚左样式");}),
                DropdownChoice("页脚中","页脚 · 中",slotOptions,slotIndex(Draft.页脚中),ChromeOptionUpdate("页脚中","页脚 · 中"),delegate{EditChromeStyle("页脚中样式");}),
                DropdownChoice("页脚右","页脚 · 右",slotOptions,slotIndex(Draft.页脚右),ChromeOptionUpdate("页脚右","页脚 · 右"),delegate{EditChromeStyle("页脚右样式");}));
            Group(readingSections,"\u542f\u52a8\u8fb9\u7ebf\u63d0\u793a",Switch("\u542f\u52a8\u8fb9\u7ebf","\u542f\u52a8\u8fb9\u7ebf"),
                Slider("\u8fb9\u7ebf\u9ad8\u5ea6","\u8fb9\u7ebf\u9ad8\u5ea6","px"),
                Slider("\u8fb9\u7ebf\u957f\u5ea6","\u7ebf\u6bb5\u957f\u5ea6","px"),
                Slider("\u5faa\u73af\u95f4\u9694","\u5faa\u73af\u95f4\u9694","ms/次"),
                Slider("\u8fb9\u7ebf\u65f6\u957f","\u663e\u793a\u65f6\u957f","\u6beb\u79d2"),
                Palette("\u8fb9\u7ebf\u989c\u8272\u4e00","\u989c\u8272\u4e00","#FF0000 #FF4D4F #FF7A45 #EF4444 #F43F5E #E11D48"),
                Palette("\u8fb9\u7ebf\u989c\u8272\u4e8c","\u989c\u8272\u4e8c","#0000FF #1677FF #2563EB #3B82F6 #06B6D4 #10B981"));

            var readingKeys=new UniformGrid{Columns=2};
            foreach(string key in new[]{"上一步","下一步","上一章","下一章"})readingKeys.Children.Add(KeyRow(key));
            FlatGroup(control,"阅读键",readingKeys);
            var globalActions=new UniformGrid{Columns=2};
            globalActions.Children.Add(KeyRow("老板键",true,"隐藏/显示"));
            foreach(UIElement item in WindowActions())globalActions.Children.Add(item);
            FlatGroup(control,"全局",globalActions);
            Ui.Tip(globalActions,"长按按钮设置快捷键；Backspace/Delete 清除，Esc 取消。Ctrl/Alt/Shift 组合可全局使用。"+reader.conflicts);

            Group(control,"翻页与自动翻页",Choice("翻页方式","手动翻页方式",new[]{"按行","整页","滚动","擦除"},(int)Draft.翻页方式,i=>Draft.翻页方式=(TurnMode)i),
                Slider("每次翻行数","手动每次翻动","行"),Slider("每次位移","手动滚动距离","px"),
                Divider(),
                Choice("自动翻页方式","自动翻页方式",new[]{"按行","整页","滚动","擦除"},(int)Draft.自动翻页方式,i=>Draft.自动翻页方式=(TurnMode)i),
                Slider("自动每次翻行数","自动每次翻动","行"),Slider("自动滚动距离","自动滚动距离","px"),Slider("每行毫秒","自动翻页间隔","毫秒"),
                Divider(),
                Palette("擦除线颜色","擦除线颜色","#5B9BFF #FFFFFF #000000 #FF4D4F #22C55E #F59E0B #A855F7"),Slider("擦除线不透明度","擦除线不透明度","%","擦除线跟随文字透明度","跟随文字透明度"),
                Choice("滚轮控制","滚轮控制",new[]{"关闭","当前窗口","全屏"},(int)Draft.滚轮控制,i=>Draft.滚轮控制=(WheelScope)i),
                Slider("滚轮间隔","滚轮触发间隔","毫秒"),Slider("透明度滚轮步长","Ctrl+滚轮透明度步长","%/格"));
            Group(control,"鼠标移出隐藏窗口",Switch("鼠标移出隐藏正文","移出隐藏正文"),
                Choice("\u9f20\u6807\u79fb\u5165\u6309\u952e","\u79fb\u5165\u663e\u793a",new[]{"\u76f4\u63a5","Ctrl","Shift","Alt","\u81ea\u5b9a\u4e49"},Math.Max(0,Array.IndexOf(new[]{"None","Ctrl","Shift","Alt","MouseButton"},Draft.鼠标移入按键)),i=>Draft.鼠标移入按键=new[]{"None","Ctrl","Shift","Alt","MouseButton"}[i]),
                RevealKeyRow(),
                Switch("双击隐藏窗口","双击隐藏窗口"));
            Group(control,"未翻页计时隐藏",TimeoutRow(true),TimeoutRow(false));
            var advanced=Page();
            Group(advanced,"系统",Tiles(2,RunButton("about","关于",reader.About,bindShortcut:false),RunButton("reset-defaults","恢复默认",delegate{Draft=new Preferences();ResolveThemePreference(Draft);collapsedGroups.Clear();preserveReadingHeight=false;Build();Preview();preserveReadingHeight=true;},bindShortcut:false)));
            var trayMenu=TrayMenuEditor();
            Group(advanced,"托盘",
                Switch("显示托盘图标","显示托盘图标"),TextField("窗口标题","托盘标题"),TextField("图标路径"),
                ReaderPanel.Caption("右键托盘菜单项目"),trayMenu);
            Group(advanced,"隐私",Switch("防截屏","防截屏"));
            string[] speechVoices=new[]{"跟随系统默认"}.Concat(Strip.InstalledSpeechVoices()).ToArray();
            int speechVoiceIndex=String.IsNullOrWhiteSpace(Draft.朗读语音)?0:Math.Max(0,Array.FindIndex(speechVoices,n=>String.Equals(n,Draft.朗读语音,StringComparison.OrdinalIgnoreCase)));
            Group(advanced,"自定义朗读配置",
                DropdownChoice("朗读语音","朗读语音",speechVoices,speechVoiceIndex,i=>Draft.朗读语音=i==0?"":speechVoices[i]),
                Slider("朗读速度","语速",""),
                Slider("朗读音量","音量","%"),
                Slider("朗读音调","音调","%"),
                Slider("朗读停顿","句间停顿","毫秒"));
            Group(advanced,"日志",RunButton("log-export","导出日志",delegate{reader.ExportLog(Dialog);},bindShortcut:false));
            var custom=look;
            var customSections=new StackPanel();
            var customPreview=BuildCustomPreview();
            Fields["CustomPreview"]=customPreview;
            Group(customSections,"日间模板",BuildBuiltInTemplates(true));
            Group(customSections,"黑夜模板",BuildBuiltInTemplates(false));
            Group(customSections,"\u8c03\u6574\u6548\u679c\u9884\u89c8",customPreview);
            Group(customSections,"\u754c\u9762\u4e0e\u6309\u94ae",Palette("\u754c\u9762\u80cc\u666f\u8272","1. 页面背景","#F7FAFC #FAFAFA #F5F7F5 #FFF7F2 #FFFFFF #F1F5F9"),Palette("\u5361\u7247\u80cc\u666f\u8272","2. 卡片背景","#FFFFFF #F8FAFC #F5F5F4 #FEFCE8 #F4F4F5 #EEF1F4"),Palette("\u63a7\u4ef6\u80cc\u666f\u8272","3. 按钮","#F0F7FF #E5E7EB #EAF3EE #FCE8DD #E7EDF4 #E9ECEF"),Palette("\u754c\u9762\u5f3a\u8c03\u8272","4. 高亮色","#0958D9 #3B82F6 #10B981 #F97316 #1677FF #6B7280"),Palette("\u754c\u9762\u6587\u5b57\u8272","5. 主文字","#1D2129 #111827 #0B1F17 #3B2A20 #1F2937 #4B5563"),Palette("\u8f85\u52a9\u6587\u5b57\u8272","6. 辅助文字","#86909C #6B7280 #42665A #9A6F5E #64748B #7C8490"),Palette("\u6309\u94ae\u60ac\u505c\u8272","7. 悬停状态","#0958D9 #3F3F46 #059669 #C2412D #1D4ED8 #1F2937"),Palette("悬浮提示背景色","8. 悬浮提示背景","#FFFFFF #F8FAFC #F4F8FD #18243A #0F172A #2B2D31"),Palette("悬浮提示文字色","9. 悬浮提示文字","#17243A #111827 #1D2129 #F1F5F9 #FFFFFF #F8FAFC"));
            Group(customSections,"\u5bfc\u822a\u4e0e\u6807\u7b7e",Palette("\u5bfc\u822a\u680f\u5e95\u8272","10. 导航栏","#EAF2FF #F3F4F6 #EAF3EE #FFF0E7 #E5EBF2 #ECEFF3"),Palette("\u9009\u4e2d\u6807\u7b7e\u5e95\u8272","11. 选中标签","#FFFFFF #F0F7FF #E6F4EA #FFF0E7 #E5EBF2 #EDE9FE"));
            Group(customSections,"我的配色",BuildCustomTemplateSlots());
            Group(custom,"自定义界面",Switch("自定义界面颜色","启用自定义界面"),customSections);

            foreach(var field in Fields)
                System.Windows.Automation.AutomationProperties.SetName(field.Value,field.Key);
            Refresh();
            RefreshShortcutHints();
            SelectPage(Math.Max(0,Tabs.Selected));
        }

        static TextBlock PreviewNumber(int number)
        {
            var label=Ui.Label(number.ToString(),Brushes.Red,10);
            label.FontWeight=FontWeights.Bold;
            label.Tag="PreviewNumber:"+number;
            return label;
        }
        static DockPanel PreviewLine(string text,Brush foreground,double size,int number)
        {
            var row=new DockPanel();
            var index=PreviewNumber(number);
            index.Margin=new Thickness(0,0,5,0);index.VerticalAlignment=VerticalAlignment.Top;
            DockPanel.SetDock(index,System.Windows.Controls.Dock.Left);
            row.Children.Add(index);
            row.Children.Add(Ui.Label(text,foreground,size));
            return row;
        }
        static Border PreviewButton(string text,Brush foreground,Brush background,int number)
        {
            var button=Ui.ButtonShell(PreviewLine(text,foreground,12,number),null,delegate{});
            button.Padding=new Thickness(8,6,11,6);button.Background=background;button.Margin=new Thickness(0,0,7,6);
            return button;
        }
        Border BuildCustomPreview()
        {
            var preview=new StackPanel();
            var nav=new Border{Background=Ui.NavBg,Padding=new Thickness(10),CornerRadius=new CornerRadius(8)};
            var navRow=new StackPanel{Orientation=Orientation.Horizontal};
            navRow.Children.Add(PreviewLine("导航项",Ui.NavText,13,10));
            navRow.Children.Add(new Border{Background=Ui.NavSelected,CornerRadius=new CornerRadius(5),Padding=new Thickness(10,5,10,5),Margin=new Thickness(10,0,0,0),Child=PreviewLine("选中标签",Ui.NavText,13,11)});
            nav.Child=navRow;preview.Children.Add(nav);
            var card=new Border{Background=Ui.CardBg,CornerRadius=new CornerRadius(9),Padding=new Thickness(14),Margin=new Thickness(0,9,0,0)};
            var body=new StackPanel{Margin=new Thickness(0,14,0,0)};
            body.Children.Add(PreviewLine("主文字：界面色彩效果",Ui.Fg,16,5));
            body.Children.Add(PreviewLine("辅助文字：卡片和控件背景、文字对比可对照查看。",Ui.FgDim,12,6));
            var samples=new WrapPanel{Margin=new Thickness(0,10,0,0)};
            samples.Children.Add(PreviewButton("按钮",Ui.Fg,Ui.Input,3));
            samples.Children.Add(PreviewButton("悬停状态",Ui.Fg,Ui.Hover,7));
            samples.Children.Add(PreviewLine("强调色 / 链接",Ui.Accent,12,4));
            body.Children.Add(samples);
            var tipLine=new DockPanel();
            var tipBackgroundNumber=PreviewNumber(8);tipBackgroundNumber.Margin=new Thickness(0,0,3,0);DockPanel.SetDock(tipBackgroundNumber,System.Windows.Controls.Dock.Left);tipLine.Children.Add(tipBackgroundNumber);
            var tipTextNumber=PreviewNumber(9);tipTextNumber.Margin=new Thickness(0,0,5,0);DockPanel.SetDock(tipTextNumber,System.Windows.Controls.Dock.Left);tipLine.Children.Add(tipTextNumber);
            tipLine.Children.Add(Ui.Label("保存设置并退出墨行",Ui.TipFg,11.5));
            var tipSample=new Border{Background=Ui.TipBg,BorderBrush=Ui.TipBorder,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(8,4,8,5),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,4,0,0),Child=tipLine};
            body.Children.Add(tipSample);
            var cardCanvas=new Grid();
            cardCanvas.Children.Add(body);
            var cardNumber=PreviewNumber(2);cardNumber.HorizontalAlignment=HorizontalAlignment.Left;cardNumber.VerticalAlignment=VerticalAlignment.Top;cardNumber.Margin=new Thickness(3,2,0,0);cardCanvas.Children.Add(cardNumber);
            card.Padding=new Thickness(15);card.Child=cardCanvas;preview.Children.Add(card);
            var inset=new Grid{Margin=new Thickness(10)};inset.Children.Add(preview);
            var canvas=new Grid();canvas.Children.Add(inset);
            var panelNumber=PreviewNumber(1);panelNumber.HorizontalAlignment=HorizontalAlignment.Left;panelNumber.VerticalAlignment=VerticalAlignment.Top;panelNumber.Margin=new Thickness(3,0,0,0);canvas.Children.Add(panelNumber);
            return new Border{Background=Ui.PanelBg,BorderBrush=Ui.PanelBorder,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Child=canvas,IsHitTestVisible=false};
        }
        string CurrentTemplateValue()
        {
            return String.Join("|",new[]{Draft.\u754c\u9762\u80cc\u666f\u8272,Draft.\u5361\u7247\u80cc\u666f\u8272,Draft.\u63a7\u4ef6\u80cc\u666f\u8272,Draft.\u754c\u9762\u5f3a\u8c03\u8272,Draft.\u754c\u9762\u6587\u5b57\u8272,Draft.\u8f85\u52a9\u6587\u5b57\u8272,Draft.\u4e3b\u6309\u94ae\u8272,Draft.\u6309\u94ae\u60ac\u505c\u8272,Draft.\u5bfc\u822a\u680f\u5e95\u8272,Draft.\u9009\u4e2d\u6807\u7b7e\u5e95\u8272}.Select(c=>Drawing.ColorTranslator.ToHtml(c)));
        }
        string TemplateValue(int index)
        {
            return index==0?Draft.CustomTemplate1:index==1?Draft.CustomTemplate2:index==2?Draft.CustomTemplate3:Draft.CustomTemplate4;
        }
        void SetTemplateValue(int index,string value)
        {
            if(index==0)Draft.CustomTemplate1=value;else if(index==1)Draft.CustomTemplate2=value;else if(index==2)Draft.CustomTemplate3=value;else Draft.CustomTemplate4=value;
        }
        string TemplateName(int index)
        {
            return index==0?Draft.CustomTemplateName1:index==1?Draft.CustomTemplateName2:index==2?Draft.CustomTemplateName3:Draft.CustomTemplateName4;
        }
        void SetTemplateName(int index,string value)
        {
            if(index==0)Draft.CustomTemplateName1=value;else if(index==1)Draft.CustomTemplateName2=value;else if(index==2)Draft.CustomTemplateName3=value;else Draft.CustomTemplateName4=value;
        }
        void SaveCustomTemplate(int index)
        {
            double offset=Dialog.Scroll.VerticalOffset;
            SetTemplateValue(index,CurrentTemplateValue());Preview();Build();SelectPage(1);
            Dialog.Scroll.ScrollToVerticalOffset(offset);
        }
        void RenameCustomTemplate(int index)
        {
            string name=reader.PromptInput("输入“我的配色”名称","重命名配色",TemplateName(index)??"",true,delegate(string text){
                string value=(text??"").Trim();
                if(value.Length==0)return "请输入配色名称。";
                if(value.Length>24)return "配色名称不能超过 24 个字符。";
                return null;
            },Dialog);
            name=(name??"").Trim();
            if(name.Length==0)return;
            double offset=Dialog.Scroll.VerticalOffset;
            SetTemplateName(index,name);Preview();Build();SelectPage(1);
            Dialog.Scroll.ScrollToVerticalOffset(offset);
        }
        void ApplyPalette(string value,bool day)
        {
            string[] c=value.Split('|');if(c.Length!=10)return;
            double offset=Dialog.Scroll.VerticalOffset;
            AppPalettes.Apply(Draft,value);
            Draft.\u65e5\u95f4\u6a21\u5f0f=day;
            Draft.\u81ea\u5b9a\u4e49\u754c\u9762\u989c\u8272=true;Theme.Selected=-1;Refresh();Preview();Build();SelectPage(1);
            Dialog.Scroll.ScrollToVerticalOffset(offset);
        }
        void ApplyBuiltInTemplate(int index,bool day)
        {
            BuiltInPalette[] palettes=day?DayPalettes:NightPalettes;
            if(index<0||index>=palettes.Length)return;
            ApplyPalette(palettes[index].Value,palettes[index].Day);
        }
        void ApplyCustomTemplate(int index,string value)
        {
            string[] c=value.Split('|');if(c.Length!=10)return;
            Drawing.Color[] colors=Array.ConvertAll(c,Drawing.ColorTranslator.FromHtml);
            bool day=Luminance(Color.FromRgb(colors[0].R,colors[0].G,colors[0].B))>=0.5;
            ApplyPalette(value,day);
        }
        UIElement BuildBuiltInTemplates(bool day)
        {
            BuiltInPalette[] palettes=day?DayPalettes:NightPalettes;
            var grid=new UniformGrid{Rows=1,Columns=4};
            string current=CurrentTemplateValue();
            for(int i=0;i<palettes.Length;i++)
            {
                BuiltInPalette item=palettes[i];string[] colors=item.Value.Split('|');
                var content=new StackPanel();
                var caption=Ui.Label(item.Name,Ui.Fg,12.5);
                caption.HorizontalAlignment=HorizontalAlignment.Center;
                content.Children.Add(caption);
                var strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,0)};
                foreach(int colorIndex in new[]{0,1,3,7})
                {
                    Drawing.Color c=Drawing.ColorTranslator.FromHtml(colors[colorIndex]);
                    strip.Children.Add(new Border{Width=16,Height=5,CornerRadius=new CornerRadius(2.5),Margin=new Thickness(0,0,3,0),Background=Ui.Solid(Color.FromRgb(c.R,c.G,c.B)),BorderBrush=Ui.PanelBorder,BorderThickness=new Thickness(0.5)});
                }
                content.Children.Add(strip);
                int index=i;
                var tile=Ui.ButtonShell(content,(day?"日间模板 · ":"黑夜模板 · ")+item.Name+"（点击应用到全部界面颜色）",delegate{ApplyBuiltInTemplate(index,day);});
                tile.Margin=new Thickness(3);tile.Padding=new Thickness(6,7,6,8);
                Ui.SetOn(tile,String.Equals(current,item.Value,StringComparison.OrdinalIgnoreCase));
                grid.Children.Add(tile);
            }
            return grid;
        }
        UIElement BuildCustomTemplateSlots()
        {
            var grid=new UniformGrid{Rows=2,Columns=2};
            for(int i=0;i<4;i++)
            {
                int slot=i;string value=TemplateValue(slot);bool empty=String.IsNullOrWhiteSpace(value);
                string name=TemplateName(slot)??"";
                string caption=empty?(name.Length==0?"\u5f85\u6dfb\u52a0":name+"（待添加）"):(name.Length==0?"\u81ea\u5b9a\u4e49\u914d\u8272 "+(slot+1):name);
                var captionLabel=Ui.Label(caption,Ui.Fg,12.5);captionLabel.TextTrimming=TextTrimming.CharacterEllipsis;
                var tile=Ui.ButtonShell(captionLabel,empty?(name.Length==0?"\u70b9\u51fb\u4fdd\u5b58\u5f53\u524d\u914d\u8272\uff1b\u957f\u6309\u5de6\u952e\u91cd\u547d\u540d":"\u70b9\u51fb\u5f53\u524d\u914d\u8272\u4fdd\u5b58\u5230\u6b64\u540d\u79f0\uff1b\u957f\u6309\u5de6\u952e\u91cd\u547d\u540d"): "\u70b9\u51fb\u5e94\u7528\uff1b\u957f\u6309\u5de6\u952e\u91cd\u547d\u540d\uff1b\u53f3\u952e\u8986\u76d6\u4fdd\u5b58",delegate{string current=TemplateValue(slot);if(String.IsNullOrWhiteSpace(current))SaveCustomTemplate(slot);else ApplyCustomTemplate(slot,current);},delegate{RenameCustomTemplate(slot);});
                tile.Margin=new Thickness(3);tile.Padding=new Thickness(12,9,12,9);Ui.SetButtonBackground(tile,empty?Ui.Input:Ui.CardBg);
                tile.MouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;SaveCustomTemplate(slot);};grid.Children.Add(tile);
            }
            return grid;
        }

        static readonly string[] modifiers={"None","Ctrl","Shift","Alt"};
        Grid Choice(string key,string label,string[] names,int index,Action<int> update,int columns=0)
        {
            var choice=new Segmented(false,names){Selected=index};
            if(columns>0)choice.SetColumns(columns);
            Fields[key]=choice;
            choice.Changed+=i=>{update(i);Refresh();Preview();};
            return FieldRow(key,label,choice);
        }
        Grid DropdownChoice(string key,string label,string[] names,int index,Action<int> update,Action longPress=null)
        {
            var choice=new Dropdown(names,index);
            Fields[key]=choice;
            choice.Changed+=i=>{update(i);Refresh();Preview();};
            if(longPress!=null){choice.LongPress=longPress;Ui.Tip(choice,"点击选择显示内容；长按打开系统字体与颜色设置");}
            return FieldRow(key,label,choice);
        }
        Action<int> ChromeOptionUpdate(string key,string slot)
        {
            return delegate(int index){
                string option=index<=0?"":Preferences.页眉页脚选项[index-1];
                props[key].SetValue(Draft,option);
                ShowChromeCostWarning(slot,option);
            };
        }
        void ShowChromeCostWarning(string slot,string option)
        {
            string warning=ChromeCostWarning(slot,option);
            if(warning==null)return;
            var notice=new ReaderPanel(reader,"计算量提醒",390);
            notice.Owner=Dialog;
            var field=Ui.Label(slot+" · "+option,Ui.Fg,13);
            field.FontWeight=FontWeights.SemiBold;
            notice.Body.Children.Add(ReaderPanel.Card(field,ReaderPanel.Note(warning+"\n\n提醒关闭后才会开始本次计算，首次计算期间界面可能短暂停顿。"),new Border{Height=5}));
            var confirm=notice.ActionButton("知道了",notice.Close,true);
            System.Windows.Automation.AutomationProperties.SetName(confirm,"ChromeCostAcknowledge");
            notice.ShowDialog();
        }
        static string ChromeCostWarning(string slot,string option)
        {
            string reason=null;
            switch(option){
                case "章节":case "章节序号":case "章节总数":
                    reason="需要识别全书章节标题，长篇首次计算可能短暂停顿；识别结果会被缓存。";break;
                case "页码":case "总页数":
                    reason="需要建立全书分页统计，长篇首次计算可能短暂停顿；分页结果会被缓存。";break;
                case "目前页数/当前章页数":
                    reason="需要识别章节并逐页计算当前章边界，计算量最大，长篇首次计算可能明显停顿。";break;
            }
            return reason==null?null:slot+"选择“"+option+"”后"+reason;
        }
        void EditChromeStyle(string styleKey)
        {
            string encoded=(string)props[styleKey].GetValue(Draft)??"";
            ChromeStyle current=reader.ReadChromeStyle(Draft,encoded);
            Drawing.FontStyle face=(current.Bold?Drawing.FontStyle.Bold:Drawing.FontStyle.Regular)|(current.Italic?Drawing.FontStyle.Italic:Drawing.FontStyle.Regular);
            Drawing.Font dialogFont;
            try{dialogFont=new Drawing.Font(current.Family,current.Points,face,Drawing.GraphicsUnit.Point);}
            catch{dialogFont=new Drawing.Font("微软雅黑",current.Points,face,Drawing.GraphicsUnit.Point);}
            using(dialogFont)
            using(var dialog=new Forms.FontDialog{Font=dialogFont,Color=current.Color,ShowColor=true,ShowEffects=false,MinSize=6,MaxSize=72,AllowVerticalFonts=false})
                if(dialog.ShowDialog(Dialog)==Forms.DialogResult.OK){
                    props[styleKey].SetValue(Draft,reader.WriteChromeStyle(dialog.Font,dialog.Color));
                    Preview();
                }
        }
        Grid Switch(string key,string label)
        {
            var sw=new ToggleSwitch{IsOn=(bool)props[key].GetValue(Draft),HorizontalAlignment=HorizontalAlignment.Right};
            Fields[key]=sw;
            sw.Toggled+=delegate{
                props[key].SetValue(Draft,sw.IsOn);
                if(sw.IsOn&&(key=="自动换行"||key=="不留空行")){
                    string other=key=="自动换行"?"不留空行":"自动换行";
                    props[other].SetValue(Draft,false);((ToggleSwitch)Fields[other]).IsOn=false;
                }
                if(key=="自定义界面颜色")Theme.Selected=Draft.自定义界面颜色?-1:(Draft.跟随系统主题?0:(Draft.日间模式?1:2));
                if(key=="多行模式"){Draft.末行可见像素=0;Draft.阅读高度=0;}
                Refresh();Preview();
            };
            return FieldRow(key,label,sw);
        }
        UniformGrid TrayMenuEditor()
        {
            return TrayMenuGrid(
                "托盘菜单打开文件","打开文件",
                "托盘菜单我的书架","我的书架",
                "托盘菜单章节目录","章节目录",
                "托盘菜单添加书签","添加书签",
                "托盘菜单书签管理","书签管理",
                "托盘菜单跳转查找","跳转与查找",
                "托盘菜单翻到下一页","翻到下一页",
                "托盘菜单自动翻页","自动翻页",
                "托盘菜单上一步","上一步",
                "托盘菜单下一步","下一步",
                "托盘菜单上一章","上一章",
                "托盘菜单下一章","下一章",
                "托盘菜单显示窗口","显示窗口",
                "托盘菜单隐藏窗口","隐藏窗口",
                "托盘菜单隐藏显示","隐藏/显示",
                "托盘菜单窗口置顶","窗口置顶",
                "托盘菜单窗口穿透","窗口穿透",
                "托盘菜单窗口依附","窗口依附",
                "托盘菜单有声朗读","有声朗读",
                "托盘菜单打开设置","打开设置",
                "托盘菜单边线提示","边线提示",
                "托盘菜单退出","退出");
        }
        UniformGrid TrayMenuGrid(params string[] items)
        {
            var grid=new UniformGrid{Columns=2};
            for(int i=0;i+1<items.Length;i+=2)
            {
                string key=items[i],label=items[i+1];
                var toggle=new ToggleSwitch{
                    IsOn=(bool)props[key].GetValue(Draft),HorizontalAlignment=HorizontalAlignment.Right,
                    VerticalAlignment=VerticalAlignment.Center
                };
                Fields[key]=toggle;
                System.Windows.Automation.AutomationProperties.SetName(toggle,label);
                toggle.Toggled+=delegate{
                    props[key].SetValue(Draft,toggle.IsOn);
                    Preview();
                };
                var row=ReaderPanel.Row(label,toggle,92);
                rows[key]=row;
                Ui.Tip(row,"控制“"+label+"”是否显示在托盘右键菜单。");
                toggle.RenderTransform=new TranslateTransform(-30,0);
                if(((i/2)&1)==1){
                    row.RenderTransform=new TranslateTransform(30,0);
                }
                grid.Children.Add(row);
            }
            return grid;
        }
        Grid TimeoutRow(bool hide)
        {
            string key=hide?"自动隐藏":"自动关闭",unit=hide?"隐藏单位":"关闭单位";
            var value=Number(key,0,int.MaxValue,null);
            value.Width=96;value.Margin=new Thickness(0,0,8,0);
            var choice=new Segmented(false,Enum.GetNames(typeof(TimeUnit))){Selected=(int)(hide?Draft.隐藏单位:Draft.关闭单位)};
            Fields[unit]=choice;
            choice.Changed+=i=>{props[unit].SetValue(Draft,(TimeUnit)i);Preview();};
            var pair=new DockPanel();pair.Children.Add(value);pair.Children.Add(choice);
            return FieldRow(key,key,pair);
        }
        Grid Slider(string key,string label,string unit,string followKey=null,string followLabel=null)
        {
            if(key=="每次位移"||key=="自动滚动距离")return DecimalSlider(key,label,unit);
            var bounds=limits[key];
            var prop=props[key];bool decimalValue=prop.PropertyType==typeof(double);
            double shownValue=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture);
            bool actualSingleLine=key=="显示行数"&&!Draft.多行模式;
            if(actualSingleLine)shownValue=1;
            var bar=new MiniSlider{Minimum=bounds[0],Maximum=bounds[1],Value=shownValue,Step=decimalValue?0.01:1};
            sliderBars[key]=bar;
            if(key=="FontOutlineWidth"||key=="透明度滚轮步长"){bar.Minimum=0.01;bar.Value=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture);}
            var pair=new DockPanel();
            if(followKey!=null){
                var follow=new CheckBox{
                    Content=followLabel,IsChecked=(bool)props[followKey].GetValue(Draft),
                    Foreground=Ui.Fg,FontFamily=Ui.UiFont,FontSize=11.5,
                    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0)
                };
                Fields[followKey]=follow;
                follow.Click+=delegate{
                    bool on=follow.IsChecked==true;props[followKey].SetValue(Draft,on);
                    if(followKey=="留白同步调整"&&on)Draft.四周留白=Draft.上留白;
                    Refresh();Preview();
                };
                DockPanel.SetDock(follow,System.Windows.Controls.Dock.Right);pair.Children.Add(follow);
            }
            var suffix=Ui.Label(unit,Ui.FgDim,11.5);
            suffix.Width=36;suffix.TextAlignment=TextAlignment.Right;
            DockPanel.SetDock(suffix,System.Windows.Controls.Dock.Right);pair.Children.Add(suffix);
            double inputMin=bar.Minimum;int inputMax=bounds[1];
            if(key=="行高"){inputMin=1;inputMax=10000;}
            else if(key=="行间距"||key=="字矩"||key=="段矩"){inputMin=-20;inputMax=10000;}
            else if(key=="每行毫秒"){inputMin=0;inputMax=Int32.MaxValue;}
            else if(key=="滚轮间隔"){inputMin=0;inputMax=10000;}
            else if(key=="朗读停顿"){inputMin=0;inputMax=30000;}
            var number=Number(key,bar.Minimum,bounds[1],bar,inputMin,inputMax,actualSingleLine?(double?)1:null);
            number.Width=60;number.Margin=new Thickness(8,0,0,0);
            DockPanel.SetDock(number,System.Windows.Controls.Dock.Right);pair.Children.Add(number);
            pair.Children.Add(bar);
            bar.ValueChanged+=delegate{((TextBox)number.Child).Text=bar.Value.ToString("0.00",CultureInfo.InvariantCulture);};
            if(key.EndsWith("留白",StringComparison.Ordinal))bar.DragCompleted+=delegate{ClearBorder();};
            return FieldRow(key,label,pair);
        }
        Grid DecimalSlider(string key,string label,string unit)
        {
            var prop=props[key];var culture=System.Globalization.CultureInfo.InvariantCulture;
            const double SliderMax=50,ManualMax=Int32.MaxValue;
            double value=(double)prop.GetValue(Draft);
            var bar=new MiniSlider{Minimum=0,Maximum=SliderMax,Step=0.01,Value=value};
            var pair=new DockPanel();
            var suffix=Ui.Label(unit,Ui.FgDim,11.5);suffix.Width=36;suffix.TextAlignment=TextAlignment.Right;DockPanel.SetDock(suffix,System.Windows.Controls.Dock.Right);pair.Children.Add(suffix);
            var input=ReaderPanel.Field(value.ToString("0.00",culture),false);input.TextAlignment=TextAlignment.Center;input.Width=60;input.MaxLength=14;Fields[key]=input;
            var well=ReaderPanel.Well(input);well.Width=60;well.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(well,System.Windows.Controls.Dock.Right);pair.Children.Add(well);pair.Children.Add(bar);
            bool updating=false;
            Action<double,bool> setValue=delegate(double next,bool format){
                next=Math.Max(0,Math.Min(ManualMax,Math.Round(next,2,MidpointRounding.AwayFromZero)));
                bool changed=Math.Abs((double)prop.GetValue(Draft)-next)>1e-9;
                updating=true;try{prop.SetValue(Draft,next);bar.Value=Math.Max(0,Math.Min(SliderMax,next));if(format)input.Text=next.ToString("0.00",culture);}finally{updating=false;}
                if(changed)Preview();
            };
            bar.ValueChanged+=delegate{if(!updating)setValue(bar.Value,true);};
            input.TextChanged+=delegate{
                if(updating)return;double next;
                if(double.TryParse(input.Text.Trim(),System.Globalization.NumberStyles.Float,culture,out next)&&next>=0&&next<=ManualMax){
                    next=Math.Round(next,2,MidpointRounding.AwayFromZero);bool changed=Math.Abs((double)prop.GetValue(Draft)-next)>1e-9;prop.SetValue(Draft,next);bar.Value=next;if(changed)Preview();
                }
            };
            input.LostKeyboardFocus+=delegate{input.Text=((double)prop.GetValue(Draft)).ToString("0.00",culture);};
            input.PreviewMouseWheel+=(s,e)=>{if(!input.IsKeyboardFocusWithin)return;setValue((double)prop.GetValue(Draft)+(e.Delta>0?0.01:-0.01),true);input.SelectAll();e.Handled=true;};
            BindNumericExit(input,delegate{ConfirmNumericInput(input,props[key]);},false);
            Ui.Tip(input,"可手动输入大于滑块上限的数值，最多两位小数");Ui.Tip(bar,"0.00 – 50.00 px；可在数值框手动输入更大值");
            return FieldRow(key,label,pair);
        }
        Grid ShadowOffsetRow()
        {
            const string key="FontShadowOffset";
            const int scale=Preferences.ShadowStepsPerPixel;
            const int last=Preferences.ShadowMaxPixels*scale;
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            var bar=new MiniSlider{Minimum=0,Maximum=last,Value=(int)Math.Round(Draft.FontShadowOffset*scale)};
            bar.WheelStep=scale;
            var input=ReaderPanel.Field(Draft.FontShadowOffset.ToString("0.00",culture),false);
            Fields[key]=input;
            input.TextAlignment=TextAlignment.Center;
            Ui.Tip(input,"默认显示两位小数；滑块 0～3 px，输入框可手动输入更大值");
            Ui.Tip(bar,"0～3 px；输入框每步 0.01 px");
            bool updating=false;
            Action<double,bool> setPixels=(requested,format)=>{
                double pixels=Math.Max(0,Math.Min(Preferences.ShadowManualMaxPixels,Math.Round(requested*scale,MidpointRounding.AwayFromZero)/scale));
                bool changed=Draft.FontShadowOffset!=pixels;
                updating=true;
                try{
                    Draft.FontShadowOffset=pixels;
                    bar.Value=Math.Max(0,Math.Min(last,pixels*scale));
                    if(format)input.Text=pixels.ToString("0.00",culture);
                }finally{updating=false;}
                if(changed)Preview();
            };
            bar.ValueChanged+=delegate{if(!updating)setPixels(bar.Value/(double)scale,true);};
            input.TextChanged+=delegate{
                if(updating)return;
                double pixels;
                if(double.TryParse(input.Text.Trim().Replace(',','.'),System.Globalization.NumberStyles.AllowDecimalPoint,culture,out pixels)
                   && pixels>=0 && pixels<=Preferences.ShadowManualMaxPixels)
                    setPixels(pixels,false);
            };
            input.LostKeyboardFocus+=delegate{input.Text=Draft.FontShadowOffset.ToString("0.00",culture);};
            input.PreviewMouseWheel+=(s,e)=>{
                if(!input.IsKeyboardFocusWithin)return;
                setPixels(Draft.FontShadowOffset+Math.Sign(e.Delta)*0.01,true);
                input.SelectAll();e.Handled=true;
            };
            BindNumericExit(input,delegate{ConfirmNumericInput(input,props[key]);},false);
            var pair=new DockPanel();
            var suffix=Ui.Label("px",Ui.FgDim,11.5);
            suffix.Width=36;suffix.TextAlignment=TextAlignment.Right;
            DockPanel.SetDock(suffix,System.Windows.Controls.Dock.Right);pair.Children.Add(suffix);
            var number=ReaderPanel.Well(input);
            number.Width=60;number.Margin=new Thickness(8,0,0,0);
            DockPanel.SetDock(number,System.Windows.Controls.Dock.Right);pair.Children.Add(number);
            pair.Children.Add(bar);
            return FieldRow(key,"阴影偏移",pair);
        }
        void ConfirmNumericInput(TextBox input,PropertyDescriptor prop)
        {
            input.Text=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture).ToString("0.00",CultureInfo.InvariantCulture);
            ExitNumericInput(input);
        }
        void ExitNumericInput(TextBox input)
        {
            input.Select(input.Text.Length,0);
            Dialog.Scroll.Focusable=true;
            Keyboard.Focus(Dialog.Scroll);
            if(input.IsKeyboardFocusWithin)Keyboard.ClearFocus();
        }
        void BindNumericExit(TextBox input,Action confirm,bool negative)
        {
            input.PreviewKeyDown+=(s,e)=>{
                Key pressed=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers==System.Windows.Input.ModifierKeys.None&&IsNumericCharacterKey(pressed,true,negative))return;
                confirm();e.Handled=true;
            };
        }
        static bool IsNumericCharacterKey(Key key,bool allowDecimal,bool allowNegative)
        {
            if((key>=Key.D0&&key<=Key.D9)||(key>=Key.NumPad0&&key<=Key.NumPad9))return true;
            if(allowNegative&&(key==Key.OemMinus||key==Key.Subtract))return true;
            if(allowDecimal&&(key==Key.OemPeriod||key==Key.Decimal))return true;
            return false;
        }
        Border Number(string key,double min,int max,MiniSlider bar,double? manualMin=null,int? manualMax=null,double? shownValue=null)
        {
            var prop=props[key];
            double low=manualMin??min;int high=Int32.MaxValue;
            var input=ReaderPanel.Field((shownValue??Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture)).ToString("0.00",CultureInfo.InvariantCulture),false);
            input.TextAlignment=TextAlignment.Center;
            input.MaxLength=16;
            Fields[key]=input;minimums[key]=low;maximums[key]=high;
            input.TextChanged+=delegate{
                double value;
                if(!double.TryParse((input.Text??"").Trim().Replace(',','.'),System.Globalization.NumberStyles.Float,CultureInfo.InvariantCulture,out value)||value<low||value>high)return;
                value=Math.Round(value,2,MidpointRounding.AwayFromZero);
                if(bar!=null)bar.Value=Math.Max(min,Math.Min(max,value));
                object stored=prop.PropertyType==typeof(double)?(object)value:(object)(int)Math.Round(value,MidpointRounding.AwayFromZero);
                double current=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture);
                if(Math.Abs(current-Convert.ToDouble(stored,CultureInfo.InvariantCulture))<0.0001)return;
                prop.SetValue(Draft,stored);
                if(key=="显示行数"){Draft.多行模式=Draft.显示行数>1;Draft.末行可见像素=0;Draft.阅读高度=0;}
                if(key=="自动关闭"||key=="自动隐藏"){Preview();return;}
                MarkBorder(key);Preview();
            };
            bool hoverAdjust=key.EndsWith("边距",StringComparison.Ordinal);
            input.PreviewMouseWheel+=(s,e)=>{
                if(!input.IsKeyboardFocusWithin&&!hoverAdjust)return;
                double current=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture);
                double next=Math.Max(low,Math.Min(high,current+(e.Delta>0?1:-1)));
                input.Text=next.ToString("0.00",CultureInfo.InvariantCulture);
                if(input.IsKeyboardFocusWithin)input.SelectAll();
                e.Handled=true;
            };
            BindNumericExit(input,delegate{ConfirmNumericInput(input,props[key]);},low<0);
            input.LostKeyboardFocus+=delegate{
                input.Text=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture).ToString("0.00",CultureInfo.InvariantCulture);
                if(key.EndsWith("留白",StringComparison.Ordinal)||key.EndsWith("边距"))ClearBorder();
            };
            Ui.Tip(input,hoverAdjust?"鼠标悬停时滚轮每次调整 1 px；也可直接输入更大数值":"默认显示两位小数；输入框可手动输入更大数值");
            return ReaderPanel.Well(input);
        }
        void CommitNumbers()
        {
            foreach(var item in minimums)
            {
                string key=item.Key;
                double value;
                if(!double.TryParse(((TextBox)Fields[key]).Text.Trim().Replace(',','.'),System.Globalization.NumberStyles.Float,CultureInfo.InvariantCulture,out value)||value<item.Value||value>maximums[key])
                    throw new Exception(key+" 的范围为 "+item.Value+" 至 "+maximums[key]+"。");
            }
        }
        Grid RevealKeyRow()
        {
            bool capturing=false,ignoreRelease=false;
            var cap=new KeyCap(delegate{}){Focusable=true};
            Fields["MouseRevealButton"]=cap;
            Action refresh=delegate{
                int code;
                string text=Int32.TryParse(Draft.MouseRevealButton,out code)?((Keys)code).ToString():Draft.MouseRevealButton;
                cap.SetText(String.IsNullOrWhiteSpace(text)||text=="None"||text=="Keys.None"?"未设置":text);
            };
            Action<int> record=delegate(int key){Draft.MouseRevealButton=key.ToString();capturing=false;cap.SetCapturing(false);refresh();Preview();};
            refresh();
            cap.AddHandler(UIElement.MouseLeftButtonUpEvent,new MouseButtonEventHandler(delegate(object sender,MouseButtonEventArgs e){if(ignoreRelease){ignoreRelease=false;return;}if(!capturing){capturing=true;cap.Focus();cap.SetCapturing(true);}}),true);
            cap.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(!capturing)return;var key=e.Key==Key.System?e.SystemKey:e.Key;e.Handled=true;if(key==Key.Escape){capturing=false;cap.SetCapturing(false);return;}int vk=KeyInterop.VirtualKeyFromKey(key);if(vk>0)record(vk);};
            cap.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){if(!capturing)return;int vk=e.ChangedButton==MouseButton.Left?1:e.ChangedButton==MouseButton.Right?2:e.ChangedButton==MouseButton.Middle?4:e.ChangedButton==MouseButton.XButton1?5:6;if(vk==1)ignoreRelease=true;e.Handled=true;record(vk);};
            cap.LostKeyboardFocus+=delegate{capturing=false;cap.SetCapturing(false);};
            Ui.Tip(cap,"\u70b9\u51fb\u540e\u6309\u4e0b\u952e\u76d8\u6216\u9f20\u6807\u6309\u952e\uff0cEsc \u53d6\u6d88");
            return FieldRow("MouseRevealButton","\u81ea\u5b9a\u4e49\u6309\u952e",cap);
        }

        Grid KeyRow(string key,bool allowModifiers=true,string label=null)
        {
            KeyCap cap=null;bool recording=false;
            Action begin=delegate{
                recording=true;keyRowMouseMask=0;cap.SetCapturing(true);
                if(!cap.IsKeyboardFocused)cap.Focus();
            };
            cap=new KeyCap(begin){Focusable=true,Margin=new Thickness(0,0,10,0)};
            Fields[key]=cap;
            var prop=props[key];
            Action refresh=delegate{
                object value=prop.GetValue(Draft);
                string text=value is Keys?FormatShortcut((Keys)value):value==null?"":FormatShortcut(ParseShortcut(prop.Converter.ConvertToInvariantString(value)));
                bool unset=value==null||(value is Keys&&(Keys)value==Keys.None)||
                    String.IsNullOrWhiteSpace(text)||text=="None"||text=="Keys.None";
                cap.SetText(unset?"未设置":text);
            };
            refresh();
            cap.GotKeyboardFocus+=delegate{if(!recording)begin();};
            cap.LostKeyboardFocus+=delegate{recording=false;keyRowMouseMask=0;cap.SetCapturing(false);};
            cap.PreviewKeyDown+=(s,e)=>{
                if(!recording)return;
                var k=e.Key==Key.System?e.SystemKey:e.Key;
                if(k==Key.Tab||k==Key.Enter)return;
                e.Handled=true;
                if(k==Key.Escape){recording=false;cap.SetCapturing(false);e.Handled=true;Keyboard.Focus(Dialog);return;}
                if(k==Key.Back||k==Key.Delete){recording=false;prop.SetValue(Draft,prop.PropertyType==typeof(Keys)?(object)Keys.None:"");cap.SetCapturing(false);refresh();Preview();return;}
                if(k==Key.LeftCtrl||k==Key.RightCtrl||k==Key.LeftShift||k==Key.RightShift||k==Key.LeftAlt||k==Key.RightAlt)return;
                Keys data=(Keys)KeyInterop.VirtualKeyFromKey(k);
                if(allowModifiers)data|=Forms.Control.ModifierKeys;
                if(keyRowMouseMask!=0)data=MakeMouseShortcut(data,keyRowMouseMask);
                string id=key=="老板键"?"window-hide":key=="上一步"?"read-prev":key=="下一步"?"read-next":key=="上一章"?"read-prev-chapter":"read-next-chapter";
                if(reader.ShortcutConflict(Draft,id,data)!=null)return;
                prop.SetValue(Draft,prop.PropertyType==typeof(Keys)?(object)data:SerializeShortcut(data));
                refresh();
                recording=false;keyRowMouseMask=0;cap.SetCapturing(false);
                Preview();
            };
            cap.PreviewMouseDown+=(s,e)=>{
                if(!recording)return;
                int bit=ShortcutMouseBit(e.ChangedButton);if(bit==0)return;
                keyRowMouseMask|=bit;e.Handled=true;
            };
            cap.PreviewMouseUp+=(s,e)=>{
                if(!recording)return;
                int bit=ShortcutMouseBit(e.ChangedButton);if(bit==0)return;
                e.Handled=true;int completed=keyRowMouseMask;keyRowMouseMask&=~bit;if(completed==0)return;
                Keys data=MakeMouseShortcut(allowModifiers?Forms.Control.ModifierKeys:Keys.None,completed);
                if(IsUnsupportedStandaloneMouseShortcut(data))return;
                string id=key=="老板键"?"window-hide":key=="上一步"?"read-prev":key=="下一步"?"read-next":key=="上一章"?"read-prev-chapter":"read-next-chapter";
                if(reader.ShortcutConflict(Draft,id,data)!=null)return;
                prop.SetValue(Draft,prop.PropertyType==typeof(Keys)?(object)data:SerializeShortcut(data));
                refresh();recording=false;keyRowMouseMask=0;cap.SetCapturing(false);Preview();
            };
            return ReaderPanel.Row(label??key,cap,90);
        }
        TextBlock hiddenPixelStatus;
        readonly TextBox[] hiddenImageRegionInputs=new TextBox[4];
        bool syncingHiddenImageRegion;
        double[] HiddenImageRegionValues()
        {
            var value=new double[]{0,0,1,1};string[] parts=(Draft.隐藏常显图片区域??"").Split(',');
            for(int i=0;i<4&&i<parts.Length;i++)Double.TryParse(parts[i],NumberStyles.Float,CultureInfo.InvariantCulture,out value[i]);
            value[0]=Math.Max(0,Math.Min(0.99,value[0]));value[1]=Math.Max(0,Math.Min(0.99,value[1]));
            value[2]=Math.Max(0.001,Math.Min(1-value[0],value[2]));value[3]=Math.Max(0.001,Math.Min(1-value[1],value[3]));return value;
        }
        void RefreshHiddenImageRegionInputs()
        {
            if(hiddenImageRegionInputs[0]==null)return;
            double[] values=HiddenImageRegionValues();syncingHiddenImageRegion=true;
            try{for(int i=0;i<4;i++)hiddenImageRegionInputs[i].Text=(values[i]*100).ToString("0.##",CultureInfo.InvariantCulture);}finally{syncingHiddenImageRegion=false;}
        }
        StackPanel HiddenImageRegionRow()
        {
            var box=new StackPanel();Fields["隐藏常显图片区域"]=box;
            var pick=Ui.Button("从主界面框选",null,delegate{StartHiddenImageAreaSelection();});box.Children.Add(pick);
            var grid=new UniformGrid{Rows=1,Columns=4,Margin=new Thickness(0,5,0,0)};
            string[] labels={"左","上","宽","高"};
            for(int i=0;i<4;i++){
                int index=i;var cell=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,4,0)};
                cell.Children.Add(Ui.Label(labels[i],Ui.FgDim,10.5));
                var input=ReaderPanel.Field("",false);input.Width=38;input.TextAlignment=TextAlignment.Center;input.Margin=new Thickness(2,0,0,0);input.MaxLength=7;cell.Children.Add(input);hiddenImageRegionInputs[i]=input;
                input.TextChanged+=delegate{
                    if(syncingHiddenImageRegion)return;double[] values=new double[4];
                    for(int n=0;n<4;n++)if(!Double.TryParse(hiddenImageRegionInputs[n].Text.Trim().Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out values[n]))return;
                    if(values[2]<=0||values[3]<=0)return;
                    double x=Math.Max(0,Math.Min(99,values[0]/100)),y=Math.Max(0,Math.Min(99,values[1]/100));
                    double w=Math.Max(0.1,Math.Min(100-values[0],values[2]))/100,h=Math.Max(0.1,Math.Min(100-values[1],values[3]))/100;
                    Draft.隐藏常显图片区域=String.Join(",",new[]{x,y,w,h}.Select(v=>v.ToString("0.######",CultureInfo.InvariantCulture)).ToArray());Preview();
                };
                input.PreviewMouseWheel+=(s,e)=>{
                    double current;if(!Double.TryParse(input.Text.Trim().Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out current))return;
                    double next=Math.Max(0,Math.Min(100,current+(e.Delta>0?0.1:-0.1)));input.Text=next.ToString("0.##",CultureInfo.InvariantCulture);e.Handled=true;
                };
                grid.Children.Add(cell);
            }
            box.Children.Add(grid);RefreshHiddenImageRegionInputs();return box;
        }
        void StartHiddenImageAreaSelection()
        {
            Dialog.Hide();reader.BeginHiddenImageAreaSelection(delegate{
                if(Dialog.IsVisible)return;Dialog.Show();Dialog.Activate();RefreshHiddenImageRegionInputs();Preview();
            });
        }
        void EditHiddenImageCrop()
        {
            string path=Draft.隐藏常显图片??"";if(path.Length==0||!File.Exists(path)){Forms.MessageBox.Show(Dialog,"请先选择一张有效图片。","裁剪图片",Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Information);return;}
            System.Windows.Media.Imaging.BitmapImage image;
            try{image=new System.Windows.Media.Imaging.BitmapImage();image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.UriSource=new Uri(path,UriKind.Absolute);image.EndInit();image.Freeze();}catch(Exception ex){Forms.MessageBox.Show(Dialog,"无法加载图片："+ex.Message,"裁剪图片",Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Warning);return;}
            const double stageW=500,stageH=340;double fit=Math.Min(stageW/image.Width,stageH/image.Height),drawW=image.Width*fit,drawH=image.Height*fit,offX=(stageW-drawW)/2,offY=(stageH-drawH)/2;
            double[] crop={0,0,1,1};string[] parts=(Draft.隐藏常显图片裁剪??"").Split(',');
            if(parts.Length==4)for(int i=0;i<4;i++)Double.TryParse(parts[i],NumberStyles.Float,CultureInfo.InvariantCulture,out crop[i]);
            crop[0]=Math.Max(0,Math.Min(1,crop[0]));crop[1]=Math.Max(0,Math.Min(1,crop[1]));crop[2]=Math.Max(0.01,Math.Min(1-crop[0],crop[2]));crop[3]=Math.Max(0.01,Math.Min(1-crop[1],crop[3]));
            var dialog=new ReaderPanel(reader,"裁剪图片",560){Owner=Dialog};
            var stage=new Canvas{Width=stageW,Height=stageH,Background=Ui.PanelBg,ClipToBounds=true,Cursor=Cursors.Cross};
            var preview=new Image{Source=image,Width=drawW,Height=drawH,Stretch=Stretch.Fill};Canvas.SetLeft(preview,offX);Canvas.SetTop(preview,offY);stage.Children.Add(preview);
            var shade=new System.Windows.Shapes.Rectangle{Width=drawW,Height=drawH,Fill=Ui.Solid(Color.FromArgb(90,0,0,0)),IsHitTestVisible=false};Canvas.SetLeft(shade,offX);Canvas.SetTop(shade,offY);stage.Children.Add(shade);
            var selection=new Border{Background=Ui.AccentSoft,BorderBrush=Ui.Accent,BorderThickness=new Thickness(2),IsHitTestVisible=false};stage.Children.Add(selection);
            Action refresh=delegate{Canvas.SetLeft(selection,offX+crop[0]*drawW);Canvas.SetTop(selection,offY+crop[1]*drawH);selection.Width=Math.Max(1,crop[2]*drawW);selection.Height=Math.Max(1,crop[3]*drawH);};
            refresh();bool dragging=false;double startX=0,startY=0;
            Func<Point,Point> normalized=delegate(Point p){return new Point(Math.Max(0,Math.Min(1,(p.X-offX)/drawW)),Math.Max(0,Math.Min(1,(p.Y-offY)/drawH)));};
            Action<Point,Point> setCrop=delegate(Point a,Point b){crop[0]=Math.Min(a.X,b.X);crop[1]=Math.Min(a.Y,b.Y);crop[2]=Math.Max(0.01,Math.Abs(b.X-a.X));crop[3]=Math.Max(0.01,Math.Abs(b.Y-a.Y));if(crop[0]+crop[2]>1)crop[0]=1-crop[2];if(crop[1]+crop[3]>1)crop[1]=1-crop[3];refresh();};
            stage.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){var p=normalized(e.GetPosition(stage));startX=p.X;startY=p.Y;dragging=true;stage.CaptureMouse();setCrop(p,p);e.Handled=true;};
            stage.MouseMove+=delegate(object s,MouseEventArgs e){if(!dragging)return;setCrop(new Point(startX,startY),normalized(e.GetPosition(stage)));};
            stage.MouseLeftButtonUp+=delegate(object s,MouseButtonEventArgs e){if(!dragging)return;dragging=false;stage.ReleaseMouseCapture();setCrop(new Point(startX,startY),normalized(e.GetPosition(stage)));e.Handled=true;};
            dialog.Body.Children.Add(ReaderPanel.Card(ReaderPanel.Note("在图片上按住左键拖动，框选需要保留的裁剪区域。"),stage));
            dialog.ActionButton("重置",delegate{crop[0]=0;crop[1]=0;crop[2]=1;crop[3]=1;refresh();},false,true);
            dialog.ActionButton("取消",dialog.Close);
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            dialog.ActionButton("确定",delegate{Draft.隐藏常显图片裁剪=String.Join(",",new[]{crop[0].ToString("0.######",culture),crop[1].ToString("0.######",culture),crop[2].ToString("0.######",culture),crop[3].ToString("0.######",culture)});Preview();dialog.Close();},true);
            dialog.ShowDialog();
        }
        void UpdateHiddenPixelStatus()
        {
            if(hiddenPixelStatus!=null)hiddenPixelStatus.Text="已选择 "+reader.HiddenOverlayPoints().Count+" 个像素";
        }
        StackPanel HiddenOverlayRows()
        {
            var panel=new StackPanel();
            panel.Children.Add(Switch("边框隐藏常显","边框线常显"));
            string[] modes={"关闭","自定义图片","主界面像素"};
            panel.Children.Add(DropdownChoice("隐藏常显模式","隐藏常显图案",modes,Math.Max(0,Array.IndexOf(modes,Draft.隐藏常显模式)),i=>Draft.隐藏常显模式=modes[i]));
            var image=ReaderPanel.Field(Draft.隐藏常显图片??"");Fields["隐藏常显图片"]=image;
            image.TextChanged+=delegate{Draft.隐藏常显图片=image.Text;Preview();};
            var browse=Ui.Button("浏览…",null,delegate{
                using(var f=new Forms.OpenFileDialog{Title="选择隐藏后常显图片",Filter="图片 (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件 (*.*)|*.*"})
                    if(f.ShowDialog(Dialog)==Forms.DialogResult.OK)image.Text=f.FileName;
            });
            var crop=Ui.Button("裁剪…","拖动框选要保留的图片区域",EditHiddenImageCrop);Fields["隐藏常显图片裁剪"]=crop;
            var imageBox=new DockPanel();DockPanel.SetDock(browse,System.Windows.Controls.Dock.Right);imageBox.Children.Add(browse);DockPanel.SetDock(crop,System.Windows.Controls.Dock.Right);imageBox.Children.Add(crop);imageBox.Children.Add(ReaderPanel.Well(image));
            panel.Children.Add(FieldRow("隐藏常显图片","图片文件",imageBox));
            panel.Children.Add(FieldRow("隐藏常显图片区域","显示区域",HiddenImageRegionRow()));
            panel.Children.Add(Slider("隐藏常显图片大小","图片大小","%"));
            var pick=Ui.Button("从主界面选择",null,delegate{StartHiddenPixelPicking();});
            Fields["隐藏常显像素"]=pick;
            hiddenPixelStatus=Ui.Label("",Ui.FgDim,11.5);hiddenPixelStatus.Margin=new Thickness(8,0,8,0);hiddenPixelStatus.VerticalAlignment=VerticalAlignment.Center;
            var clear=Ui.Button("清除",null,delegate{Draft.隐藏常显像素="";UpdateHiddenPixelStatus();Preview();});
            var pixelBox=new DockPanel();DockPanel.SetDock(clear,System.Windows.Controls.Dock.Right);pixelBox.Children.Add(clear);
            DockPanel.SetDock(hiddenPixelStatus,System.Windows.Controls.Dock.Right);pixelBox.Children.Add(hiddenPixelStatus);pixelBox.Children.Add(pick);
            panel.Children.Add(FieldRow("隐藏常显像素","主界面像素",pixelBox));
            panel.Children.Add(Slider("隐藏常显像素粗细","像素粗细","px"));
            panel.Children.Add(Palette("隐藏常显颜色","像素颜色","#FF0000 #FFFFFF #000000 #5B9BFF #22C55E #F59E0B #A855F7"));
            panel.Children.Add(Slider("隐藏常显不透明度","图案不透明度","%"));
            UpdateHiddenPixelStatus();
            return panel;
        }
        void StartHiddenPixelPicking()
        {
            UpdateHiddenPixelStatus();Dialog.Hide();
            reader.BeginHiddenPixelPicking(delegate{
                if(Dialog.IsVisible)return;
                Dialog.Show();Dialog.Activate();UpdateHiddenPixelStatus();Preview();
            });
        }
        Grid TextField(string key,string label=null)
        {
            var input=ReaderPanel.Field((string)props[key].GetValue(Draft));
            Fields[key]=input;
            input.TextChanged+=delegate{props[key].SetValue(Draft,input.Text);Preview();};
            var box=new DockPanel();
            if(key=="图标路径")
            {
                var browse=Ui.Button("浏览…",null,delegate{
                    using(var f=new Forms.OpenFileDialog{Title="选择墨行图标",Filter="图标与图片 (*.ico;*.png;*.jpg;*.jpeg)|*.ico;*.png;*.jpg;*.jpeg|程序或资源 (*.exe;*.dll)|*.exe;*.dll|所有文件 (*.*)|*.*"})
                        if(f.ShowDialog(Dialog)==Forms.DialogResult.OK)input.Text=f.FileName;
                });
                DockPanel.SetDock(browse,System.Windows.Controls.Dock.Right);box.Children.Add(browse);
            }
            box.Children.Add(ReaderPanel.Well(input));
            return FieldRow(key,label??key,box);
        }
        Grid FontRow(out Grid sizeRow)
        {
            var label=Ui.Label("",Ui.Fg,12.5);
            const double pointsPerPixel=72.0/96*1.2;
            var bar=new MiniSlider{Minimum=6.7,Maximum=80,Step=0.1};
            var input=ReaderPanel.Field("",false);
            input.TextAlignment=TextAlignment.Center;
            input.MaxLength=6;
            Fields["字体点数"]=input;
            var pair=new DockPanel();
            var unit=Ui.Label("px",Ui.FgDim,11.5);
            unit.Width=36;unit.TextAlignment=TextAlignment.Right;
            DockPanel.SetDock(unit,System.Windows.Controls.Dock.Right);pair.Children.Add(unit);
            var well=ReaderPanel.Well(input);
            well.Width=60;well.Margin=new Thickness(8,0,0,0);
            DockPanel.SetDock(well,System.Windows.Controls.Dock.Right);pair.Children.Add(well);
            pair.Children.Add(bar);
            sizeRow=FieldRow("字体点数","字体大小",pair);
            bool syncing=false;
            Action syncSize=delegate{
                syncing=true;
                try{
                    bar.Value=Math.Round(Draft.字体.SizeInPoints/pointsPerPixel,1);
                    input.Text=bar.Value.ToString("0.#",CultureInfo.InvariantCulture);
                }finally{syncing=false;}
            };
            Action<double> resize=delegate(double px){
                var old=Draft.字体;
                px=Math.Round(px,1,MidpointRounding.AwayFromZero);
                bar.Value=px;
                if(Math.Round(old.SizeInPoints/pointsPerPixel,1)==px)return;
                Draft.字体=new Drawing.Font(old.FontFamily,(float)(px*pointsPerPixel),old.Style,Drawing.GraphicsUnit.Point,old.GdiCharSet,old.GdiVerticalFont);
                Draft.字体点数=Draft.字体.SizeInPoints;
                Preview();
            };
            bar.ValueChanged+=delegate{resize(bar.Value);syncSize();};
            input.TextChanged+=delegate{
                double px;
                if(!syncing&&double.TryParse(input.Text.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out px)&&px>=bar.Minimum&&px<=bar.Maximum)resize(px);
            };
            input.LostKeyboardFocus+=delegate{syncSize();};
            BindNumericExit(input,delegate{syncSize();ExitNumericInput(input);},false);
            Action refresh=delegate{
                var f=Draft.字体;
                Draft.字体点数=f.SizeInPoints;
                syncSize();
                label.Text=f.Name+(String.IsNullOrEmpty(Draft.字体文件)?"":"  · 字体文件");
                label.TextTrimming=TextTrimming.CharacterEllipsis;
                Ui.Tip(label,label.Text);
            };
            refresh();
            var button=Ui.Button("系统","选择系统字体、字号和字形",delegate{
                using(var f=new Forms.FontDialog{Font=Draft.字体,MinSize=6,MaxSize=72,ShowEffects=false})
                    if(f.ShowDialog(Dialog)==Forms.DialogResult.OK){
                        Draft.字体=f.Font;Draft.字体文件="";
                        if(f.Font.Bold)Draft.字重="粗体";else if(Draft.字重=="粗体"||Draft.字重=="特粗")Draft.字重="常规";
                        var weight=Fields.ContainsKey("字重")?Fields["字重"] as Dropdown:null;if(weight!=null)weight.Selected=Math.Max(0,Array.IndexOf(Preferences.字重选项,Draft.字重));
                        refresh();Preview();
                    }
            });
            var import=Ui.Button("导入","从 .ttf、.ttc 或 .otf 文件导入字体",delegate{
                using(var f=new Forms.OpenFileDialog{Title="导入字体文件",Filter="字体文件 (*.ttf;*.ttc;*.otf)|*.ttf;*.ttc;*.otf|所有文件 (*.*)|*.*"})
                    if(f.ShowDialog(Dialog)==Forms.DialogResult.OK){string error;if(!reader.ApplyFontFile(Draft,f.FileName,out error))Forms.MessageBox.Show(Dialog,"无法加载字体文件：\n"+error,"导入字体",Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Warning);else{refresh();Preview();}}
            });
            Fields["字体"]=button;
            var box=new DockPanel();
            DockPanel.SetDock(button,System.Windows.Controls.Dock.Right);box.Children.Add(button);
            DockPanel.SetDock(import,System.Windows.Controls.Dock.Right);box.Children.Add(import);
            box.Children.Add(label);
            return FieldRow("字体","字体",box);
        }
        Grid Palette(string key,string label,string hexes)
        {
            var box=new WrapPanel();Fields[key]=box;
            var prop=props[key];
            Action refresh=null;
            Action<Drawing.Color> applyColor=delegate(Drawing.Color chosen){
                if(key=="界面背景色"||key=="卡片背景色"||key=="控件背景色"||key=="界面强调色"||key=="界面文字色"||key=="辅助文字色"||key=="按钮悬停色"||key=="悬浮提示背景色"||key=="悬浮提示文字色"||key=="导航栏底色"||key=="选中标签底色"){
                    Draft.自定义界面颜色=true;Theme.Selected=-1;
                }
                prop.SetValue(Draft,chosen);refresh();Preview();
            };
            refresh=delegate{
                var c=(Drawing.Color)prop.GetValue(Draft);
                var current=Color.FromRgb(c.R,c.G,c.B);
                bool matched=false;
                foreach(Swatch sw in box.Children)
                {
                    bool custom=sw==box.Children[box.Children.Count-1];
                    if(custom){if(matched)sw.ClearColor();else sw.SetColor(current);}
                    bool selected=custom?!matched:sw.Color==current;
                    sw.SetSelected(selected);matched|=selected;
                }
            };
            foreach(string hex in hexes.Split(' '))
            {
                var sw=new Swatch((Color)ColorConverter.ConvertFromString(hex),false,chosen=>{
                    applyColor(Drawing.Color.FromArgb(chosen.Color.R,chosen.Color.G,chosen.Color.B));});
                Ui.Tip(sw,hex+"  "+"\u53f3\u952e\u53ef\u4fee\u6539\u989c\u8272");
                sw.MouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;Drawing.Color? picked=reader.PickCustomColor(Dialog,Drawing.Color.FromArgb(sw.Color.R,sw.Color.G,sw.Color.B));if(picked.HasValue)applyColor(picked.Value);};
                box.Children.Add(sw);
            }
            var customDot=new Swatch(Colors.Transparent,true,delegate{
                Drawing.Color? picked=reader.PickCustomColor(Dialog,(Drawing.Color)prop.GetValue(Draft));
                if(picked.HasValue)applyColor(picked.Value);
            });
            Ui.Tip(customDot,"自定义颜色");box.Children.Add(customDot);refresh();
            return FieldRow(key,label,box);
        }
    }
}
