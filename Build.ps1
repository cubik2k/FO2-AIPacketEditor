# Fallout 2 AI Packet Editor - build script.
# Builds the self-tests, runs them, then builds AIPacketEditor_<version>.exe and copies it to AIPacketEditor.exe.
# Needs only .NET Framework 4 (csc.exe ships with Windows).
#
#   .\Build.ps1                          tests use the ai.txt files listed in samples.local.txt (one path per line)
#   .\Build.ps1 -Samples D:\Game\data\data\ai.txt
#   .\Build.ps1 -SkipTests
param(
    [string[]]$Samples,
    [string]$TestTemp = $env:TEMP,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$refs = @('/reference:System.dll','/reference:System.Core.dll','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll')
$src = @('AiModel.cs','AiHeader.cs','Schema.cs','GameData.cs','GamePaths.cs','MainForm.cs','MainForm.Edit.cs','MainForm.Files.cs','MainForm.Header.cs','MainForm.Paths.cs')

$version = ([regex]::Match((Get-Content -LiteralPath 'MainForm.cs' -Raw -Encoding UTF8), 'Version\s*=\s*"([^"]+)"')).Groups[1].Value
$exeName = 'AIPacketEditor_' + $version.Replace('.', '_') + '.exe'

if (-not $SkipTests) {
    if (-not $Samples -and (Test-Path -LiteralPath 'samples.local.txt')) {
        $Samples = Get-Content -LiteralPath 'samples.local.txt' -Encoding UTF8 | Where-Object { $_.Trim() -and -not $_.TrimStart().StartsWith('#') }
    }
    if (-not $Samples) { Write-Output '[INFO] No sample ai.txt given: only the tests that need no game files will run.' }
    $test = Join-Path $TestTemp 'AIPacketEditor_SelfTest.exe'
    & $csc /nologo /codepage:65001 /target:exe /main:AiPacketEditor.SelfTest /optimize+ "/out:$test" $refs $src SelfTest.cs
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    & $test "--temp=$TestTemp" $Samples
    $result = $LASTEXITCODE
    Remove-Item -LiteralPath $test
    if ($result -ne 0) { exit $result }
}

& $csc /nologo /codepage:65001 /target:winexe /main:AiPacketEditor.Program /platform:anycpu /optimize+ "/out:$exeName" $refs $src
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Output "[OK] Built $exeName."
$target = Join-Path $PSScriptRoot 'AIPacketEditor.exe'
$running = Get-Process -Name AIPacketEditor -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $target }
if ($running) {
    Write-Output "[INFO] AIPacketEditor.exe is running, so it was not replaced. Use $exeName."
} else {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $exeName) -Destination $target -Force
    Write-Output '[OK] Updated AIPacketEditor.exe.'
}
exit 0
