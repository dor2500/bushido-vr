# Runs one ProjectSetup method in batch mode: pwsh tools/unity.ps1 BuildTest [Android]
param([string]$Method, [string]$Target = 'StandaloneWindows64')
$root = Split-Path $PSScriptRoot
$log = "$root\Logs\$Method.log"
$p = Start-Process 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe' -PassThru -Wait -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$root`"", '-buildTarget', $Target, '-executeMethod', "Bushido.EditorTools.ProjectSetup.$Method", '-logFile', "`"$log`""
"exit $($p.ExitCode)"
Select-String $log -Pattern '^BUSHIDO', 'error CS\d', 'Shader error', 'Shader warning', '^\w*Exception', '^Error' -CaseSensitive | ForEach-Object Line | Select-Object -Unique -First 40
