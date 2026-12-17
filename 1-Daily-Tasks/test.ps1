# Check bundled translations and run scheduler tests without an Android SDK.
$ErrorActionPreference = 'Stop'

function Get-TranslationSignatures([string]$Path) {
    [xml]$document = Get-Content -LiteralPath $Path -Raw -Encoding utf8
    foreach ($entry in $document.resources.ChildNodes) {
        if ($entry.NodeType -ne 'Element') { continue }
        $key = $entry.LocalName + '/' + $entry.GetAttribute('name')
        $values = if ($entry.LocalName -eq 'plurals') {
            if (!$entry.SelectSingleNode("item[@quantity='other']")) { throw "Missing plural fallback for $key" }
            $entry.SelectNodes('item')
        } else { $entry }
        # Languages can use different plural forms, but each must accept the same arguments.
        $formats = foreach ($value in $values) {
            if (!$value.InnerText.Trim()) { throw "Empty translation for $key in $Path" }
            ([regex]::Matches($value.InnerText, '%\d+\$[ds]').Value | Sort-Object) -join ','
        }
        "$key $($formats | Sort-Object -Unique)"
    }
}

Push-Location -LiteralPath $PSScriptRoot
try {
    $english = Get-TranslationSignatures 'src/main/res/values/strings.xml'
    $chinese = Get-TranslationSignatures 'src/main/res/values-zh/strings.xml'
    $differences = Compare-Object $english $chinese -CaseSensitive
    if ($differences) { throw "Mismatched translation keys or arguments: $($differences.InputObject)" }
    Write-Host "$($english.Count) bilingual resources checked"

    $out = 'build/tests'
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $tests = (Get-ChildItem src/test/java -Recurse -Filter '*.java').FullName
    javac '-J-Duser.language=en' '-Xlint:-options' --release 8 -encoding UTF-8 -d $out src/main/java/cn/jinribizuo/daily/Plan.java $tests
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }

    foreach ($suite in 'PlanTest', 'Compare') {
        java -cp $out "cn.jinribizuo.daily.$suite"
        if ($LASTEXITCODE) { throw "$suite failed." }
    }
} finally {
    Pop-Location
}
