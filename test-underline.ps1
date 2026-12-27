Set-Location $PSScriptRoot
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,System.Windows.Forms
Add-Type @'
public static class InkTest {
    public static int LastGlyph(byte[] p, int w) {
        for(int i=p.Length-4;i>=0;i-=4)
            if(p[i+3]>p[i+2]+1) return i/(w*4)+1;
        throw new System.Exception("Missing text");
    }
    public static int Underline(byte[] p,int w,int y1,int y2) {
        int count=0;
        for(int i=y1*w*4;i<y2*w*4;i+=4)
            if(p[i+2]>p[i+1] && p[i+2]>p[i]) count++;
        return count;
    }
}
'@
$state=Join-Path $env:TEMP ('MoXingLine-'+[guid]::NewGuid().ToString('N')+'.xml')
$type=[Reflection.Assembly]::LoadFrom((Resolve-Path 'build\app\MoXing.App.exe')).GetType('Strip')
$form=[Activator]::CreateInstance($type,@("$state"))
function Invoke-Reader([string]$name,[object[]]$arguments=@()) {
    $type.GetMethod($name,36).Invoke($form,$arguments)
}
function Get-Frame([int]$height) {
    $opt.阅读高度=$height+$type.GetProperty('FooterBand',36).GetValue($form)
    $null=Invoke-Reader ApplyPreferences @($false)
    Get-RenderedPixels
}
function Get-RenderedPixels {
    $image=Invoke-Reader PaintPage @($form.Width,$form.Height)
    $data=New-Object byte[] ($form.Width*$form.Height*4)
    $image.CopyPixels($data,($form.Width*4),0)
    return ,$data
}
try {
    $opt=$type.GetField('opt',36).GetValue($form)
    $opt.启动边线=$false
    $opt.显示托盘图标=$false
    $opt.四周留白=0
    $opt.背景色=[Drawing.Color]::White
    $opt.文字色=[Drawing.Color]::Black
    $opt.下划线颜色=[Drawing.Color]::Red
    $opt.行高=30
    $opt.行间距=-3
    $opt.宽度=300
    $opt.多行模式=$true
    $opt.翻页方式='像素位移'
    $opt.下划线高度=2
    $opt.下划线距离=7
    $form.Show()
    [Windows.Forms.Application]::DoEvents()
    Invoke-Reader SetBook @('probe.txt',"末行文字测试`n末行文字测试")
    $step=$type.GetProperty('Step',36).GetValue($form)
    $styles=$opt.GetType().GetField('下划线选项',24).GetValue($null)
    foreach($gap in @(0,2.5)){
        $opt.字矩=$gap
        $opt.显示页脚=$opt.显示进度条=$opt.FontShadow=$opt.FontOutline=$false
        $opt.下边距=0
        $opt.下划线样式='无'
        $ref=Get-Frame (3*$step)
        $w=$form.Width
        $bottom=[InkTest]::LastGlyph($ref,$w)
        $split=$step+15
        if($bottom -le $split){throw '未正确渲染末行'}
        foreach($style in $styles){
            if($style -eq '无'){continue}
            $opt.下划线样式=$style
            $full=Get-Frame (3*$step)
            $expected=[InkTest]::Underline($full,$w,$split,$form.Height)
            if(!$expected){throw "$style 缺少参照下划线"}
            $cut=Get-Frame ($bottom-1)
            if([InkTest]::Underline($cut,$w,$split,$form.Height) -or ![InkTest]::Underline($cut,$w,0,$split)){throw "$style 字矩 $gap 末行少一个像素时下划线错误"}
            $fit=Get-Frame $bottom
            $actual=[InkTest]::Underline($fit,$w,$split,$form.Height)
            if($actual -ne $expected){throw "$style 字矩 $gap 末行刚好完整时下划线被裁剪 $actual/$expected"}
        }
        $opt.下划线样式='双横线'
        $opt.下边距=36
        $edge=$bottom-4
        $cut=Get-Frame $edge
        $bounds=$form.Bounds
        $linePixels=[InkTest]::Underline($cut,$w,0,$split)
        $shown=$hidden=0
        foreach($tick in (0..32 + 31..0)){
            Invoke-Reader SetPosition @(0,($tick/4.0))
            $current=Get-RenderedPixels
            $count=[InkTest]::Underline($current,$w,$split,$form.Height)
            if($form.Bounds -ne $bounds -or ($count -ne 0 -and $count -ne $linePixels)){throw "滚动至 $tick/4 像素时出现残线或窗口跳动"}
            if($count){$shown++}else{$hidden++}
        }
        if(!$shown -or !$hidden){throw '滚动未经过完整行与残行的临界点'}
        Write-Host "PASS 字矩 $gap，小数滚动往返 65 帧"
        $opt.FontShadow=$opt.FontOutline=$true
        $cut=Get-Frame ($bottom-6)
        if([InkTest]::LastGlyph($cut,$w) -gt $bottom-6 -or [InkTest]::Underline($cut,$w,$split,$form.Height)){throw '残行装饰进入下边距'}
        $opt.显示页脚=$opt.显示进度条=$true
        $opt.下边距=0
        $fit=Get-Frame $bottom
        $footer=$form.Height-$type.GetField('padBottom',36).GetValue($form)+$type.GetField('underlineFooterGap',36).GetValue($form)-$type.GetProperty('FooterBand',36).GetValue($form)
        if([InkTest]::Underline($fit,$w,$split,$footer) -ne [InkTest]::Underline($fit,$w,0,$split)){throw '双横线与页脚或进度条重叠'}
        Write-Host "PASS 字矩 $gap，八种下划线逐像素对比、末行残影、页脚与进度条"
    }
} finally {
    $form.Dispose()
    if(Test-Path -LiteralPath $state){Remove-Item -LiteralPath $state -Force}
}
