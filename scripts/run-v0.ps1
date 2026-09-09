param(
    [string]$InputDwg,
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($InputDwg)) { $InputDwg = Join-Path (Split-Path -Parent $projectRoot) 'Drawing1.dwg' }
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot 'artifacts\v0' }
$InputDwg = [IO.Path]::GetFullPath($InputDwg)
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (-not (Test-Path -LiteralPath $InputDwg)) { throw "DWG not found: $InputDwg" }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

$tempRoot = [IO.Path]::GetFullPath((Join-Path $env:TEMP 'PipeModelChecker'))
$runDirectory = [IO.Path]::GetFullPath((Join-Path $tempRoot ('cad-' + [Guid]::NewGuid().ToString('N'))))
if (-not $runDirectory.StartsWith($tempRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Temporary directory validation failed.' }
New-Item -ItemType Directory -Path $runDirectory -Force | Out-Null
try {
    $stagedDwg = Join-Path $runDirectory (Split-Path -Leaf $InputDwg)
    Copy-Item -LiteralPath $InputDwg -Destination $stagedDwg
    $scriptPath = Join-Path $runDirectory 'v0.scr'
    $pluginDll = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\PipeModelChecker.bundle\Contents\Windows\PipeModelChecker.AutoCAD.V0.dll'
    if (-not (Test-Path -LiteralPath $pluginDll)) { throw "Installed V0 plugin not found: $pluginDll" }
    $trustedPluginDirectory = (Split-Path -Parent $pluginDll).Replace('\', '/')
    @(
        '(setq pmcOldTrusted (getvar "TRUSTEDPATHS"))',
        '(setq pmcOldFileDia (getvar "FILEDIA"))',
        "(setvar `"TRUSTEDPATHS`" (strcat pmcOldTrusted `";$trustedPluginDirectory`"))",
        '(setvar "FILEDIA" 0)',
        'NETLOAD',
        $pluginDll,
        'PMC_V0_SCAN',
        '(setvar "FILEDIA" pmcOldFileDia)',
        '(setvar "TRUSTEDPATHS" pmcOldTrusted)',
        'QUIT'
    ) | Set-Content -LiteralPath $scriptPath -Encoding ASCII
    $jsonOutput = Join-Path $OutputDirectory 'cad-v0-scan.json'
    $consoleLog = Join-Path $OutputDirectory 'cad-v0-console.log'
    $before = (Get-FileHash -Algorithm SHA256 -LiteralPath $InputDwg).Hash
    $env:PIPEMODELCHECKER_V0_OUTPUT = $jsonOutput
    $coreConsole = 'D:\AutoCAD 2021\accoreconsole.exe'
    & $coreConsole /i $stagedDwg /s $scriptPath /l en-US /product ACAD 2>&1 | Tee-Object -FilePath $consoleLog
    $exitCode = $LASTEXITCODE
    $after = (Get-FileHash -Algorithm SHA256 -LiteralPath $InputDwg).Hash
    if ($before -ne $after) { throw 'Source DWG hash changed.' }
    if ($exitCode -ne 0) { throw "AutoCAD Core Console failed. Exit code: $exitCode" }
    if (-not (Test-Path -LiteralPath $jsonOutput)) { throw "V0 JSON was not generated: $jsonOutput" }
    Write-Output "V0_OK HASH_UNCHANGED=True JSON=$jsonOutput LOG=$consoleLog"
} finally {
    Remove-Item Env:\PIPEMODELCHECKER_V0_OUTPUT -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $runDirectory) { Remove-Item -LiteralPath $runDirectory -Recurse -Force }
}
