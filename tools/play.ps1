# Builds the development version, lets the automated player play it and prints its log.
param([switch]$NoBuild)
$root = Split-Path $PSScriptRoot
if (-not $NoBuild) {
    Remove-Item "$root\Builds\Test" -Recurse -Force -ErrorAction SilentlyContinue
    & "$PSScriptRoot\unity.ps1" BuildTest
}
if (-not (Test-Path "$root\Builds\Test\Test.exe")) { 'no build'; exit 1 }
$out = "$root\Builds\shots"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
$p = Start-Process "$root\Builds\Test\Test.exe" -PassThru -ArgumentList '-batchmode', '-flat', '-autoplay', "`"$out`"", '-logFile', "`"$root\Logs\play.log`""
if (-not $p.WaitForExit(600000)) { $p.Kill(); 'TIMEOUT' }
"play exit $($p.ExitCode)"
Get-Content "$out\log.txt" -ErrorAction SilentlyContinue | Select-Object -First 150
(Get-ChildItem $out -ErrorAction SilentlyContinue).Name -join ' '
