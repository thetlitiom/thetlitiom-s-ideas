$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Force -Path build/tests | Out-Null
    $package = 'cn/thetlitiom/focuslock'
    & javac -encoding UTF-8 --release 8 -Xlint:-options -d build/tests `
        "src/main/java/$package/Rules.java" "src/main/java/$package/ChromeRecovery.java" `
        "src/test/java/$package/RulesTest.java"
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
    & java -cp build/tests cn.thetlitiom.focuslock.RulesTest
    if ($LASTEXITCODE -ne 0) { throw 'Rule checks failed' }
} finally {
    Pop-Location
}
