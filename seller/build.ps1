$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$references = 'WindowsBase','UIAutomationClient','UIAutomationTypes' | ForEach-Object {
    "/reference:$framework\WPF\$_.dll"
}
$sources = 'Program','ChromeWindow','ChartReader','ListingFlow','OrderLog','SelfTest' | ForEach-Object {
    Join-Path $PSScriptRoot "$_.cs"
}
$sources += Join-Path $PSScriptRoot '..\shared\PriceRule.cs'
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $bin -Force | Out-Null
$exe = Join-Path $bin 'SteamCardAutoSeller.exe'
& $compiler /nologo /codepage:65001 /warnaserror+ /optimize+ /target:exe /platform:x64 "/out:$exe" @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
& $exe --self-test
if ($LASTEXITCODE -ne 0) { throw 'Seller checks failed' }
Copy-Item -LiteralPath $exe -Destination (Join-Path $bin 'CardSeller.exe')
