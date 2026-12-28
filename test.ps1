Set-Location $PSScriptRoot
$ErrorActionPreference='Stop'
$d=New-Item -ItemType Directory (Join-Path $env:TEMP ([Guid]::NewGuid()))
$t=[Reflection.Assembly]::LoadFrom((Resolve-Path 'build\app\MoXing.App.exe')).GetType('Strip')
$f=[Activator]::CreateInstance($t,@("$d/state.xml"))
$t.GetField('opt',36).GetValue($f).多行模式=$false
$t.GetField('data',36).SetValue($f,"$d/state.xml")
('章节正文测试'*120)|Set-Content "$d/b.txt" -Encoding UTF8
function Invoke-Strip($m,$a){$t.GetMethod($m,36).Invoke($f,$a)}
Invoke-Strip Open @("$d/b.txt")
Invoke-Strip Next
$p=$t.GetField('pos',36)
$v=$p.GetValue($f)
Invoke-Strip Prev
if($v -le 0 -or $p.GetValue($f) -ne 0){throw 'paging'}
Invoke-Strip Next
Invoke-Strip Save
Invoke-Strip Open @("$d/b.txt")
if($v -ne $p.GetValue($f)){throw 'restore'}
Add-Type -AssemblyName System.Windows.Forms
$onWheel=[System.Windows.Forms.Control].GetMethod('OnMouseWheel',36)
$onWheel.Invoke($f,@([System.Windows.Forms.MouseEventArgs]::new([System.Windows.Forms.MouseButtons]::None,0,0,0,120)))
if($p.GetValue($f) -ne 0){throw 'wheel up should move left'}
$onWheel.Invoke($f,@([System.Windows.Forms.MouseEventArgs]::new([System.Windows.Forms.MouseButtons]::None,0,0,0,-120)))
if($p.GetValue($f) -ne $v){throw 'wheel down should move right'}
$indent=([char]0x3000).ToString()*2
Set-Content "$d/indent.txt" ('第一段'+"`n"+$indent+'首行缩进测试') -Encoding UTF8
Invoke-Strip Open @("$d/indent.txt")
Invoke-Strip Jump @(4)
$rows=$t.GetField('rows',36).GetValue($f)
if($rows[0] -ne '首行缩进测试'){throw 'single-line indent'}
$t.GetField('opt',36).GetValue($f).多行模式=$true
Invoke-Strip Render
$rows=$t.GetField('rows',36).GetValue($f)
if($rows[0] -ne '首行缩进测试'){throw 'zero indent must clear original source spaces in multiline mode'}
"PASS $v, single-line first-line indent"
$f.Dispose()
$html='<html><head><title>Test</title></head><p>甲</p><p>乙</p><script>hidden</script><a href="2.html">下一章</a></html>'
if($t.GetMethod("NextLink",40).Invoke($null,@($html,[uri]'https://example.org/a/1.html')) -ne 'https://example.org/a/2.html'){throw 'link'}
if($t.GetMethod("Plain",40).Invoke($null,@($html)) -match 'hidden|Test'){throw 'html'}
$b=New-Object byte[] 160
$b[77]=2;$b[81]=96;$b[89]=144;$b[97]=1;$b[103]=16;$b[105]=1
[Text.Encoding]::ASCII.GetBytes("MOBI").CopyTo($b,112)
$b[126]=253;$b[127]=233
[Text.Encoding]::ASCII.GetBytes("<p>read test</p>").CopyTo($b,144)
[IO.File]::WriteAllBytes("$d/b.mobi",$b)
if($t.GetMethod("Mobi",40).Invoke($null,@("$d/b.mobi")) -ne 'read test'){throw 'mobi'}
"PASS HTML, link, MOBI"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$epubPath="$d/malformed.epub"
$zip=[IO.Compression.ZipFile]::Open($epubPath,[IO.Compression.ZipArchiveMode]::Create)
function Add-EpubText($name,$content){
    $entry=$zip.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal)
    $writer=[IO.StreamWriter]::new($entry.Open(),[Text.UTF8Encoding]::new($false))
    try{$writer.Write($content)}finally{$writer.Dispose()}
}
try{
    Add-EpubText 'META-INF/container.xml' '<container xmlns="urn:oasis:names:tc:opendocument:xmlns:container"><rootfiles><rootfile full-path="OEBPS/content.opf"/></rootfiles></container>'
    Add-EpubText 'OEBPS/content.opf' '<package xmlns="http://www.idpf.org/2007/opf"><manifest><item id="c1" href="chapter.xhtml" media-type="application/xhtml+xml"/></manifest><spine><itemref idref="c1"/></spine></package>'
    Add-EpubText 'OEBPS/chapter.xhtml' '<html xmlns="http://www.w3.org/1999/xhtml"><body><p>“快夸夸我！(｡>∀<｡)”</p><p>ε٩(๑> ₃ <)۶з</p><p>A & B &amp; C</p><script>hidden</script></body></html>'
}finally{$zip.Dispose()}
$epubText=$t.GetMethod('LoadBook',40).Invoke($null,@($epubPath))
if(!$epubText.Contains('(｡>∀<｡)') -or !$epubText.Contains('ε٩(๑> ₃ <)۶з') -or !$epubText.Contains('A & B & C') -or $epubText.Contains('hidden') -or !$epubText.Contains("`n")){throw 'malformed epub'}
"PASS EPUB malformed XHTML"
$docxPath="$d/sample.docx"
$zip=[IO.Compression.ZipFile]::Open($docxPath,[IO.Compression.ZipArchiveMode]::Create)
try{
    $entry=$zip.CreateEntry('word/document.xml')
    $writer=[IO.StreamWriter]::new($entry.Open(),[Text.UTF8Encoding]::new($false))
    try{$writer.Write('<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>第一章 DOCX</w:t></w:r></w:p><w:p><w:r><w:t>正文</w:t><w:tab/><w:t>第二列</w:t><w:br/><w:t>换行内容</w:t></w:r></w:p></w:body></w:document>')}finally{$writer.Dispose()}
}finally{$zip.Dispose()}
function New-TestPdf([string]$path,[string]$text){
    $content="BT /F1 18 Tf 72 720 Td ($text) Tj ET"
    $objects=@(
        '<< /Type /Catalog /Pages 2 0 R >>',
        '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
        '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
        '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
        "<< /Length $($content.Length) >>`nstream`n$content`nendstream"
    )
    $pdf=[Text.StringBuilder]::new();[void]$pdf.Append("%PDF-1.4`n");$offsets=@()
    for($i=0;$i -lt $objects.Count;$i++){$offsets+=$pdf.Length;[void]$pdf.Append("$($i+1) 0 obj`n$($objects[$i])`nendobj`n")}
    $xref=$pdf.Length;[void]$pdf.Append("xref`n0 6`n0000000000 65535 f `n")
    foreach($offset in $offsets){[void]$pdf.Append(('{0:D10} 00000 n '+"`n" -f $offset))}
    [void]$pdf.Append("trailer`n<< /Size 6 /Root 1 0 R >>`nstartxref`n$xref`n%%EOF`n")
    [IO.File]::WriteAllText($path,$pdf.ToString(),[Text.Encoding]::ASCII)
}
$loadBook=$t.GetMethod('LoadBook',40)
$docxText=[string]$loadBook.Invoke($null,@($docxPath))
if($docxText -notmatch '第一章 DOCX' -or $docxText -notmatch '正文\s+第二列' -or $docxText -notmatch '换行内容'){throw 'docx text extraction'}
$pdfPath="$d/text.pdf";New-TestPdf $pdfPath 'PDF text extraction 123'
$pdfText=[string]$loadBook.Invoke($null,@($pdfPath))
if($pdfText -notmatch 'PDF' -or $pdfText -notmatch 'extraction' -or $pdfText -notmatch '123'){throw 'pdf text extraction'}
$scannedPath="$d/scanned.pdf";New-TestPdf $scannedPath ''
try{$loadBook.Invoke($null,@($scannedPath))|Out-Null;throw 'scanned pdf was accepted'}catch{if(!$_.Exception.InnerException -or $_.Exception.InnerException.Message -notmatch '扫描图片型'){throw}}
"PASS DOCX and text PDF extraction"
Add-Type -AssemblyName System.Xml.Linq
$argsHtml=[object[]]@('<html><title>标题</title><div id="story"><p>正文</p><span>过滤</span></div><a href="/b">继续</a></html>',[uri]'https://example.org/a',[System.Xml.Linq.XElement]::Parse('<site body="//div" remove="//span" next="//a"/>'),$null,$null)
$text=$t.GetMethod('Extract',40).Invoke($null,$argsHtml)
if($text -ne '正文' -or $argsHtml[4] -ne 'https://example.org/b'){throw 'site extraction'}
$f=[Activator]::CreateInstance($t,@("$d/state.xml"))
$t.GetField('data',36).SetValue($f,"$d/state.xml")
$t.GetField('db',36).SetValue($f,[System.Xml.Linq.XElement]::Parse('<state />'))
$t.GetField('mouseAwayHidden',36).SetValue($f,$false)
$opt=$t.GetField('opt',36).GetValue($f)
$opt.不透明度=0
$opt.文字不透明度=100
$opt.多行模式=$true
$opt.自动换行=$true
$opt.鼠标移出隐藏正文=$false
Invoke-Strip Open @("$d/b.txt")
Invoke-Strip Jump @(0)
$firstLineEnd=$t.GetField('end',36).GetValue($f)
$pageEnd=$t.GetField('pageEnd',36).GetValue($f)
if($pageEnd -le $firstLineEnd){throw 'multi-line page boundary'}
$onWheel.Invoke($f,@([System.Windows.Forms.MouseEventArgs]::new([System.Windows.Forms.MouseButtons]::None,0,0,0,-120)))
if($t.GetField('pos',36).GetValue($f) -ne $pageEnd){throw 'wheel down did not turn to next page'}
$onWheel.Invoke($f,@([System.Windows.Forms.MouseEventArgs]::new([System.Windows.Forms.MouseButtons]::None,0,0,0,120)))
if($t.GetField('pos',36).GetValue($f) -ne 0){throw 'wheel up did not turn to previous page'}
$bitmap=Invoke-Strip PaintPage @([int]$f.Width,300)
$bytes=New-Object byte[] ($f.Width*300*4)
$bitmap.CopyPixels($bytes,($f.Width*4),0)
if($bytes[3] -gt 1 -or !($bytes -contains 255)){throw 'alpha'}
if($t.GetField('rows',36).GetValue($f).Count -lt 2){throw 'rows'}
if($f.ShowInTaskbar){throw 'taskbar'}
$opt.不透明度=100
$bitmap=Invoke-Strip PaintPage @([int]$f.Width,300)
$bytes=New-Object byte[] ($f.Width*300*4)
$bitmap.CopyPixels($bytes,($f.Width*4),0)
$m=[int]$t.GetField('marginTop',36).GetValue($f)
if($bytes[(5*$f.Width+5)*4+3] -gt 1){throw 'margin is not transparent'}
if($bytes[(($m*$f.Width)+$m)*4+3] -gt 1){throw 'rounded corner is not transparent'}
$centerX=[int]($f.Width/2);$centerY=[int]($m+150)
if($bytes[(($centerY*$f.Width)+$centerX)*4+3] -lt 250){throw 'content background missing'}
$t.GetField('mouseAwayHidden',36).SetValue($f,$true)
$bitmap=Invoke-Strip PaintPage @([int]$f.Width,300)
$bytes=New-Object byte[] ($f.Width*300*4)
$bitmap.CopyPixels($bytes,($f.Width*4),0)
for($k=3;$k -lt $bytes.Length;$k+=4){if($bytes[$k] -gt 1){throw 'mouse hidden content'}}
$t.GetField('mouseAwayHidden',36).SetValue($f,$false)
$bitmap=Invoke-Strip PaintPage @([int]$f.Width,300)
$bytes=New-Object byte[] ($f.Width*300*4)
$bitmap.CopyPixels($bytes,($f.Width*4),0)
if(!($bytes -contains 255)){throw 'mouse shown content'}
$opt.鼠标移出隐藏正文=$true
$opt.鼠标移入按键='Ctrl'
$t.GetField('mouseOver',36).SetValue($f,$false)
$t.GetField('mouseAwayHidden',36).SetValue($f,$true)
$t.GetMethod('RevealMouse',36).Invoke($f,@([System.Windows.Forms.Keys]::ControlKey))
if($t.GetField('mouseAwayHidden',36).GetValue($f)){throw 'ctrl entry did not reveal'}
[System.Windows.Forms.Control].GetMethod('OnKeyUp',36).Invoke($f,@([System.Windows.Forms.KeyEventArgs]::new([System.Windows.Forms.Keys]::ControlKey)))
[System.Windows.Forms.Control].GetMethod('OnMouseMove',36).Invoke($f,@([System.Windows.Forms.MouseEventArgs]::new([System.Windows.Forms.MouseButtons]::None,0,0,0,0)))
if($t.GetField('mouseAwayHidden',36).GetValue($f)){throw 'content hid while mouse remained inside'}
[System.Windows.Forms.Control].GetMethod('OnMouseLeave',36).Invoke($f,@([EventArgs]::Empty))
if(!$t.GetField('mouseAwayHidden',36).GetValue($f)){throw 'mouse leave did not hide'}
$t.GetField('userAwayHidden',36).SetValue($f,$true)
$t.GetField('mouseOver',36).SetValue($f,$false)
[System.Windows.Forms.Control].GetMethod('OnKeyDown',36).Invoke($f,@([System.Windows.Forms.KeyEventArgs]::new([System.Windows.Forms.Keys]::ControlKey)))
if(!$t.GetField('userAwayHidden',36).GetValue($f) -or !$t.GetField('mouseAwayHidden',36).GetValue($f)){throw 'key alone revealed boss-hidden window'}
$t.GetMethod('RevealMouse',36).Invoke($f,@([System.Windows.Forms.Keys]::ControlKey))
if(!$t.GetField('userAwayHidden',36).GetValue($f)){throw 'mouse must not cancel manual hide'}
$f.Dispose()
"PASS site rules, transparent margin, text layer, multiline, mouse hide, one-time reveal, manual hide isolation"

$match=$t.GetMethod('RevealKeyMatches',40)
$cases=@(
 @('None',[System.Windows.Forms.Keys]::None,[System.Windows.Forms.Keys]::A,$true),
 @('Ctrl',[System.Windows.Forms.Keys]::None,[System.Windows.Forms.Keys]::A,$false),
 @('Ctrl',[System.Windows.Forms.Keys]::Control,[System.Windows.Forms.Keys]::A,$true),
 @('Ctrl',[System.Windows.Forms.Keys]::None,[System.Windows.Forms.Keys]::ControlKey,$true),
 @('Shift',[System.Windows.Forms.Keys]::Shift,[System.Windows.Forms.Keys]::A,$true),
 @('Shift',[System.Windows.Forms.Keys]::Control,[System.Windows.Forms.Keys]::A,$false),
 @('Alt',[System.Windows.Forms.Keys]::Alt,[System.Windows.Forms.Keys]::A,$true)
)
foreach($case in $cases){if($match.Invoke($null,$case[0..2]) -ne $case[3]){throw "mouse reveal $($case[0])"}}
"PASS mouse reveal modifiers"

$pt=$t.Assembly.GetType('Preferences')
$validate=$t.GetMethod('ValidatePreferences',40)
$prefs=[Activator]::CreateInstance($pt)
if($prefs.背景色.ToArgb() -ne [Drawing.Color]::FromArgb(244,248,253).ToArgb() -or $prefs.文字色.ToArgb() -ne [Drawing.Color]::Black.ToArgb()){throw 'default colors'}
if($prefs.圆角半径 -ne 7){throw 'default rounded corners'}
if($prefs.上边距 -ne 0 -or $prefs.下边距 -ne 0 -or $prefs.左边距 -ne 0 -or $prefs.右边距 -ne 0){throw 'default content margins'}
$altA=[System.Windows.Forms.Keys]([int][System.Windows.Forms.Keys]::A -bor [int][System.Windows.Forms.Keys]::Alt)
$altD=[System.Windows.Forms.Keys]([int][System.Windows.Forms.Keys]::D -bor [int][System.Windows.Forms.Keys]::Alt)
if($prefs.老板键 -ne 'Alt+S' -or $prefs.上一步 -ne [System.Windows.Forms.Keys]::A -or $prefs.下一步 -ne [System.Windows.Forms.Keys]::D -or $prefs.上一章 -ne $altA -or $prefs.下一章 -ne $altD -or $prefs.快捷命令 -ne '' -or $prefs.自动播放 -ne '' -or $prefs.有声阅读 -ne '' -or $prefs.下一页 -ne '' -or $prefs.关键词 -ne ''){throw 'default shortcuts'}
$validate.Invoke($null,@($prefs)) | Out-Null
$prefs.快捷命令='find-text=Alt+S'
try{$validate.Invoke($null,@($prefs));throw 'duplicate hotkey was accepted'}catch{if(!$_.Exception.InnerException -or $_.Exception.InnerException.Message -notmatch '不能相同'){throw}}
$prefs=[Activator]::CreateInstance($pt);$prefs.快捷命令='find-text=A'
try{$validate.Invoke($null,@($prefs));throw 'reading key shortcut conflict was accepted'}catch{if(!$_.Exception.InnerException -or $_.Exception.InnerException.Message -notmatch '上一步'){throw}}
$prefs=[Activator]::CreateInstance($pt);$prefs.网页代理='127.0.0.1:7890'
try{$validate.Invoke($null,@($prefs));throw 'proxy without scheme was accepted'}catch{if(!$_.Exception.InnerException -or $_.Exception.InnerException.Message -notmatch '代理格式无效'){throw}}
$prefs=[Activator]::CreateInstance($pt);$prefs.窗口标题='   '
try{$validate.Invoke($null,@($prefs));throw 'blank title was accepted'}catch{if(!$_.Exception.InnerException -or $_.Exception.InnerException.Message -notmatch '不能为空'){throw}}
"PASS settings validation"
