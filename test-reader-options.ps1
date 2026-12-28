Set-Location $PSScriptRoot
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,PresentationFramework,PresentationCore,WindowsBase
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ShortcutMouseProbe
{
    [DllImport("user32.dll")]
    public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")]
    public static extern int GetWindowLong(IntPtr window, int index);
}
'@
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path 'build\app\MoXing.App.exe'))
$type=$assembly.GetType('Strip')
$folder=Join-Path $env:TEMP ('MoXingOptions-'+[guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $folder)
$form=[Activator]::CreateInstance($type,@("$folder\state.xml"))
function Invoke-Reader($name,[object[]]$arguments=@()){$type.GetMethod($name,36).Invoke($form,$arguments)}
function Field($name){$type.GetField($name,36).GetValue($form)}
function Check($ok,$name){if(!$ok){throw $name};Write-Host "PASS $name"}
function Pump{[Windows.Forms.Application]::DoEvents()}
function Choose($key,$index){
    $control=$view.Fields[$key]
    if($control -is [ReaderStyle.Dropdown]){$control.GetType().GetMethod('Choose',36).Invoke($control,@([int]$index))}
    else{$control.Selected=[int]$index;$control.GetType().GetField('Changed',36).GetValue($control).Invoke([int]$index)}
}
function Toggle($key,$on){$control=$view.Fields[$key];$control.IsOn=$on;$control.GetType().GetField('Toggled',36).GetValue($control).Invoke($control,[EventArgs]::Empty)}
function Pixel($bitmap,$x,$y){
    $bytes=New-Object byte[] 4
    $bitmap.CopyPixels([Windows.Int32Rect]::new([int]$x,[int]$y,1,1),$bytes,4,0)
    return ($bytes[2] -eq 255 -and $bytes[1] -eq 0 -and $bytes[0] -eq 0)
}
function PixelAt($bitmap,$x,$y){
    $bytes=New-Object byte[] 4
    $bitmap.CopyPixels([Windows.Int32Rect]::new([int]$x,[int]$y,1,1),$bytes,4,0)
    return [Drawing.Color]::FromArgb($bytes[3],$bytes[2],$bytes[1],$bytes[0])
}
function Get-LogicalNodes($root){
    $root
    if($root -is [Windows.Controls.Panel]){foreach($child in $root.Children){Get-LogicalNodes $child}}
    elseif($root -is [Windows.Controls.Border]){if($root.Child){Get-LogicalNodes $root.Child}}
    elseif($root -is [Windows.Controls.ContentControl] -and $root.Content -is [Windows.DependencyObject]){Get-LogicalNodes $root.Content}
}
function Test-Descendant($node,$ancestor){while($node){if([Object]::ReferenceEquals($node,$ancestor)){return $true};$node=$node.Parent};return $false}
$legacyState="$folder\legacy-tray.xml"
'<state option显示托盘图标="False" />' | Set-Content -LiteralPath $legacyState -Encoding UTF8
$legacy=[Activator]::CreateInstance($type,@($legacyState))
try{
    $legacyOptions=$type.GetField('opt',36).GetValue($legacy)
    Check ($legacyOptions.显示托盘图标) '每次启动时显示托盘图标都默认开启'
    $legacyOptions.显示托盘图标=$false
    $type.GetMethod('Apply',36).Invoke($legacy,@())
    $legacyTray=$type.GetField('tray',36).GetValue($legacy)
    Check (!$legacyOptions.显示托盘图标 -and !$legacyTray.Visible) '同一次运行期间保留用户手动关闭状态'
    $type.GetMethod('Save',36).Invoke($legacy,@())
}finally{$type.GetMethod('Shutdown',36).Invoke($legacy,@());$legacy.Dispose()}
$persisted=[Activator]::CreateInstance($type,@($legacyState))
try{
    $persistedOptions=$type.GetField('opt',36).GetValue($persisted)
    Check ($persistedOptions.显示托盘图标) '关闭后再次启动软件仍恢复托盘图标默认开启'
}finally{$type.GetMethod('Shutdown',36).Invoke($persisted,@());$persisted.Dispose()}
$dialog=$null
try{
    $opt=Field opt;$opt.鼠标移出隐藏正文=$false;$opt.启动边线=$false
    $form.Show();Invoke-Reader Apply;Pump
    $middleProbe=$type.GetMethod('MakeMouseShortcut',40).Invoke($null,@([Windows.Forms.Keys]::None,4))
    $opt.快捷命令='window-topmost='+([int]$middleProbe);Invoke-Reader Apply;$beforeTopMost=$form.TopMost
    [ShortcutMouseProbe]::mouse_event(0x20,0,0,0,[UIntPtr]::Zero);Start-Sleep -Milliseconds 70
    [ShortcutMouseProbe]::mouse_event(0x40,0,0,0,[UIntPtr]::Zero)
    for($probe=0;$probe -lt 12;$probe++){Pump;Start-Sleep -Milliseconds 20}
    Check ($form.TopMost -ne $beforeTopMost) '鼠标中键全局快捷键可触发命令'
    $opt.快捷命令='';$form.TopMost=$beforeTopMost;Invoke-Reader Apply
    $opt.鼠标移出隐藏正文=$true;$opt.鼠标移入按键='Ctrl'
    $type.GetField('mouseOver',36).SetValue($form,$false);Invoke-Reader Apply
    $visibility=@{Seen=$false;Visible=$false;ContentHidden=$true;MouseAway=$true;Editing=$false}
    $visibilityWatch=[Windows.Forms.Timer]::new();$visibilityWatch.Interval=60
    $visibilityTick={
        $v=$type.GetField('settingsView',36).GetValue($form)
        if($v){
            $visibility.Seen=$true
            $visibility.Visible=$form.Visible
            $visibility.ContentHidden=[bool]$type.GetProperty('ContentHidden',36).GetValue($form)
            $visibility.MouseAway=[bool]$type.GetField('mouseAwayHidden',36).GetValue($form)
            $visibility.Editing=[bool]$type.GetField('editing',36).GetValue($form)
            $visibilityWatch.Stop();$v.Dialog.Close()
        }
    }.GetNewClosure()
    $visibilityWatch.add_Tick($visibilityTick);$visibilityWatch.Start()
    Invoke-Reader Settings
    $visibilityWatch.Dispose()
    Check ($visibility.Seen -and $visibility.Visible -and !$visibility.ContentHidden -and !$visibility.MouseAway -and $visibility.Editing) '设置打开时主界面保持常显且不会被移出隐藏'
    Check ($type.GetField('mouseAwayHidden',36).GetValue($form)) '关闭设置后恢复移出隐藏状态'
    $type.GetField('mouseAwayHidden',36).SetValue($form,$false)
    $type.GetField('mouseOver',36).SetValue($form,$false)
    Invoke-Reader HideReader
    $manualVisibility=@{Seen=$false;Visible=$false;ContentHidden=$true}
    $manualWatch=[Windows.Forms.Timer]::new();$manualWatch.Interval=60
    $manualTick={
        $v=$type.GetField('settingsView',36).GetValue($form)
        if($v){
            $manualVisibility.Seen=$true;$manualVisibility.Visible=$form.Visible
            $manualVisibility.ContentHidden=[bool]$type.GetProperty('ContentHidden',36).GetValue($form)
            $manualWatch.Stop();$v.Dialog.Close()
        }
    }.GetNewClosure()
    $manualWatch.add_Tick($manualTick);$manualWatch.Start()
    Invoke-Reader Settings
    $manualWatch.Dispose()
    Check ($manualVisibility.Seen -and $manualVisibility.Visible -and !$manualVisibility.ContentHidden) '从手动隐藏状态打开设置时临时显示主界面'
    Check (!$form.Visible -and [bool]$type.GetField('userAwayHidden',36).GetValue($form)) '关闭设置后恢复手动隐藏状态'
    $type.GetField('userAwayHidden',36).SetValue($form,$false);$type.GetField('mouseAwayHidden',36).SetValue($form,$false)
    $opt=Field opt
    $opt.鼠标移出隐藏正文=$false;$opt.鼠标移入按键='None';$form.Show();Invoke-Reader Apply
    $source="甲`n`n  乙`r`n丙`n　丁"+[char]::ConvertFromUtf32(0x1F600)+('连续内容测试'*80)
    Invoke-Reader SetBook @('continuous-test',$source)
    $opt.不留空行=$true;$opt.自动换行=$false;$opt.多行模式=$true;$opt.显示行数=3;$opt.阅读高度=0;$opt.段矩=20
    Invoke-Reader Apply
    $actual=[Text.StringBuilder]::new();$at=0;$boundaries=[Collections.Generic.List[int]]::new()
    while($at -lt $source.Length){
        $boundaries.Add($at)
        $rowsField=$type.GetField('rows',36).GetValue($form)
        $rowsField.Clear();$type.GetField('rowIds',36).GetValue($form).Clear()
        $next=Invoke-Reader LayoutRow @($at,$true)
        Check ($next -gt $at) '连续排版每行前进'
        [void]$actual.Append($rowsField[0]);$at=$next
    }
    $expected=$source -replace '[\r\n]+[\s　]*',''
    Check ($actual.ToString() -ceq $expected -and (Field body) -ceq $source) '连续排版跨段拼接，保留全部文字、表情和原始偏移'
    for($i=1;$i -lt $boundaries.Count;$i++){
        Check ((Invoke-Reader PreviousRowStartForPage @($boundaries[$i])) -eq $boundaries[$i-1]) '连续排版反向翻页边界一致'
        Check ((Invoke-Reader AdvanceToRow @($boundaries[$i])) -eq $type.GetProperty('Step',36).GetValue($form)) '连续排版不插入段距'
    }
    Invoke-Reader Jump @(17);$savedPos=Field pos
    $opt.不留空行=$false;$opt.自动换行=$true;Invoke-Reader Apply
    Check ((Field pos) -eq $savedPos -and (Field body) -ceq $source) '切回自动换行保留原阅读位置'

    Invoke-Reader SetBook @('progress-test',('正文'*100))
    $opt.显示进度条=$true;$opt.进度条高度=8;$opt.进度条颜色=[Drawing.Color]::Red;$opt.进度条不透明度=100
    $opt.背景色=[Drawing.Color]::White;$opt.不透明度=100;$opt.文字不透明度=0
    foreach($side in @('上','下','左','右')){
        $vertical=$side -in @('左','右');$opt.进度条位置=$side
        foreach($reverse in @($false,$true)){
            $opt.进度条方向=if($vertical){if($reverse){'从下到上'}else{'从上到下'}}else{if($reverse){'从右到左'}else{'从左到右'}}
            Invoke-Reader Apply;Invoke-Reader Jump @(50)
            $bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
            $m=Field marginTop;$ml=Field marginLeft;$mr=Field marginRight;$mb=Field marginBottom
            $panelW=$form.Width-$ml-$mr;$panelH=$form.Height-$m-$mb
            $progressPadding=Field $(if($vertical){if($side -eq '左'){'padLeft'}else{'padRight'}}else{if($side -eq '上'){'padTop'}else{'padBottom'}})
            Check ($progressPadding -ge ([int][Math]::Ceiling($opt.进度条高度)+4)) "进度条 $side 为正文预留边距、避免遮挡"
            if($vertical){
                $x=if($side -eq '左'){$m+6}else{$m+$panelW-6}
                $a=@($x,($m+2+($panelH-4)*0.1));$b=@($x,($m+2+($panelH-4)*0.9))
            }else{
                $y=if($side -eq '上'){$m+6}else{$m+$panelH-6}
                $left=$m+(Field padLeft)+5;$width=$type.GetProperty('ContentWidth',36).GetValue($form)-10
                $a=@(($left+$width*0.1),$y);$b=@(($left+$width*0.9),$y)
            }
            Check ((Pixel $bitmap $a[0] $a[1]) -eq !$reverse -and (Pixel $bitmap $b[0] $b[1]) -eq $reverse) "进度条 $side / $($opt.进度条方向) 实际填充方向"
            Invoke-Reader Jump @(0);$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
            Check (!(Pixel $bitmap $a[0] $a[1]) -and !(Pixel $bitmap $b[0] $b[1])) '零进度没有已填充色'
            Invoke-Reader Jump @(199);$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
            Check ((Pixel $bitmap $a[0] $a[1]) -and (Pixel $bitmap $b[0] $b[1])) '满进度覆盖两端'
        }
    }
    $opt.进度条位置='下';$opt.进度条方向='从左到右';$opt.进度条跟随文字透明度=$true;$opt.文字不透明度=0;Invoke-Reader Apply;Invoke-Reader Jump @(50)
    $bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    Check (!(Pixel $bitmap ($m+(Field padLeft)+5+($type.GetProperty('ContentWidth',36).GetValue($form)-10)*0.1) ($form.Height-$m-6))) '进度条跟随文字透明度后随文字透明度隐藏'
    $opt.文字不透明度=50;Invoke-Reader Apply;$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $progressPixel=New-Object byte[] 4;$bitmap.CopyPixels([Windows.Int32Rect]::new([int]($m+(Field padLeft)+5+($type.GetProperty('ContentWidth',36).GetValue($form)-10)*0.1),[int]($form.Height-$m-6),1,1),$progressPixel,4,0)
    Check ($progressPixel[2] -gt 240 -and $progressPixel[1] -gt 100 -and $progressPixel[1] -lt 160) '进度条实际使用文字透明度混合绘制'
    $opt.进度条跟随文字透明度=$false;$opt.进度条不透明度=100;$opt.文字不透明度=0;Invoke-Reader Apply;$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    Check (Pixel $bitmap ($m+(Field padLeft)+5+($type.GetProperty('ContentWidth',36).GetValue($form)-10)*0.1) ($form.Height-$m-6)) '取消跟随后进度条恢复独立不透明度'
    $opt.显示进度条=$false;$opt.背景跟随文字透明度=$true;$opt.不透明度=100;$opt.文字不透明度=50;Invoke-Reader Apply;$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $backgroundPixel=New-Object byte[] 4;$bitmap.CopyPixels([Windows.Int32Rect]::new([int]($form.Width/2),[int]($form.Height-$m-2),1,1),$backgroundPixel,4,0)
    Check ($backgroundPixel[3] -ge 120 -and $backgroundPixel[3] -le 135) '背景跟随文字透明度实际改变背景 Alpha'
    $opt.背景跟随文字透明度=$false;$opt.文字不透明度=0;Invoke-Reader Apply
    $opt.显示进度条=$false;$opt.不透明度=0;$opt.阅读边框=$true;$opt.阅读边框高度=2;$opt.阅读边框颜色=[Drawing.Color]::Red;$opt.阅读边框不透明度=100;$opt.阅读边框跟随文字透明度=$false;$opt.边框隐藏常显=$true
    Invoke-Reader Apply;Invoke-Reader HideReader
    $bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height);$borderPixel=PixelAt $bitmap ([int]($form.Width/2)) ([int]((Field marginTop)+1))
    Check ($form.Visible -and (Field userAwayHidden) -and $borderPixel.R -gt 200 -and $borderPixel.G -lt 80 -and $borderPixel.A -gt 200) '隐藏主界面后背景边框线可保持显示'
    Invoke-Reader RestoreReader;Pump
    $opt.边框隐藏常显=$false;Invoke-Reader Apply;Invoke-Reader HideReader
    Check (!$form.Visible) '隐藏常显关闭时主界面仍按原方式完全隐藏'
    Invoke-Reader RestoreReader;Pump
    $opt.阅读边框=$false;$opt.隐藏常显模式='主界面像素';$opt.隐藏常显像素='0.5,0.5';$opt.隐藏常显颜色=[Drawing.Color]::Blue
    Invoke-Reader Apply;Invoke-Reader HideReader
    $bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height);$pixel=PixelAt $bitmap ([int]($form.Width/2)) ([int]($form.Height/2))
    Check ($form.Visible -and $pixel.B -gt 200 -and $pixel.R -lt 40 -and $pixel.A -gt 200) '隐藏主界面后可常显所选像素点并使用自定义颜色'
    $opt.隐藏常显不透明度=50;Invoke-Reader Apply;$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height);$pixel=PixelAt $bitmap ([int]($form.Width/2)) ([int]($form.Height/2))
    Check ($pixel.A -ge 120 -and $pixel.A -le 135 -and $pixel.B -ge 100 -and $pixel.B -le 150) '主界面常显像素支持透明度调整'
    $opt.隐藏常显不透明度=100;Invoke-Reader Apply
    $opt.隐藏常显像素粗细=5;Invoke-Reader Apply;$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height);$pixel=PixelAt $bitmap ([int]($form.Width/2)+2) ([int]($form.Height/2)+2)
    Check ($pixel.B -gt 200 -and $pixel.R -lt 40) '主界面常显像素粗细可调'
    $opt.隐藏常显像素粗细=1;Invoke-Reader Apply
    Invoke-Reader RestoreReader;Pump
    $overlayImage="$folder\overlay.png";$bitmapSource=New-Object Drawing.Bitmap 4,4
    try{for($iy=0;$iy -lt 4;$iy++){for($ix=0;$ix -lt 4;$ix++){$bitmapSource.SetPixel($ix,$iy,[Drawing.Color]::Magenta)}};$bitmapSource.Save($overlayImage,[Drawing.Imaging.ImageFormat]::Png)}finally{$bitmapSource.Dispose()}
    $opt.隐藏常显模式='自定义图片';$opt.隐藏常显图片=$overlayImage;Invoke-Reader Apply;Invoke-Reader HideReader
    $bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height);$pixel=PixelAt $bitmap ([int]($form.Width/2)) ([int]($form.Height/2))
    Check ($form.Visible -and $pixel.R -gt 200 -and $pixel.B -gt 200 -and $pixel.G -lt 50) '隐藏主界面后可常显自定义图片'
    $opt.隐藏常显图片区域='0.25,0.25,0.2,0.2';$opt.隐藏常显图片大小=50;Invoke-Reader Apply;$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $pixel=PixelAt $bitmap ([int]($form.Width*0.35)) ([int]($form.Height*0.35));$outside=PixelAt $bitmap ([int]($form.Width*0.7)) ([int]($form.Height*0.7))
    Check ($pixel.R -gt 200 -and $pixel.B -gt 200 -and $outside.A -le 1) '自定义图片显示区域和大小可微调并按区域裁剪'
    Invoke-Reader RestoreReader;Pump
    $opt.隐藏常显模式='关闭';$opt.隐藏常显图片='';$opt.隐藏常显图片区域='0,0,1,1';$opt.隐藏常显图片大小=100;$opt.隐藏常显像素='';$opt.隐藏常显不透明度=100;$opt.不透明度=100;Invoke-Reader Apply
    $opt.透明度滚轮步长=2.5;$opt.不透明度=50
    [void](Invoke-Reader AdjustBackgroundOpacity @(120));Check ($opt.不透明度 -eq 52.5) 'Ctrl 滚轮应用自定义 2.5 步长'
    [void](Invoke-Reader AdjustBackgroundOpacity @(-120));Check ($opt.不透明度 -eq 50) 'Ctrl 滚轮反向恢复'
    $opt.不透明度=99;[void](Invoke-Reader AdjustBackgroundOpacity @(120));Check ($opt.不透明度 -eq 100) 'Ctrl 滚轮上限保持 100'

    $largeText=('向上翻页性能回归'*11250)
    foreach($continuous in @($false,$true)){
        Invoke-Reader SetBook @("reverse-$continuous",$largeText)
        $opt.不留空行=$continuous;$opt.自动换行=!$continuous;$opt.多行模式=$true;$opt.显示行数=3;$opt.阅读高度=0
        $opt.翻页方式='整页';Invoke-Reader Apply;Invoke-Reader Jump @([int]($largeText.Length/2))
        $beforeMove=(Field pos);$scrollWatch=[Diagnostics.Stopwatch]::StartNew()
        Invoke-Reader MoveUp;$scrollWatch.Stop()
        Check ((Field pos) -lt $beforeMove -and $scrollWatch.ElapsedMilliseconds -lt 3000) "$(if($continuous){'不留空行'}else{'自动换行'})长文上滚快速返回且不卡死 ($($scrollWatch.ElapsedMilliseconds) ms)"
    }
    $opt=Field opt;$opt.不留空行=$false;$opt.自动换行=$true;$opt.多行模式=$true;$opt.显示行数=3;Invoke-Reader Apply
    Invoke-Reader Jump @([int]($largeText.Length/2))
    $type.GetField('editing',36).SetValue($form,$true)
    $view=[Activator]::CreateInstance($type.GetNestedType('SettingsView',32),@($form,$opt.Copy(),$false,$false))
    $dialog=$view.Dialog;$dialog.Show();Pump
    Toggle '不留空行' $true;Pump
    $beforeMove=(Field pos);$scrollWatch=[Diagnostics.Stopwatch]::StartNew();Invoke-Reader MoveUp;$scrollWatch.Stop()
    Check ($view.Draft.不留空行 -and (Field pos) -lt $beforeMove -and $scrollWatch.ElapsedMilliseconds -lt 1000) "设置中开启不留空行后主界面上滚不卡顿 ($($scrollWatch.ElapsedMilliseconds) ms)"
    $dialog.Close();$dialog=$null;$type.GetField('editing',36).SetValue($form,$false);$opt=Field opt

    $opt.多行模式=$false;$opt.显示行数=6;Invoke-Reader Apply
    $type.GetField('editing',36).SetValue($form,$true)
    $view=[Activator]::CreateInstance($type.GetNestedType('SettingsView',32),@($form,$opt.Copy(),$false,$false))
    $dialog=$view.Dialog;$dialog.Show();$view.SelectPage(1);Pump
    Check ([double]::Parse($view.Fields['显示行数'].Text) -eq 1) '单行状态打开设置时正文高度显示一行'
    $hintRows=$view.GetType().GetField('rows',36).GetValue($view)
    $missingHints=@($hintRows.Keys | Where-Object {!$hintRows[$_].ToolTip})
    Check ($missingHints.Count -eq 0) '所有设置项均提供简洁悬浮提示'
    $readingCaption=@($view.GetType().GetField('pages',36).GetValue($view)[1].Children | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '正文区域'})
    Check ($hintRows['阅读边框'].Children[0].Text -eq '背景边框线' -and $hintRows['显示行数'].Children[0].Text -eq '正文高度' -and $readingCaption.Count -eq 1) '阅读区域文案已改为正文区域和背景边框线'
    $toggleFields=@($view.Fields.Values | Where-Object {$_ -is [ReaderStyle.ToggleSwitch]})
    $delayedSwitches=@($toggleFields | Where-Object {$_.HasAnimatedProperties -or [double]$_.GetValue([ReaderStyle.ToggleSwitch]::KnobProperty) -ne $(if($_.IsOn){1.0}else{0.0})})
    Check ($toggleFields.Count -gt 0 -and $delayedSwitches.Count -eq 0) '开关初始状态直接定位、不创建延迟滑动动画'
    $settingPages=$view.GetType().GetField('pages',36).GetValue($view)
    $longNotes=@($settingPages | ForEach-Object { $_.Children } | Where-Object { $_ -is [Windows.Controls.TextBlock] -and $_.TextWrapping -eq [Windows.TextWrapping]::Wrap })
    Check ($longNotes.Count -eq 0) '功能说明已移入悬浮提示、不再常驻占用页面'
    $restoredChoiceKeys=@('翻页方式','自动翻页方式','滚轮控制','鼠标移入按键','隐藏单位','关闭单位')
    Check (@($restoredChoiceKeys | Where-Object {$view.Fields[$_] -isnot [ReaderStyle.Segmented]}).Count -eq 0) '已恢复上一版分段选择控件'
    $restoredTurnItems=$view.Fields['翻页方式'].GetType().GetField('items',36).GetValue($view.Fields['翻页方式'])
    Check ((@($restoredTurnItems | ForEach-Object {$_.Child.Text})-join ',') -eq '按行,整页,滚动,擦除') '恢复后的翻页模式选项完整'
    $followControls=@{'下划线跟随文字透明度'='下划线不透明度';'背景跟随文字透明度'='不透明度';'FontOutlineFollowText'='FontOutlineOpacity';'FontShadowFollowText'='FontShadowOpacity';'进度条跟随文字透明度'='进度条不透明度';'擦除线跟随文字透明度'='擦除线不透明度';'阅读边框跟随文字透明度'='阅读边框不透明度'}
    Check (@($followControls.Keys | Where-Object {$view.Fields[$_] -isnot [Windows.Controls.CheckBox]}).Count -eq 0) '所有独立不透明度控件均提供跟随文字透明度复选框'
    $view.Draft.文字不透明度=37;$view.GetType().GetMethod('Preview',36).Invoke($view,@());$opacityValue=$type.GetMethod('OpacityValue',36)
    Check (@($followControls.Keys | Where-Object {[double]$opacityValue.Invoke($form,@($true,84.0)) -ne 37 -or [double]$opacityValue.Invoke($form,@($false,84.0)) -ne 84}).Count -eq 0) '跟随与独立不透明度取值正确'
    $allSettingNodes=@($settingPages | ForEach-Object {Get-LogicalNodes $_})
    $allFoldHeaders=@($allSettingNodes | Where-Object {$_.GetType().Name -eq 'FoldHeader'})
    $findFold={param($name) @($allFoldHeaders | Where-Object {$_.Text -eq $name})[0]}
    $lookChildren=$settingPages[1].Children
    $textUnit=$lookChildren[$lookChildren.IndexOf((@($lookChildren | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '文字'})[0]))+1]
    $underlineHeader=& $findFold '下划线';$underlinePanel=$underlineHeader.Parent.Children[$underlineHeader.Parent.Children.IndexOf($underlineHeader)+1]
    Check ((Test-Descendant $underlineHeader $textUnit) -and (Test-Descendant (& $findFold '字体描边') $textUnit) -and (Test-Descendant (& $findFold '字体阴影') $textUnit)) '下划线、字体描边、字体阴影归入文字单元'
    $readingHeader=@($lookChildren | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '正文区域'})[0]
    $readingUnit=$lookChildren[$lookChildren.IndexOf($readingHeader)+1]
    Check ((Test-Descendant (& $findFold '内容边距（像素）') $readingUnit) -and (Test-Descendant (& $findFold '进度条') $readingUnit) -and (Test-Descendant (& $findFold '启动边线提示') $readingUnit)) '内容边距、进度条、启动边线提示归入正文区域单元'
    $hiddenHeader=& $findFold '隐藏后常显';$marginHeader=& $findFold '内容边距（像素）'
    Check ((Test-Descendant $hiddenHeader $readingUnit) -and $hiddenHeader.Parent.Children.IndexOf($hiddenHeader) -lt $hiddenHeader.Parent.Children.IndexOf($marginHeader) -and $hintRows['边框隐藏常显'].Children[0].Text -eq '边框线常显') '边框线常显和隐藏图案五类设置归入隐藏后常显并位于内容边距上方'
    $syncMargin=$view.Fields['留白同步调整'];$marginBars=$view.GetType().GetField('sliderBars',36).GetValue($view)
    Check ($syncMargin -is [Windows.Controls.CheckBox] -and $syncMargin.IsChecked -and !$hintRows['上留白'].IsEnabled -and $marginBars['四周留白'].IsEnabled) '四周透明留白默认同步，下方上下左右控件变灰'
    $view.Fields['四周留白'].Text='20';Pump
    Check ($view.Draft.上留白 -eq 20 -and $view.Draft.下留白 -eq 20 -and $view.Draft.左留白 -eq 20 -and $view.Draft.右留白 -eq 20 -and (Field marginTop) -eq 20) '同步调整四周透明留白同时更新四个方向'
    $syncMargin.IsChecked=$false;$syncMargin.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent));Pump
    Check (!$view.Draft.留白同步调整 -and $hintRows['上留白'].IsEnabled -and !$marginBars['四周留白'].IsEnabled -and $marginBars['上留白'].IsEnabled) '取消同步后启用上下左右独立调整'
    $view.Fields['上留白'].Text='30';$view.Fields['下留白'].Text='21';$view.Fields['左留白'].Text='18';$view.Fields['右留白'].Text='15';Pump
    Check ($view.Draft.四周留白 -eq 30 -and (Field marginTop) -eq 30 -and (Field marginBottom) -eq 21 -and (Field marginLeft) -eq 18 -and (Field marginRight) -eq 15) '上下左右透明留白可分别生效'
    $marginBitmap=Invoke-Reader PaintPage @($form.Width,$form.Height);$probe=New-Object byte[] 4
    $marginBitmap.CopyPixels([Windows.Int32Rect]::new(8,[int]($form.Height/2),1,1),$probe,4,0);$leftClear=$probe[3]
    $marginBitmap.CopyPixels([Windows.Int32Rect]::new((Field marginLeft)+20,[int]($form.Height/2),1,1),$probe,4,0);$leftInside=$probe[3]
    $marginBitmap.CopyPixels([Windows.Int32Rect]::new([int]($form.Width/2),6,1,1),$probe,4,0);$topClear=$probe[3]
    $marginBitmap.CopyPixels([Windows.Int32Rect]::new([int]($form.Width/2),[int]($form.Height-6),1,1),$probe,4,0);$bottomClear=$probe[3]
    Check ($leftClear -le 1 -and $topClear -le 1 -and $bottomClear -le 1 -and $leftInside -gt 200) '非对称透明留白在窗口四边正确绘制和命中'
    $syncMargin.IsChecked=$true;$syncMargin.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent));Pump
    Check ($view.Draft.留白同步调整 -and $view.Draft.上留白 -eq 30 -and $view.Draft.下留白 -eq 30 -and $view.Draft.左留白 -eq 30 -and $view.Draft.右留白 -eq 30 -and !$hintRows['上留白'].IsEnabled) '重新勾选同步后以上方数值统一四边'
    $view.Fields['四周留白'].Text='16';Pump
    $customHeader=@($lookChildren | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '自定义界面'})[0]
    $customUnit=$lookChildren[$lookChildren.IndexOf($customHeader)+1]
    $customMembers=@('日间模板','黑夜模板','调整效果预览','界面与按钮','导航与标签','我的配色')
    Check (@($customMembers | Where-Object {!(Test-Descendant (& $findFold $_) $customUnit)}).Count -eq 0) '六个自定义配色分组全部归入自定义界面单元'
    Check ($view.Fields.ContainsKey('隐藏常显模式') -and $view.Fields.ContainsKey('隐藏常显图片') -and $view.Fields.ContainsKey('隐藏常显图片区域') -and $view.Fields.ContainsKey('隐藏常显图片大小') -and $view.Fields.ContainsKey('隐藏常显像素') -and $view.Fields.ContainsKey('隐藏常显像素粗细') -and $view.Fields.ContainsKey('隐藏常显颜色') -and $view.Fields.ContainsKey('隐藏常显不透明度') -and $view.Draft.隐藏常显模式 -eq '关闭' -and !$hintRows['隐藏常显图片'].IsEnabled -and !$hintRows['隐藏常显图片区域'].IsEnabled -and !$hintRows['隐藏常显图片大小'].IsEnabled -and !$hintRows['隐藏常显像素'].IsEnabled -and !$hintRows['隐藏常显不透明度'].IsEnabled) '隐藏后常显面板提供边框线常显、图片、显示区域、显示大小、主界面像素、粗细、颜色和不透明度设置'
    Choose '隐藏常显模式' 1;Check ($hintRows['隐藏常显图片'].IsEnabled -and $hintRows['隐藏常显图片区域'].IsEnabled -and $hintRows['隐藏常显图片大小'].IsEnabled -and !$hintRows['隐藏常显像素'].IsEnabled -and !$hintRows['隐藏常显颜色'].IsEnabled -and $hintRows['隐藏常显不透明度'].IsEnabled) '选择自定义图片后启用图片路径、显示区域、显示大小与不透明度设置'
    $view.Fields['隐藏常显图片'].Text=$overlayImage;$view.Draft.隐藏常显图片区域='0.2,0.2,0.4,0.4';$view.Draft.隐藏常显图片大小=80;$view.Draft.隐藏常显图片裁剪='0,0,1,1'
    $view.GetType().GetMethod('Preview',36).Invoke($view,@());Pump
    $transparentStyle=[ShortcutMouseProbe]::GetWindowLong($form.Handle,-20)
    Check ([bool](Field previewHiddenOverlay) -and [bool]$type.GetProperty('ContentHidden',36).GetValue($form) -and ($transparentStyle -band 0x20) -ne 0 -and $view.Fields.ContainsKey('隐藏常显图片裁剪')) '调整图片显示区域、大小或裁剪时主界面临时隐藏并以鼠标穿透方式实时预览'
    $cropImage="$folder\crop.png";$cropBitmap=New-Object Drawing.Bitmap 8,4
    try{for($iy=0;$iy -lt 4;$iy++){for($ix=0;$ix -lt 8;$ix++){$cropBitmap.SetPixel($ix,$iy,$(if($ix -lt 4){[Drawing.Color]::Red}else{[Drawing.Color]::Blue}))}};$cropBitmap.Save($cropImage,[Drawing.Imaging.ImageFormat]::Png)}finally{$cropBitmap.Dispose()}
    $view.Fields['隐藏常显图片'].Text=$cropImage;$view.Draft.隐藏常显图片区域='0,0,1,1';$view.Draft.隐藏常显图片大小=100;$view.Draft.隐藏常显图片裁剪='0,0,0.5,1'
    $view.GetType().GetMethod('Preview',36).Invoke($view,@());$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $leftCrop=PixelAt $bitmap ([int]($form.Width/2)) ([int]($form.Height/2))
    $view.Draft.隐藏常显图片裁剪='0.5,0,0.5,1';$view.GetType().GetMethod('Preview',36).Invoke($view,@());$bitmap=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $rightCrop=PixelAt $bitmap ([int]($form.Width/2)) ([int]($form.Height/2))
    Check ($leftCrop.R -gt 200 -and $leftCrop.B -lt 70 -and $rightCrop.B -gt 200 -and $rightCrop.R -lt 70) '图片裁剪保留所选区域并实际改变常显输出'
    Choose '隐藏常显模式' 2;Check (!$hintRows['隐藏常显图片'].IsEnabled -and $hintRows['隐藏常显像素'].IsEnabled -and $hintRows['隐藏常显像素粗细'].IsEnabled -and $hintRows['隐藏常显颜色'].IsEnabled -and $hintRows['隐藏常显不透明度'].IsEnabled) '选择主界面像素后启用像素选择、粗细、颜色与不透明度设置'
    Choose '隐藏常显模式' 0
    $pickState=@{Done=$false};$pickCallback=[Action]{$pickState.Done=$true}
    $type.GetMethod('BeginHiddenPixelPicking',36).Invoke($form,@($pickCallback))
    $pickHint=$type.GetField('pickHintForm',36).GetValue($form)
    Check ($pickHint -and $pickHint.Visible -and !$pickHint.ShowInTaskbar -and @($pickHint.Controls | Where-Object {$_.Text -like '*右键或 Esc 结束*'}).Count -eq 1) '像素选择模式显示独立且跟随鼠标的悬浮提示'
    $type.GetMethod('MovePickHint',36).Invoke($form,@())
    $type.GetMethod('AddHiddenOverlayLine',36).Invoke($form,@([Drawing.Point]::new(20,[int]($form.Height/2)),[Drawing.Point]::new(90,[int]($form.Height/2))))
    $type.GetMethod('FinishHiddenPixelPicking',36).Invoke($form,@())
    $pickedPoints=$type.GetMethod('HiddenOverlayPoints',36).Invoke($form,@())
    Check ($pickState.Done -and $view.Draft.隐藏常显模式 -eq '主界面像素' -and $pickedPoints.Count -ge 70) '可从主界面拖动划选连续像素并结束选择'
    $view.Draft.隐藏常显模式='关闭';$view.Draft.隐藏常显像素='';$view.GetType().GetMethod('Preview',36).Invoke($view,@())
    $foldClick=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $foldClick.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent;$underlineHeader.RaiseEvent($foldClick);Pump
    Check ($underlineHeader.GetType().GetProperty('Expanded').GetValue($underlineHeader) -eq $false -and $underlinePanel.Visibility -eq [Windows.Visibility]::Collapsed) '下划线六项设置可折叠'
    $foldClick=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $foldClick.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent;$underlineHeader.RaiseEvent($foldClick);Pump
    Check ($underlineHeader.GetType().GetProperty('Expanded').GetValue($underlineHeader) -and $underlinePanel.Visibility -eq [Windows.Visibility]::Visible) '下划线折叠面板可再次展开'
    $foldNames=@($allFoldHeaders | ForEach-Object {$_.Text})
    Check ($allFoldHeaders.Count -ge 25 -and @('字体描边','字体阴影','内容边距（像素）','进度条','页眉与页脚','未翻页计时隐藏','自定义朗读配置' | Where-Object {$_ -notin $foldNames}).Count -eq 0) '其它功能分组也统一使用折叠面板'
    $operationHeaders=@($settingPages[0].Children | Where-Object {$_ -is [Windows.Controls.TextBlock]})
    $operationFoldNames=@($operationHeaders | Where-Object {$_.GetType().Name -eq 'FoldHeader'} | ForEach-Object {$_.Text})
    Check ('阅读键' -notin $operationFoldNames -and '全局' -notin $operationFoldNames) '阅读键与全局不使用折叠面板'
    Check (@($operationHeaders | Where-Object {$_.Text -in @('鼠标移出隐藏窗口','未翻页计时隐藏')}).Count -eq 2 -and $hintRows['滚轮间隔'].Children[0].Text -eq '滚轮触发间隔') '鼠标隐藏、计时隐藏与滚轮触发间隔文案已更新'
    $advancedChildren=$settingPages[2].Children
    Check ($advancedChildren[0] -is [Windows.Controls.TextBlock] -and $advancedChildren[0].Text -eq '系统') '系统栏位于高级界面最上面'
    $turnCard=$hintRows['翻页方式'].Parent.Parent
    $dividers=@($turnCard.Child.Children | Where-Object {$_ -is [Windows.Controls.Border] -and $_.Height -eq 1})
    Check ($dividers.Count -eq 2 -and $turnCard.Child.Children.IndexOf($dividers[0]) -lt $turnCard.Child.Children.IndexOf($hintRows['自动翻页方式']) -and $turnCard.Child.Children.IndexOf($dividers[1]) -lt $turnCard.Child.Children.IndexOf($hintRows['擦除线颜色'])) '自动翻页方式和擦除线颜色上方各有分隔线'

    $foldClick=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $foldClick.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent;$underlineHeader.RaiseEvent($foldClick);Pump
    Check ($view.Draft.折叠面板状态 -match '下划线') '折叠面板状态写入设置'
    $foldView=[Activator]::CreateInstance($type.GetNestedType('SettingsView',32),@($form,$view.Draft.Copy(),$false,$false))
    $foldDialog=$foldView.Dialog;$foldDialog.Show();Pump
    $foldNodes=@(Get-LogicalNodes (@($foldView.GetType().GetField('pages',36).GetValue($foldView))[1]))
    $restoredUnderline=@($foldNodes | Where-Object {$_.GetType().Name -eq 'FoldHeader' -and $_.Text -eq '下划线'})[0]
    Check ($restoredUnderline -and !$restoredUnderline.GetType().GetProperty('Expanded').GetValue($restoredUnderline)) '重新打开设置后恢复折叠状态'
    $foldClick=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $foldClick.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent;$restoredUnderline.RaiseEvent($foldClick);Pump
    $foldView2=[Activator]::CreateInstance($type.GetNestedType('SettingsView',32),@($form,$foldView.Draft.Copy(),$false,$false))
    $foldDialog2=$foldView2.Dialog;$foldDialog2.Show();Pump
    $foldNodes2=@(Get-LogicalNodes (@($foldView2.GetType().GetField('pages',36).GetValue($foldView2))[1]))
    $reopenedUnderline=@($foldNodes2 | Where-Object {$_.GetType().Name -eq 'FoldHeader' -and $_.Text -eq '下划线'})[0]
    Check ($reopenedUnderline -and $reopenedUnderline.GetType().GetProperty('Expanded').GetValue($reopenedUnderline)) '展开状态同样可记忆'
    $foldDialog2.Close();$foldDialog.Close()

    $draftRows=$hintRows
    Check (!$draftRows['下划线高度'].IsEnabled -and $draftRows['下划线高度'].Opacity -eq 0.4) '下划线关闭后相关设置变灰'
    Choose '下划线样式' 1
    Check ($draftRows['下划线高度'].IsEnabled -and $draftRows['下划线距离'].IsEnabled) '启用下划线后相关设置恢复'
    Choose '下划线样式' 0
    Check (!$draftRows['下划线高度'].IsEnabled) '再次关闭下划线后恢复灰色'
    Toggle 'FontOutline' $true;Check ($draftRows['FontOutlineWidth'].IsEnabled) '开启描边后描边设置可用'
    Toggle 'FontOutline' $false;Check (!$draftRows['FontOutlineWidth'].IsEnabled) '关闭描边后描边设置变灰'
    Toggle '阅读边框' $true;Check ($draftRows['阅读边框高度'].IsEnabled -and $draftRows['阅读边框颜色'].IsEnabled) '开启阅读边框后边框设置可用'
    Toggle '阅读边框' $false;Check (!$draftRows['阅读边框高度'].IsEnabled -and $draftRows['阅读边框不透明度'].Opacity -eq 0.4) '关闭阅读边框后边框设置变灰'
    Toggle '显示进度条' $false;Check (!$draftRows['进度条高度'].IsEnabled -and !$draftRows['进度条位置'].IsEnabled -and $draftRows['进度条颜色'].Opacity -eq 0.4) '关闭进度条后全部进度条设置变灰'
    Toggle '显示进度条' $true;Check ($draftRows['进度条位置'].IsEnabled -and $draftRows['进度条颜色'].IsEnabled) '重新开启进度条后设置恢复'
    Toggle '显示页眉' $false;Check (!$draftRows['页眉左'].IsEnabled) '关闭页眉后槽位设置变灰'
    Toggle '显示页眉' $true;Check ($draftRows['页眉左'].IsEnabled) '开启页眉后槽位设置恢复'
    Toggle '显示页眉' $false
    Toggle '显示托盘图标' $false;Check (!$draftRows['托盘菜单打开设置'].IsEnabled -and $draftRows['托盘菜单打开设置'].Opacity -eq 0.4) '关闭托盘图标后托盘菜单项目变灰'
    Toggle '显示托盘图标' $true;Check ($draftRows['托盘菜单打开设置'].IsEnabled) '开启托盘图标后菜单项目恢复'
    Choose '滚轮控制' 0;Check (!$draftRows['滚轮间隔'].IsEnabled -and $draftRows['滚轮间隔'].Opacity -eq 0.4) '关闭滚轮控制后滚轮间隔变灰'
    Choose '滚轮控制' 1;Check ($draftRows['滚轮间隔'].IsEnabled) '启用滚轮控制后滚轮间隔恢复'
    $view.SelectPage(0)
    Check (!$draftRows['鼠标移入按键'].IsEnabled -and !$draftRows['MouseRevealButton'].IsEnabled) '关闭移出隐藏后移入显示设置变灰'
    Toggle '鼠标移出隐藏正文' $true;Check ($draftRows['鼠标移入按键'].IsEnabled -and !$draftRows['MouseRevealButton'].IsEnabled) '开启移出隐藏后移入方式可用、自定义键仍按选项联动'
    Choose '鼠标移入按键' 4;Check ($draftRows['MouseRevealButton'].IsEnabled) '选择自定义移入键后自定义键设置可用'
    Choose '鼠标移入按键' 0;Toggle '鼠标移出隐藏正文' $false

    $shortcutCap=$view.Fields['上一步'];[void]$dialog.Activate();[void]$shortcutCap.Focus();[void][Windows.Input.Keyboard]::Focus($shortcutCap);Pump
    $keyEvent=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($dialog),0,[Windows.Input.Key]::A)
    $keyEvent.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent;$shortcutCap.RaiseEvent($keyEvent);Pump
    Check ($view.Draft.上一步 -eq [Windows.Forms.Keys]::A -and !$shortcutCap.GetType().GetField('capturing',36).GetValue($shortcutCap)) '快捷键首次录入成功并结束捕获'
    $click=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $click.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent;$shortcutCap.RaiseEvent($click);Pump
    Check ([bool]$shortcutCap.GetType().GetField('capturing',36).GetValue($shortcutCap)) '已设置快捷键的键帽再次点击会重新进入捕获'
    $keyEvent=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($dialog),0,[Windows.Input.Key]::B)
    $keyEvent.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent;$shortcutCap.RaiseEvent($keyEvent);Pump
    Check ($view.Draft.上一步 -eq [Windows.Forms.Keys]::B) '再次点击后可以录入新的快捷键'
    $makeMouse=$type.GetMethod('MakeMouseShortcut',40);$formatShortcut=$type.GetMethod('FormatShortcut',40);$unsupported=$type.GetMethod('IsUnsupportedStandaloneMouseShortcut',40)
    $middleKey=$makeMouse.Invoke($null,@([Windows.Forms.Keys]::None,4));$bothKey=$makeMouse.Invoke($null,@([Windows.Forms.Keys]::None,3));$sideKey=$makeMouse.Invoke($null,@([Windows.Forms.Keys]::None,(8 -bor 16)));$ctrlLeft=$makeMouse.Invoke($null,@([Windows.Forms.Keys]::Control,1));$mixedKey=$makeMouse.Invoke($null,@(([Windows.Forms.Keys]::Control -bor [Windows.Forms.Keys]::A),4))
    Check (($formatShortcut.Invoke($null,@($middleKey)) -eq '中键') -and ($formatShortcut.Invoke($null,@($bothKey)) -eq '左键+右键') -and ($formatShortcut.Invoke($null,@($sideKey)) -eq '侧键1+侧键2') -and ($formatShortcut.Invoke($null,@($ctrlLeft)) -eq 'Ctrl+左键') -and ($formatShortcut.Invoke($null,@($mixedKey)) -eq 'Ctrl+A+中键')) '鼠标中键、左右键组合、侧键及混合组合编码显示正确'
    Check ($unsupported.Invoke($null,@($makeMouse.Invoke($null,@([Windows.Forms.Keys]::None,1)))) -and $unsupported.Invoke($null,@($makeMouse.Invoke($null,@([Windows.Forms.Keys]::None,2)))) -and !$unsupported.Invoke($null,@($middleKey)) -and !$unsupported.Invoke($null,@($bothKey)) -and !$unsupported.Invoke($null,@($ctrlLeft))) '仅拒绝单独左键或单独右键，其它组合均允许'
    $view.Draft.快捷命令='window-topmost='+([int]$sideKey);$decodedShortcuts=$type.GetMethod('ReadCommandShortcuts',40).Invoke($null,@($view.Draft))
    Check ($decodedShortcuts['window-topmost'] -eq $sideKey) '鼠标组合快捷命令可持久化解析'
    $beginCapture=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left);$beginCapture.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent;[void]$shortcutCap.RaiseEvent($beginCapture);Pump
    $leftDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left);$leftDown.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseDownEvent;$shortcutCap.RaiseEvent($leftDown)
    $leftUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left);$leftUp.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseUpEvent;$shortcutCap.RaiseEvent($leftUp)
    Check ($view.Draft.上一步 -eq [Windows.Forms.Keys]::B -and [bool]$shortcutCap.GetType().GetField('capturing',36).GetValue($shortcutCap)) '捕获快捷键时单独左键不生效'
    $middleDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Middle);$middleDown.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseDownEvent;$shortcutCap.RaiseEvent($middleDown)
    $middleUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Middle);$middleUp.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseUpEvent;$shortcutCap.RaiseEvent($middleUp);Pump
    Check ($formatShortcut.Invoke($null,@($view.Draft.上一步)) -eq '中键') '键帽可直接录入鼠标中键快捷键'
    $beginCapture=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left);$beginCapture.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent;[void]$shortcutCap.RaiseEvent($beginCapture);Pump
    $leftDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left);$leftDown.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseDownEvent;$shortcutCap.RaiseEvent($leftDown)
    $rightDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Right);$rightDown.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseDownEvent;$shortcutCap.RaiseEvent($rightDown)
    $rightUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Right);$rightUp.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseUpEvent;$shortcutCap.RaiseEvent($rightUp);Pump
    Check ($formatShortcut.Invoke($null,@($view.Draft.上一步)) -eq '左键+右键') '键帽可录入同时按下左键与右键的组合'

    $view.SelectPage(1);[void]$dialog.Activate();[Windows.Input.Keyboard]::ClearFocus();Pump
    $marginInput=$view.Fields['上边距'];$marginBefore=$view.Draft.上边距
    $wheel=[Windows.Input.MouseWheelEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,([Environment]::TickCount),120)
    $wheel.RoutedEvent=[Windows.UIElement]::PreviewMouseWheelEvent;$marginInput.RaiseEvent($wheel);Pump
    Check (!$marginInput.IsKeyboardFocused -and $wheel.Handled -and $view.Draft.上边距 -eq $marginBefore+1) '内容边距输入框悬停滚轮向上增加 1 px 且不抢占焦点'
    $wheel=[Windows.Input.MouseWheelEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,([Environment]::TickCount),-120)
    $wheel.RoutedEvent=[Windows.UIElement]::PreviewMouseWheelEvent;$marginInput.RaiseEvent($wheel);Pump
    Check ($view.Draft.上边距 -eq $marginBefore) '内容边距输入框悬停滚轮向下减少 1 px'
    $view.Fields['显示行数'].Text='1'
    $view.Fields['FontOutlineWidth'].Text='0.01'
    Check ($view.Draft.显示行数 -eq 1 -and $view.Draft.FontOutlineWidth -eq 0.01 -and $type.GetProperty('BodyTextHeight',36).GetValue($form) -eq $type.GetProperty('Step',36).GetValue($form)) '正文一行及描边 0.01 立即生效'
    $view.Fields['显示行数'].Text='2';Check ($view.Draft.多行模式) '正文高度可从一行调回多行'
    Toggle '不留空行' $true;Check ($view.Draft.不留空行 -and !$view.Draft.自动换行 -and !$view.Fields['自动换行'].IsOn) '不留空行关闭自动换行'
    Toggle '自动换行' $true;Check (!$view.Draft.不留空行 -and $view.Draft.自动换行 -and !$view.Fields['不留空行'].IsOn) '自动换行关闭不留空行'
    Choose '进度条位置' 2;Check (($view.Fields['进度条方向'].Items -join ',') -eq '从上到下,从下到上') '左侧提供垂直方向选项'
    Choose '进度条方向' 1;Choose '进度条位置' 0
    Check ($view.Draft.进度条方向 -eq '从右到左' -and ($view.Fields['进度条方向'].Items -join ',') -eq '从左到右,从右到左') '切换水平位置保持反向选择'
    Toggle 'FontShadow' $true
    foreach($key in @('行高','每行毫秒','FontShadowOffset','字体点数')){
        $view.SelectPage($(if($key -eq '每行毫秒'){0}else{1}));$input=$view.Fields[$key]
        [void]$dialog.Activate();$input.BringIntoView();Pump;Pump;[void]$input.Focus();[void][Windows.Input.Keyboard]::Focus($input);Pump
        Check $input.IsKeyboardFocused "$key 获取输入焦点"
        $event=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($dialog),0,[Windows.Input.Key]::A)
        $event.RoutedEvent=[Windows.Input.Keyboard]::PreviewKeyDownEvent;$input.RaiseEvent($event);Pump
        Check ($event.Handled -and !$input.IsKeyboardFocused -and $input.SelectionLength -eq 0) "$key 非数字键确认并退出输入"
    }
    $ui=$assembly.GetType('ReaderStyle.Ui')
    $button=$ui.GetMethod('ButtonShell').Invoke($null,@([Windows.Controls.TextBlock]::new(),'test',[Action]{},$null))
    $brush=[Windows.Media.Brushes]::Blue;$ui.GetMethod('SetButtonBackground').Invoke($null,@($button,$brush))
    $enter=[Windows.Input.MouseEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0);$enter.RoutedEvent=[Windows.UIElement]::MouseEnterEvent;$button.RaiseEvent($enter)
    $hoverBackground=$button.Background
    Check ($hoverBackground.Color.A -eq 255 -and !$hoverBackground.Color.Equals([Windows.Media.Colors]::Blue)) '配色按钮悬停时保留不透明底色并叠加悬停色'
    $leave=[Windows.Input.MouseEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0);$leave.RoutedEvent=[Windows.UIElement]::MouseLeaveEvent;$button.RaiseEvent($leave)
    Check ([Object]::ReferenceEquals($button.Background,$brush)) '配色按钮悬停后恢复常驻底色'
    Check ($button.ToolTip.Placement -eq [Windows.Controls.Primitives.PlacementMode]::MousePoint -and $button.ToolTip.VerticalOffset -eq 0) '悬浮提示以鼠标光标为定位点'
    $tipProbe=$view.Fields['行高'];$tipProbe.ToolTip.PlacementTarget=$tipProbe;$tipProbe.ToolTip.IsOpen=$true
    for($i=0;$i -lt 6;$i++){Pump;Start-Sleep -Milliseconds 25}
    $shownTip=$tipProbe.ToolTip
    Check ($shownTip.ActualWidth -gt 0 -and $shownTip.HorizontalOffset -eq -[Math]::Round($shownTip.ActualWidth/2) -and $shownTip.VerticalOffset -eq -[Math]::Round($shownTip.ActualHeight)-20) '悬浮提示居中位于光标正上方 20 px'
    $shownTip.IsOpen=$false
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class RevealKeyProbe
{
    [DllImport("user32.dll")]
    public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
}
'@
    $opt.鼠标移出隐藏正文=$true;$opt.鼠标移入按键='Ctrl'
    [RevealKeyProbe]::keybd_event(0x11,0,0,[UIntPtr]::Zero)
    try{
        Start-Sleep -Milliseconds 30
        $allowed=$type.GetMethod('MouseRevealAllowed',36).Invoke($form,@([Windows.Forms.Keys]::None))
        Check $allowed '移入显示在焦点不由阅读器持有时仍识别修饰键'
    }finally{[RevealKeyProbe]::keybd_event(0x11,0,2,[UIntPtr]::Zero)}
    $view.Draft.透明度滚轮步长=2.5;$view.Draft.FontOutlineWidth=0.01
    $view.Draft.背景跟随文字透明度=$true;$view.Draft.进度条跟随文字透明度=$true;$view.Draft.擦除线跟随文字透明度=$true
    $view.Draft.FontOutlineFollowText=$true;$view.Draft.FontShadowFollowText=$true;$view.Draft.阅读边框跟随文字透明度=$true
    $view.Draft.留白同步调整=$false;$view.Draft.上留白=10;$view.Draft.下留白=11;$view.Draft.左留白=12;$view.Draft.右留白=13
    $view.Draft.边框隐藏常显=$true;$view.Draft.隐藏常显模式='主界面像素';$view.Draft.隐藏常显图片区域='0.1,0.2,0.3,0.4';$view.Draft.隐藏常显图片大小=123.45;$view.Draft.隐藏常显像素='0.25,0.75;0.5,0.5';$view.Draft.隐藏常显像素粗细=6;$view.Draft.隐藏常显颜色=[Drawing.Color]::FromArgb(1,2,3);$view.Draft.隐藏常显不透明度=37;$view.Draft.上一步=$bothKey
    Toggle '不留空行' $true
    Invoke-Reader Apply
    $copy=[Activator]::CreateInstance($type,@("$folder\state.xml"))
    try{
        $saved=$type.GetField('opt',36).GetValue($copy)
        Check ($saved.不留空行 -and !$saved.自动换行 -and $saved.FontOutlineWidth -eq 0.01 -and $saved.透明度滚轮步长 -eq 2.5 -and $saved.进度条位置 -eq '上' -and $saved.进度条方向 -eq '从右到左' -and $saved.背景跟随文字透明度 -and $saved.进度条跟随文字透明度 -and $saved.擦除线跟随文字透明度 -and $saved.FontOutlineFollowText -and $saved.FontShadowFollowText -and $saved.阅读边框跟随文字透明度 -and !$saved.留白同步调整 -and $saved.上留白 -eq 10 -and $saved.下留白 -eq 11 -and $saved.左留白 -eq 12 -and $saved.右留白 -eq 13 -and $saved.四周留白 -eq 10 -and $saved.折叠面板状态 -match '下划线' -and $saved.边框隐藏常显 -and $saved.隐藏常显模式 -eq '主界面像素' -and $saved.隐藏常显图片区域 -eq '0.1,0.2,0.3,0.4' -and $saved.隐藏常显图片大小 -eq 123.45 -and $saved.隐藏常显图片裁剪 -eq '0.5,0,0.5,1' -and $saved.隐藏常显像素 -eq '0.25,0.75;0.5,0.5' -and $saved.隐藏常显像素粗细 -eq 6 -and $saved.隐藏常显颜色.ToArgb() -eq [Drawing.Color]::FromArgb(1,2,3).ToArgb() -and $saved.隐藏常显不透明度 -eq 37 -and $saved.上一步 -eq $bothKey -and $saved.快捷命令 -match ('window-topmost='+([int]$sideKey))) '新设置保存重载一致'
    }finally{$copy.Dispose()}
}finally{
    if($dialog){$dialog.Close()}
    $form.Dispose()
}
