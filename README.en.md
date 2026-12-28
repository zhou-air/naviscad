# NavisCAD (PipeModelChecker) – AutoCAD P&ID and Navisworks model comparison

[简体中文 / Detailed documentation](README.md)

NavisCAD checks pipe and instrument tags between piping and instrumentation diagrams (P&ID) in AutoCAD DWG files and 3D plant models available as NWC or RVM. It uses the Autodesk .NET APIs and rule-based matching instead of screenshot interpretation or fuzzy guesses, producing an auditable Chinese-language Excel report without modifying the engineering files.

## Input, output and compatibility

| Item | Details |
| --- | --- |
| Input | One or more DWG drawings and one NWC or RVM model |
| Output | Model-name_PID_Model_Check.xlsx with pipe and instrument results, original drawing audit, warnings and statistics |
| Supported build | Windows x64, .NET Framework 4.8, AutoCAD 2021 and Navisworks Manage 2024 |
| Current scope | V4, with configurable pipe and instrument extraction and matching rules |
| Not supported | NWD/NWF, OCR of scanned drawings, visual interpretation of unattributed nested instrument symbols |

Autodesk assemblies must come from your installed Autodesk products; the repository does not distribute them.

## Quick start

Run the build script from the repository root, using your actual installation paths:

```powershell
.\scripts\build.ps1 -NavisworksInstallDir 'E:\auto\Navisworks Manage 2024' -AutoCadInstallDir 'D:\AutoCAD 2021'
```

Then open the built PipeModelChecker.exe from the complete dist/PipeModelChecker directory. Select drawing(s), model and output directory. A command-line interface is available; see the [technical README](README.md).

## How to interpret results

| Rule result | Meaning |
| --- | --- |
| EXACT | Full normalized pipe tag, or valid instrument code and serial, matches |
| FIELD_DIFFERENCE_REVIEW | A pipe's service and serial agree but diameter, specification or suffix differs |
| NOT_FOUND | No matching tag under the configured rules |
| CODE_ALIAS_REVIEW | Instrument code alias explicitly configured for review |

For an illustrative rule-level example, consider an invented drawing line tag PW-99901-50-M1B and model tag PW-99901-80-M1B. With the documented four-field pipe rule, the different diameter should be reviewed, rather than treated as an exact match. This example is not measured plant data or a run result.

## Frequently asked questions

**Can Navisworks and AutoCAD be compared automatically?** The tool reads supported drawing and model data through native Autodesk APIs, then separates exact matches, differences and missing items in Excel. The original drawings/models are not saved by the tool.

**Will it automatically correct piping or instrument information?** No. It provides deterministic matching and review evidence. Instrument extraction depends on attributed blocks and model structure; the README documents one V4 real-drawing/model validation. Configure and verify new projects with their own samples.

**Can I just find a tag on the drawing without comparing to a model?** See [PidNavigator](https://github.com/zhou-air/PidNavigator), a separate AutoCAD navigation plugin.

Source, configuration, build scripts and tests are provided; actual plant drawings, models, reports and prebuilt binaries are not included.
