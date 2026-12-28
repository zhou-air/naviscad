# NavisCAD (PipeModelChecker) · AutoCAD P&ID 与 Navisworks 三维模型核对工具

[English overview and quick start](README.en.md)

**Read-only P&ID-to-3D model verification for piping and instrumentation.** 对比 AutoCAD DWG 中的管道号、仪表位号与 Navisworks NWC/RVM 模型，自动输出精确匹配、差异待确认和未找到项的 Excel 审计报告。

PipeModelChecker 是面向 P&ID（AutoCAD DWG）与 Navisworks 三维模型的管道、仪表自动核对工具。程序通过 Autodesk 官方 .NET API 只读读取工程数据，采用确定性匹配规则，将精确匹配、差异待确认和未找到项分别输出到中文 Excel 报表。

当前功能版本为 V4。本仓库提供源码、配置、构建脚本和测试，不包含实际工程图纸、模型、运行报表或预编译程序。

## 常见使用场景

- **怎样核对 P&ID 与三维模型的管道号和仪表位号？** 选择 DWG 和 NWC/RVM，程序用 Autodesk 官方 .NET API 只读提取文字、属性和模型结构，按规则匹配。
- **管号相同但管径或等级不同怎么办？** 介质和流水号一致而管径、等级或后缀有差异时进入 `FIELD_DIFFERENCE_REVIEW`，保留供工程师确认；不会自动改正图纸。
- **能否识别扫描 PDF 或仅含图形的仪表？** 不能。当前读取 DWG 文字和具属性的仪表块，不做 OCR；NWD/NWF 未启用。新项目须按图纸和模型样本校验规则。
- **只想在 AutoCAD 图纸里定位位号？** 使用 [PidNavigator](https://github.com/zhou-air/PidNavigator)；它负责图内导航，不负责二维/三维比对。

## 运行环境与源码构建

需要 Windows x64、.NET SDK、.NET Framework 4.8，以及本机安装的 AutoCAD 2021 和 Navisworks Manage 2024。Autodesk API 由软件安装目录提供，不随仓库分发。

在仓库根目录执行（将路径改为实际安装位置）：

```powershell
.\scripts\build.ps1 -NavisworksInstallDir 'E:\auto\Navisworks Manage 2024' -AutoCadInstallDir 'D:\AutoCAD 2021'
```

构建输出位于 `dist/PipeModelChecker/`。使用时保留整个目录，包括依赖、`cad-plugin` 和 `config`。

核心自动测试：

```powershell
dotnet run --project ./tests/PipeModelChecker.Tests/PipeModelChecker.Tests.csproj -c Release
```

`scripts/run-v1-samples.ps1` 是需要自行提供模型的样本测试脚本；`tests/fixtures/` 中三个小文件是故意损坏或不支持的测试占位文件，不是工程模型。

## 直接使用

双击 `dist\PipeModelChecker\PipeModelChecker.exe`：

1. 选择一张或多张 P&ID DWG。
2. 选择一份 NWC 或 RVM。
3. 选择输出目录并点击“开始综合核对”。
4. 管道查看“管道…”工作表，仪表查看“仪表…”工作表；两类结果不会混在同一张表。

程序自动调用 AutoCAD 2021 Core Console，不要求手工安装 CAD 插件。窗口保留“仅导出模型管线”，用于兼容 V1 的模型管线导出。

## 命令行

综合核对：

```text
PipeModelChecker.exe --dwg <a.dwg> [--dwg <b.dwg> ...] --model <model.nwc|model.rvm> --output <目录>
```

可选参数：`--pid-config`、`--matching-config`、`--navis-config`、`--instrument-config`、`--instrument-matching-config`、`--logs`。

仅导出模型管线：

```text
PipeModelChecker.exe --input <model.nwc|model.rvm> [--input <更多模型>] --output <目录>
```

## 管道与仪表规则

管道保持 V3 规则：完全一致为 `EXACT`；介质和流水号一致但管径、等级或后缀不同为 `FIELD_DIFFERENCE_REVIEW`；其余为 `NOT_FOUND`。

仪表不识别块的图形外观，而是按父块 Handle 将块属性重组：

- 默认块 `I-就地集中DCS仪表`：`上`为代码，`下`为5或6位数字序号，组成 `CODE-SERIAL`。
- `右上`、`右下`、`中`作为审计字段，不参与默认精确匹配。
- 空代码、空序号且`中=M`的块作为电机审计，不参与核对。
- `仪表阀门`且`M=1`的块没有位号，仅进入仪表未解析审计。
- Navisworks 仪表必须具有 `BRANCH_LEAF` 或 `INSTRUMENT_CONTAINER` 结构证据，不能只靠全局名称猜测。
- 仪表只有 `CODE-SERIAL`完全一致才为 `EXACT`；同序号不同代码默认不是待确认。只有 `instrument_matching.json` 明确列出的方向性代码别名才进入 `CODE_ALIAS_REVIEW`。

所有标准化仅执行 Unicode NFKC、大写、横线统一、空白清理和可配置的单个前导斜杠处理，不交换属性、不重排字段、不计算字符串相似度。

## 综合工作簿

每次生成 `<模型名>_PID_Model_Check.xlsx`，重名追加时间戳，绝不覆盖。

管道：`管道核对明细`、`管道唯一编号`、`管道待确认`、`管道模型独有`、`模型管道`、`管道分支`、`管道未解析`、`管道统计`、`管道警告`。

仪表：`仪表核对明细`、`仪表唯一位号`、`仪表待确认`、`仪表模型独有`、`模型仪表`、`仪表未解析`、`仪表统计`、`仪表警告`。

共享：`图纸原始审计`保存全部CAD文字和属性，`图纸状态`保存文件状态、实体计数和处理前后哈希。所有表头和统计项目名称均为中文；规则码、错误码等程序审计值保留英文原值。

“仅导出模型管线”工作簿包含`模型管道`、`管道分支`、`模型统计`、`模型警告`四张中文工作表。

工作簿使用 ClosedXML 0.105.1 生成，含冻结表头、筛选、列宽、状态条件格式、统计审计公式和人工复核下拉框，并在保存后重新打开验证。

## 目录结构

| 目录 | 内容 |
| --- | --- |
| `src/PipeModelChecker.Navisworks` | Windows 界面、模型读取和综合核对入口 |
| `src/PipeModelChecker.AutoCAD.V0` | AutoCAD 文字与属性提取 |
| `src/PipeModelChecker.Core` | 标准化、分类、匹配和 Excel 报告 |
| `src/PipeModelChecker.Contracts` | CAD 提取数据契约 |
| `config` | 管道、仪表提取及匹配配置 |
| `scripts` | 构建、环境检查和样本运行脚本 |
| `tests` | 自动测试与异常输入占位文件 |

## 构建与边界

- 运行 `scripts\build.ps1` 构建并发布到 `dist\PipeModelChecker`。
- 技术栈为 C# / .NET Framework 4.8；发布目录包含无 ClosedXML 依赖的 `cad-plugin` 和5份运行配置。
- 所有DWG、NWC、RVM先复制到 `%TEMP%\PipeModelChecker\<RunId>`，API只读且不保存工程文件。
- AutoCAD调用期间会备份并恢复 `TRUSTEDPATHS`和`FILEDIA`；异常时执行恢复检查。
- 当前V4仪表规则只由一张真实P&ID和一份NWC验收；其他项目的块名、属性Tag和模型容器结构必须通过配置及真实样本再验收。
- NWD/NWF继续禁用；不创建CAD标记、不修改DWG，不解析无属性嵌套符号。
- 个人内部使用版本按约定只做程序化重开校验，不做截图式视觉验收。
