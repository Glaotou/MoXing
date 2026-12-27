Set-Location $PSScriptRoot
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms,System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

public sealed class LayerProbe : NativeWindow {
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    struct RECT { public int l,t,r,b; }
    public Rectangle Actual {
        get {
            RECT r;
            if (!GetWindowRect(Handle,out r)) throw new InvalidOperationException();
            return Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
        }
    }
    public int LayerDrops, IntermediateBounds, Samples, DarkMargin, DarkPadding;
    Rectangle before, initial;
    public void BeginChange() { initial=before=Actual; }
    protected override void WndProc(ref Message m) {
        if (m.Msg==0x7D && m.WParam.ToInt32()==-20 &&
            (Marshal.ReadInt32(m.LParam) & 0x80000)!=0 &&
            (Marshal.ReadInt32(m.LParam,4) & 0x80000)==0) LayerDrops++;
        if (m.Msg==0x47 && before!=Rectangle.Empty && Actual!=before) {
            IntermediateBounds++;
            before=Actual;
        }
        base.WndProc(ref m);
    }
    public void EndChange(Rectangle expected) {
        if (Actual!=expected) throw new Exception("Native bounds "+Actual+" != "+expected);
        if (initial!=expected && before==expected) IntermediateBounds--;
        before=Rectangle.Empty;
    }
    volatile bool running;
    Thread thread;
    public void StartSampling(int x,int y,int paddingY) {
        DwmFlush();
        running=true;
        thread=new Thread(delegate() {
            IntPtr dc=GetDC(IntPtr.Zero);
            try {
                while (running) {
                    uint margin=GetPixel(dc,x,y),padding=GetPixel(dc,x,paddingY);
                    if (margin!=0xffffffff && padding!=0xffffffff) {
                        Samples++;
                        if ((margin & 0xc0c0c0)==0) DarkMargin++;
                        if ((padding & 0xc0c0c0)==0) DarkPadding++;
                    }
                    Thread.Sleep(1);
                }
            } finally { ReleaseDC(IntPtr.Zero,dc); }
        });
        thread.Start();
    }
    public void StopSampling() { running=false; if(thread!=null) thread.Join(); }
}
'@
$state=Join-Path $env:TEMP ('MoXingLayer-'+[guid]::NewGuid().ToString('N')+'.xml')
'<state option四周留白="24" option上边距="20" option左边距="18" option启动边线="False" option显示托盘图标="False"/>' | Set-Content -LiteralPath $state -Encoding UTF8
$type=[Reflection.Assembly]::LoadFrom((Resolve-Path 'build\app\MoXing.App.exe')).GetType('Strip')
$back=[Windows.Forms.Form]::new()
$form=[Activator]::CreateInstance($type,@("$state"))
$probe=[LayerProbe]::new()
function Invoke-Reader([string]$name,[object[]]$arguments=@()) {
    $type.GetMethod($name,36).Invoke($form,$arguments)
}
try {
    $back.FormBorderStyle='None'
    $back.StartPosition='Manual'
    $back.Bounds=[Drawing.Rectangle]::new(40,40,860,400)
    $back.BackColor=[Drawing.Color]::White
    $back.TopMost=$true
    $back.Show()
    $form.StartPosition='Manual'
    $form.Location=[Drawing.Point]::new(120,120)
    $form.Show()
    [Windows.Forms.Application]::DoEvents()
    $probe.AssignHandle($form.Handle)
    $opt=$type.GetField('opt',36).GetValue($form)
    $anchor=[Drawing.Point]::new(($form.Left+42),($form.Top+44))
    # 两个采样点分别位于透明外圈和正文上边距内。独立线程检测两次提交之间的黑帧。
    $probe.StartSampling(($form.Left+100),($form.Top+8),($anchor.Y-8))
    foreach($i in 1..120) {
        $opt.字矩=($i%6)*0.5
        $opt.段矩=$i%9
        $opt.不透明度=($i%11)*10
        if($i -le 60) {
            $opt.四周留白=24+$i%9
            $opt.左边距=18+$i%4
            $opt.上边距=20+$i%5
            $opt.宽度=400+($i%10)*10
        }
        $probe.BeginChange()
        Invoke-Reader Apply
        $probe.EndChange($form.Bounds)
        if($form.Left+$opt.四周留白+$opt.左边距 -ne $anchor.X -or $form.Top+$opt.四周留白+$opt.上边距 -ne $anchor.Y -or
           $form.Width -ne $opt.宽度*1.2+2*$opt.四周留白+$opt.左边距) {throw '正文锚点或宽度错误'}
        [Windows.Forms.Application]::DoEvents()
    }
    $probe.StopSampling()
    Write-Host "预览 120 次，分层中断 $($probe.LayerDrops) 次，中间尺寸或位置 $($probe.IntermediateBounds) 次，外圈与上边距各采样 $($probe.Samples) 次，分别闪黑 $($probe.DarkMargin)、$($probe.DarkPadding) 次"
    $start=$form.Bounds
    $type.GetField('initialBounds',36).SetValue($form,$start)
    $edge=$type.GetField('edges',36)
    $edge.SetValue($form,[Enum]::Parse($edge.FieldType,'Left, Top'))
    $previous=$probe.IntermediateBounds
    foreach($i in 1..12) {
        $probe.BeginChange()
        Invoke-Reader ResizePanel @( (-5*$i), (-6*$i) )
        $probe.EndChange($form.Bounds)
        if($form.Right -ne $start.Right -or $form.Bottom -ne $start.Bottom){throw '拖动左上角时对边漂移'}
    }
    Write-Host "拖动 12 次，中间尺寸或位置 $($probe.IntermediateBounds-$previous) 次"
    if($probe.LayerDrops -or $probe.IntermediateBounds -or !$probe.Samples -or $probe.DarkMargin -or $probe.DarkPadding){throw '分层窗口更新不连续'}
    $opt.防截屏=$true
    Invoke-Reader Apply
    if(!(Invoke-Reader CaptureProtectionActive)){throw '防截屏未开启'}
    $drops=$probe.LayerDrops
    $opt.字矩=1
    Invoke-Reader Apply
    if($probe.LayerDrops -ne $drops -or !(Invoke-Reader CaptureProtectionActive)){throw '预览中防截屏被重置'}
    $opt.防截屏=$false
    Invoke-Reader Apply
    if(Invoke-Reader CaptureProtectionActive){throw '防截屏未关闭'}
    Write-Host 'PASS 分层窗口连续提交、透明留白与防截屏切换'
} finally {
    $probe.StopSampling()
    $probe.ReleaseHandle()
    $form.Dispose()
    $back.Dispose()
    Remove-Item -LiteralPath $state -Force
}
