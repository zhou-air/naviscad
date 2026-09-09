$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$workspace = Split-Path -Parent $projectRoot
$exe = Join-Path $projectRoot 'src\PipeModelChecker.Navisworks\bin\Release\net48\PipeModelChecker.exe'
$output = Join-Path $projectRoot 'output'
$logs = Join-Path $projectRoot 'logs'
$config = Join-Path $projectRoot 'config\navisworks_extraction.json'
$nwc = Join-Path $workspace 'DEMO-SITE-2026-08-12.nwc'
$rvm = Join-Path $workspace 'DEMO-SITE-2026-08-12.RVM'
if (-not (Test-Path -LiteralPath $exe)) { throw "Build Release first: $exe" }
$arguments = @('--input', ('"' + $nwc + '"'), '--input', ('"' + $rvm + '"'), '--output', ('"' + $output + '"'), '--config', ('"' + $config + '"'), '--logs', ('"' + $logs + '"'))
$process = Start-Process -FilePath $exe -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
if ($process.ExitCode -ne 0) { throw "V1 sample run failed. Exit code: $($process.ExitCode)" }
Write-Output "V1_OK OUTPUT=$output LOGS=$logs"
