$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$workspace = Split-Path -Parent $projectRoot
$reportPath = Join-Path $projectRoot 'docs\environment-report.md'
$autoCad = 'D:\AutoCAD 2021'
$navisworks = 'E:\auto\Navisworks Manage 2024'
$netFx = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue
$autoCadCore = Join-Path $autoCad 'AcCoreMgd.dll'
$autoCadDb = Join-Path $autoCad 'AcDbMgd.dll'
$autoCadUi = Join-Path $autoCad 'AcMgd.dll'
$navisApi = Join-Path $navisworks 'Autodesk.Navisworks.Api.dll'
$navisControls = Join-Path $navisworks 'Autodesk.Navisworks.Controls.dll'
$pythonCommand = Get-Command python -ErrorAction SilentlyContinue
$pythonDescription = if ($pythonCommand) { "$(& python --version 2>&1) at $($pythonCommand.Source)" } else { 'not detected' }
$excelCommand = Get-Command excel.exe -ErrorAction SilentlyContinue
$wpsCommand = Get-Command wps.exe -ErrorAction SilentlyContinue
$excelRegistry = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\excel.exe' -ErrorAction SilentlyContinue
$wpsRegistry = Get-ItemProperty 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\et.exe' -ErrorAction SilentlyContinue
$spreadsheetApps = @()
if ($excelCommand) { $spreadsheetApps += "Microsoft Excel at $($excelCommand.Source)" }
if ($wpsCommand) { $spreadsheetApps += "WPS Spreadsheets at $($wpsCommand.Source)" }
if ($excelRegistry -and -not ($spreadsheetApps -match 'Microsoft Excel')) { $spreadsheetApps += "Microsoft Excel at $($excelRegistry.'(default)')" }
if ($wpsRegistry -and -not ($spreadsheetApps -match 'WPS')) { $spreadsheetApps += "WPS Spreadsheets at $($wpsRegistry.'(default)')" }
if ($spreadsheetApps.Count -eq 0) { $spreadsheetApps = @('no Excel/WPS executable detected on PATH; desktop spreadsheet software is not required') }
$desktop = Split-Path -Parent $workspace
$samplePaths = @(
    @{ Name = 'Drawing1.dwg'; Path = (Join-Path $workspace 'Drawing1.dwg') },
    @{ Name = 'DEMO-SITE-2026-08-12.nwc'; Path = (Join-Path $workspace 'DEMO-SITE-2026-08-12.nwc') },
    @{ Name = 'DEMO-SITE-2026-08-12.RVM'; Path = (Join-Path $workspace 'DEMO-SITE-2026-08-12.RVM') },
    @{ Name = 'DEMO-PID.dwg'; Path = (Join-Path $desktop 'DEMO-PID.dwg') },
    @{ Name = 'DEMO-MODEL.nwc'; Path = (Join-Path $desktop 'DEMO-MODEL.nwc') }
)
$samples = $samplePaths | ForEach-Object {
    $path = $_.Path
    if (Test-Path -LiteralPath $path) {
        $item = Get-Item -LiteralPath $path
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash
        "| $($_.Name) | $($item.Length) | $hash |"
    }
}
$lines = @(
    '# V0-V4 Environment Report', '',
    "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')", '',
    '## Verified environment', '',
    "- AutoCAD 2021: $autoCad. AcCoreMgd=$((Get-Item $autoCadCore).VersionInfo.FileVersion); AcDbMgd=$((Get-Item $autoCadDb).VersionInfo.FileVersion); AcMgd=$((Get-Item $autoCadUi).VersionInfo.FileVersion).",
    "- Navisworks Manage 2024: $navisworks. Api=$((Get-Item $navisApi).VersionInfo.FileVersion); Controls=$((Get-Item $navisControls).VersionInfo.FileVersion).",
    "- .NET Framework: Release=$($netFx.Release), Version=$($netFx.Version).",
    "- dotnet SDK: $(& dotnet --version).",
    "- Python: $pythonDescription.",
    "- Desktop spreadsheet environment: $($spreadsheetApps -join '; ').",
    '- Excel output: ClosedXML 0.105.1 with post-save reopen validation.', '',
    '## Sample baseline', '',
    '| File | Bytes | SHA-256 |', '|---|---:|---|'
) + $samples + @('', '## Safety boundary', '', '- API tests use workspace copies or temporary copies only.', '- Engineering inputs are never saved by the application.', '- No OCR, screenshots, computer use, vision models, fuzzy matching, or AI.', '', '## V4 runtime additions', '', '- Runtime configs additionally include instrument_extraction.json and instrument_matching.json.', '- The CAD plugin emits placed block references and parent-grouped attributes while remaining free of spreadsheet dependencies.', '- Combined reports are reopened programmatically after ClosedXML export.')
New-Item -ItemType Directory -Path (Split-Path -Parent $reportPath) -Force | Out-Null
$lines | Set-Content -LiteralPath $reportPath -Encoding UTF8
Write-Output "REPORT=$reportPath"
