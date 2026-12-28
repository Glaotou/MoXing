Set-Location $PSScriptRoot
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms,System.Drawing -TypeDefinition @"
using System;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
public class ReaderWheelTest : Form {
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    public long wheel;
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x20A) { wheel = m.WParam.ToInt64(); return; }
        base.WndProc(ref m);
    }
}
"@
function Assert-Reader([bool]$ok,[string]$description) {
    if (!$ok) {throw $description}
    Write-Host "PASS $description"
}
function Invoke-Reader([string]$name, [object[]]$arguments=@()) {
    $type.GetMethod($name,36).Invoke($form,$arguments)
}
function Get-ReaderField([string]$name) {$type.GetField($name,36).GetValue($form)}
function Wait-Reader([int]$ms) {
    $watch=[Diagnostics.Stopwatch]::StartNew()
    do {
        [Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 5
    } while ($watch.ElapsedMilliseconds -lt $ms)
}
function Get-ReaderPixel([int]$x,[int]$y) {
    $bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $bytes=New-Object byte[] ($form.Width*$form.Height*4)
    $bitmap.CopyPixels($bytes,($form.Width*4),0)
    [Drawing.Color]::FromArgb([BitConverter]::ToInt32($bytes,($y*$form.Width+$x)*4))
}
function Get-ReaderDarkTextLeft([int]$top,[int]$bottom) {
    $bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $bytes=New-Object byte[] ($form.Width*$form.Height*4)
    $bitmap.CopyPixels($bytes,($form.Width*4),0)
    $left=[int](Get-ReaderField marginLeft)+(Get-ReaderField padLeft);$right=$left+[int]$type.GetProperty('ContentWidth',36).GetValue($form)
    for($x=$left;$x -lt $right;$x++){
        for($y=$top;$y -lt $bottom;$y++){
            $i=($y*$form.Width+$x)*4
            if($bytes[$i+3] -gt 100 -and $bytes[$i+2] -lt 90 -and $bytes[$i+1] -lt 90 -and $bytes[$i] -lt 90){return $x}
        }
    }
    return -1
}
function Send-ReaderMouse([string]$name, [int]$x, [int]$y) {
    $e=[Windows.Forms.MouseEventArgs]::new([Windows.Forms.MouseButtons]::Left,1,$x,$y,0)
    [Windows.Forms.Control].GetMethod('OnMouse'+$name,36).Invoke($form,@($e))
}
function Get-VisualTreeNodes([Windows.DependencyObject]$root) {
    $queue=[Collections.Generic.Queue[Windows.DependencyObject]]::new()
    $queue.Enqueue($root)
    while($queue.Count -gt 0){
        $node=$queue.Dequeue();$node
        $count=[Windows.Media.VisualTreeHelper]::GetChildrenCount($node)
        for($i=0;$i -lt $count;$i++){$queue.Enqueue([Windows.Media.VisualTreeHelper]::GetChild($node,$i))}
    }
}
function Test-IsDescendant($node,$ancestor) {
    while($node){
        if([Object]::ReferenceEquals($node,$ancestor)){return $true}
        $node=$node.Parent
    }
    return $false
}
$folder=Join-Path $env:TEMP ('MoXingInput-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder | Out-Null
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path 'build\app\MoXing.App.exe'))
$type=$assembly.GetType('Strip')
$other=New-Object ReaderWheelTest
$other.FormBorderStyle='None'
$other.StartPosition='Manual'
$other.Bounds=[Drawing.Rectangle]::new(50,50,840,320)
$other.TopMost=$true
$other.Show()
$state="$folder\state.xml"
'<state option超时分钟="4"/>' | Set-Content -LiteralPath $state -Encoding UTF8
$form=[Activator]::CreateInstance($type,@("$state"))
try {
    $opt=Get-ReaderField opt
    Assert-Reader ($opt.背景色.R -eq 244 -and $opt.背景色.G -eq 248 -and $opt.背景色.B -eq 253 -and $opt.文字色.R -eq 0 -and $opt.文字色.G -eq 0 -and $opt.文字色.B -eq 0) '默认正文背景为 F4F8FD 文字色为 000000'
    Assert-Reader ($opt.翻页方式 -eq '整页' -and $opt.自动翻页方式 -eq '擦除' -and $opt.自动每次翻行数 -eq 1 -and $opt.自动滚动距离 -eq 1) '手动与自动翻页默认参数相互独立'
    Assert-Reader (!$opt.显示进度条 -and $opt.进度条高度 -eq 4 -and $opt.进度条颜色.ToArgb() -eq [Drawing.Color]::FromArgb(91,155,255).ToArgb() -and $opt.进度条不透明度 -eq 100 -and !$opt.防截屏 -and $opt.显示托盘图标) '进度条防截屏与托盘图标默认状态正确'
    Assert-Reader ($opt.自动隐藏 -eq 4 -and $opt.隐藏单位 -eq '分' -and $opt.自动关闭 -eq 0) '旧超时分钟自动迁移，关闭默认禁用'
    $form.StartPosition='Manual'
    $form.Location=[Drawing.Point]::new(90,90)
    $form.Show()
    Wait-Reader 45
    $backgroundArgs=New-Object 'object[]' 1
    $eraseMessage=New-Object Windows.Forms.Message
    $eraseMessage.HWnd=$form.Handle;$eraseMessage.Msg=0x14;$eraseMessage.WParam=[IntPtr]::Zero;$eraseMessage.LParam=[IntPtr]::Zero
    $backgroundArgs[0]=$eraseMessage
    $type.GetMethod('WndProc',36).Invoke($form,$backgroundArgs)
    Assert-Reader ($backgroundArgs[0].Result -eq [IntPtr]1 -and $type.GetMethod('OnPaintBackground',36).DeclaringType -eq $type) '分层阅读窗口禁止原生擦除背景以防重排时黑闪'
    $logExport="$folder\exported.log"
    $assembly.GetType('AppLog').GetMethod('Export').Invoke($null,@($logExport)) | Out-Null
    $logText=Get-Content -LiteralPath $logExport -Raw -Encoding UTF8
    Assert-Reader ($logText -match '^墨行日志' -and $logText -match '程序版本：' -and $logText -match '操作系统：') '日志可导出并包含运行环境信息'
    $uiType=$assembly.GetType('ReaderStyle.Ui')
    Assert-Reader $opt.跟随系统主题 '系统主题跟随选项默认开启'
    Invoke-Reader SyncSystemTheme @($true)
    $nightPanel=$uiType.GetField('PanelBg',24).GetValue($null).Color.ToString()
    $nightCard=$uiType.GetField('CardBg',24).GetValue($null).Color.ToString()
    Assert-Reader (!$opt.日间模式 -and $nightPanel -eq '#FF0F172A' -and $nightCard -eq '#FF18243A' -and $opt.界面背景色.ToArgb() -eq [Drawing.ColorTranslator]::FromHtml('#0F172A').ToArgb() -and $opt.卡片背景色.ToArgb() -eq [Drawing.ColorTranslator]::FromHtml('#18243A').ToArgb()) '系统夜间模式自动使用深海蓝'
    Invoke-Reader SyncSystemTheme @($false)
    $dayPanel=$uiType.GetField('PanelBg',24).GetValue($null).Color.ToString()
    $dayCard=$uiType.GetField('CardBg',24).GetValue($null).Color.ToString()
    Assert-Reader ($opt.日间模式 -and $dayPanel -eq '#FFF4F8FD' -and $dayCard -eq '#FFFFFFFF' -and $opt.界面背景色.ToArgb() -eq [Drawing.ColorTranslator]::FromHtml('#F4F8FD').ToArgb()) '系统日间模式默认使用晨雾蓝'
    Invoke-Reader SyncSystemTheme @($null)
    $png="$folder\icon.png"
    $jpg="$folder\icon.jpg"
    $image=[Drawing.Bitmap]::new(24,24)
    try{
        $graphics=[Drawing.Graphics]::FromImage($image)
        try{$graphics.Clear([Drawing.Color]::FromArgb(29,78,216))}finally{$graphics.Dispose()}
        $image.Save($png,[Drawing.Imaging.ImageFormat]::Png)
        $image.Save($jpg,[Drawing.Imaging.ImageFormat]::Jpeg)
    }finally{$image.Dispose()}
    $iconLoader=$type.GetMethod('LoadConfiguredIcon',40)
    $pngIcon=$iconLoader.Invoke($null,@($png))
    $jpgIcon=$iconLoader.Invoke($null,@($jpg))
    try{Assert-Reader ($pngIcon.Width -gt 0 -and $jpgIcon.Width -gt 0) '托盘图标支持 PNG 和 JPG'}finally{$pngIcon.Dispose();$jpgIcon.Dispose()}
    $altA=[Windows.Forms.Keys]([int][Windows.Forms.Keys]::A -bor [int][Windows.Forms.Keys]::Alt)
    $altD=[Windows.Forms.Keys]([int][Windows.Forms.Keys]::D -bor [int][Windows.Forms.Keys]::Alt)
    Assert-Reader ($opt.老板键 -eq 'Alt+S' -and $opt.上一步 -eq [Windows.Forms.Keys]::A -and $opt.下一步 -eq [Windows.Forms.Keys]::D -and $opt.上一章 -eq $altA -and $opt.下一章 -eq $altD -and $opt.快捷命令 -eq '' -and $opt.自动播放 -eq '' -and $opt.有声阅读 -eq '' -and $opt.下一页 -eq '' -and $opt.关键词 -eq '') '旧版其他快捷键迁移为空，阅读键与隐藏键保留'
    $setShortcut=$type.GetMethod('SetCommandShortcut',36)
    $shortcutText=$type.GetMethod('ShortcutText',36)
    $shortcutConflict=$type.GetMethod('ShortcutConflict',36)
    $ctrlO=[Windows.Forms.Keys]([int][Windows.Forms.Keys]::O -bor [int][Windows.Forms.Keys]::Control)
    $setShortcut.Invoke($form,@($opt,'file-open',$ctrlO))
    Assert-Reader ($shortcutText.Invoke($form,@($opt,'file-open')) -eq 'Ctrl+O' -and $opt.快捷命令 -match 'file-open=Ctrl\+O') '任意命令按钮可保存自定义快捷键'
    Assert-Reader ($shortcutConflict.Invoke($form,@($opt,'chapters',$ctrlO)) -eq '打开文件' -and $shortcutConflict.Invoke($form,@($opt,'chapters',[Windows.Forms.Keys]::A)) -eq '上一步') '重复快捷键和阅读键冲突可检测'
    $toggleKey=[Windows.Forms.Keys]([int][Windows.Forms.Keys]::F11 -bor [int][Windows.Forms.Keys]::Control -bor [int][Windows.Forms.Keys]::Alt)
    $setShortcut.Invoke($form,@($opt,'toggle-lines',$toggleKey))
    Invoke-Reader ApplyPreferences @($true)
    $saved=[xml](Get-Content -LiteralPath $state -Raw)
    Assert-Reader ($saved.state.GetAttribute('option快捷命令') -match 'toggle-lines=Ctrl\+Alt\+F11') '自定义快捷键随设置持久化'
    $registered=(Get-ReaderField hotkeyCommands).GetEnumerator() | Where-Object {$_.Value -eq 'toggle-lines'} | Select-Object -First 1
    Assert-Reader ($null -ne $registered) '带修饰键的命令注册为全局快捷键'
    $beforeLines=$opt.多行模式
    [ReaderWheelTest]::SendMessage($form.Handle,0x312,[IntPtr]$registered.Key,[IntPtr]0) | Out-Null
    Wait-Reader 30
    Assert-Reader ($opt.多行模式 -ne $beforeLines) '全局快捷键触发对应按钮命令'
    Invoke-Reader PerformCommand @('toggle-lines')
    $setShortcut.Invoke($form,@($opt,'file-open',[Windows.Forms.Keys]::None))
    $setShortcut.Invoke($form,@($opt,'toggle-lines',[Windows.Forms.Keys]::None))
    Invoke-Reader ApplyPreferences @($true)
    $unexpected=@((Get-ReaderField hotkeyCommands).Values | Where-Object {$_ -notin @('read-prev-chapter','read-next-chapter')})
    Assert-Reader ($opt.快捷命令 -eq '' -and $unexpected.Count -eq 0) '清除快捷键后释放全局注册'
    $m=Get-ReaderField marginTop
    $cue=Get-ReaderField cue
    $cueSignature=""
    for($x=$m+8;$x -lt $m+208;$x+=4){$pixel=Get-ReaderPixel $x $m;if($pixel.R -gt 200 -and $pixel.G -lt 80 -and $pixel.B -lt 80){$cueSignature+='R'}elseif($pixel.B -gt 200 -and $pixel.R -lt 80 -and $pixel.G -lt 80){$cueSignature+='B'}else{$cueSignature+='.'}}
    Assert-Reader ($cue.Enabled -and $opt.边线时长 -eq 3000 -and $opt.边线高度 -eq 7 -and $opt.循环间隔 -eq 200 -and $opt.边线颜色一.ToArgb() -eq [Drawing.Color]::Red.ToArgb() -and $opt.边线颜色二.ToArgb() -eq [Drawing.Color]::Blue.ToArgb() -and $cueSignature.Contains('R') -and $cueSignature.Contains('B')) '默认启动边线为红蓝相间七像素边框，循环间隔 200 毫秒'
    $cueMoved=$false
    for($wait=0;$wait -lt 30;$wait++){
        Wait-Reader 20;$nextSignature=""
        for($x=$m+8;$x -lt $m+208;$x+=4){$pixel=Get-ReaderPixel $x $m;if($pixel.R -gt 200 -and $pixel.G -lt 80 -and $pixel.B -lt 80){$nextSignature+='R'}elseif($pixel.B -gt 200 -and $pixel.R -lt 80 -and $pixel.G -lt 80){$nextSignature+='B'}else{$nextSignature+='.'}}
        if($nextSignature -ne $cueSignature){$cueMoved=$true;break}
    }
    Assert-Reader $cueMoved '启动边线按循环间隔沿边框移动'
    $inside=[Drawing.Point]::new(190,125)
    $outside=[Drawing.Point]::new(192,95)
    [ReaderWheelTest]::SendMessage($form.Handle,0x312,[IntPtr]1,[IntPtr]0) | Out-Null
    Wait-Reader 30
    Assert-Reader (!$form.Visible -and !$cue.Enabled -and [ReaderWheelTest]::WindowFromPoint($inside) -eq $other.Handle -and [ReaderWheelTest]::WindowFromPoint($outside) -eq $other.Handle) '隐藏快捷键打断边线，正文和留白命中下层窗口'
    Invoke-Reader Toggle
    Wait-Reader 40
    Assert-Reader (!$cue.Enabled -and [ReaderWheelTest]::WindowFromPoint($inside) -eq $form.Handle) '恢复后边线不再播放'
    $opt.边线时长=125
    Invoke-Reader StartCue
    Wait-Reader 200
    Assert-Reader (!$cue.Enabled) '自定义启动时长生效'
    $opt.边线时长=600;$opt.循环间隔=100;$opt.边线颜色一=[Drawing.Color]::Lime;$opt.边线颜色二=[Drawing.Color]::Gold
    Invoke-Reader StartCue
    Wait-Reader 45
    $greenSeen=$false;$goldSeen=$false
    for($x=$m+8;$x -lt $m+208;$x+=4){$pixel=Get-ReaderPixel $x $m;if($pixel.G -gt 200 -and $pixel.R -lt 80 -and $pixel.B -lt 80){$greenSeen=$true};if($pixel.R -gt 200 -and $pixel.G -gt 150 -and $pixel.B -lt 80){$goldSeen=$true}}
    Assert-Reader ($greenSeen -and $goldSeen -and $opt.循环间隔 -eq 100) '启动边线两种颜色与循环间隔可调整'
    $cue.Stop();$opt.边线时长=3000;$opt.循环间隔=200
    $opt.启动边线=$false
    Invoke-Reader StartCue
    Assert-Reader (!$cue.Enabled) '关闭启动边线'
    Invoke-Reader SetBook @('trial',((1..60) -join [char]10))
    $coords=[IntPtr](($inside.Y -shl 16) + $inside.X)
    $opacityBefore=$opt.不透明度;$other.wheel=0
    [ReaderWheelTest]::SendMessage($form.Handle,0x20A,[IntPtr](-120*65536+8),$coords) | Out-Null
    Wait-Reader 30
    Assert-Reader ($opt.不透明度 -eq [Math]::Max(0,$opacityBefore-5) -and $other.wheel -eq 0 -and (Get-ReaderField pos) -eq 0) 'Ctrl+滚轮在主页面降低背景不透明度且不翻页'
    [ReaderWheelTest]::SendMessage($form.Handle,0x20A,[IntPtr](120*65536+8),$coords) | Out-Null
    Wait-Reader 30
    Assert-Reader ($opt.不透明度 -eq $opacityBefore) 'Ctrl+滚轮向上恢复背景不透明度'
    $other.wheel=0;$ctrlOutside=[Drawing.Point]::new(200,360);$outsideCoords=[IntPtr](($ctrlOutside.Y -shl 16)+$ctrlOutside.X)
    [ReaderWheelTest]::SendMessage($form.Handle,0x20A,[IntPtr](-120*65536+8),$outsideCoords) | Out-Null
    Wait-Reader 60
    Assert-Reader ($other.wheel -eq (-120*65536+8) -and $opt.不透明度 -eq $opacityBefore -and (Get-ReaderField pos) -eq 0) 'Ctrl+滚轮离开主页面后传给下层窗口'
    [ReaderWheelTest]::SendMessage($form.Handle,0x20A,[IntPtr](-120*65536),$coords) | Out-Null
    Assert-Reader ((Get-ReaderField pos) -eq 2) '普通滚轮仍正常翻页'
    $beforeOff=(Get-ReaderField pos);$other.wheel=0
    $opt.滚轮控制='关闭'
    [ReaderWheelTest]::SendMessage($form.Handle,0x20A,[IntPtr](-120*65536),$coords) | Out-Null
    Wait-Reader 40
    Assert-Reader ((Get-ReaderField pos) -eq $beforeOff -and $other.wheel -eq -120*65536) '滚轮控制关闭时不翻页并传给下层窗口'
    $opt.滚轮控制='全屏'
    Invoke-Reader UpdateWheelHook
    Wait-Reader 80
    $hook=Get-ReaderField wheelHook
    Invoke-Reader Jump @(0)
    [ReaderWheelTest]::SendMessage($form.Handle,0x20A,[IntPtr](-120*65536),$coords) | Out-Null
    Assert-Reader ((Get-ReaderField wheelHookReady) -and $hook.Installed -and (Get-ReaderField pos) -eq 2) '全屏滚轮模式在独立线程安装钩子并处理当前窗口滚轮'
    $tryWheel=$type.GetMethod('TryWheelTurn',36)
    Invoke-Reader Jump @(0)
    $handled=$hook.Wheel.Invoke(0,0,-120)
    Wait-Reader 60
    Assert-Reader ($handled -and (Get-ReaderField pos) -eq 2) '全屏钩子拦截窗口外滚轮并异步控制阅读'
    $opt.滚轮间隔=500
    Invoke-Reader Jump @(0);(Get-ReaderField wheelClock).Reset()
    Assert-Reader ($tryWheel.Invoke($form,@([int]-120,$true)) -and !$tryWheel.Invoke($form,@([int]-120,$true)) -and (Get-ReaderField pos) -eq 2) '规定时间内多次滚轮只生效一次'
    Wait-Reader 530
    Assert-Reader ($tryWheel.Invoke($form,@([int]-120,$true)) -and (Get-ReaderField pos) -eq 4) '超过滚轮间隔后恢复生效'
    $opt.滚轮间隔=0;$opt.滚轮控制='当前窗口'
    Invoke-Reader UpdateWheelHook
    Invoke-Reader Jump @(0);(Get-ReaderField wheelClock).Reset()
    Invoke-Reader HideReader
    Wait-Reader 50
    $hiddenWheel=$tryWheel.Invoke($form,@([int]-120,$false))
    Invoke-Reader PerformCommand @('read-next')
    Assert-Reader (!$form.Visible -and !(Get-ReaderField wheelHookReady) -and !$hiddenWheel -and (Get-ReaderField pos) -eq 0) '隐藏后滚轮控制与按键翻页均失效'
    Invoke-Reader PerformCommand @('window-hide')
    Wait-Reader 40
    Assert-Reader $form.Visible '隐藏/显示命令仍可恢复窗口'
    $opt.鼠标移出隐藏正文=$true
    $opt.鼠标移入按键='Ctrl'
    Invoke-Reader HideOnLeave
    Wait-Reader 40
    Assert-Reader ([ReaderWheelTest]::WindowFromPoint($inside) -eq $other.Handle -and [ReaderWheelTest]::WindowFromPoint($outside) -eq $other.Handle) '移出隐藏同样穿透'
    Invoke-Reader RevealMouse @([Windows.Forms.Keys]::ControlKey)
    $opt.鼠标移出隐藏正文=$false
    $opt.多行模式=$true
    $opt.显示行数=3
    $opt.翻页方式='按行'
    $opt.每次翻行数=2
    Invoke-Reader Jump @(0)
    Invoke-Reader MoveRight
    Assert-Reader ((Get-ReaderField pos) -eq 4) '按行可指定 2 行'
    Invoke-Reader MoveUp
    $opt.翻页方式='整页'
    Invoke-Reader MoveDown
    Assert-Reader ((Get-ReaderField pos) -eq 6) '整页按实际显示 3 行'
    Invoke-Reader MoveLeft
    $opt.翻页方式='像素位移'
    $opt.每次位移=13
    Invoke-Reader MoveDown
    Assert-Reader ((Get-ReaderField pos) -eq 0 -and (Get-ReaderField pixelOffset) -eq 13 -and (Get-ReaderField rows).Count -eq 4) '像素翻页补绘下一行'
    1..3 | ForEach-Object {Invoke-Reader MoveDown}
    Assert-Reader ((Get-ReaderField pos) -eq 2 -and (Get-ReaderField pixelOffset) -eq 12) '像素位移正确跨行'
    Invoke-Reader Save
    Invoke-Reader SetBook @('trial',((1..60) -join [char]10))
    Assert-Reader ((Get-ReaderField pixelOffset) -eq 12) '保存并还原行内位移'
    1..4 | ForEach-Object {Invoke-Reader MoveUp}
    Assert-Reader ((Get-ReaderField pos) -eq 0 -and (Get-ReaderField pixelOffset) -eq 0) '反向像素位移回到原位置'
    $opt.多行模式=$false;$opt.阅读高度=0;$opt.翻页方式='像素位移';$opt.每次位移=13
    Invoke-Reader Apply
    Invoke-Reader SetBook @('horizontal-scroll',((1..8|ForEach-Object{'ABCDEFGHIJ'}) -join [char]10))
    Invoke-Reader Jump @(0)
    $scrollBodyTop=$m+(Get-ReaderField padTop)+[int]$type.GetProperty('HeaderBand',36).GetValue($form)
    $textLeftBefore=Get-ReaderDarkTextLeft $scrollBodyTop ($scrollBodyTop+[int]$type.GetProperty('Step',36).GetValue($form))
    Invoke-Reader MoveDown
    $textLeftAfter=Get-ReaderDarkTextLeft $scrollBodyTop ($scrollBodyTop+[int]$type.GetProperty('Step',36).GetValue($form))
    Assert-Reader ($type.GetProperty('IsHorizontalScroll',36).GetValue($form) -and (Get-ReaderField pixelOffset) -eq 13 -and (Get-ReaderField rows).Count -eq 2 -and $textLeftBefore -gt 0 -and $textLeftAfter -lt $textLeftBefore) '单行滚动时文字从右向左移动并显示下一行'
    Invoke-Reader MoveUp
    Assert-Reader ((Get-ReaderField pixelOffset) -eq 0) '单行滚动可反向回到原位置'
    $opt.多行模式=$false;$opt.阅读高度=0;$opt.翻页方式='整页';$opt.自动翻页方式='擦除';$opt.每行毫秒=5000
    Invoke-Reader Apply
    Invoke-Reader SetBook @('autopage',((1..60) -join [char]10))
    Invoke-Reader Jump @(0)
    Invoke-Reader Play
    Assert-Reader ((Get-ReaderField timer).Enabled -and $opt.翻页方式 -eq '整页' -and $opt.自动翻页方式 -eq '擦除' -and $null -ne (Get-ReaderField wipeOldPage)) '自动翻页默认使用独立擦除参数且不改变手动方式'
    Invoke-Reader Stop
    Assert-Reader (!(Get-ReaderField timer).Enabled -and $opt.翻页方式 -eq '整页' -and $opt.自动翻页方式 -eq '擦除' -and $null -eq (Get-ReaderField wipeOldPage)) '关闭自动翻页保持手动与自动方式'
    $opt.翻页方式='像素位移';$opt.每次位移=13;$opt.自动翻页方式='按行';$opt.自动每次翻行数=2
    Invoke-Reader Apply
    Invoke-Reader SetBook @('auto-isolated-lines',((1..60) -join [char]10));Invoke-Reader Jump @(0);Invoke-Reader Play
    Invoke-Reader Stop
    Assert-Reader ((Get-ReaderField pos) -eq 4 -and $opt.翻页方式 -eq '像素位移' -and $opt.每次位移 -eq 13 -and $opt.自动翻页方式 -eq '按行' -and $opt.自动每次翻行数 -eq 2) '自动与手动每次翻动参数隔离保存'
    $opt.翻页方式='整页';$opt.自动翻页方式='像素位移';$opt.自动滚动距离=7
    Invoke-Reader Apply
    Invoke-Reader SetBook @('auto-isolated-scroll',((1..60) -join [char]10));Invoke-Reader Jump @(0);Invoke-Reader Play
    $autoScrollOffset=(Get-ReaderField pixelOffset)
    Invoke-Reader Stop
    Assert-Reader ($autoScrollOffset -eq 7 -and $opt.翻页方式 -eq '整页' -and $opt.自动翻页方式 -eq '像素位移' -and $opt.自动滚动距离 -eq 7) '自动与手动滚动距离隔离保存'
    $opt.多行模式=$false;$opt.阅读高度=0;$opt.翻页方式='擦除';Invoke-Reader Apply
    Invoke-Reader SetBook @('horizontal-wipe',((1..60) -join [char]10));Invoke-Reader Jump @(0);Invoke-Reader MoveRight
    $bodyTop=$m+(Get-ReaderField padTop)+[int]$type.GetProperty('HeaderBand',36).GetValue($form)
    $wipeLeft=$m+(Get-ReaderField padLeft);$wipeRight=$wipeLeft+[int]$type.GetProperty('ContentWidth',36).GetValue($form)
    Invoke-Reader DragWipeLine @([Drawing.Point]::new([int](($wipeLeft+$wipeRight)/2),$bodyTop+5))
    $horizontalProgress=[double]$type.GetMethod('WipeProgress',36).Invoke($form,@())
    $isHorizontal=[bool]$type.GetProperty('WipeHorizontal',36).GetValue($form)
    Assert-Reader ($isHorizontal -and $horizontalProgress -gt 0.45 -and $horizontalProgress -lt 0.55 -and $type.GetMethod('WipeLineHit',36).Invoke($form,@([Drawing.Point]::new([int](($wipeLeft+$wipeRight)/2),$bodyTop+5)))) '单行擦除线从左向右移动'
    Invoke-Reader Stop
    $opt.多行模式=$true;$opt.显示行数=3;$opt.阅读高度=0;$opt.翻页方式='像素位移';Invoke-Reader Apply
    Invoke-Reader Jump @(30)
    $opt.显示进度条=$true;$opt.进度条高度=8;$opt.进度条颜色=[Drawing.Color]::Red;$opt.进度条不透明度=100
    Invoke-Reader Apply
    $progressX=$m+(Get-ReaderField padLeft)+12;$progressY=$form.Height-$m-4-2
    $progressPixel=Get-ReaderPixel $progressX $progressY
    Assert-Reader ($progressPixel.R -eq 255 -and $progressPixel.G -eq 0 -and $progressPixel.B -eq 0) '底部进度条按阅读位置绘制并可设置高度颜色'
    $opt.进度条不透明度=0;Invoke-Reader Apply
    $hiddenProgressPixel=Get-ReaderPixel $progressX $progressY
    Assert-Reader (!($hiddenProgressPixel.R -eq 255 -and $hiddenProgressPixel.G -eq 0 -and $hiddenProgressPixel.B -eq 0)) '底部进度条不透明度可调'
    $opt.显示进度条=$false;$opt.进度条高度=4;$opt.进度条颜色=[Drawing.Color]::FromArgb(91,155,255);$opt.进度条不透明度=100;Invoke-Reader Apply
    Invoke-Reader Jump @(0)
    $lineHeight=$opt.行高
    $spacing=$opt.行间距
    $right=$form.Right
    $bottom=$form.Bottom
    $width=$form.Width
    $height=$form.Height
    Send-ReaderMouse Down $m $m
    Send-ReaderMouse Move ($m-60) ($m-30)
    Send-ReaderMouse Up $m $m
    Assert-Reader ($form.Right -eq $right -and $form.Bottom -eq $bottom -and $form.Width -eq $width+60 -and $form.Height -eq $height+30) '拖左上角调整宽高，右下角保持原位'
    Assert-Reader ($opt.行高 -eq $lineHeight -and $opt.行间距 -eq $spacing -and (Get-ReaderField rows).Count -eq 4 -and $opt.末行可见像素 -eq 30) '增高 30 像素露出第四行，行高和行间距不变'
    $opt.翻页方式='整页'
    Invoke-Reader MoveDown
    Assert-Reader ((Get-ReaderField pos) -eq 6 -and (Get-ReaderField rows)[0] -eq '4') '下一页从先前未完整显示的第四行开始'
    Invoke-Reader MoveUp
    $top=$form.Top
    $y=$form.Height-$m-1
    Send-ReaderMouse Down 110 $y
    Send-ReaderMouse Move 110 ($y-110)
    Send-ReaderMouse Up 110 ($y-110)
    Assert-Reader (!$opt.多行模式 -and $form.Height -eq (40+2*$m) -and $form.Top -eq $top -and (Get-ReaderField rows).Count -eq 1) '下边框缩回单行，顶边固定'
    $minimumWidth=[int]$type.GetProperty('MinimumLogicalWidth',36).GetValue($form)
    $minimumContentWidth=[int]$type.GetProperty('MinimumContentWidth',36).GetValue($form)
    $rightX=$form.Width-$m-1
    Send-ReaderMouse Down $rightX 30
    Send-ReaderMouse Move 0 30
    Send-ReaderMouse Up 0 30
    $minimumOuterWidth=[int]($opt.宽度*1.2)+2*$m
    Assert-Reader ($opt.宽度 -eq $minimumWidth -and ([int]$type.GetProperty('ContentWidth',36).GetValue($form)) -ge $minimumContentWidth -and $form.Width -eq $minimumOuterWidth) '右边框缩到最窄仍保留一个正文宽度字符'
    $opt.宽度=525
    $opt.阅读高度=0
    Invoke-Reader Apply
    $opt.显示页眉=$true
    $opt.显示页脚=$true
    Invoke-Reader Apply
    $minimumHeight=[int]$type.GetProperty('MinimumReadingHeight',36).GetValue($form)
    $y=$form.Height-$m-1
    Send-ReaderMouse Down 110 $y
    Send-ReaderMouse Move 110 ($y-1000)
    Send-ReaderMouse Up 110 ($y-1000)
    Assert-Reader ($form.Height -eq ($minimumHeight+2*$m) -and ([int]$type.GetProperty('BodyTextHeight',36).GetValue($form)) -ge ([int]$type.GetProperty('Step',36).GetValue($form))) '开启页眉页脚时正文高度仍至少保留一行'
    $opt.显示页眉=$false
    $opt.显示页脚=$false
    $opt.阅读高度=0
    Invoke-Reader Apply
    foreach($mode in @('按行','整页')) {
        $opt.翻页方式=$mode
        $startHeight=$form.Height
        $startTop=$form.Top
        $y=$form.Height-$m-1
        Send-ReaderMouse Down 110 $y
        Send-ReaderMouse Move 110 ($y+75)
        Send-ReaderMouse Up 110 ($y+75)
        Assert-Reader ($form.Top -eq $startTop -and $form.Height -eq $startHeight+80 -and $opt.末行可见像素 -eq 0 -and (Get-ReaderField rows).Count -eq 3) "$mode 下拉后吸附整行"
        $beforeBottom=$form.Bottom
        Send-ReaderMouse Down 110 $m
        Send-ReaderMouse Move 110 ($m+73)
        Send-ReaderMouse Up 110 $m
        Assert-Reader ($form.Bottom -eq $beforeBottom -and $form.Height -eq $startHeight -and (Get-ReaderField rows).Count -eq 1) "$mode 上边框向下收缩后无半行"
    }
    $startTop=$form.Top
    $workArea=[Windows.Forms.Screen]::FromControl($form).WorkingArea
    $opt.翻页方式='整页'
    $opt.末行可见像素=17
    $form.Top=$workArea.Bottom-$m*2-109
    $y=$form.Height-$m-1
    Send-ReaderMouse Down 110 $y
    Send-ReaderMouse Move 110 ($y+220)
    Send-ReaderMouse Up 110 ($y+220)
    Assert-Reader ($form.Bottom -le $workArea.Bottom -and $form.Height -eq (80+2*$m) -and $opt.末行可见像素 -eq 0) '工作区边缘只容纳两整行，清除旧版余量'
    $form.Top=$startTop
    $opt.多行模式=$false
    $opt.阅读高度=0
    $opt.行高=52
    $opt.行间距=10
    $opt.上边距=7
    $opt.下边距=11
    $opt.翻页方式='像素位移'
    Invoke-Reader Apply
    Invoke-Reader MoveDown
    $top=$form.Top
    $y=$form.Height-$m-1
    Send-ReaderMouse Down 110 $y
    Send-ReaderMouse Move 110 ($y+114)
    Send-ReaderMouse Up 110 ($y+114)
    Assert-Reader ($form.Top -eq $top -and $form.Height -eq (166+2*$m+18) -and $opt.多行模式 -and $opt.显示行数 -eq 3 -and $opt.行高 -eq 52 -and $opt.行间距 -eq 10) '单行拉高为三整行，保留自定义行高、间距及上下边距'
    Assert-Reader ((Get-ReaderField pos) -eq 0 -and (Get-ReaderField pixelOffset) -eq 13 -and (Get-ReaderField rows).Count -eq 4) '拖动不改变行内阅读位置'
    $copy=[Activator]::CreateInstance($type,@("$state"))
    try {
        $saved=$type.GetField('opt',36).GetValue($copy)
        Assert-Reader ($saved.行高 -eq 52 -and $saved.行间距 -eq 10 -and $saved.显示行数 -eq 3 -and $saved.多行模式 -and $type.GetProperty('TextHeight',36).GetValue($copy) -eq 166) '重载设置后恢复拖动高度和原排版'
    } finally { $copy.Dispose() }
    $script:uiError=$null
    $script:checkedDialog=$false
    $probe=New-Object Windows.Forms.Timer
    $probe.Interval=180
    $probe.add_Tick({
        $probe.Stop()
        $view=Get-ReaderField settingsView
        $dialog=$view.Dialog
        try {
            $all=$view.Draft.GetType().GetProperties() | Where-Object {$_.Name -notin @('末行可见像素','显示行号')}
            foreach($option in $all){
                if(!$view.Fields.ContainsKey($option.Name)){throw "缺少设置项 $($option.Name)"}
            }
            Assert-Reader (($all | Where-Object {!$view.Fields.ContainsKey($_.Name)}).Count -eq 0) "全部 $($all.Count) 个设置项均可访问"
            Assert-Reader ($view.Fields['显示进度条'].GetType().Name -eq 'ToggleSwitch' -and $view.Fields['防截屏'].GetType().Name -eq 'ToggleSwitch' -and $view.Fields['显示托盘图标'].GetType().Name -eq 'ToggleSwitch' -and !$view.Draft.显示进度条 -and !(Get-ReaderField tray).Visible -eq $false) '外观与高级提供进度条防截屏和托盘图标开关'
            $traySwitchRow=$view.Fields['显示托盘图标'].Parent
            $trayTitleRow=$view.Fields['窗口标题']
            while($trayTitleRow -and $trayTitleRow.GetType().Name -ne 'Grid'){$trayTitleRow=$trayTitleRow.Parent}
            $trayIconRow=$view.Fields['图标路径']
            while($trayIconRow -and $trayIconRow.GetType().Name -ne 'Grid'){$trayIconRow=$trayIconRow.Parent}
            $trayCard=$traySwitchRow.Parent
            Assert-Reader ([object]::ReferenceEquals($trayTitleRow.Parent,$trayCard) -and [object]::ReferenceEquals($trayIconRow.Parent,$trayCard) -and $trayCard.Children.IndexOf($traySwitchRow) -eq 0 -and $trayCard.Children.IndexOf($trayTitleRow) -eq 1 -and $trayCard.Children.IndexOf($trayIconRow) -eq 2) '显示托盘图标位于托盘栏最上方'
            $view.Draft.防截屏=$true
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $captureOn=[bool]$type.GetMethod('CaptureProtectionActive',36).Invoke($form,@())
            $view.Draft.防截屏=$false
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $captureOff=[bool]$type.GetMethod('CaptureProtectionActive',36).Invoke($form,@())
            Assert-Reader ($captureOn -and !$captureOff) '防截屏开关立即应用并可关闭'
            $view.Draft.显示托盘图标=$false
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $trayHidden=!(Get-ReaderField tray).Visible
            $view.Draft.显示托盘图标=$true
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            Assert-Reader ($trayHidden -and (Get-ReaderField tray).Visible) '托盘图标开关立即隐藏和恢复'
            $shiftRoot=$view.Fields['每次位移'].Parent
            while($shiftRoot -and $shiftRoot.GetType().Name -ne 'DockPanel'){$shiftRoot=$shiftRoot.Parent}
            $shiftNodes=@(Get-VisualTreeNodes $shiftRoot)
            $shiftSlider=$shiftNodes | Where-Object {$_.GetType().Name -eq 'MiniSlider' -and $_.Maximum -eq 50} | Select-Object -First 1
            $oldShiftText=$view.Fields['每次位移'].Text
            $view.Fields['每次位移'].Text='12.34'
            $wheelUp=[Windows.Input.MouseWheelEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,120)
            $wheelUp.RoutedEvent=[Windows.Input.Mouse]::MouseWheelEvent
            $shiftSlider.RaiseEvent($wheelUp)
            Assert-Reader ($view.Draft.每次位移 -eq 13.34) '滑动条滚轮向上以1增加数值'
            $wheelDown=[Windows.Input.MouseWheelEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,-120)
            $wheelDown.RoutedEvent=[Windows.Input.Mouse]::MouseWheelEvent
            $shiftSlider.RaiseEvent($wheelDown)
            Assert-Reader ($view.Draft.每次位移 -eq 12.34) '滑动条滚轮向下以1减少数值'
            $view.Fields['每次位移'].Text='75.25'
            Assert-Reader ($null -ne $shiftSlider -and $view.Draft.每次位移 -eq 75.25) '每次位移滑块上限为50且仍可手动突破'
            $enterDecimal=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($dialog),0,[Windows.Input.Key]::Enter)
            $enterDecimal.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent
            $view.Fields['每次位移'].RaiseEvent($enterDecimal)
            Assert-Reader ($enterDecimal.Handled -and $view.Fields['每次位移'].Text -eq '75.25') '小数数值框按回车自动确认'
            $view.Fields['每次位移'].Text=$oldShiftText
            $numberMaxima=$view.GetType().GetField('maximums',36).GetValue($view)
            Assert-Reader (@($numberMaxima.Values | Where-Object {$_ -ne [Int32]::MaxValue}).Count -eq 0) '所有整数数值输入框均允许手动突破滑块上限'
            $oldRowHeight=$view.Fields['行高'].Text;$view.Fields['行高'].Text='301';Assert-Reader ($view.Draft.行高 -eq 301) '行高可手动突破滑块上限'
            $letterKey=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($dialog),0,[Windows.Input.Key]::A)
            $letterKey.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent
            $view.Fields['行高'].RaiseEvent($letterKey)
            Assert-Reader ($letterKey.Handled -and $view.Fields['行高'].Text -eq '301.00' -and $view.Draft.行高 -eq 301) '行高输入框按非数字键确认并恢复两位小数'
            $view.Fields['行高'].Text=$oldRowHeight
            $oldShadow=$view.Fields['FontShadowOffset'].Text;$view.Fields['FontShadowOffset'].Text='4.0';Assert-Reader ($view.Draft.FontShadowOffset -eq 4) '阴影偏移可手动突破滑块上限';$view.Fields['FontShadowOffset'].Text=$oldShadow
            $oldMargin=$view.Fields['上边距'].Text;$view.Fields['上边距'].Text='201';Assert-Reader ($view.Draft.上边距 -eq 201) '内容边距可手动突破滑块上限';$view.Fields['上边距'].Text=$oldMargin
            $wheelChoices=$view.Fields['滚轮控制'].GetType().GetField('items',36).GetValue($view.Fields['滚轮控制'])
            $wheelChoiceNames=@($wheelChoices | ForEach-Object {$_.Child.Text})
            $view.Fields['滚轮间隔'].Text='250'
            Assert-Reader (($wheelChoiceNames -join ',') -eq '关闭,当前窗口,全屏' -and $view.Draft.滚轮控制 -eq '当前窗口' -and $view.Draft.滚轮间隔 -eq 250) '提供滚轮控制和滚轮间隔设置'
            $view.Fields['滚轮间隔'].Text='0'
            $turnChoices=$view.Fields['翻页方式'].GetType().GetField('items',36).GetValue($view.Fields['翻页方式'])
            $turnNames=@($turnChoices | ForEach-Object {$_.Child.Text})
            $settingRows=$view.GetType().GetField('rows',36).GetValue($view)
            $autoTurnItems=$view.Fields['自动翻页方式'].GetType().GetField('items',36).GetValue($view.Fields['自动翻页方式'])
            $autoTurnNames=@($autoTurnItems | ForEach-Object {$_.Child.Text})
            Assert-Reader (($turnNames -join ',') -eq '按行,整页,滚动,擦除' -and $settingRows['每次位移'].Children[0].Text -eq '手动滚动距离' -and $settingRows['自动滚动距离'].Children[0].Text -eq '自动滚动距离' -and ($autoTurnNames -join ',') -eq '按行,整页,滚动,擦除') '手动与自动翻页方式及滚动距离分别显示'
            $operationPages=$view.GetType().GetField('pages',36).GetValue($view)
            $turnCaption=@($operationPages[0].Children | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '翻页与自动翻页'})[0]
            Assert-Reader ($turnCaption.ToolTip.Content -match '分别保存' -and $turnCaption.ToolTip.Content -match '数字越小') '翻页与自动翻页的速度和独立保存提示位于悬浮提示'
            $view.Draft.翻页方式='整页';$view.Draft.滚轮间隔=0;$view.Draft.滚轮控制='当前窗口';$view.Draft.鼠标移出隐藏正文=$false
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            Invoke-Reader Jump @(0)
            $settingsWheel=$tryWheel.Invoke($form,@([int]-120,$false))
            $afterSettingsWheel=(Get-ReaderField pos)
            Invoke-Reader PerformCommand @('read-next')
            $afterSettingsKey=(Get-ReaderField pos)
            Assert-Reader ($settingsWheel -and $afterSettingsWheel -gt 0 -and $afterSettingsKey -gt $afterSettingsWheel) '设置界面打开时主界面滚轮和按键翻页仍正常'
            $view.SelectPage(1)
            $dialog.UpdateLayout()
            $dropdownFields=@('字重','下划线样式','页眉左','页眉中','页眉右','页脚左','页脚中','页脚右')
            $underlineNames=@($view.Fields['下划线样式'].Items)
            Assert-Reader (@($dropdownFields | Where-Object {$view.Fields[$_].GetType().Name -ne 'Dropdown'}).Count -eq 0 -and $view.Fields['页眉左'].Items.Count -eq 10 -and $view.Fields['字重'].Items.Count -eq 6 -and ($underlineNames -join ',') -eq '无,单横线,双横线,短虚线,长虚线,大间隔虚线,点-短线,点-点-短线,波浪线') '字重、下划线与六个页眉页脚槽位使用下拉框'
            $oldHeaderLeft=$view.Draft.页眉左
            $costDropdown=$view.Fields['页眉左'];$costChanged=$costDropdown.GetType().GetField('Changed',36).GetValue($costDropdown)
            $chromeOptions=[string[]]$view.Draft.GetType().GetField('页眉页脚选项',24).GetValue($null)
            $costPopups=[Collections.Generic.List[string]]::new()
            $pageIndex=1+[Array]::IndexOf($chromeOptions,'总页数')
            $ratioIndex=$chromeOptions.Length
            $ratioIndex=1+[Array]::IndexOf($chromeOptions,'目前页数/当前页章页数')
            $ratioIndex=$chromeOptions.Length
            foreach($costIndex in @($pageIndex,$ratioIndex)){
                $costWatch=[Windows.Forms.Timer]::new();$costWatch.Interval=150
                $costWatch.add_Tick({
                    $costWatch.Stop()
                    $popup=[Windows.PresentationSource]::CurrentSources | ForEach-Object {$_.RootVisual} | Where-Object {$_ -is [Windows.Window] -and $_.Title -eq '计算量提醒' -and $_.IsVisible} | Select-Object -First 1
                    try{
                        if(!$popup){throw '页眉页脚计算量提醒弹窗未出现'}
                        $texts=@((Get-VisualTreeNodes $popup) | Where-Object {$_ -is [Windows.Controls.TextBlock]} | ForEach-Object {$_.Text})
                        $costPopups.Add($texts -join ' ')
                        $popup.Confirm.Invoke()
                    }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
                })
                $costWatch.Start()
                try{$costDropdown.Selected=$costIndex;$costChanged.DynamicInvoke($costIndex)}finally{$costWatch.Dispose()}
                if($script:problem){throw $script:problem}
            }
            Assert-Reader ($costPopups.Count -eq 2 -and $costPopups[0] -like '*建立全书分页统计*' -and $costPopups[1] -like '*计算量最大*') '选择高计算量页眉页脚时以弹窗提醒'
            $popupCountBeforeCheap=$costPopups.Count
            $timeIndex=1+[Array]::IndexOf($chromeOptions,'时间')
            $costDropdown.Selected=$timeIndex;$costChanged.DynamicInvoke($timeIndex)
            Assert-Reader ($costPopups.Count -eq $popupCountBeforeCheap) '选择低开销页眉页脚时不弹出计算提醒'
            $restoreIndex=if([String]::IsNullOrEmpty($oldHeaderLeft)){0}else{1+[Array]::IndexOf($chromeOptions,$oldHeaderLeft)}
            $view.Draft.页眉左=$oldHeaderLeft;$costDropdown.Selected=$restoreIndex
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $chromeSlots=@('页眉左','页眉中','页眉右','页脚左','页脚中','页脚右')
            Assert-Reader (@($chromeSlots | Where-Object {$null -eq $view.Fields[$_].LongPress}).Count -eq 0 -and $null -eq $view.Fields['字重'].LongPress) '六个页眉页脚槽位可长按单独设置样式'
            $appearanceChildren=$operationPages[1].Children
            $textCaption=$appearanceChildren | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '文字'} | Select-Object -First 1
            $textCard=$appearanceChildren[$appearanceChildren.IndexOf($textCaption)+1]
            $appearanceNodes=@(Get-VisualTreeNodes $operationPages[1])
            $effectCaption=$appearanceNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '下划线'} | Select-Object -First 1
            $outlineCaption=$appearanceNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '字体描边'} | Select-Object -First 1
            $shadowCaption=$appearanceNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '字体阴影'} | Select-Object -First 1
            Assert-Reader ($textCaption -and $effectCaption -and $outlineCaption -and $shadowCaption -and (Test-IsDescendant $effectCaption $textCard) -and (Test-IsDescendant $outlineCaption $textCard) -and (Test-IsDescendant $shadowCaption $textCard)) '下划线、字体描边和字体阴影归入文字单元'
            $longPressEvents=[Collections.Generic.List[string]]::new()
            $dropdownTest=[Activator]::CreateInstance($assembly.GetType('ReaderStyle.Dropdown'),[object[]]@([string[]]@('甲','乙'),0))
            $dropdownTest.LongPress=[Action]{$longPressEvents.Add('long')}
            $dropDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
            $dropDown.RoutedEvent=[Windows.UIElement]::MouseLeftButtonDownEvent
            $dropdownTest.RaiseEvent($dropDown)
            $dropTimer=[Windows.Threading.DispatcherTimer]::new();$dropTimer.Interval=[TimeSpan]::FromMilliseconds(680)
            $dropFrame=[Windows.Threading.DispatcherFrame]::new()
            $dropTimer.add_Tick({$dropTimer.Stop();$dropFrame.Continue=$false})
            $dropTimer.Start();[Windows.Threading.Dispatcher]::PushFrame($dropFrame)
            $dropUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,1,[Windows.Input.MouseButton]::Left)
            $dropUp.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
            $dropdownTest.RaiseEvent($dropUp)
            Assert-Reader (($longPressEvents -join ',') -eq 'long') '下拉框长按只触发样式设置而不展开选项'
            $fontSystem=$view.Fields['字体']
            $fontButtons=$fontSystem.Parent
            Assert-Reader ($fontSystem.Child.Text -eq '系统' -and $fontButtons.Children[1].Child.Text -eq '导入') '字体按钮显示为导入和系统'
            $sampleFont=[Drawing.Font]::new('Arial',15,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Point)
            try{$encoded=$type.GetMethod('WriteChromeStyle',36).Invoke($form,@($sampleFont,[Drawing.Color]::FromArgb(18,52,86)))}finally{$sampleFont.Dispose()}
            $parsed=$type.GetMethod('ReadChromeStyle',36).Invoke($form,@($view.Draft,$encoded))
            Assert-Reader ($parsed.Family -eq 'Arial' -and $parsed.Points -eq 15 -and $parsed.Bold -and !$parsed.Italic -and $parsed.Color.ToArgb() -eq [Drawing.Color]::FromArgb(18,52,86).ToArgb()) '页眉页脚独立样式可保存字体字形字号颜色'
            $metricsHeight=$form.Height
            $oldLineHeight=$view.Draft.行高;$oldLineSpacing=$view.Draft.行间距
            $view.Fields['行高'].Text='650'
            Assert-Reader ($view.Draft.行高 -eq 650 -and $form.Height -eq $metricsHeight) '行高可手动突破滑块上限且不改变边框'
            $view.Fields['行间距'].Text='180'
            Assert-Reader ($view.Draft.行间距 -eq 180 -and $form.Height -eq $metricsHeight) '行间距可手动输入更大值且不改变边框'
            $view.Fields['行间距'].Text='-20'
            $view.Fields['字矩'].Text='150'
            $view.Fields['段矩'].Text='-20'
            Assert-Reader ($view.Draft.行间距 -eq -20 -and $view.Draft.字矩 -eq 150 -and $view.Draft.段矩 -eq -20 -and $form.Height -eq $metricsHeight) '字矩和段矩支持负值与大值手动输入且不改变边框'
            $view.Fields['行高'].Text=$oldLineHeight.ToString()
            $view.Fields['行间距'].Text=$oldLineSpacing.ToString()
            $view.Fields['字矩'].Text='0'
            $view.Fields['段矩'].Text='0'
            $grayBg=$view.Draft.背景色;$grayFg=$view.Draft.文字色;$grayAlpha=$view.Draft.不透明度;$grayTextAlpha=$view.Draft.文字不透明度;$grayCue=$view.Draft.启动边线
            $view.Draft.背景色=[Drawing.Color]::White;$view.Draft.文字色=[Drawing.Color]::Black;$view.Draft.不透明度=100;$view.Draft.文字不透明度=100;$view.Draft.字矩=20;$view.Draft.段矩=0;$view.Draft.启动边线=$false;$view.Draft.显示进度条=$false
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $grayPage=$type.GetMethod('PaintPage',36).Invoke($form,@($form.Width,$form.Height))
            $grayBytes=New-Object byte[] ($form.Width*$form.Height*4)
            $grayPage.CopyPixels($grayBytes,($form.Width*4),0)
            $coloredLetters=0
            for($gy=20;$gy -lt $form.Height-20;$gy++){for($gx=20;$gx -lt $form.Width-20;$gx++){
                $gi=($gy*$form.Width+$gx)*4
                if($grayBytes[$gi+3] -gt 0 -and ($grayBytes[$gi] -ne $grayBytes[$gi+1] -or $grayBytes[$gi+1] -ne $grayBytes[$gi+2])){$coloredLetters++}
            }}
            Assert-Reader ($coloredLetters -eq 0) '非零字距逐字绘制使用灰度抗锯齿且不产生彩色黑块'
            $underlineHeightBefore=$view.Draft.下划线高度;$underlineColorBefore=$view.Draft.下划线颜色;$underlineDistanceBefore=$view.Draft.下划线距离
            $underlineCounts=@{}
            foreach($underlineStyle in @('无','单横线','双横线','短虚线','长虚线')){
                $view.Draft.下划线样式=$underlineStyle
                $view.GetType().GetMethod('Preview',36).Invoke($view,@())
                $underlinePage=$type.GetMethod('PaintPage',36).Invoke($form,@($form.Width,$form.Height))
                $underlineBytes=New-Object byte[] ($form.Width*$form.Height*4)
                $underlinePage.CopyPixels($underlineBytes,($form.Width*4),0)
                $darkPixels=0
                for($uy=0;$uy -lt $form.Height;$uy++){for($ux=0;$ux -lt $form.Width;$ux++){
                    $ui=($uy*$form.Width+$ux)*4
                    if($underlineBytes[$ui+3] -gt 200 -and $underlineBytes[$ui] -lt 80 -and $underlineBytes[$ui+1] -lt 80 -and $underlineBytes[$ui+2] -lt 80){$darkPixels++}
                }}
                $underlineCounts[$underlineStyle]=$darkPixels
            }
            Assert-Reader ($underlineCounts['单横线'] -gt $underlineCounts['无'] -and $underlineCounts['双横线'] -gt $underlineCounts['单横线'] -and $underlineCounts['短虚线'] -gt $underlineCounts['无'] -and $underlineCounts['长虚线'] -gt $underlineCounts['短虚线']) '四种文字下划线样式生成对应的单线双线与长短虚线'
            $view.Draft.下划线样式='单横线';$view.Draft.下划线高度=4
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $thickPage=$type.GetMethod('PaintPage',36).Invoke($form,@($form.Width,$form.Height));$thickBytes=New-Object byte[] ($form.Width*$form.Height*4);$thickPage.CopyPixels($thickBytes,($form.Width*4),0)
            $thickDark=0
            for($ty=0;$ty -lt $form.Height;$ty++){for($tx=0;$tx -lt $form.Width;$tx++){$ti=($ty*$form.Width+$tx)*4;if($thickBytes[$ti+3] -gt 200 -and $thickBytes[$ti] -lt 80 -and $thickBytes[$ti+1] -lt 80 -and $thickBytes[$ti+2] -lt 80){$thickDark++}}}
            Assert-Reader ($thickDark -gt $underlineCounts['单横线']) '下划线高度独立控制线条粗细'
            $view.Draft.下划线高度=3;$view.Draft.下划线颜色=[Drawing.Color]::Red;$view.Draft.下划线距离=2
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $redNear=$type.GetMethod('PaintPage',36).Invoke($form,@($form.Width,$form.Height));$redNearBytes=New-Object byte[] ($form.Width*$form.Height*4);$redNear.CopyPixels($redNearBytes,($form.Width*4),0)
            $nearMinY=$form.Height;$redPixels=0
            for($ry=0;$ry -lt $form.Height;$ry++){for($rx=0;$rx -lt $form.Width;$rx++){$ri=($ry*$form.Width+$rx)*4;if($redNearBytes[$ri+3] -gt 200 -and $redNearBytes[$ri+2] -gt 180 -and $redNearBytes[$ri+1] -lt 80 -and $redNearBytes[$ri] -lt 80){$redPixels++;if($ry -lt $nearMinY){$nearMinY=$ry}}}}
            $view.Draft.下划线距离=12
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $redFar=$type.GetMethod('PaintPage',36).Invoke($form,@($form.Width,$form.Height));$redFarBytes=New-Object byte[] ($form.Width*$form.Height*4);$redFar.CopyPixels($redFarBytes,($form.Width*4),0)
            $farMinY=$form.Height
            for($ry=0;$ry -lt $form.Height;$ry++){for($rx=0;$rx -lt $form.Width;$rx++){$ri=($ry*$form.Width+$rx)*4;if($redFarBytes[$ri+3] -gt 200 -and $redFarBytes[$ri+2] -gt 180 -and $redFarBytes[$ri+1] -lt 80 -and $redFarBytes[$ri] -lt 80 -and $ry -lt $farMinY){$farMinY=$ry}}}
            Assert-Reader ($redPixels -gt 0 -and $farMinY-$nearMinY -eq 10) '下划线颜色与距文字距离可独立调整'
            $view.Draft.下划线样式='无';$view.Draft.下划线高度=$underlineHeightBefore;$view.Draft.下划线颜色=$underlineColorBefore;$view.Draft.下划线距离=$underlineDistanceBefore
            $view.Draft.背景色=$grayBg;$view.Draft.文字色=$grayFg;$view.Draft.不透明度=$grayAlpha;$view.Draft.文字不透明度=$grayTextAlpha;$view.Draft.字矩=0;$view.Draft.启动边线=$grayCue
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $view.Fields['四周留白'].Text='25'
            $pixel=Get-ReaderPixel 100 0
            Assert-Reader ($pixel.R -eq 255 -and $pixel.G -eq 0) '调整留白实时显示红框'
            $bar=@($view.Fields['四周留白'].Parent.Parent.Children | Where-Object {$_.GetType().Name -eq 'MiniSlider'})[0]
            $bar.GetType().GetField('DragCompleted',36).GetValue($bar).Invoke($bar,[EventArgs]::Empty)
            $outerAfterRelease=Get-ReaderPixel 100 0
            Assert-Reader ($outerAfterRelease.A -le 1 -and $outerAfterRelease.R -ge $outerAfterRelease.A -and $outerAfterRelease.G -ge $outerAfterRelease.A -and $outerAfterRelease.B -ge $outerAfterRelease.A) '松开滑块红框立即消失且透明留白不含黑色边缘'
            $view.SelectPage(2)
            $dialog.UpdateLayout()
            $mode=$view.Fields['翻页方式']
            $mode.Selected=0
            $mode.GetType().GetField('Changed',36).GetValue($mode).Invoke(0)
            Assert-Reader ($view.Fields['每次翻行数'].IsEnabled -and !$view.Fields['每次位移'].IsEnabled -and (Get-ReaderPixel 100 0).A -le 1) '切换设置后红框消失，行数与像素控件互斥'
            $ui=$type.Assembly.GetType('ReaderStyle.Ui')
            foreach($dayMode in @($true,$false)){
                $view.Draft.日间模式=$dayMode
                $view.Draft.自定义界面颜色=$true
                $view.Draft.界面背景色=[Drawing.Color]::FromArgb(235,238,241)
                $view.Draft.卡片背景色=[Drawing.Color]::White
                $view.Draft.导航栏底色=[Drawing.Color]::FromArgb(220,232,229)
                $view.Draft.选中标签底色=[Drawing.Color]::White
                $view.Draft.界面文字色=[Drawing.Color]::FromArgb(11,31,23)
                $view.Draft.辅助文字色=[Drawing.Color]::FromArgb(66,102,90)
                $view.GetType().GetMethod('Preview',36).Invoke($view,@())
                $brush=$ui.GetField('NavBg',24).GetValue($null)
                Assert-Reader ($brush.Color.R -eq 220 -and $brush.Color.G -eq 232 -and $brush.Color.B -eq 229) '自定义导航栏底色实际应用'
                $actualNav=$view.Tabs.Background
                Assert-Reader ($actualNav.Color.R -eq 220 -and $actualNav.Color.G -eq 232 -and $actualNav.Color.B -eq 229) '设置导航栏实际使用自定义底色'
                $tabItems=$view.Tabs.GetType().GetField('items',36).GetValue($view.Tabs)
                $active=$tabItems[$view.Tabs.Selected]
                Assert-Reader ($active.Background.Color.R -eq 255 -and $active.Background.Color.G -eq 255 -and $active.Background.Color.B -eq 255) '选中导航按钮实际使用自定义底色' 
                $selected=$ui.GetField('NavSelected',24).GetValue($null)
                Assert-Reader ($selected.Color.R -eq 255 -and $selected.Color.G -eq 255 -and $selected.Color.B -eq 255) '自定义选中标签底色实际应用'
                $fg=$ui.GetField('NavText',24).GetValue($null)
                Assert-Reader ($fg.Color.R -eq 11 -and $fg.Color.G -eq 31 -and $fg.Color.B -eq 23) '导航与主题文字跟随自定义主文字色'
                $panelFg=$ui.GetField('Fg',24).GetValue($null)
                Assert-Reader ($panelFg.Color.R -eq 11 -and $panelFg.Color.G -eq 31 -and $panelFg.Color.B -eq 23) '自定义主文字严格保留所选颜色'
                $card=$ui.GetField('CardBg',24).GetValue($null)
                Assert-Reader ($card.Color.R -eq 255 -and $card.Color.G -eq 255 -and $card.Color.B -eq 255) '卡片纯色区域应用自定义色'
            }
            $dayPalettes=$view.GetType().GetField('DayPalettes',40).GetValue($null)
            $nightPalettes=$view.GetType().GetField('NightPalettes',40).GetValue($null)
            Assert-Reader ($dayPalettes.Count -eq 4 -and $nightPalettes.Count -eq 4) 'Four day and four night templates are available'
            $templateNames=@($dayPalettes.Name)+@($nightPalettes.Name)
            Assert-Reader (($templateNames | Select-Object -Unique).Count -eq 8) 'Built-in template names are unique'
            foreach($group in @([pscustomobject]@{Palettes=$dayPalettes;IsDay=$true},[pscustomobject]@{Palettes=$nightPalettes;IsDay=$false})){
                $palettes=$group.Palettes;$isDay=$group.IsDay
                for($i=0;$i -lt $palettes.Count;$i++){
                    $parts=$palettes[$i].Value.Split('|')
                    Assert-Reader ($parts.Count -eq 10) 'Each template defines all ten interface colors'
                    $view.GetType().GetMethod('ApplyBuiltInTemplate',36).Invoke($view,@($i,$isDay))
                    $actual=$view.GetType().GetMethod('CurrentTemplateValue',36).Invoke($view,@())
                    Assert-Reader ($view.Draft.日间模式 -eq $isDay -and $view.Draft.自定义界面颜色 -and $actual -eq $palettes[$i].Value) "Built-in template applies its complete palette"
                }
            }
            foreach($isDay in @($true,$false)){
                $grid=$view.GetType().GetMethod('BuildBuiltInTemplates',36).Invoke($view,@($isDay))
                Assert-Reader ($grid.Rows -eq 1 -and $grid.Columns -eq 4 -and $grid.Children.Count -eq 4) 'Built-in templates use four compact tiles per mode'
            }
            $slots=$view.GetType().GetMethod("BuildCustomTemplateSlots",36).Invoke($view,[object[]]@())
            Assert-Reader ($slots.Rows -eq 2 -and $slots.Columns -eq 2) "Custom templates use two rows and four slots"
            $view.GetType().GetMethod("SaveCustomTemplate",36).Invoke($view,[object[]]@(0))
            $saved=$view.Draft.CustomTemplate1
            Assert-Reader (![string]::IsNullOrWhiteSpace($saved)) "Empty custom template slot saves current palette"
            $view.GetType().GetMethod("ApplyCustomTemplate",36).Invoke($view,[object[]]@(0,$saved))
            Assert-Reader ($view.Draft.CustomTemplate1 -eq $saved) "Saved custom palette can be applied"
            $view.GetType().GetMethod('SetTemplateName',36).Invoke($view,@(0,'海盐蓝'))
            $namedSlots=$view.GetType().GetMethod('BuildCustomTemplateSlots',36).Invoke($view,@())
            Assert-Reader ($view.Draft.CustomTemplateName1 -eq '海盐蓝' -and $namedSlots.Children[0].Child.Text -eq '海盐蓝') '我的配色槽位可保存并显示自定义名称'
            $tip=$ui.GetField("TipBg",24).GetValue($null)
            $card=$ui.GetField("CardBg",24).GetValue($null)
            Assert-Reader ($tip.Color -eq $card.Color) "Custom tooltip background follows custom card color"
            $swatchRows=@($view.Fields.Values | Where-Object {$_.GetType().Name -eq "WrapPanel" -and $_.Children.Count -gt 1})
            $unique=$true
            foreach($row in $swatchRows){$colors=@($row.Children | Where-Object {$_.GetType().Name -eq "Swatch"} | ForEach-Object {$_.Color.ToString()});if(($colors | Select-Object -Unique).Count -ne $colors.Count){$unique=$false}}
            Assert-Reader $unique "Default colors are unique within each swatch row"
            $sampleSwatch=$swatchRows[0].Children[0]
            $swatchRing=$sampleSwatch.GetType().GetField('ring',36).GetValue($sampleSwatch)
            $swatchDot=$sampleSwatch.GetType().GetField('dot',36).GetValue($sampleSwatch)
            Assert-Reader ($sampleSwatch.Width -gt $sampleSwatch.Height -and $swatchRing.CornerRadius.TopLeft -eq 7 -and $swatchDot.CornerRadius.TopLeft -eq 5) '颜色选择与外围选择框均为圆角矩形'
            $previewBorder=$view.Fields["CustomPreview"]
            $customPages=$view.GetType().GetField('pages',36).GetValue($view)
            $customNodes=@(Get-VisualTreeNodes $customPages[1])
            $customOuterHeader=$customPages[1].Children | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '自定义界面'} | Select-Object -First 1
            $customOuterCard=$customPages[1].Children[$customPages[1].Children.IndexOf($customOuterHeader)+1]
            $dayHeader=$customNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '日间模板'} | Select-Object -First 1
            $nightHeader=$customNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '黑夜模板'} | Select-Object -First 1
            $previewHeader=$customNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '调整效果预览'} | Select-Object -First 1
            $customCaptions=@($dayHeader.Parent.Children | Where-Object {$_ -is [Windows.Controls.TextBlock]} | ForEach-Object {$_.Text})
            $dayCaption=[Array]::IndexOf($customCaptions,'日间模板')
            $nightCaption=[Array]::IndexOf($customCaptions,'黑夜模板')
            $previewCaption=[Array]::IndexOf($customCaptions,'调整效果预览')
            $customMembers=@('日间模板','黑夜模板','调整效果预览','界面与按钮','导航与标签','我的配色')
            $customHeaderMap=@{}
            foreach($customName in $customMembers){$customHeaderMap[$customName]=$customNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq $customName} | Select-Object -First 1}
            Assert-Reader ($dayCaption -ge 0 -and $nightCaption -eq $dayCaption+1 -and $previewCaption -eq $nightCaption+1 -and @($customMembers | Where-Object {!$customHeaderMap[$_] -or !(Test-IsDescendant $customHeaderMap[$_] $customOuterCard)}).Count -eq 0) '配色模板、预览、配色项与我的配色均归入自定义界面'
            $customRows=$view.GetType().GetField('rows',36).GetValue($view)
            $numberedKeys=@('界面背景色','卡片背景色','控件背景色','界面强调色','界面文字色','辅助文字色','按钮悬停色','悬浮提示背景色','悬浮提示文字色','导航栏底色','选中标签底色')
            $numberedLabels=@($numberedKeys | ForEach-Object {$customRows[$_].Children[0].Text})
            $expectedNumbers=@('1. 页面背景','2. 卡片背景','3. 按钮','4. 高亮色','5. 主文字','6. 辅助文字','7. 悬停状态','8. 悬浮提示背景','9. 悬浮提示文字','10. 导航栏','11. 选中标签')
            Assert-Reader (($numberedLabels -join '|') -eq ($expectedNumbers -join '|') -and !$customRows.ContainsKey('主按钮色')) '主按钮项已删除且配色与悬浮提示按 1 到 11 编号'
            $previewNodes=@(Get-VisualTreeNodes $previewBorder)
            $previewMarkers=@($previewNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and ([string]$_.Tag) -like 'PreviewNumber:*'})
            $previewNumbers=@($previewMarkers | ForEach-Object {([string]$_.Tag).Substring('PreviewNumber:'.Length)} | Sort-Object {[int]$_})
            Assert-Reader ($previewMarkers.Count -eq 11 -and ($previewNumbers -join ',') -eq '1,2,3,4,5,6,7,8,9,10,11' -and @($previewMarkers | Where-Object {$_.Foreground.Color.ToString() -ne '#FFFF0000'}).Count -eq 0 -and @($previewNodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '主按钮'}).Count -eq 0) '预览已删除主按钮并显示红色序号 1 到 11'
            $colorChecks=@(
                @('界面文字色',1,[Drawing.Color]::FromArgb(17,24,39),'Fg'),
                @('辅助文字色',1,[Drawing.Color]::FromArgb(107,114,128),'FgDim'),
                @('悬浮提示背景色',3,[Drawing.Color]::FromArgb(24,36,58),'TipBg'),
                @('悬浮提示文字色',3,[Drawing.Color]::FromArgb(241,245,249),'TipFg')
            )
            foreach($check in $colorChecks){
                $swatch=$view.Fields[$check[0]].Children[$check[1]]
                $click=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $click.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
                $swatch.RaiseEvent($click)
                $actual=[Drawing.Color]$view.Draft.GetType().GetProperty($check[0]).GetValue($view.Draft)
                $uiBrush=$ui.GetField($check[3],24).GetValue($null)
                Assert-Reader ($actual.ToArgb() -eq $check[2].ToArgb() -and $uiBrush.Color.R -eq $check[2].R -and $uiBrush.Color.G -eq $check[2].G -and $uiBrush.Color.B -eq $check[2].B) ($check[0]+'保留所选颜色并立即应用')
            }
            $marker5=$previewMarkers | Where-Object {([string]$_.Tag) -eq 'PreviewNumber:5'} | Select-Object -First 1
            $marker6=$previewMarkers | Where-Object {([string]$_.Tag) -eq 'PreviewNumber:6'} | Select-Object -First 1
            $marker8=$previewMarkers | Where-Object {([string]$_.Tag) -eq 'PreviewNumber:8'} | Select-Object -First 1
            $marker9=$previewMarkers | Where-Object {([string]$_.Tag) -eq 'PreviewNumber:9'} | Select-Object -First 1
            $modeControl=$view.Fields['翻页方式']
            $modeItems=$modeControl.GetType().GetField('items',36).GetValue($modeControl)
            $otherMode=$modeItems[($modeControl.Selected+1)%$modeItems.Count]
            $faint=$view.GetType().GetField('liveStatus',36).GetValue($view)
            Assert-Reader ($marker5.Parent.Children[1].Foreground.Color.ToString() -eq '#FF111827' -and $marker6.Parent.Children[1].Foreground.Color.ToString() -eq '#FF6B7280' -and $modeItems[$modeControl.Selected].Child.Foreground.Color.ToString() -eq '#FF111827' -and $otherMode.Child.Foreground.Color.ToString() -eq '#FF6B7280' -and $faint.Foreground.Color.ToString() -eq '#FF6B7280') '主文字和辅助文字覆盖预览普通分段控件与淡色文字'
            Assert-Reader ($marker8.Parent.Parent.Background.Color.ToString() -eq '#FF18243A' -and $marker9.Parent.Children[2].Foreground.Color.ToString() -eq '#FFF1F5F9') '悬浮提示预览同步显示背景色和文字色'
            $tipControl=[Windows.Controls.Border]::new()
            $ui.GetMethod('Tip').Invoke($null,@($tipControl,'保存设置并退出墨行'))
            $actualTip=$tipControl.ToolTip
            Assert-Reader ($actualTip.Background.Color.ToString() -eq '#FF18243A' -and $actualTip.Foreground.Color.ToString() -eq '#FFF1F5F9' -and $actualTip.BorderBrush.Color.ToString() -eq '#66F1F5F9') '实际悬浮提示使用独立背景色文字色与边框'
            $tabCheck=$view.Tabs.GetType().GetField('items',36).GetValue($view.Tabs)
            $themeCheck=$view.Theme.GetType().GetField('items',36).GetValue($view.Theme)
            Assert-Reader (@(@($tabCheck)+@($themeCheck) | Where-Object {$_.Child.Foreground.Color.ToString() -ne '#FF111827'}).Count -eq 0) '导航栏及系统日间黑夜文字跟随主文字色'
            Assert-Reader (!$previewBorder.IsHitTestVisible) "Custom preview stays static while the pointer passes over it"
            Assert-Reader ($dialog.Header.Cursor.ToString() -eq "SizeAll" -and $dialog.Content.Children[0].Children.Count -eq 1) "Settings header is draggable and has no drop shadow"
            $tabItems=$view.Tabs.GetType().GetField("items",36).GetValue($view.Tabs)
            $tabNames=@($tabItems | ForEach-Object {$_.Child.Text})
            Assert-Reader ($tabNames.Count -eq 3 -and ($tabNames -join ',') -eq '操作,外观,高级') "Settings navigation uses three sections with Operation first"
            $themeItems=$view.Theme.GetType().GetField('items',36).GetValue($view.Theme)
            $themeNames=@($themeItems | ForEach-Object {$_.Child.Text})
            $themeChanged=$view.Theme.GetType().GetField('Changed',36).GetValue($view.Theme)
            $view.Theme.Selected=0;$themeChanged.Invoke(0)
            Assert-Reader (($themeNames -join ',') -eq '系统,日间,黑夜' -and $view.Theme.Selected -eq 0) '主题选择依次为系统日间黑夜且默认系统'
            Invoke-Reader SyncSystemTheme @($true)
            Assert-Reader ($view.Draft.跟随系统主题 -and !$view.Draft.日间模式 -and $ui.GetField('PanelBg',24).GetValue($null).Color.ToString() -eq '#FF0F172A') '设置页跟随系统夜间模式'
            Invoke-Reader SyncSystemTheme @($false)
            Assert-Reader ($view.Draft.跟随系统主题 -and $view.Draft.日间模式 -and $ui.GetField('PanelBg',24).GetValue($null).Color.ToString() -eq '#FFF4F8FD') '设置页跟随系统日间模式'
            $view.Theme.Selected=1;$themeChanged.Invoke(1)
            Invoke-Reader SyncSystemTheme @($true)
            Assert-Reader (!$view.Draft.跟随系统主题 -and $view.Draft.日间模式) '手动选择日间后不随系统变黑'
            $view.Theme.Selected=2;$themeChanged.Invoke(2)
            Invoke-Reader SyncSystemTheme @($false)
            Assert-Reader (!$view.Draft.跟随系统主题 -and !$view.Draft.日间模式) '手动选择黑夜后不随系统变亮'
            $view.Theme.Selected=0;$themeChanged.Invoke(0)
            $customSwitch=$view.Fields["自定义界面颜色"]
            $customToggle=$customSwitch.GetType().GetField("Toggled",36)
            $sectionBefore=$view.Tabs.Selected
            $customSwitch.IsOn=$true;$customToggle.GetValue($customSwitch).Invoke($customSwitch,[EventArgs]::Empty)
            Assert-Reader ($view.Draft.自定义界面颜色 -and $view.Tabs.Selected -eq $sectionBefore) "Custom interface switch enables custom colors"
            $customSwitch.IsOn=$false;$customToggle.GetValue($customSwitch).Invoke($customSwitch,[EventArgs]::Empty)
            Assert-Reader (!$view.Draft.自定义界面颜色 -and $view.Tabs.Selected -eq $sectionBefore) "Turning off custom interface preserves current section"
            $modeName=[string][char]0x9f20+[char]0x6807+[char]0x79fb+[char]0x5165+[char]0x6309+[char]0x952e
            $view.Draft.鼠标移出隐藏正文=$true;$view.GetType().GetMethod("Preview",36).Invoke($view,[object[]]@())
            $mode=$view.Fields[$modeName];$mode.Selected=4;$mode.GetType().GetField("Changed",36).GetValue($mode).Invoke(4)
            Assert-Reader $view.Fields["MouseRevealButton"].IsEnabled "Custom mouse button option is enabled"
            $view.Draft.鼠标移出隐藏正文=$false;$view.GetType().GetMethod("Preview",36).Invoke($view,[object[]]@())
            $view.Draft.FontOutline=$false;$view.Draft.FontShadow=$false;$view.GetType().GetMethod("Preview",36).Invoke($view,[object[]]@())
            $baseline=Invoke-Reader PaintPage @($form.Width,$form.Height);$baseBytes=New-Object byte[] ($form.Width*$form.Height*4);$baseline.CopyPixels($baseBytes,($form.Width*4),0)
            $view.Draft.FontOutline=$true;$view.GetType().GetMethod("Preview",36).Invoke($view,[object[]]@())
            $outlined=Invoke-Reader PaintPage @($form.Width,$form.Height);$outlineBytes=New-Object byte[] ($form.Width*$form.Height*4);$outlined.CopyPixels($outlineBytes,($form.Width*4),0)
            $outlineChanged=$false;for($i=0;$i -lt $baseBytes.Length;$i++){if($baseBytes[$i] -ne $outlineBytes[$i]){$outlineChanged=$true;break}}
            Assert-Reader $outlineChanged "Font outline changes rendered pixels"
            $view.Draft.FontOutline=$false;$view.Draft.FontShadow=$true;$view.GetType().GetMethod("Preview",36).Invoke($view,[object[]]@())
            $shadowed=Invoke-Reader PaintPage @($form.Width,$form.Height);$shadowBytes=New-Object byte[] ($form.Width*$form.Height*4);$shadowed.CopyPixels($shadowBytes,($form.Width*4),0)
            $shadowChanged=$false;for($i=0;$i -lt $baseBytes.Length;$i++){if($baseBytes[$i] -ne $shadowBytes[$i]){$shadowChanged=$true;break}}
            Assert-Reader $shadowChanged "Font shadow changes rendered pixels"
            $pressEvents=[Collections.Generic.List[string]]::new()
            $pressClick=[Action]{$pressEvents.Add('click')}
            $pressHold=[Action]{$pressEvents.Add('hold')}
            $pressButton=$ui.GetMethod('ButtonShell').Invoke($null,@([Windows.Controls.TextBlock]::new(),$null,$pressClick,$pressHold))
            $down=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
            $down.RoutedEvent=[Windows.UIElement]::MouseLeftButtonDownEvent
            $up=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,1,[Windows.Input.MouseButton]::Left)
            $up.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
            $pressButton.RaiseEvent($down)
            $frameTimer=[Windows.Threading.DispatcherTimer]::new();$frameTimer.Interval=[TimeSpan]::FromMilliseconds(680)
            $frame=[Windows.Threading.DispatcherFrame]::new()
            $frameTimer.add_Tick({$frameTimer.Stop();$frame.Continue=$false})
            $frameTimer.Start();[Windows.Threading.Dispatcher]::PushFrame($frame)
            $pressButton.RaiseEvent($up)
            Assert-Reader (($pressEvents -join ',') -eq 'hold') '长按按钮只触发快捷键录入，不执行原操作'
            $pressEvents.Clear()
            $shortDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,2,[Windows.Input.MouseButton]::Left)
            $shortDown.RoutedEvent=[Windows.UIElement]::MouseLeftButtonDownEvent
            $shortUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,3,[Windows.Input.MouseButton]::Left)
            $shortUp.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
            $pressButton.RaiseEvent($shortDown);$pressButton.RaiseEvent($shortUp)
            Assert-Reader (($pressEvents -join ',') -eq 'click') '短按按钮保持原有操作'
            $hintMap=$view.GetType().GetField('shortcutHints',36).GetValue($view)
            $capMap=$view.GetType().GetField('shortcutCaps',36).GetValue($view)
            $commandIds=@('file-open','recent-local','chapters','bookmark-add','bookmark-manage','jump-find-open','talk-toggle','play-toggle','window-topmost','window-pass','window-attach','settings-open','border-cue')
            Assert-Reader (@($commandIds | Where-Object {!$hintMap.ContainsKey($_) -and !$capMap.ContainsKey($_)}).Count -eq 0) '所有功能按钮均可长按绑定快捷键'
            Assert-Reader (!$hintMap.ContainsKey('about') -and !$hintMap.ContainsKey('reset-defaults') -and !$capMap.ContainsKey('about') -and !$capMap.ContainsKey('reset-defaults')) '关于和恢复默认不参与快捷键'
            Assert-Reader ($view.Actions.ContainsKey('导出日志') -and !$hintMap.ContainsKey('log-export') -and !$capMap.ContainsKey('log-export')) '高级页提供不参与快捷键的日志导出'
            Assert-Reader ($hintMap['file-open'].Text -eq '未设置' -and $capMap['window-topmost'].Child.Text -eq '未设置' -and $capMap.Count -eq 7 -and $view.Actions.ContainsKey('打开设置') -and $view.Actions.ContainsKey('边线提示')) '全局栏增加打开设置和边线提示并统一使用键帽框'
            Invoke-Reader PerformCommand @('border-cue')
            Assert-Reader ((Get-ReaderField cue).Enabled) '边线提示命令可单独触发启动边线'
            (Get-ReaderField cue).Stop()
            $setShortcut.Invoke($form,@($view.Draft,'file-open',[Windows.Forms.Keys]::F10))
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $view.GetType().GetMethod('RefreshShortcutHints',36).Invoke($view,@())
            $fileShortcutBox=$hintMap['file-open'].Parent
            Assert-Reader ($hintMap['file-open'].Text -eq 'F10' -and $fileShortcutBox.Visibility -eq [Windows.Visibility]::Visible -and $fileShortcutBox.GetType().Name -eq 'Border') '绑定后按钮以键帽框显示快捷键'
            $previousChapterKey=$view.Draft.上一章
            $view.Draft.上一章=[Windows.Forms.Keys]::None
            $view.GetType().GetMethod('KeyRow',36).Invoke($view,@('上一章',$true,$null))
            Assert-Reader ($view.Fields['上一章'].Child.Text -eq '未设置') '阅读键为空时不会显示 None'
            $view.Draft.上一章=$previousChapterKey
            $view.GetType().GetMethod('KeyRow',36).Invoke($view,@('上一章',$true,$null))
            $chapterButton=$hintMap['chapters'].Parent.Parent.Parent
            $view.GetType().GetMethod('BeginShortcutCapture',36).Invoke($view,@($chapterButton,'chapters','章节目录',$hintMap['chapters'],$null))
            $captureStatus=$view.GetType().GetField('liveStatus',36).GetValue($view)
            Assert-Reader ($captureStatus.Text -like '*请按新快捷键*' -and $hintMap['chapters'].Text -eq '请按键…') '进入快捷键录入时显示明确提示'
            $view.GetType().GetMethod('EndShortcutCapture',36).Invoke($view,@())
            $fileButton=$hintMap['file-open'].Parent.Parent.Parent
            $view.GetType().GetMethod('BeginShortcutCapture',36).Invoke($view,@($fileButton,'file-open','打开文件',$hintMap['file-open'],$null))
            $escapeArgs=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($dialog),0,[Windows.Input.Key]::Escape)
            $escapeArgs.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent
            $view.GetType().GetMethod('ShortcutCaptureKey',36).Invoke($view,@($dialog,$escapeArgs))
            Assert-Reader ($hintMap['file-open'].Text -eq 'F10' -and $captureStatus.Text -eq '实时生效 · 自动保存') '录入时按 Esc 取消修改并保留原快捷键'
            $setShortcut.Invoke($form,@($view.Draft,'file-open',[Windows.Forms.Keys]::None))
            $view.GetType().GetMethod('Preview',36).Invoke($view,@())
            $view.GetType().GetMethod('RefreshShortcutHints',36).Invoke($view,@())
            Assert-Reader ($hintMap['file-open'].Text -eq '未设置' -and $fileShortcutBox.Visibility -eq [Windows.Visibility]::Visible -and $captureStatus.Text -eq '实时生效 · 自动保存') '清除快捷键后显示未设置并恢复状态栏'
            $advancedPages=$view.GetType().GetField('pages',36).GetValue($view)
            $advancedCaptions=@($advancedPages[2].Children | Where-Object {$_ -is [Windows.Controls.TextBlock]} | ForEach-Object {$_.Text})
            $speechCaption=[Array]::IndexOf($advancedCaptions,'自定义朗读配置')
            $logCaption=[Array]::IndexOf($advancedCaptions,'日志')
            Assert-Reader ($advancedCaptions[0] -eq '系统' -and $speechCaption -ge 0 -and $logCaption -gt $speechCaption) '系统栏位于高级页最上方并提供自定义朗读配置栏'
            $voiceField=$view.Fields['朗读语音']
            Assert-Reader ($voiceField.GetType().Name -eq 'Dropdown' -and $voiceField.Items[0] -eq '跟随系统默认') '朗读语音可选择跟随系统默认或已安装语音'
            $voiceChanged=$voiceField.Items.Count -gt 1
            if($voiceChanged){$voiceField.Selected=1;$voiceField.GetType().GetField('Changed',36).GetValue($voiceField).Invoke(1)}
            $view.Fields['朗读速度'].Text='3'
            $view.Fields['朗读音量'].Text='42'
            $view.Fields['朗读音调'].Text='-12'
            $view.Fields['朗读停顿'].Text='350'
            Assert-Reader ($view.Draft.朗读速度 -eq 3 -and $view.Draft.朗读音量 -eq 42 -and $view.Draft.朗读音调 -eq -12 -and $view.Draft.朗读停顿 -eq 350 -and (!$voiceChanged -or $view.Draft.朗读语音 -eq $voiceField.Items[1])) '语速音量音调停顿与朗读语音可配置'
            $type.GetMethod('ConfigureSpeechVoice',36).Invoke($form,@())
            $speech=Get-ReaderField voice
            Assert-Reader ($speech.Rate -eq 3 -and $speech.Volume -eq 42 -and (!$voiceChanged -or $speech.Voice.Name -eq $view.Draft.朗读语音)) '自定义朗读配置实际写入系统语音引擎'
            $ssml=[string]$type.GetMethod('BuildSpeechSsml',36).Invoke($form,@('测试<&'))
            $ssmlXml=[xml]$ssml
            $ssmlLanguage=$ssmlXml.DocumentElement.GetAttribute('lang','http://www.w3.org/XML/1998/namespace')
            Assert-Reader ($ssmlXml.speak.prosody.pitch -eq '-12%' -and $ssmlXml.speak.prosody.'#text' -eq '测试<&' -and $ssmlXml.speak.break.time -eq '350ms' -and $ssmlLanguage -eq $speech.Voice.Culture.Name) '朗读音调与句间停顿生成有效 SSML'
            $script:checkedDialog=$true
        } catch {$script:uiError=$_.ToString()+$_.ScriptStackTrace}
        finally {if($dialog){$dialog.Close()}}
    })
    $probe.Start()
    Invoke-Reader Settings
    $probe.Dispose()
    if ($script:uiError) {throw $script:uiError}
    $opt=Get-ReaderField opt
    Assert-Reader ($script:checkedDialog -and $opt.四周留白 -eq 25 -and $opt.翻页方式 -eq '按行' -and $opt.自动翻页方式 -eq '像素位移' -and $opt.自动滚动距离 -eq 7 -and $opt.CustomTemplateName1 -eq '海盐蓝' -and $opt.朗读速度 -eq 3 -and $opt.朗读音量 -eq 42 -and $opt.朗读音调 -eq -12 -and $opt.朗读停顿 -eq 350) '设置调整立即生效且手动自动翻页参数分别保存'
    Invoke-Reader Stop
    $chapterText="序言内容`n第一章 开始`n正文一`n第二章 继续`n正文二`n第三章 结束`n正文三"
    $firstChapter=$chapterText.IndexOf('第一章')
    $secondChapter=$chapterText.IndexOf('第二章')
    Invoke-Reader SetBook @('chapters.txt',$chapterText)
    Invoke-Reader Jump @(0)
    Invoke-Reader PerformCommand @('read-next-chapter')
    Assert-Reader ((Get-ReaderField pos) -eq $firstChapter) '下一章从序言进入第一章'
    Invoke-Reader PerformCommand @('read-next-chapter')
    Assert-Reader ((Get-ReaderField pos) -eq $secondChapter) '下一章跳到相邻下一章'
    Invoke-Reader Jump @(($secondChapter+4))
    Invoke-Reader PerformCommand @('read-prev-chapter')
    Assert-Reader ((Get-ReaderField pos) -eq $firstChapter) '上一章从当前章节中部返回上一章'
    Invoke-Reader Jump @(($firstChapter+3))
    Invoke-Reader PerformCommand @('read-prev-chapter')
    Assert-Reader ((Get-ReaderField pos) -eq 0) '第一章之前可返回卷首'
    $commandFor=$type.GetMethod('CommandForShortcut',36)
    Assert-Reader ($commandFor.Invoke($form,@($opt,[Windows.Forms.Keys]::A)) -eq 'read-prev' -and $commandFor.Invoke($form,@($opt,[Windows.Forms.Keys]::D)) -eq 'read-next' -and $commandFor.Invoke($form,@($opt,$altA)) -eq 'read-prev-chapter' -and $commandFor.Invoke($form,@($opt,$altD)) -eq 'read-next-chapter') '阅读键准确映射上一步、下一步、上一章、下一章'
    $chrome=$type.GetMethod('ChromeValue',36)
    $longChapter="第一章 开始`n第一节课间的时候，老师正在讲课。`n"+((1..40 | ForEach-Object {"正文第$_行"}) -join "`n")
    Invoke-Reader SetBook @('chapter-pages.txt',$longChapter)
    Invoke-Reader Jump @(0)
    $chapterPagesText=$chrome.Invoke($form,@('目前页数/当前章页数'))
    $chapterStarts=Get-ReaderField chapterPageStarts
    Assert-Reader ($chapterStarts.Count -gt 1 -and $chapterPagesText -eq "1/$($chapterStarts.Count)") "当前章页数按真实排版页边界计算 ($chapterPagesText, $($chapterStarts.Count))"
    Invoke-Reader Jump @($chapterStarts[1])
    Assert-Reader ($chrome.Invoke($form,@('目前页数/当前章页数')) -eq "2/$($chapterStarts.Count)") '目前页数随真实翻页边界准确更新'
    $falseChapter="第一节课间的时候，老师正在讲课。`n章节标题示例"
    Invoke-Reader SetBook @('chapter-detect.txt',$falseChapter)
    Assert-Reader ($type.GetMethod('ChapterMatches',36).Invoke($form,@()).Count -eq 0) '章节识别不会把正文句子误判为章节'
    $normalizeChapter=$type.GetMethod('NormalizeChapterFilter',40)
    $query5=$normalizeChapter.Invoke($null,@('5'))
    Assert-Reader ($query5 -eq '5' -and $normalizeChapter.Invoke($null,@('五')) -eq '5' -and $normalizeChapter.Invoke($null,@('伍')) -eq '5' -and $normalizeChapter.Invoke($null,@('第十五章')) -eq '第15章' -and $normalizeChapter.Invoke($null,@('第伍章 风起')) -like '第5章*') '章节筛选支持阿拉伯数字与中文财务数字模糊匹配'
    $renderWeight=$type.GetMethod('RenderWeight',36)
    $opt.字重='常规';$regularWeight=$renderWeight.Invoke($form,@())
    $opt.字重='特粗';$heavyWeight=$renderWeight.Invoke($form,@())
    Assert-Reader ($regularWeight.ToOpenTypeWeight() -eq 400 -and $heavyWeight.ToOpenTypeWeight() -eq 800) '字重可选并映射到实际渲染粗细'
    $positionX=$type.GetMethod('ChromePositionX',36)
    $leftX=[double]$positionX.Invoke($form,@('左',[double]20,[double]400,[double]60))
    $centerX=[double]$positionX.Invoke($form,@('中',[double]20,[double]400,[double]60))
    $rightX=[double]$positionX.Invoke($form,@('右',[double]20,[double]400,[double]60))
    Assert-Reader ($leftX -eq 25 -and $centerX -eq 190 -and $rightX -eq 355) '页眉页脚左右位置向中间收进五像素'
    $opt.字重='常规'
    $lineWidth=$type.GetMethod('LineWidth',36)
    $opt.字矩=0;$width0=[double]$lineWidth.Invoke($form,@('AB'))
    $opt.字矩=10;$width1=[double]$lineWidth.Invoke($form,@('AB'))
    Assert-Reader ([Math]::Abs(($width1-$width0)-10) -lt 0.2) '字矩按字符间距增加行宽'
    $opt.字矩=0
    $paragraphText="甲`n乙`n丙`n丁`n戊"
    $opt.多行模式=$true;$opt.显示行数=4;$opt.阅读高度=0;$opt.行高=40;$opt.行间距=4;$opt.段矩=20;$opt.翻页方式='整页'
    Invoke-Reader Apply
    Invoke-Reader SetBook @('paragraph.txt',$paragraphText)
    Invoke-Reader Jump @(0)
    $offsets=Get-ReaderField rowOffsets
    $step=[int]$type.GetProperty('Step',36).GetValue($form)
    Assert-Reader ($offsets.Count -ge 3 -and $offsets[0] -eq 0 -and $offsets[1] -eq $step+20 -and $offsets[2] -eq 2*($step+20)) '段矩增加到段落之间且不改变首段位置'
    Invoke-Reader MoveDown
    Assert-Reader ((Get-ReaderField pos) -eq $paragraphText.IndexOf('丁')) '含段矩时整页翻动仍落到下一页首行'
    Invoke-Reader MoveUp
    Assert-Reader ((Get-ReaderField pos) -eq 0) '含段矩时向上整页翻动可返回上一页首行'
    $opt.段矩=0;$opt.行高=40;$opt.行间距=4
    Invoke-Reader Apply
    Invoke-Reader SetBook @('chapters.txt',$chapterText)
    $book=Get-ReaderField book;$book.SetAttributeValue('title','测试之书')
    Invoke-Reader Jump @(($secondChapter+2))
    $chrome=$type.GetMethod('ChromeValue',36)
    $bookName=$chrome.Invoke($form,@('书名'));$chapterName=$chrome.Invoke($form,@('章节'));$timeValue=$chrome.Invoke($form,@('时间'))
    $pageValue=$chrome.Invoke($form,@('页码'));$pagesValue=$chrome.Invoke($form,@('总页数'));$progressValue=$chrome.Invoke($form,@('阅读进度'))
    $chapterNo=$chrome.Invoke($form,@('章节序号'));$chapterTotal=$chrome.Invoke($form,@('章节总数'))
    Assert-Reader ($bookName -eq '测试之书' -and $chapterName -eq '第二章 继续' -and $timeValue -match '^\d{2}:\d{2}$' -and $pageValue -match '^\d+$' -and $pagesValue -match '^\d+$' -and $progressValue -match '%$' -and $chapterNo -eq '2' -and $chapterTotal -eq '3') '页眉页脚原有八种内容均能生成正确值'
    $chapterPageValue=$chrome.Invoke($form,@('目前页数/当前章页数'))
    Assert-Reader ($chapterPageValue -match '^\d+/\d+$') '页眉页脚可显示目前页数/当前章页数'
    $headerHeight=$form.Height
    $plainPage=Invoke-Reader PaintPage @($form.Width,$form.Height);$plainBytes=New-Object byte[] ($form.Width*$form.Height*4);$plainPage.CopyPixels($plainBytes,($form.Width*4),0)
    $opt.显示页眉=$true;$opt.页眉左='书名';$opt.显示页脚=$true;$opt.页脚右='阅读进度';Invoke-Reader Apply
    $chromePage=Invoke-Reader PaintPage @($form.Width,$form.Height);$chromeBytes=New-Object byte[] ($form.Width*$form.Height*4);$chromePage.CopyPixels($chromeBytes,($form.Width*4),0)
    $chromeChanged=$false;for($i=0;$i -lt $plainBytes.Length;$i++){if($plainBytes[$i] -ne $chromeBytes[$i]){$chromeChanged=$true;break}}
    Assert-Reader ($chromeChanged -and $form.Height -eq $headerHeight) '页眉页脚可独立绘制且不改变窗口边框高度'
    $opt.FontOutline=$false;$opt.FontShadow=$false;Invoke-Reader Apply
    $chromePlain=Invoke-Reader PaintPage @($form.Width,$form.Height);$chromePlainBytes=New-Object byte[] ($form.Width*$form.Height*4);$chromePlain.CopyPixels($chromePlainBytes,($form.Width*4),0)
    $headerBand=[int]$type.GetProperty('HeaderBand',36).GetValue($form);$footerBand=[int]$type.GetProperty('FooterBand',36).GetValue($form)
    $edge=$m+(Get-ReaderField padTop)+$headerBand;$bottomStart=$form.Height-$m-(Get-ReaderField padBottom)-$footerBand
    $bandsDiffer={
        param([byte[]]$left,[byte[]]$right)
        $stride=$form.Width*4
        foreach($y in @(0..($edge-1))+@($bottomStart..($form.Height-1))){
            $start=$y*$stride
            for($x=0;$x -lt $stride;$x++){if($left[$start+$x] -ne $right[$start+$x]){return $true}}
        }
        return $false
    }
    $opt.FontOutline=$true;Invoke-Reader Apply
    $chromeOutline=Invoke-Reader PaintPage @($form.Width,$form.Height);$chromeOutlineBytes=New-Object byte[] ($form.Width*$form.Height*4);$chromeOutline.CopyPixels($chromeOutlineBytes,($form.Width*4),0)
    Assert-Reader (& $bandsDiffer $chromePlainBytes $chromeOutlineBytes) '页眉页脚同步应用字体描边'
    $opt.FontOutline=$false;$opt.FontShadow=$true;Invoke-Reader Apply
    $chromeShadow=Invoke-Reader PaintPage @($form.Width,$form.Height);$chromeShadowBytes=New-Object byte[] ($form.Width*$form.Height*4);$chromeShadow.CopyPixels($chromeShadowBytes,($form.Width*4),0)
    Assert-Reader (& $bandsDiffer $chromePlainBytes $chromeShadowBytes) '页眉页脚同步应用字体阴影'
    $opt.FontShadow=$false;Invoke-Reader Apply
    $opt.页眉左='';$opt.页眉中='书名';$opt.页眉右='章节';$opt.页脚左='阅读进度';$opt.页脚中='页码';$opt.页脚右='总页数';Invoke-Reader Apply
    $positionedPage=Invoke-Reader PaintPage @($form.Width,$form.Height);$positionBytes=New-Object byte[] ($form.Width*$form.Height*4);$positionedPage.CopyPixels($positionBytes,($form.Width*4),0)
    $positionChanged=$false;for($i=0;$i -lt $chromeBytes.Length;$i++){if($chromeBytes[$i] -ne $positionBytes[$i]){$positionChanged=$true;break}}
    Assert-Reader ($positionChanged -and $opt.页眉中 -eq '书名' -and $opt.页眉右 -eq '章节' -and $opt.页脚左 -eq '阅读进度' -and $opt.页脚中 -eq '页码' -and $opt.页脚右 -eq '总页数') '页眉页脚六个槽位可分别选择左、中、右位置'
    Invoke-Reader SetBook @('large-header.txt',('甲乙丙丁戊'*100000))
    $largeWatch=[Diagnostics.Stopwatch]::StartNew();$largePages=$chrome.Invoke($form,@('总页数'));$largeWatch.Stop()
    Assert-Reader ($largePages -match '^\d+$' -and [int]$largePages -gt 1 -and $largeWatch.ElapsedMilliseconds -lt 1000) '大文件页眉页脚页码统计保持快速响应'
    Assert-Reader ($chrome.Invoke($form,@('目前页数/当前章页数')) -eq "1/$largePages") '无章节时当前章页数按全书页数计算'
    $opt.显示页眉=$false;$opt.显示页脚=$false;Invoke-Reader Apply
    $savedFont=$opt.字体;$savedFontPoints=$opt.字体点数;$fontFile=[string]"$env:windir\Fonts\arial.ttf"
    $fontArguments=[object[]]@($opt,$fontFile,$null)
    $fontApplied=$type.GetMethod('ApplyFontFile',36).Invoke($form,$fontArguments)
    Assert-Reader ($fontApplied -and $opt.字体文件 -eq $fontFile -and $opt.字体.Name -match 'Arial') '可从字体文件导入字体'
    Invoke-Reader Apply
    $fontCopy=[Activator]::CreateInstance($type,@("$state"))
    try {
        $reloadedFont=$type.GetField('opt',36).GetValue($fontCopy)
        Assert-Reader ($reloadedFont.字体文件 -eq $fontFile -and $reloadedFont.字体.Name -match 'Arial') '导入字体路径和字体族可重载'
    } finally {$fontCopy.Dispose()}
    $opt.字体=$savedFont;$opt.字体点数=$savedFontPoints;$opt.字体文件="";Invoke-Reader Apply
    Invoke-Reader SetBook @('timer.txt',((1..120) -join [char]10))
    Invoke-Reader Jump @(0)
    $units=$type.Assembly.GetType('TimeUnit')
    $ms=$type.GetMethod('Milliseconds',40)
    Assert-Reader ($ms.Invoke($null,@(2,[Enum]::Parse($units,'分'))) -eq 120000 -and $ms.Invoke($null,@(1000,[Enum]::Parse($units,'时'))) -eq 3600000000L) '分钟与小时按 64 位毫秒计算'
    $opt.自动隐藏=300
    $opt.隐藏单位='毫秒'
    $opt.自动关闭=1
    $opt.关闭单位='秒'
    Invoke-Reader Apply
    Invoke-Reader StartIdle
    Wait-Reader 190
    Invoke-Reader MoveRight
    Wait-Reader 180
    Assert-Reader $form.Visible '翻页重置计时'
    $opt.自动关闭=2
    Invoke-Reader UpdateDeadlines
    Send-ReaderMouse Move 110 40
    Wait-Reader 190
    Assert-Reader (!$form.Visible -and !$form.IsDisposed) '仅鼠标移动不重置计时，先隐藏'
    Wait-Reader 1250
    Assert-Reader (!$form.IsDisposed) '调整关闭时间不重置隐藏，关闭前仍在运行'
    Wait-Reader 640
    Assert-Reader ($form.IsDisposed -and (Test-Path $state)) '隐藏不重置关闭计时，自动保存退出'
} finally {
    $form.Dispose()
    $other.Dispose()
    Remove-Item -LiteralPath $folder -Recurse -Force
}
