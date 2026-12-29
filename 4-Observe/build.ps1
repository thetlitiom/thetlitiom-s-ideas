param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $fx 'csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw '需要 64 位 Windows 和 .NET Framework 4.8。' }
    $refs = @('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
    $options = @('/nologo','/utf8output','/optimize+','/r:Microsoft.CSharp.dll','/r:System.Xaml.dll',
        '/r:System.Security.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll',
        '/resource:src\Main.xaml,Main.xaml','/win32icon:src\Yeji.ico','/win32manifest:src\app.manifest')
    $sources = @('src\Core.cs','src\Dashboard.cs','src\LoginShortcut.cs','src\Usage.cs','src\CalendarReport.cs')
    [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'build')) | Out-Null
    if ($Test) {
        $options += @('/target:exe','/out:build\Tests.exe','/main:Yeji.Tests')
        $sources += 'tests\Tests.cs'
    } else {
        $options += @('/target:winexe','/out:build\页迹.exe')
    }
    & $compiler @refs @options @sources
    if ($LASTEXITCODE -ne 0) { throw '编译失败' }
} finally {
    Pop-Location
}
