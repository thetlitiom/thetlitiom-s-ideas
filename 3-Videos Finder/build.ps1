[CmdletBinding()]
param(
    [switch]$Installer,
    [string]$MakeNSIS = 'makensis.exe'
)
$ErrorActionPreference = 'Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw '需要 Windows x64 和 .NET Framework 4.8。' }
if ($Installer) { $MakeNSIS = (Get-Command $MakeNSIS -CommandType Application -ErrorAction Stop).Source }
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path 'build\bin' -Force | Out-Null
    $wv = 'third_party\WebView2'
    foreach ($file in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll') {
        Copy-Item -LiteralPath "$wv\$file" -Destination 'build\bin' -Force
    }
    foreach ($notice in 'LICENSE.txt','NOTICE.txt') {
        Copy-Item -LiteralPath "$wv\$notice" -Destination "build\bin\WebView2-$notice" -Force
    }
    & $csc /nologo /target:exe /r:System.Drawing.dll /out:build\Art.exe tools\Art.cs
    if ($LASTEXITCODE) { throw '无法编译图标生成器。' }
    Push-Location -LiteralPath 'build'
    try {
        & .\Art.exe
        if ($LASTEXITCODE) { throw '无法生成图标。' }
    } finally { Pop-Location }
    $options = @(
        '/nologo', '/platform:x64', '/optimize+',
        "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\PresentationFramework.dll", '/r:System.Xaml.dll',
        '/r:System.Web.Extensions.dll', '/r:System.Xml.Linq.dll',
        "/r:$wv\Microsoft.Web.WebView2.Core.dll", "/r:$wv\Microsoft.Web.WebView2.Wpf.dll",
        '/resource:src\Window.xaml,Main', '/resource:src\Detail.xaml,Detail',
        '/resource:build\app.ico,Icon', '/win32icon:build\app.ico',
        'src\App.cs', 'src\Core.cs', 'src\Portal.cs'
    )
    & $csc /target:winexe /out:build\bin\视频寻找酱.exe @options
    if ($LASTEXITCODE) { throw '应用编译失败。' }
    & $csc /target:exe /main:Finder.Tests /out:build\bin\Tests.exe @options tests\Tests.cs
    if ($LASTEXITCODE) { throw '测试程序编译失败。' }
    if ($Installer) {
        & $MakeNSIS /V2 tools\setup.nsi
        if ($LASTEXITCODE) { throw '安装包生成失败。' }
    }
} finally { Pop-Location }
