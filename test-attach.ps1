Set-Location $PSScriptRoot
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Xml.Linq

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class AttachNativeTest
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", SetLastError=true)]
    public static extern bool MoveWindow(IntPtr hwnd, int x, int y, int width, int height, bool repaint);
    [DllImport("user32.dll", SetLastError=true)]
    public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
}
'@

$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$testDir = Join-Path $env:TEMP ("MoXingAttachTest-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $testDir | Out-Null
$helper = Join-Path $testDir 'AttachTestWindow.exe'
& $csc /nologo /target:winexe /out:$helper "$PSScriptRoot\AttachTestWindow.cs"
if ($LASTEXITCODE) { throw '测试窗口编译失败' }

$errorCount = 0
$started = New-Object System.Collections.Generic.List[System.Diagnostics.Process]
$form = $null

function Invoke-Private {
    param([string]$name, [object[]]$arguments = @())
    $method = $script:type.GetMethod($name, 36)
    if ($null -eq $method) { throw "找不到方法 $name" }
    $raw = @()
    foreach ($argument in $arguments) {
        if ($argument -is [System.Management.Automation.PSObject] -and $null -ne $argument.BaseObject) {
            $raw += $argument.BaseObject
        } else {
            $raw += $argument
        }
    }
    $parameters = $method.GetParameters()
    if ($parameters.Count -eq 1) {
        $typed = [Array]::CreateInstance($parameters[0].ParameterType, $raw.Count)
        for ($i = 0; $i -lt $raw.Count; $i++) { $typed.SetValue($raw[$i], $i) }
        return $method.Invoke($script:form, $typed)
    }
    return $method.Invoke($script:form, [object[]]$raw)
}
function Get-Private($name) {
    return $script:type.GetField($name, 36).GetValue($script:form)
}
function Pump([int]$milliseconds) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.ElapsedMilliseconds -lt $milliseconds) {
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 10
    }
}
function Assert-True([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
    Write-Host "PASS $message"
}
function Wait-Principal([Diagnostics.Process]$process, [int]$milliseconds = 4000) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        [System.Windows.Forms.Application]::DoEvents()
        $process.Refresh()
        if ($process.HasExited) { throw "测试窗口提前退出：$($process.ExitCode)" }
        if ($process.MainWindowHandle -ne [IntPtr]::Zero) { return $process.MainWindowHandle }
        Start-Sleep -Milliseconds 25
    } while ($watch.ElapsedMilliseconds -lt $milliseconds)
    throw '等待测试窗口出现超时'
}
function Wait-Until([scriptblock]$condition, [int]$milliseconds = 3000) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        [System.Windows.Forms.Application]::DoEvents()
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 15
    } while ($watch.ElapsedMilliseconds -lt $milliseconds)
    return $false
}
function Start-TestWindow([string]$title, [int]$x, [int]$y) {
    $process = Start-Process -FilePath $helper -ArgumentList @($title, $x, $y) -PassThru
    $script:started.Add($process)
    $hwnd = Wait-Principal $process
    return [pscustomobject]@{ Process = $process; Handle = $hwnd; Title = $title }
}

try {
    $titleA = '墨行依附测试-A'
    $titleB = '墨行依附测试-B'
    $windowA = Start-TestWindow $titleA 180 120
    Pump 150

    $script:type = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'build\app\MoXing.App.exe')).GetType('Strip')
    $script:form = [Activator]::CreateInstance($script:type, @("$testDir\state.xml"))
    $script:type.GetField('data', 36).SetValue($script:form, (Join-Path $testDir 'state.xml'))
    $script:type.GetField('db', 36).SetValue($script:form, [System.Xml.Linq.XElement]::Parse('<state />'))
    $script:type.GetField('attachTarget', 36).SetValue($script:form, $null)
    $script:form.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
    $script:form.Location = [System.Drawing.Point]::new(250, 180)
    $script:form.Show()
    Pump 150

    Assert-True ($null -eq $script:form.ContextMenuStrip) '正文不再弹出旧菜单'
    Assert-True ($null -ne $script:type.GetMethod('PickAttachment',36)) '设置中的窗口依附入口可用'
    $candidates = Invoke-Private AttachWindows
    $selected = $candidates | Where-Object { $_.Title -eq $titleA -and $_.ProcessId -eq $windowA.Process.Id } | Select-Object -First 1
    Assert-True ($null -ne $selected) '可选择指定的可见窗口'
    Invoke-Private ChooseAttachTarget @($selected)
    Assert-True (Wait-Until { (Get-Private 'attachAvailable') -and $script:form.Visible }) '选择窗口后完成依附'
    $state = [System.Xml.Linq.XElement]::Load((Join-Path $testDir 'state.xml'))
    Assert-True ($null -ne $state.Element('attach')) '依附关系和相对位置写入状态文件'

    $offset = Get-Private attachOffset
    $marginLeft = [int](Get-Private marginLeft);$marginTop = [int](Get-Private marginTop)
    $sibling = Start-TestWindow $titleB 860 420
    Pump 1100
    $siblings = $script:type.GetField('attachSiblings', 36).GetValue($script:form)
    Assert-True ($siblings.Contains([IntPtr]$sibling.Handle)) '同一程序的另一个窗口被识别为平行窗口'

    [AttachNativeTest]::PostMessage([IntPtr]$windowA.Handle, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    $windowA.Process.WaitForExit(3000) | Out-Null
    Assert-True (Wait-Until { -not $script:form.Visible -and (Get-Private attachAutoHidden) }) '所选窗口关闭后自动隐藏'
    Assert-True ($script:form.Visible -eq $false) '平行窗口仍打开时也保持隐藏'

    $windowA2 = Start-TestWindow $titleA 180 120
    Assert-True (Wait-Until { $script:form.Visible -and (Get-Private attachAvailable) } 4000) '所选窗口重新打开后再次显示'
    $newTarget = Get-Private attachTarget
    Assert-True ($newTarget.Handle -eq $windowA2.Handle -and $newTarget.ProcessId -eq $windowA2.Process.Id) '重开后绑定到新窗口句柄'

    $rectBefore = New-Object AttachNativeTest+RECT
    [AttachNativeTest]::GetWindowRect([IntPtr]$windowA2.Handle, [ref]$rectBefore) | Out-Null
    [AttachNativeTest]::MoveWindow([IntPtr]$windowA2.Handle, 430, 250, ($rectBefore.Right - $rectBefore.Left), ($rectBefore.Bottom - $rectBefore.Top), $true) | Out-Null
    Assert-True (Wait-Until {
        $rect = New-Object AttachNativeTest+RECT
        [AttachNativeTest]::GetWindowRect([IntPtr]$windowA2.Handle, [ref]$rect) | Out-Null
        $script:form.Left -eq ($rect.Left + $offset.X - $marginLeft) -and $script:form.Top -eq ($rect.Top + $offset.Y - $marginTop)
    } 2000) '目标窗口移动时阅读器保持相对位置跟随'

    [AttachNativeTest]::ShowWindow([IntPtr]$windowA2.Handle, 6) | Out-Null
    Assert-True (Wait-Until { -not $script:form.Visible }) '目标窗口最小化时自动隐藏'
    [AttachNativeTest]::ShowWindow([IntPtr]$windowA2.Handle, 9) | Out-Null
    Assert-True (Wait-Until { $script:form.Visible } 3000) '目标窗口恢复时再次显示'

    [AttachNativeTest]::PostMessage([IntPtr]$windowA2.Handle, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    $windowA2.Process.WaitForExit(3000) | Out-Null
    Assert-True (Wait-Until { -not $script:form.Visible }) '再次关闭后仍会自动隐藏'

    Invoke-Private DetachAttach
    Pump 100
    $state = [System.Xml.Linq.XElement]::Load((Join-Path $testDir 'state.xml'))
    Assert-True ($script:form.Visible -and $null -eq $state.Element('attach')) '取消依附后恢复显示并清除绑定'
    Assert-True (-not $script:form.ShowInTaskbar) '界面显示时不出现在任务栏'
    $options = Get-Private opt
    $step = [int]$script:type.GetProperty('Step', 36).GetValue($script:form)
    $marginLeft = [int](Get-Private marginLeft);$marginRight = [int](Get-Private marginRight);$marginTop = [int](Get-Private marginTop);$marginBottom = [int](Get-Private marginBottom)
    $workHeight = [System.Windows.Forms.Screen]::FromControl($script:form).WorkingArea.Height
    $contentLeft = $script:form.Left + $marginLeft
    $oldWidth = $script:form.Width
    $oldHeight = $script:form.Height
    $options.四周留白 = 32
    Invoke-Private Apply
    Pump 100
    $marginLeft = [int](Get-Private marginLeft);$marginRight = [int](Get-Private marginRight);$marginTop = [int](Get-Private marginTop);$marginBottom = [int](Get-Private marginBottom)
    Assert-True (($script:form.Left + $marginLeft) -eq $contentLeft) '调整透明留白时内容位置保持不动'
    Assert-True ($script:form.Width -eq ($oldWidth + 32) -and $script:form.Height -eq ($oldHeight + 32)) '透明留白向四周扩展感应区域'
    $options.多行模式 = $false
    Invoke-Private Apply
    Pump 100
    Assert-True ($script:form.Height -eq ([Math]::Min($step, $workHeight - $marginTop - $marginBottom) + $marginTop + $marginBottom)) '单行模式窗口高度与内容一致'
    $options.多行模式 = $true
    Invoke-Private Apply
    Pump 100
    Assert-True ($script:form.Height -eq ([Math]::Min($step * $options.显示行数, $workHeight - $marginTop - $marginBottom) + $marginTop + $marginBottom)) '切到多行模式后完整高度可点击'
    $textLeft = $script:form.Left + $marginLeft + [int](Get-Private padLeft)
    $textTop = $script:form.Top + $marginTop + [int](Get-Private padTop)
    $oldContentWidth = [int]$script:type.GetProperty('ContentWidth', 36).GetValue($script:form)
    $beforePadsWidth = $script:form.Width
    $beforePadsHeight = $script:form.Height
    $options.上边距 = 10
    $options.下边距 = 20
    $options.左边距 = 30
    $options.右边距 = 40
    Invoke-Private Apply
    Pump 100
    Assert-True (($script:form.Left + $marginLeft + [int](Get-Private padLeft)) -eq $textLeft -and ($script:form.Top + $marginTop + [int](Get-Private padTop)) -eq $textTop) '调整内容边距时文字位置保持不动'
    Assert-True (([int]$script:type.GetProperty('ContentWidth', 36).GetValue($script:form)) -eq $oldContentWidth) '左右边距不压缩文字排版宽度'
    Assert-True ($script:form.Width -eq ($beforePadsWidth + 70) -and $script:form.Height -eq ($beforePadsHeight + 30)) '四个内容边距按方向扩展面板'
    $options.鼠标移出隐藏正文 = $false
    $options.鼠标移入按键 = 'Ctrl'
    Invoke-Private Toggle
    Pump 50
    Assert-True (-not $script:form.Visible -and (Get-Private userAwayHidden)) '老板键隐藏整个窗口且不再接收鼠标'
    $script:type.GetField('mousePositionKnown', 36).SetValue($script:form, $true)
    $script:type.GetField('mouseLastPosition', 36).SetValue($script:form, [System.Drawing.Point]::new(100, 100))
    $track = $script:type.GetMethod('TrackMouseMovement', 36)
    Assert-True (-not [bool]$track.Invoke($script:form, @([System.Drawing.Point]::new(102, 100)))) '鼠标微小抖动不计为移入'
    Assert-True ([bool]$track.Invoke($script:form, @([System.Drawing.Point]::new(108, 100)))) '实际移动鼠标计入移入'
    $script:type.GetField('mouseLastPosition', 36).SetValue($script:form, [System.Drawing.Point]::new(100, 100))
    $script:type.GetField('mouseOver', 36).SetValue($script:form, $true)
    [System.Windows.Forms.Control].GetMethod('OnMouseMove', 36).Invoke($script:form, @([System.Windows.Forms.MouseEventArgs]::new([System.Windows.Forms.MouseButtons]::None, 0, 100, 100, 0)))
    Assert-True ((Get-Private userAwayHidden)) '原地鼠标事件不会抵消老板键切换'
    $options.鼠标移入按键 = 'Ctrl'
    [System.Windows.Forms.Control].GetMethod('OnKeyDown', 36).Invoke($script:form, @([System.Windows.Forms.KeyEventArgs]::new([System.Windows.Forms.Keys]::ControlKey)))
    Assert-True ((Get-Private userAwayHidden)) '老板键隐藏时仅按键不会显示'
    $script:type.GetField('mouseOver', 36).SetValue($script:form, $false)
    Invoke-Private Toggle
    Pump 50
    Assert-True ((-not (Get-Private userAwayHidden)) -and (-not (Get-Private mouseAwayHidden))) '鼠标在界面外也可再次按老板键恢复显示'
    Invoke-Private Toggle
    Pump 50
    Invoke-Private RevealMouse @([System.Windows.Forms.Keys]::ControlKey)
    Assert-True ((Get-Private userAwayHidden) -and -not $script:form.Visible) '老板键隐藏时鼠标与修饰键不影响穿透'
    Write-Host 'PASS 窗口依附完整流程'
}
catch {
    Write-Host $_ -ForegroundColor Red
    $errorCount = 1
}
finally {
    if ($null -ne $script:form) {
        try { $script:form.Close(); $script:form.Dispose() } catch { }
    }
    foreach ($process in $started) {
        try { if (!$process.HasExited) { $process.Kill(); $process.WaitForExit(2000) | Out-Null } } catch { }
    }
    if (Test-Path -LiteralPath $testDir) { Remove-Item -LiteralPath $testDir -Recurse -Force }
}
exit $errorCount
