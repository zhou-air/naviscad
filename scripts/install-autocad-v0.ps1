$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$bundleSource = Join-Path $projectRoot 'autocad-bundle\PipeModelChecker.bundle'
$pluginDll = Join-Path $projectRoot 'src\PipeModelChecker.AutoCAD.V0\bin\Release\net48\PipeModelChecker.AutoCAD.V0.dll'
if (-not (Test-Path -LiteralPath $pluginDll)) { throw "Build Release first: $pluginDll" }

$pluginParent = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'))
$target = [IO.Path]::GetFullPath((Join-Path $pluginParent 'PipeModelChecker.bundle'))
if ((Split-Path -Parent $target) -ne $pluginParent) { throw "Plugin target validation failed: $target" }
if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $target 'Contents\Windows') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $bundleSource 'PackageContents.xml') -Destination (Join-Path $target 'PackageContents.xml')
Copy-Item -LiteralPath $pluginDll -Destination (Join-Path $target 'Contents\Windows\PipeModelChecker.AutoCAD.V0.dll')
Write-Output "INSTALLED=$target"
