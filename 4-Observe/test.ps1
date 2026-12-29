$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1') -Test
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'build')
try {
    & .\Tests.exe
    if ($LASTEXITCODE -ne 0) { throw '测试未通过' }
} finally {
    Pop-Location
}
