# Requires 64-bit Windows PowerShell or PowerShell 7 and the in-box .NET Framework 4.8.
param([switch]$Test)
$ErrorActionPreference='Stop'
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
Push-Location -LiteralPath $PSScriptRoot
try {
    if ($PSScriptRoot -match '^[Cc]:') { throw 'Build on a non-system drive, such as D: or F:.' }
    $out=Join-Path $PSScriptRoot 'build'
    $null=New-Item -ItemType Directory -Path "$out\temp" -Force
    $env:TEMP="$out\temp"
    $env:TMP=$env:TEMP
    $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $refs=@("/r:$fx\WPF\UIAutomationClient.dll","/r:$fx\WPF\UIAutomationTypes.dll","/r:$fx\WPF\WindowsBase.dll",
            '/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
    function Invoke-FocusCompiler {
        & "$fx\csc.exe" /nologo /codepage:65001 /utf8output /optimize+ /platform:x64 /warnaserror+ @refs @args
        if ($LASTEXITCODE -ne 0) { throw 'C# compilation failed' }
    }
    Invoke-FocusCompiler /out:build\temp\Icon.exe tools\Icon.cs src\Theme.cs
    & .\build\temp\Icon.exe build\temp\moon.ico
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed' }
    $common=@('/win32icon:build\temp\moon.ico','/win32manifest:src\app.manifest','src\Shared.cs','src\Theme.cs')
    $app=@('src\App.cs','src\Rules.cs','src\BrowserBar.cs','src\Watcher.cs')
    $wizard=@('src\Install.cs','src\Wizard.cs','/resource:build\temp\FocusLock.exe,FocusLock.exe')
    Invoke-FocusCompiler /target:winexe /out:build\temp\FocusLock.exe @common @app
    Invoke-FocusCompiler /target:winexe /out:build\FocusLock-Setup.exe @common @wizard
    if ($Test) {
        $uiRefs=@("/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\System.Xaml.dll")
        Invoke-FocusCompiler /define:TESTS /out:build\temp\Tests.exe /main:FocusLock.Tests @uiRefs @common @app @wizard tests\Tests.cs tests\TabFixture.cs
        & .\build\temp\Tests.exe
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
    }
    Get-FileHash -Algorithm SHA256 -LiteralPath "$out\FocusLock-Setup.exe" | Format-List Hash,Path
} finally {
    Pop-Location
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
}
