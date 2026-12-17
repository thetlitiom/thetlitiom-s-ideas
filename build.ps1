# Build directly with Android SDK tools. No Gradle installation is required.
param(
    [string]$Sdk = $env:ANDROID_HOME,
    [string]$Tools,
    [string]$Platform,
    [string]$Jdk = $env:JAVA_HOME
)
$ErrorActionPreference = 'Stop'

function Invoke-BuildTool {
    param([string]$Program)
    & $Program @args
    if ($LASTEXITCODE -ne 0) { throw "$Program failed with exit code $LASTEXITCODE." }
}

if (!$Sdk) { $Sdk = $env:ANDROID_SDK_ROOT }
if (!$Sdk -and !$Tools -and !$Platform -and (Test-Path -LiteralPath "$PSScriptRoot/.local/sdk.json")) {
    $paths = Get-Content -LiteralPath "$PSScriptRoot/.local/sdk.json" -Raw | ConvertFrom-Json
    $Tools = $paths.tools
    $Platform = $paths.platform
}
if (!$Sdk -and (!$Tools -or !$Platform)) {
    throw 'Set ANDROID_HOME, pass -Sdk, or specify both -Tools and -Platform.'
}
if (!$Tools) { $Tools = Join-Path $Sdk 'build-tools/35.0.0' }
if (!$Platform) { $Platform = Join-Path $Sdk 'platforms/android-35' }
$Tools = (Resolve-Path -LiteralPath $Tools).Path
$android = (Resolve-Path -LiteralPath "$Platform/android.jar").Path
if (!$Jdk) {
    $properties = & java -XshowSettings:properties -version 2>&1 | Out-String
    if ($properties -match 'java\.home = ([^\r\n]+)') { $Jdk = $Matches[1].Trim() }
}
$bin = (Resolve-Path -LiteralPath "$Jdk/bin").Path
$classpath = $android + [IO.Path]::PathSeparator + "$Tools/core-lambda-stubs.jar"
$signer = "$Tools/lib/apksigner.jar"
$previousPassword = $env:DAILY_PASS
$work = 'build/' + [Guid]::NewGuid().ToString('N')
Push-Location -LiteralPath $PSScriptRoot
try {
    # Fresh intermediates prevent stale resources and classes from entering the APK.
    New-Item -ItemType Directory -Path "$work/gen", "$work/classes", "$work/dex" | Out-Null
    # aapt2 on Windows can misread non-ASCII characters in absolute SDK paths.
    if ($IsWindows -and $android -match '[^\x00-\x7F]') {
        Copy-Item -LiteralPath $android -Destination "$work/android.jar"
        $android = "$work/android.jar"
    }
    Invoke-BuildTool "$Tools/aapt2" compile --dir src/main/res -o "$work/res.zip"
    Invoke-BuildTool "$Tools/aapt2" link -I $android --manifest src/main/AndroidManifest.xml `
        --java "$work/gen" -o "$work/base.apk" "$work/res.zip"
    $files = (Get-ChildItem src/main/java, "$work/gen" -Recurse -Filter '*.java').FullName
    Invoke-BuildTool "$bin/javac" '-J-Duser.language=en' '-Xlint:-options' -encoding UTF-8 -source 8 -target 8 -bootclasspath $classpath `
        -d "$work/classes" @files
    Invoke-BuildTool "$bin/jar" cf "$work/code.jar" -C "$work/classes" .
    Invoke-BuildTool "$bin/java" -cp "$Tools/lib/d8.jar" com.android.tools.r8.D8 `
        --min-api 26 --lib $android --output "$work/dex" "$work/code.jar"
    Invoke-BuildTool "$bin/jar" uf "$work/base.apk" -C "$work/dex" classes.dex
    Invoke-BuildTool "$Tools/zipalign" -f 4 "$work/base.apk" "$work/aligned.apk"

    $key = '.local/signing.p12'
    $passwordFile = '.local/signing.local'
    if (!(Test-Path -LiteralPath $key)) {
        if (Test-Path -LiteralPath $passwordFile) { throw 'Restore the missing signing.p12 first.' }
        New-Item -ItemType Directory -Path .local -Force | Out-Null
        $env:DAILY_PASS = [Guid]::NewGuid().ToString('N')
        Invoke-BuildTool "$bin/keytool" '-J-Duser.language=en' -genkeypair -keystore $key -storetype PKCS12 `
            '-storepass:env' DAILY_PASS -alias daily -keyalg RSA -keysize 3072 `
            -validity 15000 -dname 'CN=Daily Tasks'
        Set-Content -LiteralPath $passwordFile -Value $env:DAILY_PASS -NoNewline -Encoding ascii
    }
    $env:DAILY_PASS = (Get-Content -LiteralPath $passwordFile -Raw).Trim()
    Invoke-BuildTool "$bin/java" -jar $signer sign --ks $key --ks-pass env:DAILY_PASS `
        --v4-signing-enabled false --out "$work/DailyTasks.apk" "$work/aligned.apk"
    Invoke-BuildTool "$bin/java" -jar $signer verify --verbose "$work/DailyTasks.apk"
    Copy-Item -LiteralPath "$work/DailyTasks.apk" -Destination build/DailyTasks.apk -Force
    Write-Host 'Built and verified build/DailyTasks.apk'
} finally {
    $env:DAILY_PASS = $previousPassword
    Pop-Location
    $directory = Join-Path $PSScriptRoot $work
    if (Test-Path -LiteralPath $directory) {
        $resolved = (Resolve-Path -LiteralPath $directory).Path
        if ([IO.Path]::GetDirectoryName($resolved) -eq (Join-Path $PSScriptRoot 'build') -and
            [IO.Path]::GetFileName($resolved) -match '^[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
