using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.Core
{
    public static class ComparisonExcelWriter
    {
        private static readonly XLColor HeaderColor = XLColor.FromHtml("1F4E78");
        private static readonly XLColor ExactColor = XLColor.FromHtml("E2F0D9");
        private static readonly XLColor ReviewColor = XLColor.FromHtml("FFF2CC");
        private static readonly XLColor MissingColor = XLColor.FromHtml("F4CCCC");
        private static readonly XLColor ErrorColor = XLColor.FromHtml("D9E1F2");

        public static void Write(ComparisonResult result, string outputPath, PidExtractionConfig pidConfig)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
            using (var workbook = new XLWorkbook())
            {
                WritePidCheck(workbook, result.Occurrences);
                WritePidUnique(workbook, result.UniquePids);
                WriteNavisworksPipes(workbook, result.ModelResult.Pipes);
                WriteBranches(workbook, result.ModelResult.Branches);
                WriteReview(workbook, result.UniquePids.Where(item => item.MatchType == "FIELD_DIFFERENCE_REVIEW").ToList());
                WriteModelOnly(workbook, result.ModelOnly);
                WriteCadAllText(workbook, result, pidConfig);
                WriteUnparsed(workbook, result.Unparsed, pidConfig);
                WriteDrawings(workbook, result.Drawings);
                WriteStatistics(workbook, result);
                WriteWarnings(workbook, result.Warnings);
                workbook.CalculateMode = XLCalculateMode.Auto;
                workbook.SaveAs(outputPath);
            }
        }

        private static void WritePidCheck(XLWorkbook workbook, IList<PidCandidateOccurrence> rows)
        {
            var sheet = workbook.Worksheets.Add("P&ID_Check");
            var headers = new[] { "OccurrenceId", "Drawing", "Layout", "EntityType", "PID_Original", "PID_Plain", "PID_Normalized", "PatternId", "Service", "Sequence", "Bore", "Spec", "Suffix", "X", "Y", "Layer", "Handle", "BlockName", "Tag", "Rotation", "TextHeight", "ObjectId", "MatchType", "Status", "Matched_Model_Pipe", "Candidate_Model_Pipes", "DifferenceFields", "Confidence", "Reason" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                var values = new object[]
                {
                    item.OccurrenceId, item.Source.DrawingName, item.Source.LayoutName, item.Source.EntityType,
                    item.Source.OriginalText, item.Source.PlainText, item.NormalizedText, item.Parsed?.PatternId,
                    item.Parsed?.Service, item.Parsed?.Sequence, item.Parsed?.Bore, item.Parsed?.Spec, item.Parsed?.Suffix,
                    item.Source.X, item.Source.Y, item.Source.Layer, item.Source.Handle, item.Source.BlockName, item.Source.Tag,
                    item.Source.Rotation, item.Source.TextHeight, item.Source.ObjectId, item.MatchType, item.Status,
                    item.MatchedModelPipe, item.CandidateModelPipes, item.DifferenceFields, item.Confidence, item.Reason
                };
                WriteValues(sheet, row, values);
                ApplyStatusFill(sheet.Range(row, 1, row, headers.Length), item.Status);
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            AddStatusConditionalFormatting(sheet, 24, row - 1);
            sheet.SheetView.FreezeColumns(7);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [2] = 34, [5] = 28, [6] = 28, [7] = 26, [25] = 28, [26] = 42, [29] = 48 });
            sheet.Columns(14, 15).Style.NumberFormat.Format = "0.000";
            sheet.Columns(20, 21).Style.NumberFormat.Format = "0.000";
            sheet.Column(28).Style.NumberFormat.Format = "0.0";
        }

        private static void WritePidUnique(XLWorkbook workbook, IList<PidUniqueRecord> rows)
        {
            var sheet = workbook.Worksheets.Add("P&ID_Unique");
            var headers = new[] { "PID_Normalized", "OriginalVariants", "OccurrenceCount", "DrawingCount", "DrawingFiles", "PatternId", "Service", "Sequence", "Bore", "Spec", "Suffix", "MatchType", "Status", "Matched_Model_Pipe", "Candidate_Model_Pipes", "DifferenceFields", "Confidence", "Reason" };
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

        private static void WriteReview(XLWorkbook workbook, IList<PidUniqueRecord> rows)
        {
            var sheet = workbook.Worksheets.Add("Review");
            var headers = new[] { "PID_Normalized", "OriginalVariants", "OccurrenceCount", "DrawingFiles", "Service", "Sequence", "Bore", "Spec", "Suffix", "Candidate_Model_Pipes", "DifferenceFields", "Reason", "ReviewDecision", "ReviewerNote" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.NormalizedText, item.OriginalVariants, item.OccurrenceCount, item.DrawingFiles, item.Parsed?.Service, item.Parsed?.Sequence, item.Parsed?.Bore, item.Parsed?.Spec, item.Parsed?.Suffix, item.CandidateModelPipes, item.DifferenceFields, item.Reason, "未处理", string.Empty });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            if (row > 2)
            {
                var validation = sheet.Range(2, 13, row - 1, 13).CreateDataValidation();
                validation.List("\"未处理,确认同一管线,确认不同管线\"", true);
            }
            SetWidths(sheet, new Dictionary<int, double> { [1] = 26, [2] = 34, [4] = 38, [10] = 42, [12] = 48, [13] = 20, [14] = 34 });
        }

        private static void WriteModelOnly(XLWorkbook workbook, IList<ModelOnlyRecord> rows)
        {
            var sheet = workbook.Worksheets.Add("Model_Only");
            var headers = new[] { "ModelPipe", "CandidatePidPipes", "Reason" };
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

        private static void WriteCadAllText(XLWorkbook workbook, ComparisonResult result, PidExtractionConfig config)
        {
            var sheet = workbook.Worksheets.Add("CAD_All_Text");
            var headers = new[] { "Drawing", "Layout", "EntityType", "OriginalText", "PlainText", "NormalizedText", "Classification", "X", "Y", "Layer", "Handle", "BlockName", "Tag", "Rotation", "TextHeight", "ObjectId" };
            WriteHeader(sheet, headers);
            var candidateIds = new HashSet<string>(result.Occurrences.Select(item => item.OccurrenceId), StringComparer.Ordinal);
            var unparsedIds = new HashSet<string>(result.Unparsed.Select(RecordId), StringComparer.Ordinal);
            var row = 2;
            foreach (var record in result.Drawings.Where(item => item.Success).SelectMany(item => item.TextRecords))
            {
                var id = RecordId(record);
                var classification = candidateIds.Contains(id) ? "PIPE_CANDIDATE" : unparsedIds.Contains(id) ? "UNPARSED" : "OTHER_TEXT";
                WriteValues(sheet, row, new object[] { record.DrawingName, record.LayoutName, record.EntityType, record.OriginalText, record.PlainText, PidTextNormalizer.Normalize(record.PlainText, record.OriginalText, config), classification, record.X, record.Y, record.Layer, record.Handle, record.BlockName, record.Tag, record.Rotation, record.TextHeight, record.ObjectId });
                if (classification == "UNPARSED") sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [4] = 54, [5] = 54, [6] = 34, [7] = 20 });
            sheet.Columns(8, 9).Style.NumberFormat.Format = "0.000";
        }

        private static void WriteUnparsed(XLWorkbook workbook, IList<CadTextRecord> rows, PidExtractionConfig config)
        {
            var sheet = workbook.Worksheets.Add("Unparsed");
            var headers = new[] { "Drawing", "Layout", "EntityType", "OriginalText", "PlainText", "NormalizedText", "X", "Y", "Layer", "Handle", "Reason" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.DrawingName, item.LayoutName, item.EntityType, item.OriginalText, item.PlainText, PidTextNormalizer.Normalize(item.PlainText, item.OriginalText, config), item.X, item.Y, item.Layer, item.Handle, "形似多段工程编号但未命中规则。" });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 34, [4] = 48, [5] = 48, [6] = 34, [11] = 44 });
        }

        private static void WriteDrawings(XLWorkbook workbook, IList<CadDrawingResult> rows)
        {
            var sheet = workbook.Worksheets.Add("Drawings");
            var headers = new[] { "SourceFile", "Status", "AutoCadVersion", "TextCount", "MTextCount", "AttributeCount", "TotalTextRecords", "InputHashBefore", "InputHashAfter", "SourceUnchanged", "StartedAt", "FinishedAt", "ErrorCode", "ErrorMessage" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.SourceFile, item.Success ? "SUCCESS" : "FAILED", item.AutoCadVersion, item.TextCount, item.MTextCount, item.AttributeCount, item.TotalTextRecords, item.InputHashBefore, item.InputHashAfter, item.SourceUnchanged, item.StartedAt, item.FinishedAt, item.ErrorCode, item.ErrorMessage });
                if (!item.Success) sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = ErrorColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 44, [8] = 68, [9] = 68, [14] = 56 });
        }

        private static void WriteNavisworksPipes(XLWorkbook workbook, IList<PipeRecord> rows)
        {
            var sheet = workbook.Worksheets.Add("Navisworks_Pipes");
            var headers = new[] { "ModelFile", "ModelItemName", "NormalizedPipeName", "ObjectType", "Parent", "HierarchyPath", "SourceFile", "Container", "BranchCount", "ExtractionRule" };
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

        private static void WriteBranches(XLWorkbook workbook, IList<BranchRecord> rows)
        {
            var sheet = workbook.Worksheets.Add("Branches");
            var headers = new[] { "ModelFile", "PipeOriginal", "PipeNormalized", "BranchOriginal", "BranchCode", "HierarchyPath", "SourceFile" };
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

        private static void WriteStatistics(XLWorkbook workbook, ComparisonResult result)
        {
            var sheet = workbook.Worksheets.Add("Statistics");
            WriteHeader(sheet, new[] { "Metric", "Value", "FormulaAudit" });
            var stats = result.Statistics;
            var pidLast = Math.Max(2, result.Occurrences.Count + 1);
            var uniqueLast = Math.Max(2, result.UniquePids.Count + 1);
            var metrics = new List<Tuple<string, object, string>>
            {
                Tuple.Create<string, object, string>("Status", result.Success ? "SUCCESS" : "FAILED", string.Empty),
                Tuple.Create<string, object, string>("StartedAt", result.StartedAt, string.Empty),
                Tuple.Create<string, object, string>("FinishedAt", result.FinishedAt, string.Empty),
                Tuple.Create<string, object, string>("ModelFile", result.ModelResult.InputFile ?? string.Empty, string.Empty),
                Tuple.Create<string, object, string>("ModelStatus", result.ModelResult.Success ? "SUCCESS" : "FAILED", string.Empty),
                Tuple.Create<string, object, string>("ModelInputHashBefore", result.ModelResult.InputHashBefore ?? string.Empty, string.Empty),
                Tuple.Create<string, object, string>("ModelInputHashAfter", result.ModelResult.InputHashAfter ?? string.Empty, string.Empty),
                Tuple.Create<string, object, string>("ModelSourceUnchanged", result.ModelResult.SourceUnchanged, string.Empty),
                Tuple.Create<string, object, string>("DrawingCount", stats.DrawingCount, $"COUNTA('Drawings'!$A$2:$A${Math.Max(2, stats.DrawingCount + 1)})"),
                Tuple.Create<string, object, string>("SuccessfulDrawingCount", stats.SuccessfulDrawingCount, $"COUNTIF('Drawings'!$B$2:$B${Math.Max(2, stats.DrawingCount + 1)},\"SUCCESS\")"),
                Tuple.Create<string, object, string>("FailedDrawingCount", stats.FailedDrawingCount, $"COUNTIF('Drawings'!$B$2:$B${Math.Max(2, stats.DrawingCount + 1)},\"FAILED\")"),
                Tuple.Create<string, object, string>("CadTextRecordCount", stats.CadTextRecordCount, $"COUNTA('CAD_All_Text'!$A$2:$A${Math.Max(2, stats.CadTextRecordCount + 1)})"),
                Tuple.Create<string, object, string>("CandidateOccurrenceCount", stats.CandidateOccurrenceCount, $"COUNTA('P&ID_Check'!$A$2:$A${pidLast})"),
                Tuple.Create<string, object, string>("UniquePidCount", stats.UniquePidCount, $"COUNTA('P&ID_Unique'!$A$2:$A${uniqueLast})"),
                Tuple.Create<string, object, string>("UnparsedCount", stats.UnparsedCount, $"COUNTA('Unparsed'!$A$2:$A${Math.Max(2, stats.UnparsedCount + 1)})"),
                Tuple.Create<string, object, string>("ExactOccurrenceCount", stats.ExactOccurrenceCount, $"COUNTIF('P&ID_Check'!$X$2:$X${pidLast},\"存在\")"),
                Tuple.Create<string, object, string>("ReviewOccurrenceCount", stats.ReviewOccurrenceCount, $"COUNTIF('P&ID_Check'!$X$2:$X${pidLast},\"待确认\")"),
                Tuple.Create<string, object, string>("NotFoundOccurrenceCount", stats.NotFoundOccurrenceCount, $"COUNTIF('P&ID_Check'!$X$2:$X${pidLast},\"模型未找到\")"),
                Tuple.Create<string, object, string>("ErrorOccurrenceCount", stats.ErrorOccurrenceCount, $"COUNTIF('P&ID_Check'!$X$2:$X${pidLast},\"错误\")"),
                Tuple.Create<string, object, string>("ExactUniqueCount", stats.ExactUniqueCount, $"COUNTIF('P&ID_Unique'!$M$2:$M${uniqueLast},\"存在\")"),
                Tuple.Create<string, object, string>("ReviewUniqueCount", stats.ReviewUniqueCount, $"COUNTIF('P&ID_Unique'!$M$2:$M${uniqueLast},\"待确认\")"),
                Tuple.Create<string, object, string>("NotFoundUniqueCount", stats.NotFoundUniqueCount, $"COUNTIF('P&ID_Unique'!$M$2:$M${uniqueLast},\"模型未找到\")"),
                Tuple.Create<string, object, string>("ErrorUniqueCount", stats.ErrorUniqueCount, $"COUNTIF('P&ID_Unique'!$M$2:$M${uniqueLast},\"错误\")"),
                Tuple.Create<string, object, string>("ModelPipeCount", stats.ModelPipeCount, $"COUNTA('Navisworks_Pipes'!$A$2:$A${Math.Max(2, stats.ModelPipeCount + 1)})"),
                Tuple.Create<string, object, string>("ModelOnlyCount", stats.ModelOnlyCount, $"COUNTA('Model_Only'!$A$2:$A${Math.Max(2, stats.ModelOnlyCount + 1)})"),
                Tuple.Create<string, object, string>("WarningCount", stats.WarningCount, $"COUNTA('Warnings'!$A$2:$A${Math.Max(2, stats.WarningCount + 1)})")
            };
            for (var index = 0; index < metrics.Count; index++)
            {
                var row = index + 2;
                sheet.Cell(row, 1).Value = metrics[index].Item1;
                SetTypedValue(sheet.Cell(row, 2), metrics[index].Item2);
                if (!string.IsNullOrWhiteSpace(metrics[index].Item3)) sheet.Cell(row, 3).FormulaA1 = metrics[index].Item3;
            }
            FinishDataSheet(sheet, 3, metrics.Count + 1);
            SetWidths(sheet, new Dictionary<int, double> { [1] = 32, [2] = 24, [3] = 58 });
        }

        private static void WriteWarnings(XLWorkbook workbook, IList<ComparisonWarning> rows)
        {
            var sheet = workbook.Worksheets.Add("Warnings");
            var headers = new[] { "Severity", "Code", "SourceFile", "Item", "Location", "Reason" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                WriteValues(sheet, row, new object[] { item.Severity, item.Code, item.SourceFile, item.Item, item.Location, item.Reason });
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = string.Equals(item.Severity, "ERROR", StringComparison.OrdinalIgnoreCase) ? MissingColor : ReviewColor;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, row - 1);
            SetWidths(sheet, new Dictionary<int, double> { [3] = 38, [4] = 34, [5] = 56, [6] = 58 });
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
            else if (value is DateTime date)
            {
                cell.Value = date;
                cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
            }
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

        private static string RecordId(CadTextRecord record)
        {
            return string.Join("|", record.DrawingName ?? string.Empty, record.LayoutName ?? string.Empty, record.Handle ?? string.Empty);
        }
    }

    public static class ComparisonWorkbookValidator
    {
        private static readonly string[] RequiredSheets = { "P&ID_Check", "P&ID_Unique", "Navisworks_Pipes", "Branches", "Review", "Model_Only", "CAD_All_Text", "Unparsed", "Drawings", "Statistics", "Warnings" };

        public static void Validate(string path, ComparisonResult result)
        {
            using (var workbook = new XLWorkbook(path))
            {
                foreach (var name in RequiredSheets)
                    if (!workbook.Worksheets.Contains(name)) throw new InvalidDataException("综合工作簿缺少工作表：" + name);
                AssertRows(workbook, "P&ID_Check", result.Occurrences.Count);
                AssertRows(workbook, "P&ID_Unique", result.UniquePids.Count);
                AssertRows(workbook, "Navisworks_Pipes", result.ModelResult.Pipes.Count);
                AssertRows(workbook, "Branches", result.ModelResult.Branches.Count);
                AssertRows(workbook, "Review", result.UniquePids.Count(item => item.MatchType == "FIELD_DIFFERENCE_REVIEW"));
                AssertRows(workbook, "Model_Only", result.ModelOnly.Count);
                AssertRows(workbook, "CAD_All_Text", result.Statistics.CadTextRecordCount);
                AssertRows(workbook, "Unparsed", result.Unparsed.Count);
                AssertRows(workbook, "Drawings", result.Drawings.Count);
                AssertRows(workbook, "Warnings", result.Warnings.Count);
                if (!workbook.Worksheet("Statistics").Column(3).CellsUsed().Any(cell => cell.HasFormula))
                    throw new InvalidDataException("Statistics 缺少审计公式。");
                if (!workbook.Worksheet("P&ID_Check").ConditionalFormats.Any())
                    throw new InvalidDataException("P&ID_Check 缺少状态条件格式。");
                if (result.Statistics.ReviewUniqueCount > 0 && !workbook.Worksheet("Review").DataValidations.Any())
                    throw new InvalidDataException("Review 缺少人工结论下拉框。");
                foreach (var formulaCell in workbook.Worksheet("Statistics").Column(3).CellsUsed().Where(cell => cell.HasFormula))
                    if (formulaCell.FormulaA1.IndexOf("#REF!", StringComparison.OrdinalIgnoreCase) >= 0)
                        throw new InvalidDataException("Statistics 公式包含 #REF!。");
            }
        }

        private static void AssertRows(XLWorkbook workbook, string sheetName, int expected)
        {
            var last = workbook.Worksheet(sheetName).LastRowUsed();
            var actual = last == null ? 0 : Math.Max(0, last.RowNumber() - 1);
            if (actual != expected) throw new InvalidDataException($"{sheetName} 行数不一致：预期 {expected}，实际 {actual}。");
        }
    }
}
