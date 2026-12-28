[CmdletBinding()]
param([ValidateSet('offline', 'online', 'login', 'portal', 'remember')][string]$Mode='offline')
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
$tests = Join-Path $PSScriptRoot 'build\bin\Tests.exe'
$output = Join-Path $PSScriptRoot 'build\test-output'
New-Item -ItemType Directory -Path $output -Force | Out-Null
Push-Location -LiteralPath $output
try {
    if ($Mode -eq 'remember') {
        $id = [guid]::NewGuid().ToString('N')
        & $tests save $id
        if ($LASTEXITCODE) { throw '登录状态保存测试失败。' }
        Start-Sleep -Seconds 2
        & $tests restore $id
    } elseif ($Mode -eq 'online') {
        & $tests
    } else {
        & $tests $Mode
    }
    if ($LASTEXITCODE) { throw "测试失败 ($Mode)" }
} finally { Pop-Location }
