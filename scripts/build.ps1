param(
    [ValidateSet('Debug','Release')]
    [string]$Configuration = 'Release',
    [string]$NavisworksInstallDir = 'E:\auto\Navisworks Manage 2024',
    [string]$AutoCadInstallDir = 'D:\AutoCAD 2021'
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$navisworksDir = $NavisworksInstallDir
$autoCadDir = $AutoCadInstallDir
dotnet build (Join-Path $projectRoot 'PipeModelChecker.sln') -c $Configuration -p:NavisworksInstallDir="$navisworksDir" -p:AutoCadInstallDir="$autoCadDir"
if ($LASTEXITCODE -ne 0) { throw "Build failed. Exit code: $LASTEXITCODE" }
dotnet publish (Join-Path $projectRoot 'src\PipeModelChecker.Navisworks\PipeModelChecker.Navisworks.csproj') -c $Configuration -o (Join-Path $projectRoot 'dist\PipeModelChecker') -p:NavisworksInstallDir="$navisworksDir" -p:AutoCadInstallDir="$autoCadDir"
if ($LASTEXITCODE -ne 0) { throw "Publish failed. Exit code: $LASTEXITCODE" }
