Set-Location $PSScriptRoot
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,PresentationCore,PresentationFramework,System.Xml.Linq
$type=[Reflection.Assembly]::LoadFrom((Resolve-Path 'build\app\MoXing.App.exe')).GetType('Strip')
$folder=Join-Path $env:TEMP ('MoXingMenu-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder | Out-Null
$state="$folder\state.xml"
$form=[Activator]::CreateInstance($type,@("$state"))
function Invoke-PanelMethod([string]$name,[object[]]$params=@()) {
    $type.GetMethod($name,36).Invoke($form,$params)
}
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class ReaderMenuTest {
    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
}
"@
function Get-ReaderField([string]$name) { $type.GetField($name,36).GetValue($form) }
function Close-PanelOutside([Windows.Window]$panel,[string]$buttonName,[string]$label) {
    $oldCursor=[Windows.Forms.Cursor]::Position
    $screen=[Windows.Forms.Screen]::FromPoint([Drawing.Point]::new([int]$panel.Left,[int]$panel.Top)).WorkingArea
    $x=[int]($panel.Left+$panel.ActualWidth+35)
    if($x -ge $screen.Right){$x=[int]($panel.Left-35)}
    $y=[Math]::Max($screen.Top,[Math]::Min($screen.Bottom-10,[int]($panel.Top+20)))
    try{
        [Windows.Forms.Cursor]::Position=[Drawing.Point]::new($x,$y)
        [Windows.Forms.Application]::DoEvents()
        $button=if($buttonName -eq 'Right'){[Windows.Input.MouseButton]::Right}else{[Windows.Input.MouseButton]::Left}
        $outside=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,$button)
        $outside.RoutedEvent=[Windows.UIElement]::PreviewMouseDownEvent
        $panel.RaiseEvent($outside)
    }finally{[Windows.Forms.Cursor]::Position=$oldCursor}
    if($panel.IsVisible){throw "$label未在菜单外$buttonName键点击后关闭"}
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
function Test-Panel([string]$method,[object[]]$parameters=@(),[string]$command='') {
    $script:problem=$null
    $script:opened=$false
    $watch=[Windows.Forms.Timer]::new()
    $watch.Interval=180
    $watch.add_Tick({
        $watch.Stop()
        $d=[Windows.PresentationSource]::CurrentSources | ForEach-Object {$_.RootVisual} | Where-Object { $_ -is [Windows.Window] -and $_.IsVisible } | Select-Object -First 1
        try{
            if(!$d){throw "弹窗未出现 $method"}
            $script:opened=$true
            if($method -eq 'About'){
                if($d.Title -ne '墨行 · 本地阅读器  V1.0.2'){throw '关于标题缺少版本号 V1.0.2'}
                $nodes=@(Get-VisualTreeNodes $d)
                $content=$nodes | Where-Object {$_ -is [Windows.Controls.StackPanel] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'AboutContent'} | Select-Object -First 1
                if(!$content -or $content.Children.Count -ne 4){throw '关于内容布局不完整'}
                $note=$content.Children[0]
                $expected='by: GongJunMing'+[char]10+'有问题请带上日志发送至1147768463@qq.com'+[char]10+[char]10+'发布页：https://github.com/Glaotou/MoXing'+[char]10+[char]10+'开发这款软件的初心是市面上的软件都没有很细致的设置，如果你有想法，我来替你实现。'+[char]10+'生活已经很累了，希望大家可以偷点懒，毕竟摸鱼赚到的时间，才是真正属于自己的时间。'+[char]10+'最后祝大家摸鱼愉快！'
                $actualNoteText=-join @($note.Inlines | ForEach-Object {if($_ -is [Windows.Documents.Hyperlink]){-join @($_.Inlines | ForEach-Object {$_.Text})}else{$_.Text}})
                if($actualNoteText -ne $expected){throw '关于内容不正确'}
                $releaseLinks=@($note.Inlines | Where-Object {$_ -is [Windows.Documents.Hyperlink]})
                if($releaseLinks.Count -ne 1 -or $releaseLinks[0].NavigateUri.AbsoluteUri -ne 'https://github.com/Glaotou/MoXing'){throw '关于发布页链接不正确'}
                $blank=$content.Children[1]
                $encouragement=$content.Children[2]
                $code=$content.Children[3]
                if($blank -isnot [Windows.Controls.Border] -or $blank.Height -ne 18){throw '鼓励语上方缺少一行留白'}
                if($encouragement.Text -ne '如果觉得好用，可以给作者一点鼓励'){throw '鼓励语不正确'}
                if($code -isnot [Windows.Controls.Image] -or !$code.Source){throw '关于内容缺少收款码图片'}
                if($code.Source.PixelWidth -ne 1024 -or $code.Source.PixelHeight -ne 1536){throw '收款码图片加载不正确'}
                if([Math]::Abs($code.Width/$code.Height-1024.0/1536.0) -gt 0.01){throw '收款码未按原比例显示'}
                $d.Close()
            }elseif($method -eq 'TrayClick'){
                if($d.ActualWidth -gt 270 -or $d.ActualHeight -gt 300){throw '托盘面板尺寸不紧凑'}
                if($d.Header.Visibility -ne [Windows.Visibility]::Collapsed){throw '托盘面板仍有标题栏'}
                $trayItems=([string]$d.Tag).Split(',')
                if($trayItems.Count -ne 7 -or '隐藏/显示' -notin $trayItems -or '窗口穿透' -notin $trayItems -or '窗口依附' -notin $trayItems -or '打开设置' -notin $trayItems -or '边线提示' -notin $trayItems -or '退出' -notin $trayItems){throw '托盘菜单默认项目不正确'}
                $frame=$d.Content.Children[0].Children[0]
                if($frame.BorderThickness.Left -ne 1 -or $frame.BorderBrush.Color -ne [ReaderStyle.Ui]::Accent.Color){throw '托盘菜单高亮边框不正确'}
                if($command -in 'Left','Right'){Close-PanelOutside $d $command '托盘菜单'}else{$d.Close()}
            }elseif($method -eq 'Chapters'){
                $nodes=@(Get-VisualTreeNodes $d)
                $list=$nodes | Where-Object {$_ -is [Windows.Controls.ListBox]} | Select-Object -First 1
                $filter=$nodes | Where-Object {$_ -is [Windows.Controls.TextBox] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'ChapterFilter'} | Select-Object -First 1
                if(!$list -or !$filter){throw '章节目录缺少列表或筛选框'}
                if([Windows.Controls.ScrollViewer]::GetVerticalScrollBarVisibility($list) -ne [Windows.Controls.ScrollBarVisibility]::Visible){throw '章节目录未启用右侧滚动条'}
                $jumpLabel=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '跳转'} | Select-Object -First 1
                if(!$jumpLabel){throw '章节目录缺少跳转按钮'}
                $filterPoint=$filter.TranslatePoint([Windows.Point]::new(0,0),$d)
                $jumpPoint=$jumpLabel.TranslatePoint([Windows.Point]::new(0,0),$d)
                $listPoint=$list.TranslatePoint([Windows.Point]::new(0,0),$d)
                if($filterPoint.X -ge $jumpPoint.X -or $filterPoint.Y -lt ($listPoint.Y+$list.ActualHeight)-1){throw '筛选框未位于界面底部跳转按钮左侧'}
                1..80 | ForEach-Object {$list.Items.Add('滚动测试章节 '+$_)}
                $d.UpdateLayout()
                $bar=(Get-VisualTreeNodes $d) | Where-Object {$_ -is [Windows.Controls.Primitives.ScrollBar] -and $_.Orientation -eq [Windows.Controls.Orientation]::Vertical -and $_.ActualWidth -gt 0} | Select-Object -First 1
                if(!$bar){throw '章节目录右侧滚动条未实际显示'}
                $filter.Text='第二章'
                [Windows.Forms.Application]::DoEvents()
                if($list.Items.Count -ne 1 -or [string]$list.Items[0] -ne '第二章 继续'){throw '章节目录筛选结果不正确'}
                $filter.Text='不存在章节'
                [Windows.Forms.Application]::DoEvents()
                if($list.Items.Count -ne 0){throw '章节目录空筛选结果不正确'}
                $d.Close()
            }elseif($method -eq 'Manage' -and $command -eq 'RenameBookmark'){
                $list=(Get-VisualTreeNodes $d) | Where-Object {$_ -is [Windows.Controls.ListBox]} | Select-Object -First 1
                if(!$list){throw '书签管理缺少列表'}
                $marks=[Collections.Generic.List[System.Xml.Linq.XElement]]::new()
                foreach($mark in (Get-ReaderField book).Elements('mark')){$marks.Add($mark)}
                $bookmarkWatch=[Windows.Forms.Timer]::new();$bookmarkWatch.Interval=180
                $bookmarkWatch.add_Tick({
                    $bookmarkWatch.Stop()
                    $prompt=[Windows.PresentationSource]::CurrentSources | ForEach-Object {$_.RootVisual} | Where-Object {$_ -is [Windows.Window] -and $_.Title -eq '重命名书签' -and $_.IsVisible} | Select-Object -First 1
                    try{
                        if(!$prompt){throw '重命名书签弹窗未出现'}
                        $field=(Get-VisualTreeNodes $prompt) | Where-Object {$_ -is [Windows.Controls.TextBox]} | Select-Object -First 1
                        $field.Text='新书签名称';$prompt.Confirm.Invoke()
                    }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
                })
                $bookmarkWatch.Start()
                try{$type.GetMethod('RenameBookmark',36).Invoke($form,@($d.PSObject.BaseObject,$list.PSObject.BaseObject,$marks,0))}finally{$bookmarkWatch.Dispose()}
                if($script:problem){throw $script:problem}
                if($marks[0].Value -ne '新书签名称' -or [string]$list.Items[0] -ne '新书签名称'){throw '书签重命名未保存'}
                $d.Close()
            }elseif($method -eq 'Manage' -and $command -eq 'MultiDelete'){
                $nodes=@(Get-VisualTreeNodes $d)
                $list=$nodes | Where-Object {$_ -is [Windows.Controls.ListBox]} | Select-Object -First 1
                if(!$list -or $list.SelectionMode -ne [Windows.Controls.SelectionMode]::Extended -or $list.Items.Count -ne 2){throw '书签管理未启用多选或书签数量不正确'}
                $hint=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '左键长按书签可重命名。'} | Select-Object -First 1
                $deleteLabel=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '删除书签'} | Select-Object -First 1
                $openLabel=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '打开'} | Select-Object -First 1
                if(!$hint -or !$deleteLabel -or !$openLabel){throw '书签管理缺少提示或操作按钮'}
                $d.UpdateLayout()
                $hintX=$hint.TranslatePoint([Windows.Point]::new(0,0),$d).X
                $deleteX=$deleteLabel.TranslatePoint([Windows.Point]::new(0,0),$d).X
                $openX=$openLabel.TranslatePoint([Windows.Point]::new(0,0),$d).X
                if($deleteX -ge $hintX -or $hintX -ge $openX){throw '书签长按提示未位于删除书签和打开之间'}
                $list.SelectedItems.Add($list.Items[0])
                $list.SelectedItems.Add($list.Items[1])
                if($list.SelectedItems.Count -ne 2){throw '书签多选失败'}
                $deleteButton=$deleteLabel
                while($deleteButton -and $deleteButton.GetType().Name -ne 'Border'){$deleteButton=$deleteButton.Parent}
                $click=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $click.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
                $deleteButton.RaiseEvent($click)
                [Windows.Forms.Application]::DoEvents()
                if($list.Items.Count -ne 0 -or @((Get-ReaderField book).Elements('mark')).Count -ne 0){throw '多选书签未全部删除'}
                $d.Close()
            }elseif($method -eq 'Recent'){
                $nodes=@(Get-VisualTreeNodes $d)
                $tabs=$nodes | Where-Object {$_ -is [ReaderStyle.Segmented] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'BookshelfTabs'} | Select-Object -First 1
                $list=$nodes | Where-Object {$_ -is [Windows.Controls.ListBox] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'BookshelfList'} | Select-Object -First 1
                $addFiles=$nodes | Where-Object {$_ -is [Windows.Controls.Border] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'BookshelfAddFiles'} | Select-Object -First 1
                $deleteButton=$nodes | Where-Object {$_ -is [Windows.Controls.Border] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'BookshelfDelete'} | Select-Object -First 1
                $hint=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'BookshelfHint'} | Select-Object -First 1
                if(!$tabs -or !$list -or !$addFiles -or !$deleteButton -or !$hint){throw '我的书架缺少双栏导航、列表、删除、提示或选择文件按钮'}
                if($tabs.Selected -ne 0 -or $list.Items.Count -ne 0 -or $addFiles.Visibility -ne [Windows.Visibility]::Visible){throw '我的书架未默认进入空书架页'}
                if($list.SelectionMode -ne [Windows.Controls.SelectionMode]::Extended){throw '我的书架未启用多选'}
                $d.UpdateLayout()
                $deletePoint=$deleteButton.TranslatePoint([Windows.Point]::new(0,0),$d)
                $hintPoint=$hint.TranslatePoint([Windows.Point]::new(0,0),$d)
                $listPoint=$list.TranslatePoint([Windows.Point]::new(0,0),$d)
                if($deletePoint.X -ge $hintPoint.X -or $deletePoint.Y -lt $listPoint.Y+$list.ActualHeight-1){throw '删除按钮未位于左下方或提示未位于删除按钮右侧'}
                $tabLabels=@($nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -in @('书架','最近')})
                if($tabLabels.Count -ne 2 -or $tabLabels[0].TranslatePoint([Windows.Point]::new(0,0),$d).Y -ne $tabLabels[1].TranslatePoint([Windows.Point]::new(0,0),$d).Y -or $tabLabels[0].TranslatePoint([Windows.Point]::new(0,0),$d).X -ge $tabLabels[1].TranslatePoint([Windows.Point]::new(0,0),$d).X){throw '书架与最近导航未按两栏排列'}
                $changed=$tabs.GetType().GetField('Changed',36).GetValue($tabs)
                $tabs.Selected=1;$changed.DynamicInvoke(1);$d.UpdateLayout();[Windows.Forms.Application]::DoEvents()
                if($list.Items.Count -ne 1 -or [string]$list.Items[0] -ne 'local.txt' -or $addFiles.Visibility -ne [Windows.Visibility]::Collapsed -or $deleteButton.Visibility -ne [Windows.Visibility]::Visible -or $hint.Visibility -ne [Windows.Visibility]::Visible){throw '最近页内容或操作按钮不正确'}
                $item=$list.ItemContainerGenerator.ContainerFromIndex(0)
                if(!$item){$d.UpdateLayout();$item=$list.ItemContainerGenerator.ContainerFromIndex(0)}
                if(!$item){throw '最近书目未生成'}
                $right=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Right)
                $right.RoutedEvent=[Windows.UIElement]::PreviewMouseDownEvent
                $item.RaiseEvent($right);[Windows.Forms.Application]::DoEvents()
                $popupNodes=@()
                foreach($source in [Windows.PresentationSource]::CurrentSources){if($source.RootVisual){$popupNodes+=@(Get-VisualTreeNodes $source.RootVisual)}}
                $menuButton=$popupNodes | Where-Object {$_ -is [Windows.Controls.Border] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'BookshelfAddCommand'} | Select-Object -First 1
                if(!$menuButton){$known=@($popupNodes | ForEach-Object {[Windows.Automation.AutomationProperties]::GetName($_) } | Where-Object {$_});throw "最近书目右键未出现加入书架命令 sources=$(@([Windows.PresentationSource]::CurrentSources).Count) nodes=$($popupNodes.Count) names=$($known -join ',')"}
                $menuText=(Get-VisualTreeNodes $menuButton) | Where-Object {$_ -is [Windows.Controls.TextBlock]} | Select-Object -First 1
                $entryBefore=(Get-ReaderField db).Elements('book') | Where-Object {$_.Attribute('file').Value -eq 'local.txt'} | Select-Object -First 1
                $mouseDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $mouseDown.RoutedEvent=[Windows.UIElement]::MouseLeftButtonDownEvent
                $menuButton.RaiseEvent($mouseDown)
                $mouseUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $mouseUp.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
                $menuButton.RaiseEvent($mouseUp);[Windows.Forms.Application]::DoEvents()
                $dbgEntries=@((Get-ReaderField db).Elements('book'))
                $recentEntry=$dbgEntries | Where-Object {$_.Attribute('file').Value -eq 'local.txt'} | Select-Object -First 1
                if(!$recentEntry -or !$recentEntry.Attribute('shelf')){
                    $files=@($dbgEntries | ForEach-Object {$_.Attribute('file').Value})
                    $beforeText=if($entryBefore){[string]$entryBefore.Attribute('shelf')}else{'missing'}
                    $afterText=if($recentEntry){[string]$recentEntry.Attribute('shelf')}else{'missing'}
                    throw "右键加入书架未保存 menu=$($menuText.Text) before=$beforeText after=$afterText files=$($files -join ',')"
                }
                $shelfFile=Join-Path $folder '书架新增.txt'
                [IO.File]::WriteAllText($shelfFile,'用于验证从书架选择文件添加。',[Text.UTF8Encoding]::new($false))
                $shelfArgs=New-Object 'object[]' 1
                $shelfArgs[0]=[string[]]@($shelfFile)
                $added=$type.GetMethod('AddBookshelfFiles',36).Invoke($form,$shelfArgs)
                if($added -ne 1){throw '书架选择文件添加未生效'}
                $tabs.Selected=0;$changed.DynamicInvoke(0);$d.UpdateLayout();[Windows.Forms.Application]::DoEvents()
                $shelfNames=@($list.Items | ForEach-Object {[string]$_})
                if($shelfNames.Count -ne 2 -or 'local.txt' -notin $shelfNames -or '书架新增.txt' -notin $shelfNames -or $addFiles.Visibility -ne [Windows.Visibility]::Visible){throw '书架页未显示右键和选择文件加入的书籍'}
                $shelfEntries=[Collections.Generic.List[Xml.Linq.XElement]]::new()
                foreach($entry in (Get-ReaderField db).Elements('book')){if($entry.Attribute('shelf')){$shelfEntries.Add($entry)}}
                $renameWatch=[Windows.Forms.Timer]::new();$renameWatch.Interval=180
                $renameWatch.add_Tick({
                    $renameWatch.Stop()
                    $prompt=[Windows.PresentationSource]::CurrentSources | ForEach-Object {$_.RootVisual} | Where-Object {$_ -is [Windows.Window] -and $_.Title -eq '重命名文件' -and $_.IsVisible} | Select-Object -First 1
                    try{
                        if(!$prompt){throw '书架重命名弹窗未出现'}
                        $field=(Get-VisualTreeNodes $prompt) | Where-Object {$_ -is [Windows.Controls.TextBox]} | Select-Object -First 1
                        $field.Text='海上书架.txt';$prompt.Confirm.Invoke()
                    }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
                })
                $renameArgs=New-Object 'object[]' 4
                $renameArgs[0]=$d.PSObject.BaseObject;$renameArgs[1]=$list.PSObject.BaseObject;$renameArgs[2]=$shelfEntries;$renameArgs[3]=0
                $renameWatch.Start()
                try{$type.GetMethod('RenameBookshelfEntry',36).Invoke($form,$renameArgs)}finally{$renameWatch.Dispose()}
                if($script:problem){throw $script:problem}
                if($shelfEntries[0].Attribute('title').Value -ne '海上书架.txt' -or [string]$list.Items[0] -ne '海上书架.txt'){throw '书架文件重命名未保存'}
                $list.SelectedItems.Add($list.Items[0]);$list.SelectedItems.Add($list.Items[1])
                $deleteDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $deleteDown.RoutedEvent=[Windows.UIElement]::MouseLeftButtonDownEvent
                $deleteButton.RaiseEvent($deleteDown)
                $deleteUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $deleteUp.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
                $deleteButton.RaiseEvent($deleteUp);[Windows.Forms.Application]::DoEvents()
                if($list.Items.Count -ne 0 -or @((Get-ReaderField db).Elements('book') | Where-Object {$_.Attribute('shelf')}).Count -ne 0 -or @((Get-ReaderField db).Elements('book')).Count -ne 2){throw '书架多选删除未正确移出所选书籍'}
                $tabs.Selected=1;$changed.DynamicInvoke(1);$d.UpdateLayout();[Windows.Forms.Application]::DoEvents()
                if($list.Items.Count -ne 1 -or [string]$list.Items[0] -ne 'local.txt'){throw '从书架移出不应删除最近记录'}
                $recentEntries=[Collections.Generic.List[Xml.Linq.XElement]]::new()
                foreach($entry in (Get-ReaderField db).Elements('book')){if($entry.Attribute('recentHidden') -eq $null){$recentEntries.Add($entry)}}
                $renameWatch=[Windows.Forms.Timer]::new();$renameWatch.Interval=180
                $renameWatch.add_Tick({
                    $renameWatch.Stop()
                    $prompt=[Windows.PresentationSource]::CurrentSources | ForEach-Object {$_.RootVisual} | Where-Object {$_ -is [Windows.Window] -and $_.Title -eq '重命名文件' -and $_.IsVisible} | Select-Object -First 1
                    try{
                        if(!$prompt){throw '最近文件重命名弹窗未出现'}
                        $field=(Get-VisualTreeNodes $prompt) | Where-Object {$_ -is [Windows.Controls.TextBox]} | Select-Object -First 1
                        $field.Text='最近改名.txt';$prompt.Confirm.Invoke()
                    }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
                })
                $renameArgs=New-Object 'object[]' 4
                $renameArgs[0]=$d.PSObject.BaseObject;$renameArgs[1]=$list.PSObject.BaseObject;$renameArgs[2]=$recentEntries;$renameArgs[3]=0
                $renameWatch.Start()
                try{$type.GetMethod('RenameBookshelfEntry',36).Invoke($form,$renameArgs)}finally{$renameWatch.Dispose()}
                if($script:problem){throw $script:problem}
                if($recentEntries[0].Attribute('title').Value -ne '最近改名.txt' -or [string]$list.Items[0] -ne '最近改名.txt'){throw '最近文件重命名未保存'}
                $list.SelectedItems.Add($list.Items[0])
                $deleteDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $deleteDown.RoutedEvent=[Windows.UIElement]::MouseLeftButtonDownEvent
                $deleteButton.RaiseEvent($deleteDown)
                $deleteUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                $deleteUp.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
                $deleteButton.RaiseEvent($deleteUp);[Windows.Forms.Application]::DoEvents()
                $remainingRecent=(Get-ReaderField db).Elements('book') | Where-Object {$_.Attribute('file').Value -eq 'local.txt'} | Select-Object -First 1
                if($list.Items.Count -ne 0 -or !$remainingRecent -or !$remainingRecent.Attribute('recentHidden') -or @((Get-ReaderField db).Elements('book')).Count -ne 2){throw '最近多选删除不应抹掉书籍数据或其他书架记录'}
                $d.Close()
            }elseif($method -eq 'RightClick'){
                if(([string]$d.Tag) -ne '隐藏,设置,退出'){throw '主界面右键菜单项目不正确'}
                if($d.ActualWidth -gt 270 -or $d.ActualHeight -gt 220){throw '主界面右键菜单尺寸不正确'}
                $frame=$d.Content.Children[0].Children[0]
                if($frame.BorderThickness.Left -ne 1 -or $frame.BorderBrush.Color -ne [ReaderStyle.Ui]::Accent.Color){throw '主界面右键菜单高亮边框不正确'}
                Close-PanelOutside $d $command '主界面右键菜单'
            }elseif($method -eq 'Settings'){
                if($d.ActualWidth -lt 260 -or $d.ActualHeight -lt 100){throw "设置弹窗尺寸不正确 $method"}
                $view=$type.GetField('settingsView',36).GetValue($form)
                if(!$view -or $view.Tabs.Selected -ne 0){throw "未直接进入操作页"}
                if(!$form.Enabled){throw '设置打开时主界面被禁用'}
                $required=@('打开文件','我的书架','章节目录','书签管理','添加书签','跳转与查找','窗口依附','窗口穿透','有声朗读','自动翻页','打开设置','边线提示','关于','退出')
                foreach($key in $required){if(!$view.Actions.ContainsKey($key)){throw "缺少操作 $key"}}
                foreach($i in 0..2){
                    $view.SelectPage($i)
                    $d.UpdateLayout()
                    if($d.ActualHeight -gt $d.MaxHeight+1){throw '设置面板超出屏幕'}
                }
                if(!@($d.Header.Children | Where-Object { $_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '实时生效 · 自动保存' })){
                    throw '设置页缺少自动保存提示'
                }
                $view.SelectPage(1)
                $d.UpdateLayout()
                $bar=$d.Scroll.Template.FindName('PART_VerticalScrollBar',$d.Scroll)
                if(!$bar -or $bar.ActualWidth -gt 12){throw '深色滚动条未使用细样式'}
                $d.Scroll.ScrollToVerticalOffset(80)
                $d.UpdateLayout()
                if($d.Scroll.VerticalOffset -le 0){throw '设置内容无法滚动'}
                if($command -in 'Day','CancelDay'){
                    $view.Theme.Selected=0
                    $view.Theme.GetType().GetField('Changed',36).GetValue($view.Theme).Invoke(0)
                    if(![ReaderStyle.Ui]::Day){throw '未预览日间主题'}
                }
                if($command -eq 'Day'){
                $view.Fields['窗口标题'].Text='临时测试标题'
                $view.Fields['朗读速度'].Text='-3'
                $view.Fields['四周留白'].Text='27'
                $view.Fields['自动隐藏'].Text='55'
                $d.Close()
                }elseif($command -eq 'RenamePalette'){
                    $renameWatch=[Windows.Forms.Timer]::new();$renameWatch.Interval=180
                    $renameWatch.add_Tick({
                        $renameWatch.Stop()
                        $prompt=[Windows.PresentationSource]::CurrentSources | ForEach-Object {$_.RootVisual} | Where-Object {$_ -is [Windows.Window] -and $_.Title -eq '重命名配色' -and $_.IsVisible} | Select-Object -First 1
                        try{
                            if(!$prompt){throw '重命名配色弹窗未出现'}
                            $field=$prompt.Body.Children[0].Child.Children[1].Child
                            $field.Text='海盐蓝'
                            $prompt.Confirm.Invoke()
                        }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
                    })
                    $renameWatch.Start()
                    try{$view.GetType().GetMethod('RenameCustomTemplate',36).Invoke($view,@(0))}finally{$renameWatch.Dispose()}
                    if($script:problem){throw $script:problem}
                    if($view.Draft.CustomTemplateName1 -ne '海盐蓝'){throw '配色重命名未保存'}
                }elseif($command -eq 'ColorPicker'){
                    $colorWatch=[Windows.Forms.Timer]::new();$colorWatch.Interval=180
                    $colorWatch.add_Tick({
                        $colorWatch.Stop()
                        $prompt=[Windows.PresentationSource]::CurrentSources | ForEach-Object {$_.RootVisual} | Where-Object {$_ -is [Windows.Window] -and $_.Title -eq '自定义颜色' -and $_.IsVisible} | Select-Object -First 1
                        try{
                            if(!$prompt){throw '自定义颜色弹窗未出现'}
                            $nodes=@(Get-VisualTreeNodes $prompt)
                            $names=@($nodes | ForEach-Object {[Windows.Automation.AutomationProperties]::GetName($_)})
                            if('ColorPlane' -notin $names -or 'HueBar' -notin $names -or 'ColorR' -notin $names -or 'ColorCopy' -notin $names -or 'ColorPaste' -notin $names -or 'ColorScreenPick' -notin $names){throw '自定义取色器缺少色域、色相、RGB 输入、HEX 复制粘贴或屏幕取色按钮'}
                            $prompt.UpdateLayout()
                            $screenLabel=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '屏幕取色'} | Select-Object -First 1
                            $cancelLabel=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '取消'} | Select-Object -First 1
                            $confirmLabel=$nodes | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text -eq '确定'} | Select-Object -First 1
                            if(!$screenLabel -or !$cancelLabel -or !$confirmLabel){throw '自定义取色器底部按钮不完整'}
                            $screenX=$screenLabel.TranslatePoint([Windows.Point]::new(0,0),$prompt).X
                            $cancelX=$cancelLabel.TranslatePoint([Windows.Point]::new(0,0),$prompt).X
                            $confirmX=$confirmLabel.TranslatePoint([Windows.Point]::new(0,0),$prompt).X
                            if($screenX -ge $cancelX -or $cancelX -ge $confirmX){throw '屏幕取色未位于取消左侧'}
                            $sampleBitmap=[Drawing.Bitmap]::new(9,7)
                            $sampleBitmap.SetPixel(4,3,[Drawing.Color]::FromArgb(255,12,34,56))
                            $pickerType=$type.Assembly.GetType('ScreenColorPickerForm')
                            $pickerArgs=New-Object 'object[]' 1
                            $pickerArgs[0]=$sampleBitmap
                            $picker=[Activator]::CreateInstance($pickerType,$pickerArgs)
                            try{
                                $sampled=$pickerType.GetMethod('SampleAt',36).Invoke($picker,@(4,3))
                                if($sampled.R -ne 12 -or $sampled.G -ne 34 -or $sampled.B -ne 56){throw '屏幕取色像素读取不正确'}
                            }finally{$picker.Dispose()}
                            $screenButton=$nodes | Where-Object {$_ -is [Windows.Controls.Border] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'ColorScreenPick'} | Select-Object -First 1
                            $pickWatch=[Windows.Forms.Timer]::new();$pickWatch.Interval=100;$pickWatch.Tag=0
                            $pickWatch.add_Tick({
                                $pickWatch.Tag=[int]$pickWatch.Tag+1
                                $overlay=[Windows.Forms.Application]::OpenForms | Where-Object {$_.GetType().Name -eq 'ScreenColorPickerForm' -and $_.Visible} | Select-Object -First 1
                                if(!$overlay){
                                    if($pickWatch.Tag -ge 40){$pickWatch.Stop();$script:problem='屏幕取色层未出现'}
                                    return
                                }
                                $pickWatch.Stop()
                                try{
                                    $mouse=[Windows.Forms.MouseEventArgs]::new([Windows.Forms.MouseButtons]::Left,1,10,10,0)
                                    $overlay.GetType().GetMethod('OnMouseDown',36).Invoke($overlay,@($mouse))
                                }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
                            })
                            $pickWatch.Start()
                            try{
                                $screenDown=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                                $screenDown.RoutedEvent=[Windows.UIElement]::MouseLeftButtonDownEvent
                                $screenButton.RaiseEvent($screenDown)
                                $screenUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                                $screenUp.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
                                $screenButton.RaiseEvent($screenUp)
                            }finally{$pickWatch.Dispose()}
                            if($script:problem){throw $script:problem}
                            if([Math]::Abs($prompt.Opacity-1) -gt 0.001){throw '屏幕取色结束后自定义颜色窗口未恢复显示'}
                            $hex=$nodes | Where-Object {$_ -is [Windows.Controls.TextBox] -and [Windows.Automation.AutomationProperties]::GetName($_) -eq 'ColorHex'} | Select-Object -First 1
                            if(!$hex){throw '自定义取色器缺少 HEX 输入'}
                            $hex.Text='#123456'
                            $prompt.Confirm.Invoke()
                        }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
                    })
                    $colorWatch.Start()
                    try{
                        $customSwatch=$view.Fields['界面背景色'].Children[$view.Fields['界面背景色'].Children.Count-1]
                        $click=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
                        $click.RoutedEvent=[Windows.UIElement]::MouseLeftButtonUpEvent
                        $customSwatch.RaiseEvent($click)
                    }finally{$colorWatch.Dispose()}
                    if($script:problem){throw $script:problem}
                    $picked=$view.Draft.界面背景色
                    if($picked.R -ne 18 -or $picked.G -ne 52 -or $picked.B -ne 86){throw '自定义取色器未应用 HEX 颜色'}
                }elseif($command -and $command -ne 'CancelDay'){
                    if(!$view.Actions.ContainsKey($command)){throw "缺少操作 $command"}
                    $view.Actions[$command].Invoke()
                }
            }
        }catch{$script:problem=$_.ToString()+$_.ScriptStackTrace}
        finally{if($d -and $d.IsVisible){$d.Close()}}
    })
    $watch.Start()
    try{
        if($method -eq 'RightClick'){
            $pt=[IntPtr](65536*20+30)
            [void][ReaderMenuTest]::SendMessage($form.Handle,0x204,[IntPtr]2,$pt)
            [void][ReaderMenuTest]::SendMessage($form.Handle,0x205,[IntPtr]::Zero,$pt)
            [Windows.Forms.Application]::DoEvents()
        }elseif($method -eq 'TrayClick'){
            $argsRight=[Windows.Forms.MouseEventArgs]::new([Windows.Forms.MouseButtons]::Right,1,0,0,0)
            [Windows.Forms.NotifyIcon].GetMethod('OnMouseUp',36).Invoke((Get-ReaderField tray),@($argsRight))
            [Windows.Forms.Application]::DoEvents()
        }else{ Invoke-PanelMethod $method $parameters | Out-Null }
    }finally{$watch.Dispose()}
    if($script:problem){throw $script:problem}
    if(!$script:opened){throw "未显示 $method"}
    Write-Host "PASS $method $command"
}
try{
    $form.Show()
    [Windows.Forms.Application]::DoEvents()
    Invoke-PanelMethod SetBook @('local.txt',('第一章 测试'+[char]10+'第二章 继续'))
    if($form.ContextMenuStrip -or (Get-ReaderField tray).ContextMenuStrip){throw '右键菜单仍存在'}
    $color=(Get-ReaderField opt).文字色
    Test-Panel RightClick @() Left
    Test-Panel RightClick @() Right
    if(![ReaderStyle.Ui]::Day -or !(Get-ReaderField opt).日间模式){throw '自定义切换应立即保存日间主题'}
    Test-Panel TrayClick @() Left
    Test-Panel TrayClick @() Right
    Test-Panel Settings @() 添加书签
    if((Get-ReaderField book).Element('mark').Value -ne '第一章 测试'){throw '添加书签失败'}
    Invoke-PanelMethod HideReader
    if($form.Visible){throw '隐藏失败'}
    Invoke-PanelMethod RestoreReader
    if(!$form.Visible){throw '窗口恢复失败'}
    Test-Panel Recent
    Test-Panel PickAttachment
    Test-Panel Chapters
    Test-Panel Manage @() RenameBookmark
    (Get-ReaderField book).Add([Xml.Linq.XElement]::Parse('<mark p="0">第二个书签</mark>'))
    Test-Panel Manage @() MultiDelete
    Test-Panel About
    Test-Panel PromptText @('请输入内容','查找','')
    Test-Panel Settings @() ColorPicker
    Test-Panel Settings @() RenamePalette
    Test-Panel Settings @() Day
    if(![ReaderStyle.Ui]::Day -or !(Get-ReaderField opt).日间模式 -or (Get-ReaderField opt).文字色 -ne $color){throw '日间主题或正文颜色错误'}
    $saved=[Xml.Linq.XElement]::Load($state)
    if($saved.Attribute('option窗口标题').Value -ne '临时测试标题' -or $saved.Attribute('option朗读速度').Value -ne '-3' -or $saved.Attribute('option四周留白').Value -ne '27' -or $saved.Attribute('option自动隐藏').Value -ne '55'){throw '保存设置失败'}
    $copy=[Activator]::CreateInstance($type,@("$state"))
    try{if(!$type.GetField('opt',36).GetValue($copy).日间模式){throw '未能加载日间主题'}}finally{$copy.Dispose()}
    Write-Host 'PASS 设置保存及主题重载'
    Test-Panel Settings @() 退出
    [Windows.Forms.Application]::DoEvents()
    if($form.Visible){throw '设置页退出命令未关闭阅读器'}
    Write-Host 'PASS 设置页退出安全关闭' 
}finally{
    $form.Close();$form.Dispose()
    Remove-Item -LiteralPath $folder -Recurse -Force
}
