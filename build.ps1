Set-Location $PSScriptRoot
$ErrorActionPreference = 'Stop'
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$appDir = Join-Path $PSScriptRoot 'build\app'
New-Item -ItemType Directory -Path $appDir -Force | Out-Null
$appExe = Join-Path $appDir 'MoXing.App.exe'

$icon = Join-Path $PSScriptRoot 'TB.ico'
if (!(Test-Path -LiteralPath $icon)) { throw '找不到程序图标 TB.ico' }

$speech = Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Speech\*\System.Speech.dll" | Select-Object -First 1 -ExpandProperty FullName
$donateResource = "/resource:$PSScriptRoot\ER.png,MoXing.Donate.png"
& $csc /nologo /target:winexe /optimize+ /win32icon:TB.ico /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Xml.Linq.dll /r:Microsoft.VisualBasic.dll /r:"$speech" /platform:x64 /lib:"$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /r:HtmlAgilityPack.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll /r:System.Web.Extensions.dll /r:UglyToad.PdfPig.dll /r:UglyToad.PdfPig.Core.dll /r:UglyToad.PdfPig.Fonts.dll /r:UglyToad.PdfPig.Tokenization.dll /r:UglyToad.PdfPig.Tokens.dll /r:UglyToad.PdfPig.DocumentLayoutAnalysis.dll /r:Microsoft.Bcl.HashCode.dll /r:System.Memory.dll /r:System.Buffers.dll /r:System.Numerics.Vectors.dll /r:System.Runtime.CompilerServices.Unsafe.dll /r:System.ValueTuple.dll /resource:licenses/GlassReader-LICENSE.txt,GlassReader.LICENSE $donateResource /out:"$appExe" AssemblyInfo.cs GlassControls.cs GlassMenu.cs Panels.cs Interaction.cs Paging.cs Surface.cs Sites.cs Dialog.cs Strip.cs Book.cs Features.cs Web.cs Settings.cs Attach.cs
if ($LASTEXITCODE) { throw '核心程序编译失败' }

$runtimeFiles = @(
    'HtmlAgilityPack.dll',
    'Microsoft.Web.WebView2.Core.dll',
    'Microsoft.Web.WebView2.WinForms.dll',
    'WebView2Loader.dll',
    'UglyToad.PdfPig.dll',
    'UglyToad.PdfPig.Core.dll',
    'UglyToad.PdfPig.Fonts.dll',
    'UglyToad.PdfPig.Tokenization.dll',
    'UglyToad.PdfPig.Tokens.dll',
    'UglyToad.PdfPig.DocumentLayoutAnalysis.dll',
    'Microsoft.Bcl.HashCode.dll',
    'System.Memory.dll',
    'System.Buffers.dll',
    'System.Numerics.Vectors.dll',
    'System.Runtime.CompilerServices.Unsafe.dll',
    'System.ValueTuple.dll'
)
foreach ($file in $runtimeFiles) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination (Join-Path $appDir $file) -Force
}

$payload = Join-Path $PSScriptRoot 'build\payload.zip'
if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($appDir, $payload, [IO.Compression.CompressionLevel]::Optimal, $false)

$resourceArg = "/resource:$payload,MoXing.Payload.zip"
& $csc /nologo /target:winexe /optimize+ /platform:x64 /win32icon:TB.ico /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll $resourceArg /out:墨行.exe SingleExe.cs AssemblyInfo.cs
if ($LASTEXITCODE) { throw '单文件启动器编译失败' }

$portable = Join-Path $PSScriptRoot '墨行便携版'
New-Item -ItemType Directory -Path $portable -Force | Out-Null
foreach ($legacy in @('HtmlAgilityPack.dll','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll')) {
    $old = Join-Path $portable $legacy
    if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Force }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '墨行.exe') -Destination (Join-Path $portable '墨行.exe') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '使用说明.txt') -Destination (Join-Path $portable '使用说明.txt') -Force
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'licenses') -File | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $portable $_.Name) -Force
}
$zipPath = Join-Path $PSScriptRoot '墨行便携版.zip'
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
[IO.Compression.ZipFile]::CreateFromDirectory($portable, $zipPath, [IO.Compression.CompressionLevel]::Optimal, $true)

Write-Host ('已生成单文件程序: ' + (Join-Path $PSScriptRoot '墨行.exe'))
