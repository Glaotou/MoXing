using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Globalization;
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
        editing=true;
        UpdateWheelHook();
        idle.Stop();
        cue.Stop();
        Repaint();
        Preferences original=opt.Copy(), draft=original.Copy();
        SuspendGlobalHotkeys();
        bool accepted=false;
        try
        {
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
        readonly Dictionary<string,TextBlock> shortcutHints=new Dictionary<string,TextBlock>();
        readonly Dictionary<string,KeyCap> shortcutCaps=new Dictionary<string,KeyCap>();
        public bool PlaybackChanged;
        readonly StackPanel host=new StackPanel();
        TextBlock liveStatus,shortcutCaptureHint;KeyCap shortcutCaptureCap;
        string shortcutCaptureId;
        bool preserveReadingHeight=true;
        readonly Dictionary<string,int> minimums=new Dictionary<string,int>();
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
            { "显示行数", new[] { 2, 50 } },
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
        };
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
            if(preserveReadingHeight&&Draft.阅读高度<=0&&(Draft.行高!=reader.opt.行高||Draft.行间距!=reader.opt.行间距))Draft.阅读高度=reader.TextHeight;
            reader.opt=Draft;ApplyDraftTheme();reader.ApplyPreferences(true);
        }
        public void ClearBorder()
        {
            borderDelay.Stop();
            reader.previewPanel=reader.previewOuter=false;
            reader.Repaint();
        }
        void MarkBorder(string key)
        {
            if(key!="四周留白"&&!key.EndsWith("边距"))return;
            reader.previewOuter=key=="四周留白";reader.previewPanel=!reader.previewOuter;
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
            page.Children.Add(ReaderPanel.Caption(title));
            page.Children.Add(ReaderPanel.Card(children));
        }
        Grid FieldRow(string key,string label,FrameworkElement input)
        {
            var row=ReaderPanel.Row(label,input);
            rows[key]=row;
            return row;
        }
        void Enable(string key,bool enabled)
        {
            rows[key].IsEnabled=enabled; rows[key].Opacity=enabled?1:0.4;
        }
        void Refresh()
        {
            Enable("显示行数",Draft.多行模式);
            foreach(string key in new[]{"页眉左","页眉中","页眉右"})Enable(key,Draft.显示页眉);
            foreach(string key in new[]{"页脚左","页脚中","页脚右"})Enable(key,Draft.显示页脚);
            Enable("每次翻行数",Draft.翻页方式==TurnMode.按行);
            Enable("每次位移",Draft.翻页方式==TurnMode.像素位移);
            Enable("自动每次翻行数",Draft.自动翻页方式==TurnMode.按行);
            Enable("自动滚动距离",Draft.自动翻页方式==TurnMode.像素位移);
            foreach(string key in new[]{"进度条高度","进度条颜色","进度条不透明度"})Enable(key,Draft.显示进度条);
            bool erase=Draft.翻页方式==TurnMode.擦除||Draft.自动翻页方式==TurnMode.擦除;
            Enable("擦除线颜色",erase);
            Enable("擦除线不透明度",erase);
            foreach(string key in new[]{"边线高度","边线长度","循环间隔","边线颜色一","边线颜色二","边线时长"})Enable(key,Draft.启动边线);
            Enable("MouseRevealButton",Draft.鼠标移入按键=="MouseButton");
            foreach(string key in new[]{"FontOutlineWidth","FontOutlineOpacity","FontOutlineColor"})Enable(key,Draft.FontOutline);
            foreach(string key in new[]{"FontShadowOffset","FontShadowOpacity","FontShadowColor"})Enable(key,Draft.FontShadow);
        }

        void ExitReader()
        {
            Pending=delegate{reader.BeginInvoke(new Action(delegate{if(!reader.IsDisposed)reader.Close();}));};
            Dialog.Close();
        }

        void Build()
        {
            host.Children.Clear();pages.Clear();Fields.Clear();rows.Clear();shortcutHints.Clear();shortcutCaps.Clear();
            Fields["CustomTemplate1"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplate2"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplate3"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplate4"]=new Border{Visibility=Visibility.Collapsed};
            Fields["CustomTemplateName1"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplateName2"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplateName3"]=new Border{Visibility=Visibility.Collapsed};Fields["CustomTemplateName4"]=new Border{Visibility=Visibility.Collapsed};
            foreach(string legacy in new[]{"上","下","左","右","自动播放","有声阅读","下一页","关键词","自动下一页","多行模式","快捷命令","快捷键版本","跟随系统主题","主按钮色","变色频率","边线版本","页眉内容","页脚内容","页眉位置","页脚位置","页眉页脚版本","页眉左样式","页眉中样式","页眉右样式","页脚左样式","页脚中样式","页脚右样式","网页代理","字体文件","字体点数","阅读高度","托盘菜单版本"})Fields[legacy]=new Border{Visibility=Visibility.Collapsed};
            minimums.Clear();maximums.Clear();
            Theme.Selected=Draft.\u81ea\u5b9a\u4e49\u754c\u9762\u989c\u8272?-1:(Draft.\u8ddf\u968f\u7cfb\u7edf\u4e3b\u9898?0:(Draft.\u65e5\u95f4\u6a21\u5f0f?1:2));
            Fields["日间模式"]=Theme;
            Actions.Clear();
            Actions.Add("退出",ExitReader);
            var control=Page();
            ReadPage(control);
            var look=Page();
            Group(look,"\u989c\u8272",Palette("\u6587\u5b57\u8272","\u6587\u5b57","#FFFFFF #E8E6E0 #C0C4C8 #8A9099 #3B3228 #000000 #F9E2AF #A6E3A1"),Palette("\u80cc\u666f\u8272","\u80cc\u666f","#000000 #1E1F22 #2B2D31 #0F1B2D #3B3228 #FFFFFF #F5F1E6 #C7EDCC"),Palette("\u9ad8\u4eae\u8272","\u9ad8\u4eae","#FF0000 #FF947F #F9E2AF #A6E3A1 #74C7EC #5B9BFF #CBA6F7 #F5C2E7"),Slider("\u6587\u5b57\u4e0d\u900f\u660e\u5ea6","\u6587\u5b57\u4e0d\u900f\u660e\u5ea6","%"),Slider("\u4e0d\u900f\u660e\u5ea6","\u80cc\u666f\u4e0d\u900f\u660e\u5ea6","%"),Slider("\u5706\u89d2\u534a\u5f84","\u5706\u89d2\u534a\u5f84","px"));
            var weights=Preferences.字重选项;
            Grid fontSizeRow;
            var fontRow=FontRow(out fontSizeRow);
            Group(look,"文字",fontRow,fontSizeRow,DropdownChoice("字重","字重",weights,Math.Max(0,Array.IndexOf(weights,Draft.字重)),i=>Draft.字重=weights[i]),Slider("行高","行高","px"),Slider("行间距","行间距","px"),Slider("字矩","字矩","px"),Slider("段矩","段矩","px"),Slider("首行缩进","首行缩进","字宽"),
                Switch("自动换行","自动换行"));
            Group(look,"文字效果",
                DropdownChoice("下划线样式","下划线样式",Preferences.下划线选项,Math.Max(0,Array.IndexOf(Preferences.下划线选项,Draft.下划线样式)),i=>Draft.下划线样式=Preferences.下划线选项[i]),
                Slider("下划线高度","下划线高度","px"),Slider("下划线间隔","字符间隔","px"),
                Palette("下划线颜色","下划线颜色","#000000 #FFFFFF #EF4444 #F97316 #EAB308 #22C55E #3B82F6 #8B5CF6"),
                Slider("下划线不透明度","下划线不透明度","%","下划线跟随文字透明度","跟随文字透明度"),Slider("下划线距离","距文字","px"),
                Switch("FontOutline","字体描边"),Slider("FontOutlineWidth","描边宽度","px"),Slider("FontOutlineOpacity","描边不透明度","%"),
                Palette("FontOutlineColor","描边颜色","#000000 #FFFFFF #374151 #EF4444 #3B82F6 #10B981"),
                Switch("FontShadow","字体阴影"),ShadowOffsetRow(),Slider("FontShadowOpacity","阴影不透明度","%"),
                Palette("FontShadowColor","阴影颜色","#000000 #FFFFFF #374151 #EF4444 #3B82F6 #10B981"));
            look.Children.Add(ReaderPanel.Note("下划线高度只改变线条粗细；字符间隔控制虚线段之间的空隙并保持不受高度影响。距离表示从文字基线向下移动的像素数，勾选“跟随文字透明度”时忽略独立不透明度。"));
            var pads=new UniformGrid{Rows=1};
            foreach(string side in new[]{"上","下","左","右"})
            {
                string key=side+"边距";
                var input=Number(key,0,200,null); input.Width=58;
                pads.Children.Add(ReaderPanel.Row(side,input,21));
            }
            Group(look,"内容边距（像素）",pads);
            look.Children.Add(ReaderPanel.Note("基础文字仍限制在原阅读区域内，阴影、描边、下划线等文字效果可以延伸显示到内容边距留出的空间。"));
            Group(look,"阅读区域",Slider("宽度","正文宽度",""),
                Slider("显示行数","正文高度","行"),Slider("四周留白","四周透明留白","px"),
                Switch("阅读边框","边框线"),Slider("阅读边框高度","边框高度","px"),
                Palette("阅读边框颜色","边框颜色","#5B9BFF #FFFFFF #000000 #EF4444 #F97316 #22C55E #8B5CF6"),
                Slider("阅读边框不透明度","不透明度","%","阅读边框跟随文字透明度","跟随文字透明度"));
            look.Children.Add(ReaderPanel.Note("阅读区域边框沿圆角正文面板边缘绘制；勾选“跟随文字透明度”时忽略边框独立不透明度。"));
            Group(look,"底部进度条",Switch("显示进度条","显示进度条"),Slider("进度条高度","进度条高度","px"),
                Palette("进度条颜色","进度条颜色","#5B9BFF #FFFFFF #000000 #FF4D4F #22C55E #F59E0B #A855F7"),Slider("进度条不透明度","不透明度","%"));
            look.Children.Add(ReaderPanel.Note("底部进度条默认关闭；开启后可单独调整高度、颜色和不透明度，并随正文阅读位置更新。"));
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
            look.Children.Add(ReaderPanel.Note("页眉和页脚各有左、中、右三个槽位，最多同时显示六项；选择“不显示”可留空对应位置。长按任意槽位下拉框可单独设置该位置的系统字体、字形、字号和颜色。“章节”、章节序号/总数和页码类选项在长篇首次计算时可能短暂停顿，选择后会弹窗提醒。"));
            Group(look,"\u521d\u59cb\u8fb9\u7ebf\u63d0\u793a",Switch("\u542f\u52a8\u8fb9\u7ebf","\u542f\u52a8\u8fb9\u7ebf"),
                Slider("\u8fb9\u7ebf\u9ad8\u5ea6","\u8fb9\u7ebf\u9ad8\u5ea6","px"),
                Slider("\u8fb9\u7ebf\u957f\u5ea6","\u7ebf\u6bb5\u957f\u5ea6","px"),
                Slider("\u5faa\u73af\u95f4\u9694","\u5faa\u73af\u95f4\u9694","ms/次"),
                Slider("\u8fb9\u7ebf\u65f6\u957f","\u663e\u793a\u65f6\u957f","\u6beb\u79d2"),
                Palette("\u8fb9\u7ebf\u989c\u8272\u4e00","\u989c\u8272\u4e00","#FF0000 #FF4D4F #FF7A45 #EF4444 #F43F5E #E11D48"),
                Palette("\u8fb9\u7ebf\u989c\u8272\u4e8c","\u989c\u8272\u4e8c","#0000FF #1677FF #2563EB #3B82F6 #06B6D4 #10B981"));
            look.Children.Add(ReaderPanel.Note("两色线段沿圆角边框交替循环；颜色可点选，右键色点可自定义，循环间隔默认 200 毫秒。"));
            look.Children.Add(ReaderPanel.Note("\u5207\u6362\u65e5\u95f4\u3001\u9ed1\u591c\u6216\u81ea\u5b9a\u4e49\u65f6\u4f1a\u7acb\u5373\u751f\u6548\u3002"));

            var readingKeys=new UniformGrid{Columns=2};
            foreach(string key in new[]{"上一步","下一步","上一章","下一章"})readingKeys.Children.Add(KeyRow(key));
            Group(control,"阅读键",readingKeys);
            var globalActions=new UniformGrid{Columns=2};
            globalActions.Children.Add(KeyRow("老板键",true,"隐藏/显示"));
            foreach(UIElement item in WindowActions())globalActions.Children.Add(item);
            Group(control,"全局",globalActions);
            control.Children.Add(ReaderPanel.Note("上一步、下一步跟随当前翻页方式；上一章、下一章按正文标题定位。长按任意功能按钮即可录入快捷键；按 Backspace 或 Delete 清除，Esc 取消修改。带 Ctrl、Alt 或 Shift 的组合可全局使用，其余仅在本窗口内有效。"+reader.conflicts));

            Group(control,"翻页与自动翻页",Choice("翻页方式","手动翻页方式",new[]{"按行","整页","滚动","擦除"},(int)Draft.翻页方式,i=>Draft.翻页方式=(TurnMode)i),
                Slider("每次翻行数","手动每次翻动","行"),Slider("每次位移","手动滚动距离","px"),
                Choice("自动翻页方式","自动翻页方式",new[]{"按行","整页","滚动","擦除"},(int)Draft.自动翻页方式,i=>Draft.自动翻页方式=(TurnMode)i),
                Slider("自动每次翻行数","自动每次翻动","行"),Slider("自动滚动距离","自动滚动距离","px"),Slider("每行毫秒","自动翻页间隔","毫秒"),
                Palette("擦除线颜色","擦除线颜色","#5B9BFF #FFFFFF #000000 #FF4D4F #22C55E #F59E0B #A855F7"),Slider("擦除线不透明度","擦除线不透明度","%"),
                Choice("滚轮控制","滚轮控制",new[]{"关闭","当前窗口","全屏"},(int)Draft.滚轮控制,i=>Draft.滚轮控制=(WheelScope)i),
                Slider("滚轮间隔","滚轮间隔","毫秒"));
            control.Children.Add(ReaderPanel.Note("自动翻页中，滚动距离和自动翻页间隔数字越小翻页速度越快。手动输入数字可突破滑动条限制。"));
            control.Children.Add(ReaderPanel.Note("手动与自动的翻页方式、每次翻动行数和滚动距离分别保存；擦除线样式与自动翻页间隔为共用设置。"));
            control.Children.Add(ReaderPanel.Note("滚轮间隔填 0 时不节流；大于 0 时，同一时间间隔内连续滚轮只执行第一次。全屏模式可在其他窗口上方滚动鼠标控制阅读；Ctrl+滚轮在主页面调整背景不透明度，离开主页面后留给下层窗口。"));
            Group(control,"鼠标与窗口",Switch("鼠标移出隐藏正文","移出隐藏正文"),
                Choice("\u9f20\u6807\u79fb\u5165\u6309\u952e","\u79fb\u5165\u663e\u793a",new[]{"\u76f4\u63a5","Ctrl","Shift","Alt","\u81ea\u5b9a\u4e49"},Math.Max(0,Array.IndexOf(new[]{"None","Ctrl","Shift","Alt","MouseButton"},Draft.鼠标移入按键)),i=>Draft.鼠标移入按键=new[]{"None","Ctrl","Shift","Alt","MouseButton"}[i]),
                RevealKeyRow(),
                Switch("双击隐藏窗口","双击隐藏窗口"));
            Group(control,"未翻页计时",TimeoutRow(true),TimeoutRow(false));
            control.Children.Add(ReaderPanel.Note("两项计时独立运行，填 0 可停用对应功能。自动关闭会保存进度并退出。"));
            control.Children.Add(ReaderPanel.Note("阅读区命令执行后会立即保存当前设置。“关于”位于“高级”，“退出”在右上角。"));
            var advanced=Page();
            var trayMenu=TrayMenuEditor();
            Group(advanced,"托盘",
                Switch("显示托盘图标","显示托盘图标"),TextField("窗口标题","托盘标题"),TextField("图标路径"),
                ReaderPanel.Caption("右键托盘菜单项目"),trayMenu);
            advanced.Children.Add(ReaderPanel.Note("“显示托盘图标”关闭后仅隐藏托盘图标，程序继续运行；托盘图标支持 .ico、.png、.jpg、.jpeg、.exe、.dll，留空使用默认图标。右键托盘菜单项目按阅读、阅读栏、全局分组，右侧复选框控制是否显示，自定义后立即生效并保存。"));
            Group(advanced,"隐私",Switch("防截屏","防截屏"));
            advanced.Children.Add(ReaderPanel.Note("防截屏使用 Windows 窗口捕获排除功能，阻止常见截图和录屏获取阅读窗口。"));
            string[] speechVoices=new[]{"跟随系统默认"}.Concat(Strip.InstalledSpeechVoices()).ToArray();
            int speechVoiceIndex=String.IsNullOrWhiteSpace(Draft.朗读语音)?0:Math.Max(0,Array.FindIndex(speechVoices,n=>String.Equals(n,Draft.朗读语音,StringComparison.OrdinalIgnoreCase)));
            Group(advanced,"自定义朗读配置",
                DropdownChoice("朗读语音","朗读语音",speechVoices,speechVoiceIndex,i=>Draft.朗读语音=i==0?"":speechVoices[i]),
                Slider("朗读速度","语速",""),
                Slider("朗读音量","音量","%"),
                Slider("朗读音调","音调","%"),
                Slider("朗读停顿","句间停顿","毫秒"));
            advanced.Children.Add(ReaderPanel.Note("朗读使用 Windows 已安装的 System.Speech 本地语音。语音、语速、音量、音调和句间停顿会持久保存；句间停顿可手动输入到 30000 毫秒。"));
            Group(advanced,"日志",RunButton("log-export","导出日志",delegate{reader.ExportLog(Dialog);},bindShortcut:false));
            advanced.Children.Add(ReaderPanel.Note("日志用于排查问题；点击“导出日志”可选择保存位置。"));
            Group(advanced,"系统",Tiles(2,RunButton("about","关于",reader.About,bindShortcut:false),RunButton("reset-defaults","恢复默认",delegate{Draft=new Preferences();ResolveThemePreference(Draft);preserveReadingHeight=false;Build();Preview();preserveReadingHeight=true;},bindShortcut:false)));
            var custom=look;
            var customPreview=BuildCustomPreview();
            Fields["CustomPreview"]=customPreview;
            Group(custom,"自定义界面",Switch("自定义界面颜色","启用自定义界面"));
            Group(custom,"日间模板",BuildBuiltInTemplates(true));
            Group(custom,"黑夜模板",BuildBuiltInTemplates(false));
            Group(custom,"\u8c03\u6574\u6548\u679c\u9884\u89c8",customPreview);
            custom.Children.Add(ReaderPanel.Note("先选一套模板，再用下方色块微调；右键任意色块可自定义颜色。"));
            Group(custom,"\u754c\u9762\u4e0e\u6309\u94ae",Palette("\u754c\u9762\u80cc\u666f\u8272","1. 页面背景","#F7FAFC #FAFAFA #F5F7F5 #FFF7F2 #FFFFFF #F1F5F9"),Palette("\u5361\u7247\u80cc\u666f\u8272","2. 卡片背景","#FFFFFF #F8FAFC #F5F5F4 #FEFCE8 #F4F4F5 #EEF1F4"),Palette("\u63a7\u4ef6\u80cc\u666f\u8272","3. 按钮","#F0F7FF #E5E7EB #EAF3EE #FCE8DD #E7EDF4 #E9ECEF"),Palette("\u754c\u9762\u5f3a\u8c03\u8272","4. 高亮色","#0958D9 #3B82F6 #10B981 #F97316 #1677FF #6B7280"),Palette("\u754c\u9762\u6587\u5b57\u8272","5. 主文字","#1D2129 #111827 #0B1F17 #3B2A20 #1F2937 #4B5563"),Palette("\u8f85\u52a9\u6587\u5b57\u8272","6. 辅助文字","#86909C #6B7280 #42665A #9A6F5E #64748B #7C8490"),Palette("\u6309\u94ae\u60ac\u505c\u8272","7. 悬停状态","#0958D9 #3F3F46 #059669 #C2412D #1D4ED8 #1F2937"),Palette("悬浮提示背景色","8. 悬浮提示背景","#FFFFFF #F8FAFC #F4F8FD #18243A #0F172A #2B2D31"),Palette("悬浮提示文字色","9. 悬浮提示文字","#17243A #111827 #1D2129 #F1F5F9 #FFFFFF #F8FAFC"));
            Group(custom,"\u5bfc\u822a\u4e0e\u6807\u7b7e",Palette("\u5bfc\u822a\u680f\u5e95\u8272","10. 导航栏","#EAF2FF #F3F4F6 #EAF3EE #FFF0E7 #E5EBF2 #ECEFF3"),Palette("\u9009\u4e2d\u6807\u7b7e\u5e95\u8272","11. 选中标签","#FFFFFF #F0F7FF #E6F4EA #FFF0E7 #E5EBF2 #EDE9FE"));
            custom.Children.Add(ReaderPanel.Note("点击空位保存当前配色；点击已有配色应用，右键可覆盖保存；长按任意槽位左键可重命名。"));
            Group(custom,"我的配色",BuildCustomTemplateSlots());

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
                tile.Margin=new Thickness(3);tile.Padding=new Thickness(12,9,12,9);tile.Background=empty?Ui.Input:Ui.CardBg;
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
            var bar=new MiniSlider{Minimum=bounds[0],Maximum=bounds[1],Value=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture),Step=decimalValue?0.01:1};
            var pair=new DockPanel();
            if(followKey!=null){
                var follow=new CheckBox{
                    Content=followLabel,IsChecked=(bool)props[followKey].GetValue(Draft),
                    Foreground=Ui.Fg,FontFamily=Ui.UiFont,FontSize=11.5,
                    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0)
                };
                Fields[followKey]=follow;
                follow.Click+=delegate{props[followKey].SetValue(Draft,follow.IsChecked==true);Refresh();Preview();};
                DockPanel.SetDock(follow,System.Windows.Controls.Dock.Right);pair.Children.Add(follow);
            }
            var suffix=Ui.Label(unit,Ui.FgDim,11.5);
            suffix.Width=36;suffix.TextAlignment=TextAlignment.Right;
            DockPanel.SetDock(suffix,System.Windows.Controls.Dock.Right);pair.Children.Add(suffix);
            int inputMin=bounds[0],inputMax=bounds[1];
            if(key=="行高"){inputMin=1;inputMax=10000;}
            else if(key=="行间距"||key=="字矩"||key=="段矩"){inputMin=-20;inputMax=10000;}
            else if(key=="每行毫秒"){inputMin=0;inputMax=Int32.MaxValue;}
            else if(key=="滚轮间隔"){inputMin=0;inputMax=10000;}
            else if(key=="朗读停顿"){inputMin=0;inputMax=30000;}
            var number=Number(key,bounds[0],bounds[1],bar,inputMin,inputMax);
            number.Width=60;number.Margin=new Thickness(8,0,0,0);
            DockPanel.SetDock(number,System.Windows.Controls.Dock.Right);pair.Children.Add(number);
            pair.Children.Add(bar);
            bar.ValueChanged+=delegate{((TextBox)number.Child).Text=bar.Value.ToString("0.00",CultureInfo.InvariantCulture);};
            if(key=="四周留白")bar.DragCompleted+=delegate{ClearBorder();};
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
            input.PreviewKeyDown+=(s,e)=>{
                Key pressed=e.Key==Key.System?e.SystemKey:e.Key;
                if(pressed==Key.Up||pressed==Key.Down){setValue((double)prop.GetValue(Draft)+(pressed==Key.Up?0.01:-0.01),true);input.SelectAll();e.Handled=true;return;}
                if(pressed==Key.Enter){ConfirmNumericInput(input,prop);e.Handled=true;return;}
                if(pressed==Key.Tab){ConfirmNumericInput(input,prop);return;}
                if((Keyboard.Modifiers&System.Windows.Input.ModifierKeys.Control)!=0)return;
                if(!IsNumericCharacterKey(pressed,true,false)){ConfirmNumericInput(input,prop);e.Handled=true;}
            };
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
            input.PreviewKeyDown+=(s,e)=>{
                Key pressed=e.Key==Key.System?e.SystemKey:e.Key;
                Action confirm=delegate{input.Text=Draft.FontShadowOffset.ToString("0.00",culture);input.SelectAll();};
                if(pressed==Key.Up||pressed==Key.Down){setPixels(Draft.FontShadowOffset+(pressed==Key.Up?0.01:-0.01),true);input.SelectAll();e.Handled=true;return;}
                if(pressed==Key.Enter){confirm();e.Handled=true;return;}
                if(pressed==Key.Tab){confirm();return;}
                if((Keyboard.Modifiers&System.Windows.Input.ModifierKeys.Control)!=0)return;
                if(!IsNumericCharacterKey(pressed,true,false)){confirm();e.Handled=true;}
            };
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
            input.SelectAll();
        }
        static bool IsNumericCharacterKey(Key key,bool allowDecimal,bool allowNegative)
        {
            if((key>=Key.D0&&key<=Key.D9)||(key>=Key.NumPad0&&key<=Key.NumPad9))return true;
            if(key==Key.Back||key==Key.Delete||key==Key.Left||key==Key.Right||key==Key.Home||key==Key.End)return true;
            if(allowNegative&&(key==Key.OemMinus||key==Key.Subtract))return true;
            if(allowDecimal&&(key==Key.OemPeriod||key==Key.Decimal))return true;
            return false;
        }
        Border Number(string key,int min,int max,MiniSlider bar,int? manualMin=null,int? manualMax=null)
        {
            var prop=props[key];
            int low=manualMin??min,high=Int32.MaxValue;
            var input=ReaderPanel.Field(Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture).ToString("0.00",CultureInfo.InvariantCulture),false);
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
                if(key=="显示行数"){Draft.末行可见像素=0;Draft.阅读高度=0;}
                if(key=="自动关闭"||key=="自动隐藏"){Preview();return;}
                MarkBorder(key);Preview();
            };
            input.PreviewMouseWheel+=(s,e)=>{
                if(!input.IsKeyboardFocusWithin)return;
                double current=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture);
                double next=Math.Max(low,Math.Min(high,current+(e.Delta>0?1:-1)));
                input.Text=next.ToString("0.00",CultureInfo.InvariantCulture);
                input.SelectAll();e.Handled=true;
            };
            input.PreviewKeyDown+=(s,e)=>{
                Key pressed=e.Key==Key.System?e.SystemKey:e.Key;
                if(pressed==Key.Up||pressed==Key.Down){
                    double current=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture);
                    double next=Math.Max(low,Math.Min(high,current+(pressed==Key.Up?1:-1)));
                    input.Text=next.ToString("0.00",CultureInfo.InvariantCulture);
                    input.SelectAll();e.Handled=true;return;
                }
                if(pressed==Key.Enter){ConfirmNumericInput(input,prop);e.Handled=true;return;}
                if(pressed==Key.Tab){ConfirmNumericInput(input,prop);return;}
                if((Keyboard.Modifiers&System.Windows.Input.ModifierKeys.Control)!=0)return;
                if(!IsNumericCharacterKey(pressed,true,low<0)){ConfirmNumericInput(input,prop);e.Handled=true;}
            };
            input.LostKeyboardFocus+=delegate{
                input.Text=Convert.ToDouble(prop.GetValue(Draft),CultureInfo.InvariantCulture).ToString("0.00",CultureInfo.InvariantCulture);
                if(key=="四周留白"||key.EndsWith("边距"))ClearBorder();
            };
            Ui.Tip(input,"默认显示两位小数；滑块范围 "+min+" – "+max+"，输入框可手动输入更大数值");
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
            KeyCap cap=null;
            cap=new KeyCap(delegate{cap.Focus();}){Focusable=true,Margin=new Thickness(0,0,10,0)};
            Fields[key]=cap;
            var prop=props[key];
            bool recording=false;
            Action refresh=delegate{
                object value=prop.GetValue(Draft);
                string text=prop.Converter.ConvertToInvariantString(value);
                bool unset=value==null||(value is Keys&&(Keys)value==Keys.None)||
                    String.IsNullOrWhiteSpace(text)||text=="None"||text=="Keys.None";
                cap.SetText(unset?"未设置":text);
            };
            refresh();
            cap.GotKeyboardFocus+=delegate{recording=true;cap.SetCapturing(true);};
            cap.LostKeyboardFocus+=delegate{recording=false;cap.SetCapturing(false);};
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
                string id=key=="老板键"?"window-hide":key=="上一步"?"read-prev":key=="下一步"?"read-next":key=="上一章"?"read-prev-chapter":"read-next-chapter";
                if(reader.ShortcutConflict(Draft,id,data)!=null)return;
                prop.SetValue(Draft,prop.PropertyType==typeof(Keys)?(object)data:new Forms.KeysConverter().ConvertToInvariantString(data));
                refresh();
                recording=false;cap.SetCapturing(false);
                Preview();
            };
            return ReaderPanel.Row(label??key,cap,90);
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
            input.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Up||e.Key==Key.Down)resize(Math.Max(bar.Minimum,Math.Min(bar.Maximum,bar.Value+(e.Key==Key.Up?0.1:-0.1))));
                else if(e.Key!=Key.Enter)return;
                syncSize();input.SelectAll();e.Handled=true;
            };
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
