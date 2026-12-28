using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public enum TimeUnit { 毫秒, 秒, 分, 时 }
public enum WheelScope { 关闭, 当前窗口, 全屏 }

sealed class PickHintForm:Form
{
    public PickHintForm(string text)
    {
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
        BackColor=Color.FromArgb(42,42,42);ForeColor=Color.White;AutoScaleMode=AutoScaleMode.None;
        Padding=new Padding(10,6,10,7);Font=new Font("Microsoft YaHei UI",9.5f);
        var label=new Label{Text=text,AutoSize=true,ForeColor=Color.White,BackColor=Color.Transparent,MaximumSize=new Size(520,0)};
        Controls.Add(label);AutoSize=true;Opacity=0.94;
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{
        get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x00000080|0x00000020;return cp;}
    }
}

/// <summary>在独立消息线程上监听全局滚轮，避免界面线程繁忙时低级钩子超时失效。</summary>
sealed class GlobalWheelHook
{
    delegate IntPtr HookProc(int code,IntPtr message,IntPtr data);
    [StructLayout(LayoutKind.Sequential)] struct HookPoint{public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] struct HookData{public HookPoint Point;public uint MouseData,Flags,Time;public IntPtr Extra;}
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int hook,HookProc callback,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    readonly HookProc callback;
    IntPtr handle=IntPtr.Zero;
    volatile bool installed;
    System.Threading.Thread thread;
    System.Windows.Threading.Dispatcher pump;
    public Func<int,int,int,bool> Wheel;
    public bool Installed{get{return installed;}}
    public GlobalWheelHook(){callback=Callback;}
    public void Install(){Post(DoInstall);}
    public void Uninstall(){if(pump!=null)Post(DoUninstall);}
    public void Reinstall(){Post(delegate{DoUninstall();DoInstall();});}
    public void Shutdown(){
        var dispatcher=pump;if(dispatcher==null)return;
        try{dispatcher.BeginInvoke(new Action(DoUninstall));dispatcher.BeginInvokeShutdown(System.Windows.Threading.DispatcherPriority.Normal);}catch{}
    }
    void Post(Action action){
        try{EnsureThread();pump.BeginInvoke(action);}catch{}
    }
    void EnsureThread(){
        if(thread!=null)return;
        var ready=new System.Threading.ManualResetEvent(false);
        var worker=new System.Threading.Thread(delegate(){pump=System.Windows.Threading.Dispatcher.CurrentDispatcher;ready.Set();System.Windows.Threading.Dispatcher.Run();});
        worker.Name="MoXing global wheel hook";worker.IsBackground=true;worker.SetApartmentState(System.Threading.ApartmentState.STA);worker.Start();ready.WaitOne();thread=worker;
    }
    void DoInstall(){
        if(handle!=IntPtr.Zero)return;
        try{handle=SetWindowsHookEx(14,callback,GetModuleHandle(null),0);}catch{handle=IntPtr.Zero;}
        installed=handle!=IntPtr.Zero;
    }
    void DoUninstall(){
        if(handle==IntPtr.Zero)return;
        try{UnhookWindowsHookEx(handle);}catch{}
        handle=IntPtr.Zero;
        installed=false;
    }
    IntPtr Callback(int code,IntPtr message,IntPtr data){
        if(code>=0&&message.ToInt64()==0x020A){
            try{
                HookData info=(HookData)Marshal.PtrToStructure(data,typeof(HookData));
                int delta=unchecked((short)((info.MouseData>>16)&0xffff));
                Func<int,int,int,bool> handler=Wheel;
                if(delta!=0&&handler!=null&&handler(info.Point.X,info.Point.Y,delta))return new IntPtr(1);
            }catch{}
        }
        return CallNextHookEx(handle,code,message,data);
    }
}

partial class Strip
{
    readonly Timer idle = new Timer();
    readonly Timer cue = new Timer();
    readonly Timer hover = new Timer { Interval = 50 };
    readonly Timer chrome = new Timer { Interval = 30000 };
    readonly Timer systemTheme = new Timer { Interval = 1000 };
    readonly Timer wipeTimer = new Timer { Interval = 15 };
    readonly Stopwatch cueClock = new Stopwatch();
    readonly Stopwatch hideClock = new Stopwatch(), closeClock = new Stopwatch();
    readonly Stopwatch wheelClock = new Stopwatch();
    long hideAfter, closeAfter;
    bool hideFired, editing, previewOuter, previewPanel, pickingHiddenPixels, paintingHiddenPixels, previewHiddenOverlay;
    bool selectingHiddenImageArea;
    Point hiddenImageAreaStart;
    PickHintForm pickHintForm;
    Timer hiddenOverlayPreviewTimer;
    Point hiddenPaintLast;
    Action hiddenPixelPickCompleted;

    static int Clamp(int value, int low, int high)
    {
        return Math.Max(low, Math.Min(high, value));
    }

    static void NormalizeNewOptions(Preferences p)
    {
        if(Array.IndexOf(Preferences.下划线选项,p.下划线样式??"")<0)p.下划线样式="无";
        p.下划线不透明度=Math.Max(0,Math.Min(100,p.下划线不透明度));
        p.下划线间隔=Math.Max(0,Math.Min(1000,p.下划线间隔));
        p.阅读边框高度=Math.Max(0,Math.Min(1000,p.阅读边框高度));
        p.阅读边框不透明度=Math.Max(0,Math.Min(100,p.阅读边框不透明度));
        if(!p.自定义界面颜色)AppPalettes.Apply(p,AppPalettes.Default(p.日间模式));
        if (!Enum.IsDefined(typeof(TurnMode), p.翻页方式)) p.翻页方式 = TurnMode.整页;
        if (!Enum.IsDefined(typeof(TurnMode), p.自动翻页方式)) p.自动翻页方式 = TurnMode.擦除;
        if (!Enum.IsDefined(typeof(TimeUnit), p.隐藏单位)) p.隐藏单位 = TimeUnit.分;
        if (!Enum.IsDefined(typeof(TimeUnit), p.关闭单位)) p.关闭单位 = TimeUnit.分;
        if (!Enum.IsDefined(typeof(WheelScope), p.滚轮控制)) p.滚轮控制 = WheelScope.当前窗口;
        p.滚轮间隔 = Math.Max(0,p.滚轮间隔);
        p.透明度滚轮步长=Math.Max(0.01,Math.Min(Int32.MaxValue,p.透明度滚轮步长));
        p.折叠面板状态=(p.折叠面板状态??"").Trim();
        if(Array.IndexOf(new[]{"关闭","自定义图片","主界面像素"},p.隐藏常显模式??"")<0)p.隐藏常显模式="关闭";
        p.隐藏常显图片=(p.隐藏常显图片??"").Trim();p.隐藏常显像素=(p.隐藏常显像素??"").Trim();
        p.隐藏常显图片裁剪=(p.隐藏常显图片裁剪??"0,0,1,1").Trim();
        p.隐藏常显图片区域=(p.隐藏常显图片区域??"0,0,1,1").Trim();p.隐藏常显图片大小=ClampDouble(p.隐藏常显图片大小,1,200);
        p.隐藏常显像素粗细=ClampDouble(p.隐藏常显像素粗细,1,20);
        p.隐藏常显不透明度=ClampDouble(p.隐藏常显不透明度,0,100);
        p.四周留白=ClampDouble(p.四周留白,0,100);
        p.上留白=ClampDouble(p.上留白,0,100);p.下留白=ClampDouble(p.下留白,0,100);
        p.左留白=ClampDouble(p.左留白,0,100);p.右留白=ClampDouble(p.右留白,0,100);
        if(p.留白同步调整)p.上留白=p.下留白=p.左留白=p.右留白=p.四周留白;
        else p.四周留白=p.上留白;
        p.FontOutlineWidth=Math.Max(0.01,p.FontOutlineWidth);
        p.显示行数=Math.Max(1,p.显示行数);
        if(p.不留空行)p.自动换行=false;
        if(Array.IndexOf(new[]{"上","下","左","右"},p.进度条位置)<0)p.进度条位置="下";
        bool vertical=p.进度条位置=="左"||p.进度条位置=="右";
        bool reverse=p.进度条方向=="从右到左"||p.进度条方向=="从下到上";
        p.进度条方向=vertical?(reverse?"从下到上":"从上到下"):(reverse?"从右到左":"从左到右");
        p.自动隐藏 = Math.Max(0, p.自动隐藏);
        p.自动关闭 = Math.Max(0, p.自动关闭);
        p.每次翻行数 = Math.Max(1,p.每次翻行数);
        p.每次位移 = Math.Max(0,Math.Min(Int32.MaxValue,Math.Round(p.每次位移,2,MidpointRounding.AwayFromZero)));
        p.自动每次翻行数 = Math.Max(1,p.自动每次翻行数);
        p.自动滚动距离 = Math.Max(0,Math.Min(Int32.MaxValue,Math.Round(p.自动滚动距离,2,MidpointRounding.AwayFromZero)));
        p.每行毫秒 = Clamp(p.每行毫秒, 0, Int32.MaxValue);
        p.朗读语音 = (p.朗读语音 ?? "").Trim();
        if (p.朗读语音.Length > 0 && Array.IndexOf(InstalledSpeechVoices(), p.朗读语音) < 0) p.朗读语音 = "";
        p.擦除线不透明度 = Math.Max(0,p.擦除线不透明度);
        p.行高 = Math.Max(1,p.行高);
        p.行间距 = Math.Max(-20,p.行间距);
        p.字矩 = Math.Max(-20,p.字矩);
        p.段矩 = Math.Max(-20,p.段矩);
        p.进度条高度 = Math.Max(1,p.进度条高度);
        p.进度条不透明度 = Math.Max(0,p.进度条不透明度);
        if (Array.IndexOf(Preferences.页眉页脚选项, p.页眉内容) < 0) p.页眉内容 = "章节";
        if (Array.IndexOf(Preferences.页眉页脚选项, p.页脚内容) < 0) p.页脚内容 = "页码";
        if (p.页眉位置 != "左" && p.页眉位置 != "中" && p.页眉位置 != "右") p.页眉位置 = "左";
        if (p.页脚位置 != "左" && p.页脚位置 != "中" && p.页脚位置 != "右") p.页脚位置 = "右";
        p.页眉左=NormalizeHeaderFooterSlot(p.页眉左);p.页眉中=NormalizeHeaderFooterSlot(p.页眉中);p.页眉右=NormalizeHeaderFooterSlot(p.页眉右);
        p.页脚左=NormalizeHeaderFooterSlot(p.页脚左);p.页脚中=NormalizeHeaderFooterSlot(p.页脚中);p.页脚右=NormalizeHeaderFooterSlot(p.页脚右);
        if(Array.IndexOf(Preferences.字重选项,p.字重)<0)p.字重="常规";
        p.边线高度 = Math.Max(1,p.边线高度);
        p.边线长度 = Math.Max(4,p.边线长度);
        p.循环间隔 = Math.Max(20,p.循环间隔);
        p.变色频率 = Clamp(p.变色频率, 1, 5);
        p.边线时长 = Math.Max(100,p.边线时长);
    }

    static string NormalizeHeaderFooterSlot(string value)
    {
        return String.IsNullOrEmpty(value)||Array.IndexOf(Preferences.页眉页脚选项,value)>=0?value:"";
    }
    static double ClampDouble(double value,double low,double high)
    {
        return Math.Max(low,Math.Min(high,value));
    }

    static long Milliseconds(int value, TimeUnit unit)
    {
        switch (unit)
        {
            case TimeUnit.秒: return value * 1000L;
            case TimeUnit.分: return value * 60000L;
            case TimeUnit.时: return value * 3600000L;
            default: return value;
        }
    }

    void InitTimers()
    {
        idle.Tick += delegate { CheckIdle(); };
        cue.Tick += delegate
        {
            long elapsed = cueClock.ElapsedMilliseconds;
            if (elapsed >= opt.边线时长) cue.Stop();
            else
            {
                long interval = Math.Max(1, opt.循环间隔),next=(elapsed/interval+1)*interval;
                cue.Interval = (int)Math.Max(1L, Math.Min(opt.边线时长, next) - elapsed);
            }
            Repaint();
        };
        wipeTimer.Tick+=delegate{PaintWipeFrame();};
        hover.Tick += delegate
        {
            if (!Visible || !mouseAwayHidden || userAwayHidden || pass || editing) return;
            Point pt = PointToClient(Control.MousePosition);
            // Poll global key state even while the taskbar owns keyboard focus.
            bool moved=TrackMouseMovement(pt);
            if (ClientRectangle.Contains(pt) && (moved || opt.鼠标移入按键!="None")) RevealMouse();
        };
        chrome.Tick += delegate { bool header=HasHeaderContent&&(opt.页眉左=="时间"||opt.页眉中=="时间"||opt.页眉右=="时间"),footer=HasFooterContent&&(opt.页脚左=="时间"||opt.页脚中=="时间"||opt.页脚右=="时间");if(header||footer)Repaint(); };
        chrome.Start();
        systemTheme.Tick+=delegate{SyncSystemTheme();};
        systemTheme.Start();
        Disposed += delegate { idle.Dispose(); cue.Dispose(); hover.Dispose(); chrome.Dispose(); systemTheme.Dispose(); wipeTimer.Dispose();if(hiddenOverlayPreviewTimer!=null)hiddenOverlayPreviewTimer.Dispose();ClosePickHint(); };
    }

    void StartIdle()
    {
        hideAfter = Milliseconds(opt.自动隐藏, opt.隐藏单位);
        closeAfter = Milliseconds(opt.自动关闭, opt.关闭单位);
        PageTurned();
    }

    void UpdateDeadlines()
    {
        long hide = Milliseconds(opt.自动隐藏, opt.隐藏单位);
        long close = Milliseconds(opt.自动关闭, opt.关闭单位);
        if (hide != hideAfter)
        {
            hideAfter = hide;
            hideFired = false;
            hideClock.Restart();
        }
        if (close != closeAfter)
        {
            closeAfter = close;
            closeClock.Restart();
        }
        ScheduleIdle();
    }

    void PageTurned()
    {
        hideClock.Restart();
        closeClock.Restart();
        hideFired = false;
        ScheduleIdle();
    }

    // One wake-up for two independent deadlines. Hiding never changes the close clock.
    void ScheduleIdle()
    {
        idle.Stop();
        long due = closeAfter > 0 ? closeAfter - closeClock.ElapsedMilliseconds : long.MaxValue;
        if (!hideFired && hideAfter > 0) due = Math.Min(due, hideAfter - hideClock.ElapsedMilliseconds);
        if (due == long.MaxValue || editing) return;
        idle.Interval = (int)Math.Max(1L, Math.Min(int.MaxValue, due));
        idle.Start();
    }

    void CheckIdle()
    {
        idle.Stop();
        if (editing || Disposing || IsDisposed) return;
        if (closeAfter > 0 && closeClock.ElapsedMilliseconds >= closeAfter)
        {
            Close();
            return;
        }
        if (hideAfter > 0 && !hideFired && hideClock.ElapsedMilliseconds >= hideAfter)
        {
            hideFired = true;
            HideReader();
        }
        ScheduleIdle();
    }

    double CuePhase { get { return (cueClock.ElapsedMilliseconds/(double)Math.Max(1,opt.循环间隔))%4.0; } }

    void StartCue()
    {
        if (!Visible || !opt.启动边线 || userAwayHidden) return;
        ShowBorderCue();
    }
    void ShowBorderCue()
    {
        if (!Visible || userAwayHidden || IsDisposed) return;
        cueClock.Restart();
        cue.Interval = Math.Max(1,Math.Min(opt.边线时长, opt.循环间隔));
        cue.Start();
        Repaint();
    }

    bool ContentHidden { get { return previewHiddenOverlay || (!editing && (userAwayHidden || (mouseAwayHidden && !previewOuter && !previewPanel))); } }
    void HideOnLeave()
    {
        if (!opt.鼠标移出隐藏正文 || userAwayHidden || mouseAwayHidden) return;
        mouseAwayHidden = true;
        Repaint();
    }
    void PreviewHiddenOverlay(int milliseconds=1200)
    {
        if(hiddenOverlayPreviewTimer==null){
            hiddenOverlayPreviewTimer=new Timer{Interval=milliseconds};
            hiddenOverlayPreviewTimer.Tick+=delegate{hiddenOverlayPreviewTimer.Stop();previewHiddenOverlay=false;Repaint();};
        }
        hiddenOverlayPreviewTimer.Stop();hiddenOverlayPreviewTimer.Interval=Math.Max(100,milliseconds);previewHiddenOverlay=true;hiddenOverlayPreviewTimer.Start();Repaint();
    }
    void ClearHiddenOverlayPreview()
    {
        if(hiddenOverlayPreviewTimer!=null)hiddenOverlayPreviewTimer.Stop();previewHiddenOverlay=false;
    }

    const int Transparent = 0x20;
    void SyncPointer()
    {
        bool through = pass || previewHiddenOverlay || (!editing && (userAwayHidden || mouseAwayHidden));
        int style = GetWindowLong(Handle, -20);
        if (((style & Transparent) != 0) != through)
            SetWindowLong(Handle, -20, through ? style | Transparent : style & ~Transparent);
        bool watch = mouseAwayHidden && !pass && !userAwayHidden && !previewHiddenOverlay && !editing;
        if (watch && !hover.Enabled)
        {
            mouseLastPosition = PointToClient(Control.MousePosition);
            mousePositionKnown = true;
        }
        hover.Enabled = watch;
    }

    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp);
    GlobalWheelHook wheelHook;
    volatile bool wheelHookReady;
    readonly int processId=Process.GetCurrentProcess().Id;
    bool OnGlobalWheel(int x,int y,int delta){
        if(!wheelHookReady||ContentHidden||pass||(GetAsyncKeyState(0x11)&0x8000)!=0)return false;
        IntPtr under=WindowFromPoint(new Point(x,y));
        if(under!=IntPtr.Zero){uint pid;GetWindowThreadProcessId(under,out pid);if(pid==(uint)processId)return false;}
        try{BeginInvoke(new Action(delegate{if(wheelHookReady)TryWheelTurn(delta,true);}));}catch{return false;}
        return true;
    }
    void UpdateWheelHook(){
        if(wheelHook==null)return;
        bool wanted=opt!=null&&opt.滚轮控制==WheelScope.全屏&&Visible&&!editing&&!IsDisposed&&!Disposing;
        wheelHookReady=wanted;
        if(wanted)wheelHook.Install();else wheelHook.Uninstall();
    }
    bool TryWheelTurn(int delta,bool fromGlobalHook){
        if(opt==null||userAwayHidden||IsDisposed||Disposing||(ModifierKeys&Keys.Control)!=0||delta==0)return false;
        WheelScope scope=opt.滚轮控制;
        if(scope==WheelScope.关闭)return false;
        if(fromGlobalHook&&(scope!=WheelScope.全屏||!Visible))return false;
        if(!fromGlobalHook&&scope==WheelScope.当前窗口){
            if(ContentHidden||pass)return false;
        }
        int interval=Math.Max(0,opt.滚轮间隔);
        if(interval>0&&wheelClock.IsRunning&&wheelClock.ElapsedMilliseconds<interval)return false;
        if(interval>0)wheelClock.Restart();else wheelClock.Reset();
        if(delta<0)MoveRight();else MoveLeft();
        return true;
    }
    bool AdjustBackgroundOpacity(int delta){
        if(opt==null||IsDisposed||Disposing||editing||delta==0)return false;
        double next=Math.Max(0,Math.Min(100,opt.不透明度+Math.Sign(delta)*opt.透明度滚轮步长));
        if(Math.Abs(next-opt.不透明度)<0.0001)return true;
        opt.不透明度=next;
        ApplyPreferences(true);
        return true;
    }
    bool RouteWheel(ref Message m)
    {
        long coords = m.LParam.ToInt64();
        Point at = new Point((short)coords, (short)(coords >> 16));
        bool control = (m.WParam.ToInt64() & 8) != 0;
        if(control && Visible && !editing && Bounds.Contains(at) && WindowFromPoint(at) == Handle){
            int delta=unchecked((short)((m.WParam.ToInt64()>>16)&0xffff));
            AdjustBackgroundOpacity(delta);
            m.Result=IntPtr.Zero;
            return true;
        }
        bool local = !control && Visible && Bounds.Contains(at) && WindowFromPoint(at) == Handle &&
            ((opt.滚轮控制 == WheelScope.当前窗口 && !pass && !ContentHidden) || opt.滚轮控制 == WheelScope.全屏);
        if (local)
            return false;
        // Some Windows configurations route wheel messages to the focused window.
        // Resolve the actual underlying recipient without hooking any global input.
        int style = GetWindowLong(Handle, -20);
        bool exclude = Bounds.Contains(at) && (style & Transparent) == 0;
        IntPtr target;
        try
        {
            if (exclude) SetWindowLong(Handle, -20, style | Transparent);
            target = WindowFromPoint(at);
        }
        finally { if (exclude) SetWindowLong(Handle, -20, style); }
        if (target != IntPtr.Zero && target != Handle)
            PostMessage(target, m.Msg, m.WParam, m.LParam);
        m.Result = IntPtr.Zero;
        return true;
    }

    [Flags] enum Edges { None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }
    Edges edges;
    bool dragging;
    bool draggingWipe;
    Point downAt;
    Rectangle initialBounds;
    int initialRows;
    bool initialMulti;
    Edges ResizeEdges(Point at)
    {
        int x = at.X - marginLeft, y = at.Y - marginTop;
        int w = Width - marginLeft - marginRight, h = Height - marginTop - marginBottom;
        int band = Math.Min(6, Math.Max(2, h / 4));
        if (x < -band || x > w + band || y < -band || y > h + band) return Edges.None;
        Edges side = x <= band ? Edges.Left : x >= w - band ? Edges.Right : Edges.None;
        return side | (y <= band ? Edges.Top : y >= h - band ? Edges.Bottom : Edges.None);
    }
    static Cursor EdgeCursor(Edges side)
    {
        switch (side)
        {
            case Edges.Left: case Edges.Right: return Cursors.SizeWE;
            case Edges.Top: case Edges.Bottom: return Cursors.SizeNS;
            case Edges.Top | Edges.Left: case Edges.Bottom | Edges.Right: return Cursors.SizeNWSE;
            case Edges.Top | Edges.Right: case Edges.Bottom | Edges.Left: return Cursors.SizeNESW;
            default: return Cursors.Default;
        }
    }
    protected override bool IsInputKey(Keys keyData)
    {
        if (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down)
            return true;
        return base.IsInputKey(keyData);
    }

    void InitPointer()
    {
        wheelHook=new GlobalWheelHook{Wheel=OnGlobalWheel};
        Activated+=delegate{if(wheelHookReady)wheelHook.Reinstall();};
        Disposed+=delegate{wheelHookReady=false;if(wheelHook!=null){wheelHook.Shutdown();wheelHook=null;}};
        MouseWheel += (s, e) =>
        {
            if((ModifierKeys&Keys.Control)!=0){AdjustBackgroundOpacity(e.Delta);return;}
            TryWheelTurn(e.Delta,false);
        };
        MouseDown += (s, e) =>
        {
            if(selectingHiddenImageArea&&e.Button==MouseButtons.Left){
                Focus();hiddenImageAreaStart=e.Location;Capture=true;SetHiddenImageArea(hiddenImageAreaStart,e.Location);MovePickHint();return;
            }
            if(pickingHiddenPixels&&e.Button==MouseButtons.Left){
                Focus();paintingHiddenPixels=true;hiddenPaintLast=e.Location;Capture=true;AddHiddenOverlayPixel(e.Location);return;
            }
            if (e.Button != MouseButtons.Left || ContentHidden || pass) return;
            Focus();
            if(opt.翻页方式==TurnMode.擦除&&WipeLineHit(e.Location)){dragging=true;draggingWipe=true;Capture=true;Cursor=WipeHorizontal?Cursors.SizeWE:Cursors.SizeNS;return;}
            draggingWipe=false;
            edges = ResizeEdges(e.Location);
            initialBounds = Bounds;
            initialRows = opt.显示行数;
            initialMulti = opt.多行模式;
            downAt = PointToScreen(e.Location);
            dragging = true;
            Capture = true;
        };
        MouseMove += (s, e) =>
        {
            if(selectingHiddenImageArea){
                if(Capture&&(Control.MouseButtons&MouseButtons.Left)!=0)SetHiddenImageArea(hiddenImageAreaStart,e.Location);
                MovePickHint();return;
            }
            if(pickingHiddenPixels&&paintingHiddenPixels){
                if((Control.MouseButtons&MouseButtons.Left)!=0){AddHiddenOverlayLine(hiddenPaintLast,e.Location);hiddenPaintLast=e.Location;}
                MovePickHint();
                return;
            }
            if(pickingHiddenPixels)MovePickHint();
            if (!dragging) { Cursor = WipeLineHit(e.Location) ? (WipeHorizontal?Cursors.SizeWE:Cursors.SizeNS) : EdgeCursor(ResizeEdges(e.Location)); return; }
            if(draggingWipe){DragWipeLine(e.Location);return;}
            if (e.Button != MouseButtons.Left) return;
            Point at = PointToScreen(e.Location);
            int dx = at.X - downAt.X, dy = at.Y - downAt.Y;
            if (edges == Edges.None)
                Location = new Point(initialBounds.X + dx, initialBounds.Y + dy);
            else ResizePanel(dx, dy);
        };
        MouseUp += delegate {
            if(selectingHiddenImageArea){if(Capture)Capture=false;return;}
            if(pickingHiddenPixels&&paintingHiddenPixels){paintingHiddenPixels=false;if(Capture)Capture=false;return;}
            EndDrag();
        };
        MouseCaptureChanged += delegate {
            if(selectingHiddenImageArea){return;}
            if(pickingHiddenPixels&&paintingHiddenPixels){if(!Capture)paintingHiddenPixels=false;return;}
            if (!Capture) EndDrag();
        };
    }
    void BeginHiddenPixelPicking(Action completed)
    {
        pickingHiddenPixels=true;hiddenPixelPickCompleted=completed;
        ShowPickHint("像素选择中：按住左键拖动划选，右键或 Esc 结束");
        if(!Visible)Show();Activate();Focus();Cursor=Cursors.Cross;MovePickHint();
    }
    void BeginHiddenImageAreaSelection(Action completed)
    {
        selectingHiddenImageArea=true;hiddenPixelPickCompleted=completed;
        ShowPickHint("图片区域：按住左键框选显示区域，右键或 Esc 结束");
        if(!Visible)Show();Activate();Focus();Cursor=Cursors.Cross;MovePickHint();
    }
    void ShowPickHint(string text)
    {
        if(pickHintForm!=null){pickHintForm.Close();pickHintForm.Dispose();}
        pickHintForm=new PickHintForm(text);pickHintForm.Show();MovePickHint();
    }
    void MovePickHint()
    {
        if(pickHintForm==null||pickHintForm.IsDisposed)return;
        Point cursor=Control.MousePosition;Rectangle area=Screen.FromPoint(cursor).WorkingArea;
        int width=Math.Max(40,pickHintForm.Width),height=Math.Max(24,pickHintForm.Height);
        int x=cursor.X+18;if(x+width>area.Right)x=cursor.X-width-18;
        int y=cursor.Y+20;if(y+height>area.Bottom)y=cursor.Y-height-18;
        pickHintForm.Location=new Point(Math.Max(area.Left,x),Math.Max(area.Top,y));
    }
    void ClosePickHint()
    {
        if(pickHintForm==null)return;
        try{pickHintForm.Close();pickHintForm.Dispose();}catch{}finally{pickHintForm=null;}
    }
    void FinishHiddenPixelPicking()
    {
        if(!pickingHiddenPixels&&!selectingHiddenImageArea)return;
        paintingHiddenPixels=false;if(Capture)Capture=false;
        pickingHiddenPixels=false;selectingHiddenImageArea=false;Cursor=Cursors.Default;ClosePickHint();
        Action completed=hiddenPixelPickCompleted;hiddenPixelPickCompleted=null;
        if(completed!=null)completed();
    }
    void AddHiddenOverlayPixel(Point point)
    {
        AddHiddenOverlayLine(point,point);
    }
    void AddHiddenOverlayLine(Point from,Point to)
    {
        if(ClientSize.Width<=0||ClientSize.Height<=0)return;
        int w=ClientSize.Width,h=ClientSize.Height;
        var covered=new HashSet<string>();
        foreach(var existing in HiddenOverlayPoints())covered.Add(Math.Max(0,Math.Min(w-1,(int)Math.Round(existing.X*w)))+","+Math.Max(0,Math.Min(h-1,(int)Math.Round(existing.Y*h))));
        var added=new List<string>();int steps=Math.Max(Math.Abs(to.X-from.X),Math.Abs(to.Y-from.Y));
        for(int step=0;step<=steps;step++){
            int px=steps==0?to.X:(int)Math.Round(from.X+(to.X-from.X)*(step/(double)steps));
            int py=steps==0?to.Y:(int)Math.Round(from.Y+(to.Y-from.Y)*(step/(double)steps));
            px=Math.Max(0,Math.Min(w-1,px));py=Math.Max(0,Math.Min(h-1,py));
            string pixel=px+","+py;if(!covered.Add(pixel))continue;
            double x=px/(double)w,y=py/(double)h;
            added.Add(x.ToString("0.######",System.Globalization.CultureInfo.InvariantCulture)+","+y.ToString("0.######",System.Globalization.CultureInfo.InvariantCulture));
        }
        if(added.Count==0)return;
        string encoded=String.Join(";",added.ToArray());
        opt.隐藏常显像素=String.IsNullOrEmpty(opt.隐藏常显像素)?encoded:opt.隐藏常显像素+";"+encoded;
        opt.隐藏常显模式="主界面像素";hiddenPointsKey=null;Repaint();
    }
    void SetHiddenImageArea(Point from,Point to)
    {
        if(ClientSize.Width<=0||ClientSize.Height<=0)return;
        int x1=Math.Max(0,Math.Min(ClientSize.Width-1,from.X)),x2=Math.Max(0,Math.Min(ClientSize.Width-1,to.X));
        int y1=Math.Max(0,Math.Min(ClientSize.Height-1,from.Y)),y2=Math.Max(0,Math.Min(ClientSize.Height-1,to.Y));
        int left=Math.Min(x1,x2),top=Math.Min(y1,y2),right=Math.Max(x1,x2),bottom=Math.Max(y1,y2);
        double x=left/(double)ClientSize.Width,y=top/(double)ClientSize.Height,w=Math.Max(1,right-left+1)/(double)ClientSize.Width,h=Math.Max(1,bottom-top+1)/(double)ClientSize.Height;
        var culture=System.Globalization.CultureInfo.InvariantCulture;
        opt.隐藏常显图片区域=String.Join(",",new[]{x.ToString("0.######",culture),y.ToString("0.######",culture),w.ToString("0.######",culture),h.ToString("0.######",culture)});
        opt.隐藏常显模式="自定义图片";Repaint();
    }

    void ResizePanel(int dx, int dy)
    {
        bool left = (edges & Edges.Left) != 0, top = (edges & Edges.Top) != 0;
        Point target = Location;
        int targetWidth = Width;
        if ((edges & (Edges.Left | Edges.Right)) != 0)
        {
            int extras = marginLeft + marginRight + padLeft + padRight;
            int width = initialBounds.Width - extras + (left ? -dx : dx);
            int min = MinimumLogicalWidth;
            int max = Math.Max(1600, (int)(Screen.FromControl(this).Bounds.Width / 1.2));
            if (opt.翻页方式 != TurnMode.像素位移)
            {
                var area = Screen.FromRectangle(initialBounds).WorkingArea;
                int room = left ? initialBounds.Right - area.Left : area.Right - initialBounds.Left;
                int outer=left?marginLeft:marginRight;
                max = Math.Min(max, (int)((room - outer - padLeft - padRight) / 1.2));
            }
            opt.宽度 = Clamp((int)Math.Round(width / 1.2), min, max);
            targetWidth = (int)Math.Round(opt.宽度 * 1.2) + extras;
            if (left) target.X = initialBounds.Right - targetWidth;
        }
        if ((edges & (Edges.Top | Edges.Bottom)) != 0)
        {
            // Resize the viewport from the original bounds, keeping line metrics fixed.
            int original = initialBounds.Height - marginTop - marginBottom - padTop - padBottom;
            int bands = HeaderBand + FooterBand;
            int minimum = MinimumReadingHeight;
            int limit = (int)Math.Min(AvailableTextHeight,Math.Min(Int32.MaxValue,(long)bands+50L*Step));
            if (opt.翻页方式 != TurnMode.像素位移)
            {
                Rectangle area = Screen.FromRectangle(initialBounds).WorkingArea;
                int room = top ? initialBounds.Bottom - area.Top : area.Bottom - initialBounds.Top;
                limit = Math.Min(limit, room - marginTop - marginBottom - padTop - padBottom);
            }
            int height = Clamp(original + (top ? -dy : dy), minimum, limit);
            // Snap to a whole row while dragging, including at the work-area limit.
            if (opt.翻页方式 != TurnMode.像素位移)
            {
                int maxRows = Math.Max(1,(limit-bands)/Step);
                int rows = Clamp((height - bands + Step / 2) / Step,1,maxRows);
                height = bands + rows * Step;
            }
            int bodyHeight = Math.Max(1,height - bands);
            int fullRows = Math.Max(1,bodyHeight / Step);
            opt.多行模式 = fullRows > 1;
            opt.显示行数 = opt.多行模式 ? fullRows : initialRows;
            opt.末行可见像素 = bodyHeight % Step;
            opt.阅读高度 = height;
            if (top) target.Y = initialBounds.Bottom - TextHeight - padTop - padBottom - marginTop - marginBottom;
        }
        if ((edges & (Edges.Left | Edges.Right)) != 0 || opt.多行模式 != initialMulti) history.Clear();
        LayoutWindow(target, targetWidth, LayoutPage);
    }
    int MinimumReadingHeight { get { return (int)Math.Min(Int32.MaxValue,(long)Step + HeaderBand + FooterBand); } }
    int MinimumContentWidth { get { return Math.Max(1,(int)Math.Ceiling(LineWidth("中")+10)); } }
    int MinimumLogicalWidth { get { return Math.Max(1,(int)Math.Ceiling(MinimumContentWidth / 1.2)); } }

    void EndDrag()
    {
        if (!dragging) return;
        if(draggingWipe){dragging=false;draggingWipe=false;if(Capture)Capture=false;Cursor=Cursors.Default;FinishWipeDrag();return;}
        dragging = false;
        if (Capture) Capture = false;
        if (edges != Edges.None)
        {
            if (opt.翻页方式 != TurnMode.像素位移)
            {
                var area = Screen.FromControl(this).WorkingArea;
                Left = Clamp(Left,area.Left-marginLeft,area.Right-Width+marginRight);
                Top = Clamp(Top,area.Top-marginTop,area.Bottom-Height+marginBottom);
            }
            StoreOptions(); Save();
        }
        edges = Edges.None;
        Cursor = Cursors.Default;
        if (!Bounds.Contains(Control.MousePosition)) HideOnLeave();
    }
}
