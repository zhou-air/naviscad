using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;

namespace PipeModelChecker.Core
{
    public static class ModelWorkbookSheetNames
    {
        public const string Pipes = "模型管道";
        public const string Branches = "管道分支";
        public const string Statistics = "模型统计";
        public const string Warnings = "模型警告";
    }

    public static class ExcelReportWriter
    {
        private static readonly XLColor HeaderColor = XLColor.FromHtml("1F4E78");
        private static readonly XLColor ErrorColor = XLColor.FromHtml("F4CCCC");
        private static readonly XLColor WarningColor = XLColor.FromHtml("FFF2CC");

        public static void Write(ExtractionResult result, string outputPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
            using (var workbook = new XLWorkbook())
            {
                WritePipes(workbook, result.Pipes);
                WriteBranches(workbook, result.Branches);
                WriteStatistics(workbook, result);
                WriteWarnings(workbook, result.Warnings);
                workbook.SaveAs(outputPath);
            }
        }

        private static void WritePipes(XLWorkbook workbook, IList<PipeRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(ModelWorkbookSheetNames.Pipes);
            var headers = new[] { "模型文件", "模型节点原名", "标准化管线号", "对象类型", "父节点", "完整层级路径", "源文件", "所属容器", "分支数", "提取规则" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                sheet.Cell(row, 1).Value = item.ModelFile;
                sheet.Cell(row, 2).Value = item.ModelItemName;
                sheet.Cell(row, 3).Value = item.NormalizedPipeName;
                sheet.Cell(row, 4).Value = item.ObjectType;
                sheet.Cell(row, 5).Value = item.Parent;
                sheet.Cell(row, 6).Value = item.HierarchyPath;
                sheet.Cell(row, 7).Value = item.SourceFile;
                sheet.Cell(row, 8).Value = item.Container;
                sheet.Cell(row, 9).Value = item.BranchCount;
                sheet.Cell(row, 10).Value = item.ExtractionRule;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, Math.Max(1, row - 1));
            sheet.Column(1).Width = 32;
            sheet.Column(6).Width = 60;
            sheet.Column(7).Width = 32;
        }

        private static void WriteBranches(XLWorkbook workbook, IList<BranchRecord> rows)
        {
            var sheet = workbook.Worksheets.Add(ModelWorkbookSheetNames.Branches);
            var headers = new[] { "模型文件", "管道原名", "标准化管线号", "分支原名", "分支编号", "完整层级路径", "源文件" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                sheet.Cell(row, 1).Value = item.ModelFile;
                sheet.Cell(row, 2).Value = item.PipeOriginal;
                sheet.Cell(row, 3).Value = item.PipeNormalized;
                sheet.Cell(row, 4).Value = item.BranchOriginal;
                sheet.Cell(row, 5).Value = item.BranchCode;
                sheet.Cell(row, 6).Value = item.HierarchyPath;
                sheet.Cell(row, 7).Value = item.SourceFile;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, Math.Max(1, row - 1));
            sheet.Column(1).Width = 32;
            sheet.Column(6).Width = 60;
            sheet.Column(7).Width = 32;
        }

        private static void WriteStatistics(XLWorkbook workbook, ExtractionResult result)
        {
            var sheet = workbook.Worksheets.Add(ModelWorkbookSheetNames.Statistics);
            WriteHeader(sheet, new[] { "统计项目", "数值" });
            var metrics = new List<Tuple<string, object>>
            {
                Tuple.Create<string, object>("总体状态", result.Success ? "SUCCESS" : "FAILED"),
                Tuple.Create<string, object>("输入文件", result.InputFile ?? string.Empty),
                Tuple.Create<string, object>("输入文件扩展名", result.InputExtension ?? string.Empty),
                Tuple.Create<string, object>("处理前SHA-256", result.InputHashBefore ?? string.Empty),
                Tuple.Create<string, object>("处理后SHA-256", result.InputHashAfter ?? string.Empty),
                Tuple.Create<string, object>("源文件未变化", result.SourceUnchanged),
                Tuple.Create<string, object>("开始时间", result.StartedAt),
                Tuple.Create<string, object>("结束时间", result.FinishedAt),
                Tuple.Create<string, object>("模型节点总数", result.Statistics.TotalModelItems),
                Tuple.Create<string, object>("候选容器数", result.Statistics.CandidateContainerCount),
                Tuple.Create<string, object>("有效容器数", result.Statistics.ValidContainerCount),
                Tuple.Create<string, object>("模型管道数", result.Statistics.PipeCount),
                Tuple.Create<string, object>("唯一管道数", result.Statistics.UniquePipeNameCount),
                Tuple.Create<string, object>("模型分支数", result.Statistics.BranchCount),
                Tuple.Create<string, object>("重复管道数", result.Statistics.DuplicateNameCount),
                Tuple.Create<string, object>("警告数", result.Statistics.WarningCount),
                Tuple.Create<string, object>("处理耗时毫秒", result.Statistics.DurationMilliseconds)
            };
            for (var index = 0; index < metrics.Count; index++)
            {
                var row = index + 2;
                sheet.Cell(row, 1).Value = metrics[index].Item1;
                SetTypedValue(sheet.Cell(row, 2), metrics[index].Item2);
            }
            sheet.Column(1).Width = 30;
            sheet.Column(2).Width = 70;
            sheet.SheetView.FreezeRows(1);
            sheet.ShowGridLines = false;
            sheet.Range(1, 1, metrics.Count + 1, 2).SetAutoFilter();
            sheet.Range(1, 1, metrics.Count + 1, 2).Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            sheet.Range(1, 1, metrics.Count + 1, 2).Style.Border.BottomBorderColor = XLColor.FromHtml("D9E2F3");
        }

        private static void WriteWarnings(XLWorkbook workbook, IList<ExtractionWarning> rows)
        {
            var sheet = workbook.Worksheets.Add(ModelWorkbookSheetNames.Warnings);
            var headers = new[] { "级别", "代码", "模型节点名称", "完整层级路径", "说明" };
            WriteHeader(sheet, headers);
            var row = 2;
            foreach (var item in rows)
            {
                sheet.Cell(row, 1).Value = item.Severity;
                sheet.Cell(row, 2).Value = item.Code;
                sheet.Cell(row, 3).Value = item.ModelItemName;
                sheet.Cell(row, 4).Value = item.HierarchyPath;
                sheet.Cell(row, 5).Value = item.Reason;
                var fill = string.Equals(item.Severity, "ERROR", StringComparison.OrdinalIgnoreCase) ? ErrorColor : WarningColor;
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = fill;
                row++;
            }
            FinishDataSheet(sheet, headers.Length, Math.Max(1, row - 1));
            sheet.Column(4).Width = 60;
            sheet.Column(5).Width = 60;
        }

        private static void WriteHeader(IXLWorksheet sheet, string[] headers)
        {
            for (var index = 0; index < headers.Length; index++)
                sheet.Cell(1, index + 1).Value = headers[index];
            var range = sheet.Range(1, 1, 1, headers.Length);
            range.Style.Fill.BackgroundColor = HeaderColor;
            range.Style.Font.Bold = true;
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Row(1).Height = 24;
        }

        private static void FinishDataSheet(IXLWorksheet sheet, int columnCount, int lastRow)
        {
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

        private static void SetTypedValue(IXLCell cell, object value)
        {
            if (value is int integer) cell.Value = integer;
            else if (value is long longValue) cell.Value = longValue;
            else if (value is bool boolean) cell.Value = boolean;
            else if (value is DateTime date)
            {
                cell.Value = date;
                cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
            }
            else cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }

    public static class WorkbookValidator
    {
        private static readonly string[] RequiredSheets = { ModelWorkbookSheetNames.Pipes, ModelWorkbookSheetNames.Branches, ModelWorkbookSheetNames.Statistics, ModelWorkbookSheetNames.Warnings };

        public static void Validate(string path, ExtractionResult result)
        {
            using (var workbook = new XLWorkbook(path))
            {
                foreach (var name in RequiredSheets)
                    if (!workbook.Worksheets.Contains(name))
                        throw new InvalidDataException("工作簿缺少工作表：" + name);

                var pipeRows = DataRowCount(workbook.Worksheet(ModelWorkbookSheetNames.Pipes));
                var branchRows = DataRowCount(workbook.Worksheet(ModelWorkbookSheetNames.Branches));
                var warningRows = DataRowCount(workbook.Worksheet(ModelWorkbookSheetNames.Warnings));
                if (pipeRows != result.Pipes.Count)
                    throw new InvalidDataException($"{ModelWorkbookSheetNames.Pipes} 行数不一致：预期 {result.Pipes.Count}，实际 {pipeRows}。");
                if (branchRows != result.Branches.Count)
                    throw new InvalidDataException($"{ModelWorkbookSheetNames.Branches} 行数不一致：预期 {result.Branches.Count}，实际 {branchRows}。");
                if (warningRows != result.Warnings.Count)
                    throw new InvalidDataException($"{ModelWorkbookSheetNames.Warnings} 行数不一致：预期 {result.Warnings.Count}，实际 {warningRows}。");
            }
        }

        private static int DataRowCount(IXLWorksheet sheet)
        {
            var last = sheet.LastRowUsed();
            return last == null ? 0 : Math.Max(0, last.RowNumber() - 1);
        }
    }
}
