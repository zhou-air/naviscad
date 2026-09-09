using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.Core
{
    public static class CombinedWorkbookSheetNames
    {
        public const string PipeCheck = "管道核对明细";
        public const string PipeUnique = "管道唯一编号";
        public const string PipeReview = "管道待确认";
        public const string PipeModelOnly = "管道模型独有";
        public const string ModelPipes = "模型管道";
        public const string PipeBranches = "管道分支";
        public const string PipeUnparsed = "管道未解析";
        public const string PipeStatistics = "管道统计";
        public const string PipeWarnings = "管道警告";
        public const string InstrumentCheck = "仪表核对明细";
        public const string InstrumentUnique = "仪表唯一位号";
        public const string InstrumentReview = "仪表待确认";
        public const string InstrumentModelOnly = "仪表模型独有";
        public const string ModelInstruments = "模型仪表";
        public const string InstrumentUnparsed = "仪表未解析";
        public const string InstrumentStatistics = "仪表统计";
        public const string InstrumentWarnings = "仪表警告";
        public const string CadRawAudit = "图纸原始审计";
        public const string Drawings = "图纸状态";
    }

    public static class CombinedComparisonExcelWriter
    {
        private static readonly XLColor HeaderColor = XLColor.FromHtml("1F4E78");
        private static readonly XLColor ExactColor = XLColor.FromHtml("E2F0D9");
        private static readonly XLColor ReviewColor = XLColor.FromHtml("FFF2CC");
        private static readonly XLColor MissingColor = XLColor.FromHtml("F4CCCC");
        private static readonly XLColor ErrorColor = XLColor.FromHtml("D9E1F2");

        public static void Write(CombinedComparisonResult result, string outputPath, PidExtractionConfig pidConfig)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
            using (var workbook = new XLWorkbook())
            {
                WritePipeCheck(workbook, result.Pipes.Occurrences);
                WritePipeUnique(workbook, result.Pipes.UniquePids);
                WritePipeReview(workbook, result.Pipes.UniquePids.Where(item => item.MatchType == "FIELD_DIFFERENCE_REVIEW").ToList());
                WritePipeModelOnly(workbook, result.Pipes.ModelOnly);
                WriteNavisworksPipes(workbook, result.Pipes.ModelResult.Pipes);
                WritePipeBranches(workbook, result.Pipes.ModelResult.Branches);
                WritePipeUnparsed(workbook, result.Pipes.Unparsed, pidConfig);
                WritePipeStatistics(workbook, result.Pipes);
                WritePipeWarnings(workbook, result.Pipes.Warnings);

                WriteInstrumentCheck(workbook, result.Instruments.Occurrences);
                WriteInstrumentUnique(workbook, result.Instruments.UniqueInstruments);
                WriteInstrumentReview(workbook, result.Instruments.UniqueInstruments.Where(item => item.Match.MatchType == "CODE_ALIAS_REVIEW").ToList());
                WriteInstrumentModelOnly(workbook, result.Instruments.ModelOnly);
                WriteNavisworksInstruments(workbook, result.Instruments.ModelResult.Instruments);
                WriteInstrumentUnparsed(workbook, result.Instruments.Unparsed);
                WriteInstrumentStatistics(workbook, result.Instruments);
                WriteInstrumentWarnings(workbook, result.Instruments.Warnings);

                WriteCadRawAudit(workbook, result, pidConfig);
                WriteDrawings(workbook, result.Pipes.Drawings);
                workbook.CalculateMode = XLCalculateMode.Auto;
                workbook.SaveAs(outputPath);
            }
        }

        private static void WritePipeCheck(XLWorkbook workbook, IList<PidCandidateOccurrence> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.PipeCheck);
            var headers = new[] { "出现位置ID", "图纸", "布局", "实体类型", "管线号原文", "管线号纯文本", "标准化管线号", "识别规则", "介质", "流水号", "管径", "等级", "后缀", "X坐标", "Y坐标", "图层", "实体句柄", "块名", "属性标签", "父块句柄", "旋转", "文字高度", "本次对象ID", "匹配类型", "状态", "精确模型管道", "模型候选管道", "差异字段", "置信度", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.OccurrenceId, item.Source.DrawingName, item.Source.LayoutName, item.Source.EntityType, item.Source.OriginalText, item.Source.PlainText, item.NormalizedText, item.Parsed?.PatternId, item.Parsed?.Service, item.Parsed?.Sequence, item.Parsed?.Bore, item.Parsed?.Spec, item.Parsed?.Suffix, item.Source.X, item.Source.Y, item.Source.Layer, item.Source.Handle, item.Source.BlockName, item.Source.Tag, item.Source.ParentBlockHandle, item.Source.Rotation, item.Source.TextHeight, item.Source.ObjectId, item.MatchType, item.Status, item.MatchedModelPipe, item.CandidateModelPipes, item.DifferenceFields, item.Confidence, item.Reason });
                ApplyStatusFill(sheet.Range(row, 1, row, headers.Length), item.Status);
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            AddStatusConditionalFormatting(sheet, 25, row - 1);
            sheet.SheetView.FreezeColumns(7);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [2] = 34, [5] = 28, [6] = 28, [7] = 26, [20] = 20, [26] = 28, [27] = 42, [30] = 48 });
            sheet.Columns(14, 15).Style.NumberFormat.Format = "0.000";
            sheet.Columns(21, 22).Style.NumberFormat.Format = "0.000";
            sheet.Column(29).Style.NumberFormat.Format = "0.0";
        }

        private static void WritePipeUnique(XLWorkbook workbook, IList<PidUniqueRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.PipeUnique);
            var headers = new[] { "标准化管线号", "原文变体", "出现次数", "图纸数量", "图纸文件", "识别规则", "介质", "流水号", "管径", "等级", "后缀", "匹配类型", "状态", "精确模型管道", "模型候选管道", "差异字段", "置信度", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.NormalizedText, item.OriginalVariants, item.OccurrenceCount, item.DrawingCount, item.DrawingFiles, item.Parsed?.PatternId, item.Parsed?.Service, item.Parsed?.Sequence, item.Parsed?.Bore, item.Parsed?.Spec, item.Parsed?.Suffix, item.MatchType, item.Status, item.MatchedModelPipe, item.CandidateModelPipes, item.DifferenceFields, item.Confidence, item.Reason });
                ApplyStatusFill(sheet.Range(row, 1, row, headers.Length), item.Status);
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            AddStatusConditionalFormatting(sheet, 13, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 26, [2] = 34, [5] = 38, [14] = 28, [15] = 42, [18] = 48 });
        }

        private static void WritePipeReview(XLWorkbook workbook, IList<PidUniqueRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.PipeReview);
            var headers = new[] { "标准化管线号", "原文变体", "出现次数", "图纸文件", "介质", "流水号", "管径", "等级", "后缀", "模型候选管道", "差异字段", "说明", "复核结论", "复核备注" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.NormalizedText, item.OriginalVariants, item.OccurrenceCount, item.DrawingFiles, item.Parsed?.Service, item.Parsed?.Sequence, item.Parsed?.Bore, item.Parsed?.Spec, item.Parsed?.Suffix, item.CandidateModelPipes, item.DifferenceFields, item.Reason, "未处理", string.Empty });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            AddReviewValidation(sheet, 13, row - 1, "未处理,确认同一管线,确认不同管线");
            SetWidths(sheet, new Dictionary<int, double> { [1] = 26, [2] = 34, [4] = 38, [10] = 42, [12] = 48, [13] = 20, [14] = 34 });
        }

        private static void WritePipeModelOnly(XLWorkbook workbook, IList<ModelOnlyRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.PipeModelOnly);
            var headers = new[] { "模型管道", "P&ID候选管道", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.ModelPipe, item.CandidatePidPipes, item.Reason });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 28, [2] = 42, [3] = 56 });
        }

        private static void WriteNavisworksPipes(XLWorkbook workbook, IList<PipeRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.ModelPipes);
            var headers = new[] { "模型文件", "模型节点原名", "标准化管线号", "对象类型", "父节点", "完整层级路径", "源文件", "所属容器", "分支数", "提取规则" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.ModelFile, item.ModelItemName, item.NormalizedPipeName, item.ObjectType, item.Parent, item.HierarchyPath, item.SourceFile, item.Container, item.BranchCount, item.ExtractionRule });
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [6] = 60, [7] = 34 });
        }

        private static void WritePipeBranches(XLWorkbook workbook, IList<BranchRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.PipeBranches);
            var headers = new[] { "模型文件", "管道原名", "标准化管线号", "分支原名", "分支编号", "完整层级路径", "源文件" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.ModelFile, item.PipeOriginal, item.PipeNormalized, item.BranchOriginal, item.BranchCode, item.HierarchyPath, item.SourceFile });
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [6] = 60, [7] = 34 });
        }

        private static void WritePipeUnparsed(XLWorkbook workbook, IList<CadTextRecord> rows, PidExtractionConfig config)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.PipeUnparsed);
            var headers = new[] { "图纸", "布局", "实体类型", "原文", "纯文本", "标准化文本", "X坐标", "Y坐标", "图层", "实体句柄", "父块句柄", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.DrawingName, item.LayoutName, item.EntityType, item.OriginalText, item.PlainText, PidTextNormalizer.Normalize(item.PlainText, item.OriginalText, config), item.X, item.Y, item.Layer, item.Handle, item.ParentBlockHandle, "形似多段工程编号但未命中管线号规则。" });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [4] = 48, [5] = 48, [6] = 34, [12] = 44 });
        }

        private static void WritePipeWarnings(XLWorkbook workbook, IList<ComparisonWarning> rows)
        {
            WriteWarnings(workbook, CombinedWorkbookSheetNames.PipeWarnings, rows.Select(item => new object[] { item.Severity, item.Code, item.SourceFile, item.Item, item.Location, item.Reason }));
        }

        private static void WriteInstrumentCheck(XLWorkbook workbook, IList<CadInstrumentOccurrence> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.InstrumentCheck);
            var headers = new[] { "出现位置ID", "图纸", "布局", "原始块名", "有效块名", "块句柄", "X坐标", "Y坐标", "图层", "旋转", "本次对象ID", "识别规则", "代码原文", "序号原文", "标准化仪表位号", "仪表代码", "数字序号", "右上标记", "右下标记", "中间标记", "属性汇总", "匹配类型", "状态", "精确模型仪表", "模型候选仪表", "差异字段", "置信度", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.OccurrenceId, item.Source.DrawingName, item.Source.LayoutName, item.Source.BlockName, item.Source.EffectiveBlockName, item.Source.Handle, item.Source.X, item.Source.Y, item.Source.Layer, item.Source.Rotation, item.Source.ObjectId, item.RuleId, item.RawCode, item.RawSerial, item.Parsed.CanonicalTag, item.Parsed.Code, item.Parsed.Serial, item.TopRight, item.BottomRight, item.Middle, AttributeSummary(item.Source), item.Match.MatchType, item.Match.Status, item.Match.MatchedModelInstrument, item.Match.CandidateModelInstruments, item.Match.DifferenceFields, item.Match.Confidence, item.Match.Reason });
                ApplyStatusFill(sheet.Range(row, 1, row, headers.Length), item.Match.Status);
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            AddStatusConditionalFormatting(sheet, 23, row - 1);
            sheet.SheetView.FreezeColumns(6);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [2] = 34, [4] = 28, [5] = 28, [15] = 22, [21] = 58, [24] = 28, [25] = 42, [28] = 48 });
            sheet.Columns(7, 8).Style.NumberFormat.Format = "0.000";
            sheet.Column(10).Style.NumberFormat.Format = "0.000";
            sheet.Column(27).Style.NumberFormat.Format = "0.0";
        }

        private static void WriteInstrumentUnique(XLWorkbook workbook, IList<InstrumentUniqueRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.InstrumentUnique);
            var headers = new[] { "标准化仪表位号", "原文变体", "出现次数", "图纸数量", "图纸文件", "仪表代码", "数字序号", "模型出现次数", "匹配类型", "状态", "精确模型仪表", "模型候选仪表", "差异字段", "置信度", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.CanonicalTag, item.OriginalVariants, item.OccurrenceCount, item.DrawingCount, item.DrawingFiles, item.Parsed.Code, item.Parsed.Serial, item.ModelOccurrenceCount, item.Match.MatchType, item.Match.Status, item.Match.MatchedModelInstrument, item.Match.CandidateModelInstruments, item.Match.DifferenceFields, item.Match.Confidence, item.Match.Reason });
                ApplyStatusFill(sheet.Range(row, 1, row, headers.Length), item.Match.Status);
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            AddStatusConditionalFormatting(sheet, 10, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 24, [2] = 34, [5] = 40, [11] = 28, [12] = 42, [15] = 48 });
        }

        private static void WriteInstrumentReview(XLWorkbook workbook, IList<InstrumentUniqueRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.InstrumentReview);
            var headers = new[] { "标准化仪表位号", "原文变体", "出现次数", "图纸文件", "仪表代码", "数字序号", "模型候选仪表", "差异字段", "说明", "复核结论", "复核备注" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.CanonicalTag, item.OriginalVariants, item.OccurrenceCount, item.DrawingFiles, item.Parsed.Code, item.Parsed.Serial, item.Match.CandidateModelInstruments, item.Match.DifferenceFields, item.Match.Reason, "未处理", string.Empty });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            AddReviewValidation(sheet, 10, row - 1, "未处理,确认同一仪表,确认不同仪表");
            SetWidths(sheet, new Dictionary<int, double> { [1] = 24, [2] = 34, [4] = 40, [7] = 42, [9] = 48, [10] = 20, [11] = 34 });
        }

        private static void WriteInstrumentModelOnly(XLWorkbook workbook, IList<InstrumentModelOnlyRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.InstrumentModelOnly);
            var headers = new[] { "模型仪表", "模型出现次数", "P&ID候选仪表", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.ModelInstrument, item.ModelOccurrenceCount, item.CandidateCadInstruments, item.Reason });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 26, [3] = 42, [4] = 56 });
        }

        private static void WriteNavisworksInstruments(XLWorkbook workbook, IList<ModelInstrumentOccurrence> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.ModelInstruments);
            var headers = new[] { "模型文件", "模型节点原名", "标准化仪表位号", "仪表代码", "数字序号", "父节点", "完整层级路径", "源文件", "所属容器", "结构证据" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.ModelFile, item.ModelItemName, item.CanonicalTag, item.Code, item.Serial, item.Parent, item.HierarchyPath, item.SourceFile, item.Container, item.EvidenceRule });
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [2] = 34, [7] = 60, [8] = 34, [9] = 34 });
        }

        private static void WriteInstrumentUnparsed(XLWorkbook workbook, IList<InstrumentUnparsedRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.InstrumentUnparsed);
            var headers = new[] { "图纸", "布局", "原始块名", "有效块名", "块句柄", "X坐标", "Y坐标", "图层", "识别规则", "代码原文", "序号原文", "右上标记", "右下标记", "中间标记", "属性汇总", "原因代码", "原因说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.Source.DrawingName, item.Source.LayoutName, item.Source.BlockName, item.Source.EffectiveBlockName, item.Source.Handle, item.Source.X, item.Source.Y, item.Source.Layer, item.RuleId, item.RawCode, item.RawSerial, item.TopRight, item.BottomRight, item.Middle, AttributeSummary(item.Source), item.ReasonCode, item.Reason });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = item.ReasonCode == "INVALID_TAG_FIELDS" || item.ReasonCode == "MISSING_REQUIRED_ATTRIBUTE" || item.ReasonCode == "DUPLICATE_REQUIRED_ATTRIBUTE" ? MissingColor : ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [3] = 28, [4] = 28, [15] = 58, [16] = 32, [17] = 52 });
            sheet.Columns(6, 7).Style.NumberFormat.Format = "0.000";
        }

        private static void WriteInstrumentWarnings(XLWorkbook workbook, IList<InstrumentComparisonWarning> rows)
        {
            WriteWarnings(workbook, CombinedWorkbookSheetNames.InstrumentWarnings, rows.Select(item => new object[] { item.Severity, item.Code, item.SourceFile, item.Item, item.Location, item.Reason }));
        }

        private static void WriteCadRawAudit(XLWorkbook workbook, CombinedComparisonResult result, PidExtractionConfig config)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.CadRawAudit);
            var headers = new[] { "图纸", "布局", "实体类型", "原文", "纯文本", "标准化文本", "分类", "X坐标", "Y坐标", "图层", "实体句柄", "块名", "属性标签", "父块句柄", "旋转", "文字高度", "本次对象ID" };
            WriteHeader(sheet, headers);
            var pipeCandidates = new HashSet<string>(result.Pipes.Occurrences.Select(item => item.OccurrenceId), StringComparer.Ordinal);
            var pipeUnparsed = new HashSet<string>(result.Pipes.Unparsed.Select(TextRecordId), StringComparer.Ordinal);
            var instrumentBlocks = new HashSet<string>(result.Instruments.Occurrences.Select(item => item.OccurrenceId), StringComparer.Ordinal);
            var unparsedInstrumentBlocks = new HashSet<string>(result.Instruments.Unparsed.Select(item => BlockId(item.Source)), StringComparer.Ordinal);
            var row = 2;
            foreach (var record in result.Pipes.Drawings.Where(item => item.Success).SelectMany(item => item.TextRecords))
            {
                var id = TextRecordId(record);
                var parentId = ParentBlockId(record);
                var classification = pipeCandidates.Contains(id) ? "PIPE_CANDIDATE" : pipeUnparsed.Contains(id) ? "PIPE_UNPARSED" : instrumentBlocks.Contains(parentId) ? "INSTRUMENT_ATTRIBUTE" : unparsedInstrumentBlocks.Contains(parentId) ? "INSTRUMENT_UNPARSED_ATTRIBUTE" : "OTHER_TEXT";
                WriteValues(sheet, row, new object[] { record.DrawingName, record.LayoutName, record.EntityType, record.OriginalText, record.PlainText, PidTextNormalizer.Normalize(record.PlainText, record.OriginalText, config), classification, record.X, record.Y, record.Layer, record.Handle, record.BlockName, record.Tag, record.ParentBlockHandle, record.Rotation, record.TextHeight, record.ObjectId });
                if (classification.EndsWith("UNPARSED", StringComparison.Ordinal) || classification.Contains("UNPARSED_")) sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [4] = 54, [5] = 54, [6] = 34, [7] = 30, [14] = 20 });
            sheet.Columns(8, 9).Style.NumberFormat.Format = "0.000";
        }

        private static void WriteDrawings(XLWorkbook workbook, IList<CadDrawingResult> rows)
        {
            var sheet = workbook.Worksheets.Add(CombinedWorkbookSheetNames.Drawings);
            var headers = new[] { "源文件", "状态", "AutoCAD版本", "TEXT数量", "MTEXT数量", "ATTRIB数量", "块数量", "文字记录总数", "处理前SHA-256", "处理后SHA-256", "源文件未变化", "开始时间", "结束时间", "错误代码", "错误信息" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.SourceFile, item.Success ? "SUCCESS" : "FAILED", item.AutoCadVersion, item.TextCount, item.MTextCount, item.AttributeCount, item.BlockCount, item.TotalTextRecords, item.InputHashBefore, item.InputHashAfter, item.SourceUnchanged, item.StartedAt, item.FinishedAt, item.ErrorCode, item.ErrorMessage });
                if (!item.Success) sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ErrorColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 44, [9] = 68, [10] = 68, [15] = 56 });
        }

        private static void WritePipeStatistics(XLWorkbook workbook, ComparisonResult result)
        {
            var stats = result.Statistics;
            var checkLast = Math.Max(2, result.Occurrences.Count + 1);
            var uniqueLast = Math.Max(2, result.UniquePids.Count + 1);
            var metrics = new List<Tuple<string, object, string>>
            {
                Metric("总体状态", result.Success ? "SUCCESS" : "FAILED"), Metric("模型文件", result.ModelResult.InputFile), Metric("模型状态", result.ModelResult.Success ? "SUCCESS" : "FAILED"), Metric("模型处理前哈希", result.ModelResult.InputHashBefore), Metric("模型处理后哈希", result.ModelResult.InputHashAfter), Metric("模型源文件未变化", result.ModelResult.SourceUnchanged),
                Metric("图纸数量", stats.DrawingCount, $"COUNTA('{CombinedWorkbookSheetNames.Drawings}'!$A$2:$A${Math.Max(2, stats.DrawingCount + 1)})"), Metric("成功图纸数量", stats.SuccessfulDrawingCount, $"COUNTIF('{CombinedWorkbookSheetNames.Drawings}'!$B$2:$B${Math.Max(2, stats.DrawingCount + 1)},\"SUCCESS\")"), Metric("失败图纸数量", stats.FailedDrawingCount, $"COUNTIF('{CombinedWorkbookSheetNames.Drawings}'!$B$2:$B${Math.Max(2, stats.DrawingCount + 1)},\"FAILED\")"), Metric("CAD文字记录数", stats.CadTextRecordCount, $"COUNTA('{CombinedWorkbookSheetNames.CadRawAudit}'!$A$2:$A${Math.Max(2, stats.CadTextRecordCount + 1)})"),
                Metric("管线号位置数", stats.CandidateOccurrenceCount, $"COUNTA('{CombinedWorkbookSheetNames.PipeCheck}'!$A$2:$A${checkLast})"), Metric("唯一管线号数", stats.UniquePidCount, $"COUNTA('{CombinedWorkbookSheetNames.PipeUnique}'!$A$2:$A${uniqueLast})"), Metric("管道未解析数", stats.UnparsedCount, $"COUNTA('{CombinedWorkbookSheetNames.PipeUnparsed}'!$A$2:$A${Math.Max(2, stats.UnparsedCount + 1)})"),
                Metric("位置精确数", stats.ExactOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeCheck}'!$Y$2:$Y${checkLast},\"存在\")"), Metric("位置待确认数", stats.ReviewOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeCheck}'!$Y$2:$Y${checkLast},\"待确认\")"), Metric("位置未找到数", stats.NotFoundOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeCheck}'!$Y$2:$Y${checkLast},\"模型未找到\")"), Metric("位置错误数", stats.ErrorOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeCheck}'!$Y$2:$Y${checkLast},\"错误\")"),
                Metric("唯一精确数", stats.ExactUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeUnique}'!$M$2:$M${uniqueLast},\"存在\")"), Metric("唯一待确认数", stats.ReviewUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeUnique}'!$M$2:$M${uniqueLast},\"待确认\")"), Metric("唯一未找到数", stats.NotFoundUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeUnique}'!$M$2:$M${uniqueLast},\"模型未找到\")"), Metric("唯一错误数", stats.ErrorUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.PipeUnique}'!$M$2:$M${uniqueLast},\"错误\")"),
                Metric("模型管道数", stats.ModelPipeCount, $"COUNTA('{CombinedWorkbookSheetNames.ModelPipes}'!$A$2:$A${Math.Max(2, stats.ModelPipeCount + 1)})"), Metric("模型分支数", result.ModelResult.Branches.Count, $"COUNTA('{CombinedWorkbookSheetNames.PipeBranches}'!$A$2:$A${Math.Max(2, result.ModelResult.Branches.Count + 1)})"), Metric("模型独有管道数", stats.ModelOnlyCount, $"COUNTA('{CombinedWorkbookSheetNames.PipeModelOnly}'!$A$2:$A${Math.Max(2, stats.ModelOnlyCount + 1)})"), Metric("警告数", stats.WarningCount, $"COUNTA('{CombinedWorkbookSheetNames.PipeWarnings}'!$A$2:$A${Math.Max(2, stats.WarningCount + 1)})")
            };
            WriteStatistics(workbook, CombinedWorkbookSheetNames.PipeStatistics, metrics);
        }

        private static void WriteInstrumentStatistics(XLWorkbook workbook, InstrumentComparisonResult result)
        {
            var stats = result.Statistics;
            var checkLast = Math.Max(2, result.Occurrences.Count + 1);
            var uniqueLast = Math.Max(2, result.UniqueInstruments.Count + 1);
            var metrics = new List<Tuple<string, object, string>>
            {
                Metric("总体状态", result.Success ? "SUCCESS" : "FAILED"), Metric("模型文件", result.ModelResult.InputFile), Metric("模型状态", result.ModelResult.Success ? "SUCCESS" : "FAILED"), Metric("模型处理前哈希", result.ModelResult.InputHashBefore), Metric("模型处理后哈希", result.ModelResult.InputHashAfter), Metric("模型源文件未变化", result.ModelResult.SourceUnchanged),
                Metric("图纸数量", stats.DrawingCount), Metric("成功图纸数量", stats.SuccessfulDrawingCount), Metric("失败图纸数量", stats.FailedDrawingCount), Metric("CAD块数量", stats.CadBlockCount), Metric("主仪表块数量", stats.InstrumentCandidateBlockCount), Metric("有效仪表位置数", stats.ValidOccurrenceCount, $"COUNTA('{CombinedWorkbookSheetNames.InstrumentCheck}'!$A$2:$A${checkLast})"), Metric("唯一CAD仪表数", stats.UniqueCadTagCount, $"COUNTA('{CombinedWorkbookSheetNames.InstrumentUnique}'!$A$2:$A${uniqueLast})"), Metric("重复CAD仪表数", stats.DuplicateCadTagCount),
                Metric("仪表未解析数", stats.UnparsedCount, $"COUNTA('{CombinedWorkbookSheetNames.InstrumentUnparsed}'!$A$2:$A${Math.Max(2, stats.UnparsedCount + 1)})"), Metric("电机符号数", stats.MotorSymbolCount), Metric("无位号仪表阀门数", stats.UntaggedValveCount), Metric("异常仪表块数", stats.InvalidBlockCount),
                Metric("位置精确数", stats.ExactOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentCheck}'!$W$2:$W${checkLast},\"存在\")"), Metric("位置待确认数", stats.ReviewOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentCheck}'!$W$2:$W${checkLast},\"待确认\")"), Metric("位置未找到数", stats.NotFoundOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentCheck}'!$W$2:$W${checkLast},\"模型未找到\")"), Metric("位置错误数", stats.ErrorOccurrenceCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentCheck}'!$W$2:$W${checkLast},\"错误\")"),
                Metric("唯一精确数", stats.ExactUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentUnique}'!$J$2:$J${uniqueLast},\"存在\")"), Metric("唯一待确认数", stats.ReviewUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentUnique}'!$J$2:$J${uniqueLast},\"待确认\")"), Metric("唯一未找到数", stats.NotFoundUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentUnique}'!$J$2:$J${uniqueLast},\"模型未找到\")"), Metric("唯一错误数", stats.ErrorUniqueCount, $"COUNTIF('{CombinedWorkbookSheetNames.InstrumentUnique}'!$J$2:$J${uniqueLast},\"错误\")"),
                Metric("模型仪表位置数", stats.ModelOccurrenceCount, $"COUNTA('{CombinedWorkbookSheetNames.ModelInstruments}'!$A$2:$A${Math.Max(2, stats.ModelOccurrenceCount + 1)})"), Metric("唯一模型仪表数", stats.UniqueModelTagCount), Metric("重复模型仪表数", stats.DuplicateModelTagCount), Metric("模型独有仪表数", stats.ModelOnlyCount, $"COUNTA('{CombinedWorkbookSheetNames.InstrumentModelOnly}'!$A$2:$A${Math.Max(2, stats.ModelOnlyCount + 1)})"), Metric("警告数", stats.WarningCount, $"COUNTA('{CombinedWorkbookSheetNames.InstrumentWarnings}'!$A$2:$A${Math.Max(2, stats.WarningCount + 1)})")
            };
            WriteStatistics(workbook, CombinedWorkbookSheetNames.InstrumentStatistics, metrics);
        }

        private static void WriteStatistics(XLWorkbook workbook, string name, IList<Tuple<string, object, string>> metrics)
        {
            var sheet = workbook.Worksheets.Add(name);
            WriteHeader(sheet, new[] { "统计项目", "数值", "审计公式" });
            for (var index = 0; index < metrics.Count; index++)
            {
                var row = index + 2;
                sheet.Cell(row, 1).Value = metrics[index].Item1;
                SetTypedValue(sheet.Cell(row, 2), metrics[index].Item2);
                if (!string.IsNullOrWhiteSpace(metrics[index].Item3)) sheet.Cell(row, 3).FormulaA1 = metrics[index].Item3;
            }
            FinishDataSheet(sheet, 3, metrics.Count + 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [2] = 26, [3] = 62 });
        }

        private static Tuple<string, object, string> Metric(string name, object value, string formula = "") => Tuple.Create(name, value, formula);

        private static void WriteWarnings(XLWorkbook workbook, string name, IEnumerable<object[]> rows)
        {
            var sheet = workbook.Worksheets.Add(name);
            var headers = new[] { "级别", "代码", "源文件", "对象", "位置", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var values in rows)
            {
                WriteValues(sheet, row, values);
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = string.Equals(Convert.ToString(values[0]), "ERROR", StringComparison.OrdinalIgnoreCase) ? MissingColor : ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [3] = 38, [4] = 34, [5] = 56, [6] = 58 });
        }

        private static void AddReviewValidation(IXLWorksheet sheet, int column, int lastRow, string values)
        {
            if (lastRow < 2) return;
            var validation = sheet.Range(2, column, lastRow, column).CreateDataValidation();
            validation.List("\"" + values + "\"", true);
        }

        private static void AddStatusConditionalFormatting(IXLWorksheet sheet, int statusColumn, int lastRow)
        {
            if (lastRow < 2) return;
            var range = sheet.Range(2, statusColumn, lastRow, statusColumn);
            range.AddConditionalFormat().WhenEquals("\"存在\"").Fill.SetBackgroundColor(ExactColor);
            range.AddConditionalFormat().WhenEquals("\"待确认\"").Fill.SetBackgroundColor(ReviewColor);
            range.AddConditionalFormat().WhenEquals("\"模型未找到\"").Fill.SetBackgroundColor(MissingColor);
            range.AddConditionalFormat().WhenEquals("\"错误\"").Fill.SetBackgroundColor(ErrorColor);
        }

        private static void ApplyStatusFill(IXLRange range, string status)
        {
            if (status == "存在") range.Style.Fill.BackgroundColor = ExactColor;
            else if (status == "待确认") range.Style.Fill.BackgroundColor = ReviewColor;
            else if (status == "模型未找到") range.Style.Fill.BackgroundColor = MissingColor;
            else if (status == "错误") range.Style.Fill.BackgroundColor = ErrorColor;
        }

        private static void WriteHeader(IXLWorksheet sheet, string[] headers)
        {
            for (var index = 0; index < headers.Length; index++) sheet.Cell(1, index + 1).Value = headers[index];
            var header = sheet.Range(1, 1, 1, headers.Length);
            header.Style.Fill.BackgroundColor = HeaderColor;
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Row(1).Height = 24;
        }

        private static void WriteValues(IXLWorksheet sheet, int row, object[] values)
        {
            for (var index = 0; index < values.Length; index++) SetTypedValue(sheet.Cell(row, index + 1), values[index]);
        }

        private static void SetTypedValue(IXLCell cell, object value)
        {
            if (value == null) cell.Value = string.Empty;
            else if (value is int integer) cell.Value = integer;
            else if (value is long longValue) cell.Value = longValue;
            else if (value is double doubleValue) cell.Value = doubleValue;
            else if (value is bool boolean) cell.Value = boolean;
            else if (value is DateTime date) { cell.Value = date; cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss"; }
            else cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static void FinishDataSheet(IXLWorksheet sheet, int columnCount, int lastRow)
        {
            lastRow = Math.Max(1, lastRow);
            sheet.SheetView.FreezeRows(1);
            sheet.ShowGridLines = false;
            sheet.Range(1, 1, lastRow, columnCount).SetAutoFilter();
            sheet.Columns(1, columnCount).AdjustToContents(1, Math.Min(lastRow, 500));
            foreach (var column in sheet.Columns(1, columnCount))
            {
                if (column.Width < 10) column.Width = 10;
                if (column.Width > 45) column.Width = 45;
            }
            if (lastRow >= 2)
            {
                var body = sheet.Range(2, 1, lastRow, columnCount);
                body.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                body.Style.Border.BottomBorder = XLBorderStyleValues.Hair;
                body.Style.Border.BottomBorderColor = XLColor.FromHtml("D9E2F3");
            }
        }

        private static void SetWidths(IXLWorksheet sheet, IDictionary<int, double> widths)
        {
            foreach (var item in widths) sheet.Column(item.Key).Width = item.Value;
        }

        private static string AttributeSummary(CadBlockRecord block)
        {
            return string.Join(" | ", (block.Attributes ?? new List<CadBlockAttributeRecord>()).Select(item => (item.Tag ?? string.Empty) + "=" + (item.OriginalText ?? string.Empty) + "[" + (item.Handle ?? string.Empty) + "]"));
        }

        private static string TextRecordId(CadTextRecord record) => string.Join("|", record.DrawingName ?? string.Empty, record.LayoutName ?? string.Empty, record.Handle ?? string.Empty);
        private static string ParentBlockId(CadTextRecord record) => string.Join("|", record.DrawingName ?? string.Empty, record.LayoutName ?? string.Empty, record.ParentBlockHandle ?? string.Empty);
        private static string BlockId(CadBlockRecord block) => string.Join("|", block.DrawingName ?? string.Empty, block.LayoutName ?? string.Empty, block.Handle ?? string.Empty);
    }

    public static class CombinedComparisonWorkbookValidator
    {
        private static readonly string[] RequiredSheets =
        {
            CombinedWorkbookSheetNames.PipeCheck, CombinedWorkbookSheetNames.PipeUnique, CombinedWorkbookSheetNames.PipeReview, CombinedWorkbookSheetNames.PipeModelOnly,
            CombinedWorkbookSheetNames.ModelPipes, CombinedWorkbookSheetNames.PipeBranches, CombinedWorkbookSheetNames.PipeUnparsed, CombinedWorkbookSheetNames.PipeStatistics, CombinedWorkbookSheetNames.PipeWarnings,
            CombinedWorkbookSheetNames.InstrumentCheck, CombinedWorkbookSheetNames.InstrumentUnique, CombinedWorkbookSheetNames.InstrumentReview, CombinedWorkbookSheetNames.InstrumentModelOnly,
            CombinedWorkbookSheetNames.ModelInstruments, CombinedWorkbookSheetNames.InstrumentUnparsed, CombinedWorkbookSheetNames.InstrumentStatistics, CombinedWorkbookSheetNames.InstrumentWarnings,
            CombinedWorkbookSheetNames.CadRawAudit, CombinedWorkbookSheetNames.Drawings
        };

        public static void Validate(string path, CombinedComparisonResult result)
        {
            using (var workbook = new XLWorkbook(path))
            {
                foreach (var name in RequiredSheets)
                    if (!workbook.Worksheets.Contains(name)) throw new InvalidDataException("综合工作簿缺少工作表：" + name);
                AssertRows(workbook, CombinedWorkbookSheetNames.PipeCheck, result.Pipes.Occurrences.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.PipeUnique, result.Pipes.UniquePids.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.PipeReview, result.Pipes.UniquePids.Count(item => item.MatchType == "FIELD_DIFFERENCE_REVIEW"));
                AssertRows(workbook, CombinedWorkbookSheetNames.PipeModelOnly, result.Pipes.ModelOnly.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.ModelPipes, result.Pipes.ModelResult.Pipes.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.PipeBranches, result.Pipes.ModelResult.Branches.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.PipeUnparsed, result.Pipes.Unparsed.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.PipeWarnings, result.Pipes.Warnings.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.InstrumentCheck, result.Instruments.Occurrences.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.InstrumentUnique, result.Instruments.UniqueInstruments.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.InstrumentReview, result.Instruments.UniqueInstruments.Count(item => item.Match.MatchType == "CODE_ALIAS_REVIEW"));
                AssertRows(workbook, CombinedWorkbookSheetNames.InstrumentModelOnly, result.Instruments.ModelOnly.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.ModelInstruments, result.Instruments.ModelResult.Instruments.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.InstrumentUnparsed, result.Instruments.Unparsed.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.InstrumentWarnings, result.Instruments.Warnings.Count);
                AssertRows(workbook, CombinedWorkbookSheetNames.CadRawAudit, result.Pipes.Statistics.CadTextRecordCount);
                AssertRows(workbook, CombinedWorkbookSheetNames.Drawings, result.Pipes.Drawings.Count);
                ValidateStatistics(workbook, CombinedWorkbookSheetNames.PipeStatistics);
                ValidateStatistics(workbook, CombinedWorkbookSheetNames.InstrumentStatistics);
                if (result.Pipes.Occurrences.Count > 0 && !workbook.Worksheet(CombinedWorkbookSheetNames.PipeCheck).ConditionalFormats.Any()) throw new InvalidDataException(CombinedWorkbookSheetNames.PipeCheck + " 缺少状态条件格式。");
                if (result.Instruments.Occurrences.Count > 0 && !workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentCheck).ConditionalFormats.Any()) throw new InvalidDataException(CombinedWorkbookSheetNames.InstrumentCheck + " 缺少状态条件格式。");
                if (result.Pipes.Statistics.ReviewUniqueCount > 0 && !workbook.Worksheet(CombinedWorkbookSheetNames.PipeReview).DataValidations.Any()) throw new InvalidDataException(CombinedWorkbookSheetNames.PipeReview + " 缺少人工结论下拉框。");
                if (result.Instruments.Statistics.ReviewUniqueCount > 0 && !workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentReview).DataValidations.Any()) throw new InvalidDataException(CombinedWorkbookSheetNames.InstrumentReview + " 缺少人工结论下拉框。");
            }
        }

        private static void ValidateStatistics(XLWorkbook workbook, string name)
        {
            var sheet = workbook.Worksheet(name);
            if (!sheet.Column(3).CellsUsed().Any(cell => cell.HasFormula)) throw new InvalidDataException(name + " 缺少审计公式。");
            foreach (var formulaCell in sheet.Column(3).CellsUsed().Where(cell => cell.HasFormula))
                if (formulaCell.FormulaA1.IndexOf("#REF!", StringComparison.OrdinalIgnoreCase) >= 0) throw new InvalidDataException(name + " 公式包含 #REF!。");
        }

        private static void AssertRows(XLWorkbook workbook, string sheetName, int expected)
        {
            var last = workbook.Worksheet(sheetName).LastRowUsed();
            var actual = last == null ? 0 : Math.Max(0, last.RowNumber() - 1);
            if (actual != expected) throw new InvalidDataException($"{sheetName} 行数不一致：预期 {expected}，实际 {actual}。");
        }
    }
}
