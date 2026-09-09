$ErrorActionPreference = 'Stop'
$pluginParent = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'))
$target = [IO.Path]::GetFullPath((Join-Path $pluginParent 'PipeModelChecker.bundle'))
if ((Split-Path -Parent $target) -ne $pluginParent) { throw "Plugin target validation failed: $target" }
if (Test-Path -LiteralPath $target) {
    Remove-Item -LiteralPath $target -Recurse -Force
    Write-Output "REMOVED=$target"
} else {
    Write-Output "ABSENT=$target"
}
