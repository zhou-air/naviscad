using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using PipeModelChecker.Contracts;
using PipeModelChecker.Core;

namespace PipeModelChecker.Tests
{
    internal static class Program
    {
        private static int _passed;

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 3 && string.Equals(args[0], "--verify-samples", StringComparison.OrdinalIgnoreCase))
                {
                    VerifySampleReports(args[1], args[2]);
                    Console.WriteLine("REPORT_VERIFICATION_OK");
                    return 0;
                }
                if (args.Length == 2 && string.Equals(args[0], "--verify-negative", StringComparison.OrdinalIgnoreCase))
                {
                    VerifyNegativeReports(args[1]);
                    Console.WriteLine("NEGATIVE_REPORT_VERIFICATION_OK");
                    return 0;
                }
                if (args.Length == 2 && string.Equals(args[0], "--verify-comparison", StringComparison.OrdinalIgnoreCase))
                {
                    VerifyComparisonReport(args[1]);
                    Console.WriteLine("COMPARISON_REPORT_VERIFICATION_OK");
                    return 0;
                }
                if (args.Length == 2 && string.Equals(args[0], "--verify-v4", StringComparison.OrdinalIgnoreCase))
                {
                    VerifyV4ReferenceReport(args[1]);
                    Console.WriteLine("V4_REFERENCE_VERIFICATION_OK");
                    return 0;
                }
                if (args.Length == 2 && string.Equals(args[0], "--verify-model-only-v4", StringComparison.OrdinalIgnoreCase))
                {
                    VerifyV4ModelOnlyReport(args[1]);
                    Console.WriteLine("V4_MODEL_ONLY_VERIFICATION_OK");
                    return 0;
                }
                if (args.Length == 2 && string.Equals(args[0], "--verify-v4-failure", StringComparison.OrdinalIgnoreCase))
                {
                    VerifyV4FailureReport(args[1]);
                    Console.WriteLine("V4_FAILURE_VERIFICATION_OK");
                    return 0;
                }
                if (args.Length == 3 && string.Equals(args[0], "--verify-comparison-failure", StringComparison.OrdinalIgnoreCase))
                {
                    VerifyComparisonFailure(args[1], args[2]);
                    Console.WriteLine("COMPARISON_FAILURE_VERIFICATION_OK mode=" + args[2]);
                    return 0;
                }
                if (args.Length == 3 && string.Equals(args[0], "--verify-comparison-pair", StringComparison.OrdinalIgnoreCase))
                {
                    VerifyComparisonPair(args[1], args[2]);
                    Console.WriteLine("COMPARISON_PAIR_VERIFICATION_OK");
                    return 0;
                }

                TestNormalizer();
                TestConfig();
                TestOutputCollision();
                TestPidNormalizationAndParsing();
                TestDeterministicMatching();
                TestInstrumentModelClassification();
                TestInstrumentBlockMatching();
                TestInstrumentAliasReview();
                TestComparisonWorkbookRoundTrip();
                TestWorkbookRoundTrip();
                TestZeroContainer();
                TestMissingBranchEvidence();
                TestDuplicatePipeNames();
                Console.WriteLine("SELF_TESTS_OK passed=" + _passed);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("SELF_TESTS_FAILED " + exception);
                return 1;
            }
        }

        private static void VerifyComparisonReport(string path)
        {
            True(File.Exists(path), "comparison report not found: " + path);
            using (var workbook = new XLWorkbook(path))
            {
                var required = CombinedRequiredSheets();
                foreach (var name in required) True(workbook.Worksheets.Contains(name), "missing comparison sheet: " + name);

                var stats = ReadStatistics(workbook.Worksheet(CombinedWorkbookSheetNames.PipeStatistics));
                Equal("SUCCESS", stats["Status"], "comparison status");
                Equal("TRUE", stats["ModelSourceUnchanged"].ToUpperInvariant(), "model source unchanged");
                Equal("1", stats["DrawingCount"], "drawing count");
                Equal("1", stats["SuccessfulDrawingCount"], "successful drawing count");
                Equal("0", stats["FailedDrawingCount"], "failed drawing count");
                Equal("1822", stats["CadTextRecordCount"], "CAD text count");
                Equal("217", stats["CandidateOccurrenceCount"], "candidate occurrence count");
                Equal("184", stats["UniquePidCount"], "unique PID count");
                Equal("0", stats["UnparsedCount"], "unparsed count");
                Equal("144", stats["ExactOccurrenceCount"], "exact occurrence count");
                Equal("2", stats["ReviewOccurrenceCount"], "review occurrence count");
                Equal("71", stats["NotFoundOccurrenceCount"], "not-found occurrence count");
                Equal("118", stats["ExactUniqueCount"], "exact unique count");
                Equal("2", stats["ReviewUniqueCount"], "review unique count");
                Equal("64", stats["NotFoundUniqueCount"], "not-found unique count");
                Equal("120", stats["ModelPipeCount"], "model pipe count");
                Equal("2", stats["ModelOnlyCount"], "model only count");
                Equal("20", stats["WarningCount"], "warning count");

                Equal("217", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.PipeCheck)).ToString(), "Pipe_Check rows");
                Equal("184", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.PipeUnique)).ToString(), "Pipe_Unique rows");
                Equal("120", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.ModelPipes)).ToString(), "Navisworks_Pipes rows");
                Equal("180", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.PipeBranches)).ToString(), "Pipe_Branches rows");
                Equal("2", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.PipeReview)).ToString(), "Pipe_Review rows");
                Equal("2", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.PipeModelOnly)).ToString(), "Pipe_Model_Only rows");
                Equal("1822", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.CadRawAudit)).ToString(), "CAD_Raw_Audit rows");
                Equal("0", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.PipeUnparsed)).ToString(), "Pipe_Unparsed rows");
                Equal("20", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.PipeWarnings)).ToString(), "Pipe_Warnings rows");

                var drawing = workbook.Worksheet(CombinedWorkbookSheetNames.Drawings).Row(2);
                Equal("SUCCESS", drawing.Cell(2).GetString(), "drawing status");
                Equal("1798", drawing.Cell(4).GetString(), "TEXT count");
                Equal("0", drawing.Cell(5).GetString(), "MTEXT count");
                Equal("24", drawing.Cell(6).GetString(), "ATTRIB count");
                Equal("1822", drawing.Cell(8).GetString(), "total CAD records");
                Equal(drawing.Cell(9).GetString(), drawing.Cell(10).GetString(), "DWG hash unchanged");
                Equal("TRUE", drawing.Cell(11).GetString().ToUpperInvariant(), "DWG unchanged flag");

                var reviewRows = workbook.Worksheet(CombinedWorkbookSheetNames.PipeReview).RowsUsed().Skip(1).ToDictionary(row => row.Cell(1).GetString(), StringComparer.Ordinal);
                True(reviewRows.ContainsKey("WG-10202-150-L1G"), "bore review row missing");
                True(reviewRows["WG-10202-150-L1G"].Cell(10).GetString().Contains("WG-10202-40-L1G"), "bore review candidate missing");
                Equal("Bore", reviewRows["WG-10202-150-L1G"].Cell(11).GetString(), "bore difference field");
                True(reviewRows.ContainsKey("WG-10105-300-PP"), "spec review row missing");
                True(reviewRows["WG-10105-300-PP"].Cell(10).GetString().Contains("WG-10105-300-M1B"), "spec review candidate missing");
                Equal("Spec", reviewRows["WG-10105-300-PP"].Cell(11).GetString(), "spec difference field");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeReview).DataValidations.Any(), "review dropdown validation missing");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeCheck).ConditionalFormats.Any(), "status conditional formatting missing");
                var uniqueNames = workbook.Worksheet(CombinedWorkbookSheetNames.PipeUnique).RowsUsed().Skip(1).Select(row => row.Cell(1).GetString()).ToArray();
                Equal(uniqueNames.Length.ToString(), uniqueNames.Distinct(StringComparer.Ordinal).Count().ToString(), "P&ID unique names");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeStatistics).Column(3).CellsUsed().Any(cell => cell.HasFormula), "statistics formulas missing");
            }
        }

        private static void VerifyV4ReferenceReport(string path)
        {
            True(File.Exists(path), "V4 reference report not found: " + path);
            using (var workbook = new XLWorkbook(path))
            {
                var required = CombinedRequiredSheets();
                Equal(required.Length.ToString(), workbook.Worksheets.Count.ToString(), "V4 sheet count");
                foreach (var name in required)
                {
                    True(workbook.Worksheets.Contains(name), "missing V4 sheet: " + name);
                    AssertChineseHeaders(workbook.Worksheet(name));
                }

                var pipe = ReadStatistics(workbook.Worksheet(CombinedWorkbookSheetNames.PipeStatistics));
                Equal("SUCCESS", pipe["Status"], "V4 pipe status");
                Equal("10360", pipe["CadTextRecordCount"], "V4 CAD text count");
                Equal("604", pipe["CandidateOccurrenceCount"], "V4 pipe occurrences");
                Equal("375", pipe["UniquePidCount"], "V4 pipe unique");
                Equal("356", pipe["ExactOccurrenceCount"], "V4 pipe exact occurrences");
                Equal("37", pipe["ReviewOccurrenceCount"], "V4 pipe review occurrences");
                Equal("211", pipe["NotFoundOccurrenceCount"], "V4 pipe not-found occurrences");
                Equal("209", pipe["ExactUniqueCount"], "V4 pipe exact unique");
                Equal("32", pipe["ReviewUniqueCount"], "V4 pipe review unique");
                Equal("134", pipe["NotFoundUniqueCount"], "V4 pipe not-found unique");
                Equal("272", pipe["ModelPipeCount"], "V4 model pipes");
                Equal("386", pipe["BranchCount"], "V4 model branches");
                Equal("63", pipe["ModelOnlyCount"], "V4 pipe model-only");

                var instrument = ReadStatistics(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentStatistics));
                Equal("SUCCESS", instrument["Status"], "V4 instrument status");
                Equal("3769", instrument["CadBlockCount"], "V4 CAD block count");
                Equal("437", instrument["InstrumentCandidateBlockCount"], "V4 candidate instrument blocks");
                Equal("403", instrument["ValidOccurrenceCount"], "V4 valid instrument occurrences");
                Equal("388", instrument["UniqueCadTagCount"], "V4 unique CAD instruments");
                Equal("15", instrument["DuplicateCadTagCount"], "V4 duplicate CAD instruments");
                Equal("104", instrument["UnparsedCount"], "V4 instrument unparsed");
                Equal("33", instrument["MotorSymbolCount"], "V4 motor symbols");
                Equal("70", instrument["UntaggedValveCount"], "V4 untagged instrument valves");
                Equal("1", instrument["InvalidBlockCount"], "V4 invalid instrument blocks");
                Equal("254", instrument["ExactOccurrenceCount"], "V4 instrument exact occurrences");
                Equal("0", instrument["ReviewOccurrenceCount"], "V4 instrument review occurrences");
                Equal("149", instrument["NotFoundOccurrenceCount"], "V4 instrument not-found occurrences");
                Equal("246", instrument["ExactUniqueCount"], "V4 instrument exact unique");
                Equal("0", instrument["ReviewUniqueCount"], "V4 instrument review unique");
                Equal("142", instrument["NotFoundUniqueCount"], "V4 instrument not-found unique");
                Equal("634", instrument["ModelOccurrenceCount"], "V4 model instrument occurrences");
                Equal("287", instrument["UniqueModelTagCount"], "V4 unique model instruments");
                Equal("282", instrument["DuplicateModelTagCount"], "V4 duplicate model instrument tags");
                Equal("41", instrument["ModelOnlyCount"], "V4 instrument model-only");

                Equal("403", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentCheck)).ToString(), "Instrument_Check rows");
                Equal("388", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentUnique)).ToString(), "Instrument_Unique rows");
                Equal("0", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentReview)).ToString(), "Instrument_Review rows");
                Equal("41", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentModelOnly)).ToString(), "Instrument_Model_Only rows");
                Equal("634", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.ModelInstruments)).ToString(), "Navisworks_Instruments rows");
                Equal("104", DataRowCount(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentUnparsed)).ToString(), "Instrument_Unparsed rows");
                var reasons = workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentUnparsed).RowsUsed().Skip(1).GroupBy(row => row.Cell(16).GetString(), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
                Equal("33", reasons["MOTOR_SYMBOL"].ToString(), "motor reason rows");
                Equal("70", reasons["UNTAGGED_INSTRUMENT_VALVE"].ToString(), "untagged valve reason rows");
                Equal("1", reasons["INVALID_TAG_FIELDS"].ToString(), "invalid fields reason rows");
                var evidence = workbook.Worksheet(CombinedWorkbookSheetNames.ModelInstruments).RowsUsed().Skip(1).GroupBy(row => row.Cell(10).GetString(), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
                Equal("564", evidence["BRANCH_LEAF"].ToString(), "branch-leaf evidence rows");
                Equal("70", evidence["INSTRUMENT_CONTAINER"].ToString(), "container evidence rows");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeCheck).ConditionalFormats.Any(), "Pipe_Check conditional formats missing");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentCheck).ConditionalFormats.Any(), "Instrument_Check conditional formats missing");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeReview).DataValidations.Any(), "Pipe_Review validation missing");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeStatistics).Column(3).CellsUsed().Any(cell => cell.HasFormula), "Pipe statistics formulas missing");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentStatistics).Column(3).CellsUsed().Any(cell => cell.HasFormula), "Instrument statistics formulas missing");

                var drawing = workbook.Worksheet(CombinedWorkbookSheetNames.Drawings).Row(2);
                Equal("SUCCESS", drawing.Cell(2).GetString(), "V4 drawing status");
                Equal("3977", drawing.Cell(4).GetString(), "V4 TEXT count");
                Equal("471", drawing.Cell(5).GetString(), "V4 MTEXT count");
                Equal("5912", drawing.Cell(6).GetString(), "V4 ATTRIB count");
                Equal("3769", drawing.Cell(7).GetString(), "V4 block count");
                Equal("10360", drawing.Cell(8).GetString(), "V4 total text count");
                Equal("CB5B06D86F5BD352F230AFFBE520D09225A999976D6DE780025E8946CCE2CC25", drawing.Cell(9).GetString(), "V4 DWG hash before");
                Equal(drawing.Cell(9).GetString(), drawing.Cell(10).GetString(), "V4 DWG hash unchanged");
                Equal("TRUE", drawing.Cell(11).GetString().ToUpperInvariant(), "V4 DWG unchanged flag");
                Equal("541D4246058011BD946278682333D93CE8F9CD9DB9A68AA56EBE5212257716C2", instrument["ModelInputHashBefore"], "V4 model hash before");
                Equal(instrument["ModelInputHashBefore"], instrument["ModelInputHashAfter"], "V4 model hash unchanged");
            }
        }

        private static void VerifyV4FailureReport(string path)
        {
            True(File.Exists(path), "V4 failure report not found: " + path);
            using (var workbook = new XLWorkbook(path))
            {
                var pipe = ReadStatistics(workbook.Worksheet(CombinedWorkbookSheetNames.PipeStatistics));
                var instrument = ReadStatistics(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentStatistics));
                Equal("FAILED", pipe["Status"], "failure pipe status");
                Equal("FAILED", instrument["Status"], "failure instrument status");
                Equal("2", pipe["DrawingCount"], "failure drawing count");
                Equal("1", pipe["SuccessfulDrawingCount"], "failure successful drawings");
                Equal("1", pipe["FailedDrawingCount"], "failure failed drawings");
                Equal("10360", pipe["CadTextRecordCount"], "failure continued CAD text");
                Equal("604", pipe["CandidateOccurrenceCount"], "failure continued pipe occurrences");
                Equal("604", pipe["ErrorOccurrenceCount"], "failure pipe error occurrences");
                Equal("403", instrument["ValidOccurrenceCount"], "failure continued instrument occurrences");
                Equal("403", instrument["ErrorOccurrenceCount"], "failure instrument error occurrences");
                Equal("104", instrument["UnparsedCount"], "failure instrument audit count");
                Equal("0", instrument["ModelOccurrenceCount"], "failure model instruments");
                var statuses = workbook.Worksheet(CombinedWorkbookSheetNames.Drawings).RowsUsed().Skip(1).Select(row => row.Cell(2).GetString()).ToArray();
                True(statuses.Contains("SUCCESS") && statuses.Contains("FAILED"), "failure drawing statuses missing");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeWarnings).RowsUsed().Skip(1).Any(row => row.Cell(1).GetString() == "ERROR"), "failure pipe error warning missing");
                True(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentWarnings).RowsUsed().Skip(1).Any(row => row.Cell(1).GetString() == "ERROR"), "failure instrument error warning missing");
            }
        }

        private static void VerifyV4ModelOnlyReport(string path)
        {
            True(File.Exists(path), "V4 model-only report not found: " + path);
            using (var workbook = new XLWorkbook(path))
            {
                var required = new[] { ModelWorkbookSheetNames.Pipes, ModelWorkbookSheetNames.Branches, ModelWorkbookSheetNames.Statistics, ModelWorkbookSheetNames.Warnings };
                Equal(required.Length.ToString(), workbook.Worksheets.Count.ToString(), "V4 model-only sheet count");
                foreach (var name in required)
                {
                    True(workbook.Worksheets.Contains(name), "missing V4 model-only sheet: " + name);
                    AssertChineseHeaders(workbook.Worksheet(name));
                }

                var statistics = ReadStatistics(workbook.Worksheet(ModelWorkbookSheetNames.Statistics));
                Equal("SUCCESS", statistics["Status"], "V4 model-only status");
                Equal("TRUE", statistics["SourceUnchanged"].ToUpperInvariant(), "V4 model-only source unchanged");
                Equal("272", statistics["PipeCount"], "V4 model-only pipes");
                Equal("272", statistics["UniquePipeNameCount"], "V4 model-only unique pipes");
                Equal("386", statistics["BranchCount"], "V4 model-only branches");
                Equal("272", DataRowCount(workbook.Worksheet(ModelWorkbookSheetNames.Pipes)).ToString(), "V4 model-only pipe rows");
                Equal("386", DataRowCount(workbook.Worksheet(ModelWorkbookSheetNames.Branches)).ToString(), "V4 model-only branch rows");
            }
        }

        private static void VerifyComparisonFailure(string path, string mode)
        {
            True(File.Exists(path), "failure comparison report not found: " + path);
            using (var workbook = new XLWorkbook(path))
            {
                var stats = ReadStatistics(workbook.Worksheet(CombinedWorkbookSheetNames.PipeStatistics));
                Equal("FAILED", stats["Status"], mode + " overall status");
                if (string.Equals(mode, "partial-cad", StringComparison.OrdinalIgnoreCase))
                {
                    Equal("2", stats["DrawingCount"], "partial drawing count");
                    Equal("1", stats["SuccessfulDrawingCount"], "partial successful drawing count");
                    Equal("1", stats["FailedDrawingCount"], "partial failed drawing count");
                    Equal("1822", stats["CadTextRecordCount"], "partial continued CAD records");
                    Equal("217", stats["CandidateOccurrenceCount"], "partial continued candidate count");
                    Equal("144", stats["ExactOccurrenceCount"], "partial exact count");
                    Equal("2", stats["ReviewOccurrenceCount"], "partial review count");
                    Equal("71", stats["NotFoundOccurrenceCount"], "partial not-found count");
                    var drawingStatuses = workbook.Worksheet(CombinedWorkbookSheetNames.Drawings).RowsUsed().Skip(1).Select(row => row.Cell(2).GetString()).ToArray();
                    True(drawingStatuses.Contains("FAILED") && drawingStatuses.Contains("SUCCESS"), "partial drawing statuses missing");
                    True(workbook.Worksheet(CombinedWorkbookSheetNames.PipeWarnings).RowsUsed().Skip(1).Any(row => row.Cell(1).GetString() == "ERROR"), "partial CAD error warning missing");
                }
                else if (string.Equals(mode, "model-error", StringComparison.OrdinalIgnoreCase))
                {
                    Equal("1", stats["SuccessfulDrawingCount"], "model-error CAD success");
                    Equal("1822", stats["CadTextRecordCount"], "model-error CAD records");
                    Equal("217", stats["CandidateOccurrenceCount"], "model-error candidates");
                    Equal("217", stats["ErrorOccurrenceCount"], "model-error occurrence classification");
                    Equal("184", stats["ErrorUniqueCount"], "model-error unique classification");
                    Equal("0", stats["ModelPipeCount"], "model-error pipe count");
                    Equal("0", stats["ModelOnlyCount"], "model-error model-only count");
                    Equal("FAILED", stats["ModelStatus"], "model-error model status");
                }
                else throw new ArgumentException("unknown comparison failure verification mode: " + mode);
            }
        }

        private static void VerifyComparisonPair(string firstPath, string secondPath)
        {
            using (var first = new XLWorkbook(firstPath))
            using (var second = new XLWorkbook(secondPath))
            {
                var firstModel = new HashSet<string>(first.Worksheet(CombinedWorkbookSheetNames.ModelPipes).RowsUsed().Skip(1).Select(row => row.Cell(3).GetString()), StringComparer.Ordinal);
                var secondModel = new HashSet<string>(second.Worksheet(CombinedWorkbookSheetNames.ModelPipes).RowsUsed().Skip(1).Select(row => row.Cell(3).GetString()), StringComparer.Ordinal);
                True(firstModel.SetEquals(secondModel), "NWC/RVM model pipe sets differ");
                var firstPid = first.Worksheet(CombinedWorkbookSheetNames.PipeUnique).RowsUsed().Skip(1).ToDictionary(row => row.Cell(1).GetString(), row => row.Cell(12).GetString(), StringComparer.Ordinal);
                var secondPid = second.Worksheet(CombinedWorkbookSheetNames.PipeUnique).RowsUsed().Skip(1).ToDictionary(row => row.Cell(1).GetString(), row => row.Cell(12).GetString(), StringComparer.Ordinal);
                True(firstPid.Count == secondPid.Count && firstPid.All(item => secondPid.TryGetValue(item.Key, out var matchType) && matchType == item.Value), "NWC/RVM P&ID classifications differ");
                Equal("120", firstModel.Count.ToString(), "NWC/RVM model set count");
                Equal("184", firstPid.Count.ToString(), "NWC/RVM PID set count");
            }
        }

        private static void VerifySampleReports(string nwcReport, string rvmReport)
        {
            var nwcNames = VerifySampleReport(nwcReport, ".nwc");
            var rvmNames = VerifySampleReport(rvmReport, ".rvm");
            True(nwcNames.SetEquals(rvmNames), "NWC and RVM normalized pipe name sets must be identical");
            Console.WriteLine("NWC_RVM_NAME_SET_EQUAL count=" + nwcNames.Count);
        }

        private static HashSet<string> VerifySampleReport(string path, string expectedExtension)
        {
            True(File.Exists(path), "report not found: " + path);
            using (var workbook = new XLWorkbook(path))
            {
                var required = new[] { ModelWorkbookSheetNames.Pipes, ModelWorkbookSheetNames.Branches, ModelWorkbookSheetNames.Statistics, ModelWorkbookSheetNames.Warnings };
                foreach (var name in required)
                {
                    True(workbook.Worksheets.Contains(name), "missing sheet: " + name);
                    AssertChineseHeaders(workbook.Worksheet(name));
                }

                var pipes = workbook.Worksheet(ModelWorkbookSheetNames.Pipes);
                var branches = workbook.Worksheet(ModelWorkbookSheetNames.Branches);
                var warnings = workbook.Worksheet(ModelWorkbookSheetNames.Warnings);
                var statistics = ReadStatistics(workbook.Worksheet(ModelWorkbookSheetNames.Statistics));
                Equal("SUCCESS", statistics["Status"], "status");
                Equal(expectedExtension, statistics["InputExtension"].ToLowerInvariant(), "input extension");
                Equal("TRUE", statistics["SourceUnchanged"], "source unchanged");
                Equal("6411", statistics["TotalModelItems"], "total model items");
                Equal("4", statistics["ValidContainerCount"], "valid containers");
                Equal("120", statistics["PipeCount"], "pipe count");
                Equal("120", statistics["UniquePipeNameCount"], "unique pipe count");
                Equal("180", statistics["BranchCount"], "branch count");
                Equal("0", statistics["DuplicateNameCount"], "duplicate pipe names");
                Equal("20", statistics["WarningCount"], "warning count");
                Equal("120", DataRowCount(pipes).ToString(), "pipe rows");
                Equal("180", DataRowCount(branches).ToString(), "branch rows");
                Equal("20", DataRowCount(warnings).ToString(), "warning rows");

                var warningCodes = warnings.RowsUsed().Skip(1).Select(row => row.Cell(2).GetString()).Distinct(StringComparer.Ordinal).ToArray();
                True(warningCodes.Length == 1 && warningCodes[0] == "BRANCH_PREFIX_DIFFERS_FROM_PIPE", "unexpected warning codes");
                var names = new HashSet<string>(pipes.RowsUsed().Skip(1).Select(row => row.Cell(3).GetString()), StringComparer.Ordinal);
                Equal("120", names.Count.ToString(), "normalized name set size");
                Console.WriteLine(string.Format("REPORT_OK file={0} pipes=120 branches=180 warnings=20", Path.GetFileName(path)));
                return names;
            }
        }

        private static void VerifyNegativeReports(string directory)
        {
            var reports = Directory.GetFiles(directory, "*.xlsx", SearchOption.TopDirectoryOnly);
            Equal("4", reports.Length.ToString(), "negative report count");
            VerifyFailureReport(FindReport(reports, "missing_"), "INPUT_NOT_FOUND");
            VerifyFailureReport(FindReport(reports, "Drawing1_"), "UNSUPPORTED_EXTENSION");
            VerifyFailureReport(FindReport(reports, "corrupt_"), "EXTRACTION_ERROR");

            var validReport = FindReport(reports, "DEMO-SITE");
            using (var workbook = new XLWorkbook(validReport))
            {
                var statistics = ReadStatistics(workbook.Worksheet(ModelWorkbookSheetNames.Statistics));
                Equal("SUCCESS", statistics["Status"], "continued valid file status");
                Equal("120", statistics["PipeCount"], "continued valid file pipes");
                Equal("180", statistics["BranchCount"], "continued valid file branches");
            }
            Console.WriteLine("NEGATIVE_BATCH_OK failures=3 continued_success=1");
        }

        private static void VerifyFailureReport(string path, string expectedCode)
        {
            using (var workbook = new XLWorkbook(path))
            {
                var statistics = ReadStatistics(workbook.Worksheet(ModelWorkbookSheetNames.Statistics));
                Equal("FAILED", statistics["Status"], expectedCode + " status");
                var codes = workbook.Worksheet(ModelWorkbookSheetNames.Warnings).RowsUsed().Skip(1).Select(row => row.Cell(2).GetString()).ToArray();
                True(codes.Contains(expectedCode, StringComparer.Ordinal), expectedCode + " warning missing");
            }
        }

        private static string FindReport(IEnumerable<string> reports, string prefix)
        {
            var matches = reports.Where(path => Path.GetFileName(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
            Equal("1", matches.Length.ToString(), "report prefix " + prefix);
            return matches[0];
        }

        private static string[] CombinedRequiredSheets()
        {
            return new[]
            {
                CombinedWorkbookSheetNames.PipeCheck, CombinedWorkbookSheetNames.PipeUnique, CombinedWorkbookSheetNames.PipeReview, CombinedWorkbookSheetNames.PipeModelOnly,
                CombinedWorkbookSheetNames.ModelPipes, CombinedWorkbookSheetNames.PipeBranches, CombinedWorkbookSheetNames.PipeUnparsed, CombinedWorkbookSheetNames.PipeStatistics, CombinedWorkbookSheetNames.PipeWarnings,
                CombinedWorkbookSheetNames.InstrumentCheck, CombinedWorkbookSheetNames.InstrumentUnique, CombinedWorkbookSheetNames.InstrumentReview, CombinedWorkbookSheetNames.InstrumentModelOnly,
                CombinedWorkbookSheetNames.ModelInstruments, CombinedWorkbookSheetNames.InstrumentUnparsed, CombinedWorkbookSheetNames.InstrumentStatistics, CombinedWorkbookSheetNames.InstrumentWarnings,
                CombinedWorkbookSheetNames.CadRawAudit, CombinedWorkbookSheetNames.Drawings
            };
        }

        private static void AssertChineseHeaders(IXLWorksheet sheet)
        {
            var headerCells = sheet.Row(1).CellsUsed().ToArray();
            True(headerCells.Length > 0, sheet.Name + " header row is empty");
            foreach (var cell in headerCells)
            {
                var header = cell.GetString();
                True(!string.IsNullOrWhiteSpace(header), sheet.Name + " contains an empty header");
                True(header.Any(character => character >= '\u4e00' && character <= '\u9fff'), sheet.Name + " header is not Chinese: " + header);
            }
        }

        private static Dictionary<string, string> ReadStatistics(IXLWorksheet sheet)
        {
            return sheet.RowsUsed().Skip(1).ToDictionary(row => NormalizeStatisticKey(sheet.Name, row.Cell(1).GetString()), row => row.Cell(2).GetString(), StringComparer.Ordinal);
        }

        private static string NormalizeStatisticKey(string sheetName, string key)
        {
            if (key == "总体状态") return "Status";
            if (sheetName == ModelWorkbookSheetNames.Statistics)
            {
                if (key == "输入文件") return "InputFile";
                if (key == "输入文件扩展名") return "InputExtension";
                if (key == "处理前SHA-256") return "InputHashBefore";
                if (key == "处理后SHA-256") return "InputHashAfter";
                if (key == "源文件未变化") return "SourceUnchanged";
                if (key == "开始时间") return "StartedAt";
                if (key == "结束时间") return "FinishedAt";
                if (key == "模型节点总数") return "TotalModelItems";
                if (key == "候选容器数") return "CandidateContainerCount";
                if (key == "有效容器数") return "ValidContainerCount";
                if (key == "模型管道数") return "PipeCount";
                if (key == "唯一管道数") return "UniquePipeNameCount";
                if (key == "模型分支数") return "BranchCount";
                if (key == "重复管道数") return "DuplicateNameCount";
                if (key == "警告数") return "WarningCount";
                if (key == "处理耗时毫秒") return "DurationMilliseconds";
                return key;
            }

            if (key == "模型文件") return "ModelFile";
            if (key == "模型状态") return "ModelStatus";
            if (key == "模型处理前哈希") return "ModelInputHashBefore";
            if (key == "模型处理后哈希") return "ModelInputHashAfter";
            if (key == "模型源文件未变化") return "ModelSourceUnchanged";
            if (key == "图纸数量") return "DrawingCount";
            if (key == "成功图纸数量") return "SuccessfulDrawingCount";
            if (key == "失败图纸数量") return "FailedDrawingCount";
            if (key == "CAD文字记录数") return "CadTextRecordCount";
            if (key == "管线号位置数") return "CandidateOccurrenceCount";
            if (key == "唯一管线号数") return "UniquePidCount";
            if (key == "管道未解析数" || key == "仪表未解析数") return "UnparsedCount";
            if (key == "位置精确数") return "ExactOccurrenceCount";
            if (key == "位置待确认数") return "ReviewOccurrenceCount";
            if (key == "位置未找到数") return "NotFoundOccurrenceCount";
            if (key == "位置错误数") return "ErrorOccurrenceCount";
            if (key == "唯一精确数") return "ExactUniqueCount";
            if (key == "唯一待确认数") return "ReviewUniqueCount";
            if (key == "唯一未找到数") return "NotFoundUniqueCount";
            if (key == "唯一错误数") return "ErrorUniqueCount";
            if (key == "模型管道数") return "ModelPipeCount";
            if (key == "模型分支数") return "BranchCount";
            if (key == "模型独有管道数" || key == "模型独有仪表数") return "ModelOnlyCount";
            if (key == "警告数") return "WarningCount";
            if (key == "CAD块数量") return "CadBlockCount";
            if (key == "主仪表块数量") return "InstrumentCandidateBlockCount";
            if (key == "有效仪表位置数") return "ValidOccurrenceCount";
            if (key == "唯一CAD仪表数") return "UniqueCadTagCount";
            if (key == "重复CAD仪表数") return "DuplicateCadTagCount";
            if (key == "电机符号数") return "MotorSymbolCount";
            if (key == "无位号仪表阀门数") return "UntaggedValveCount";
            if (key == "异常仪表块数") return "InvalidBlockCount";
            if (key == "模型仪表位置数") return "ModelOccurrenceCount";
            if (key == "唯一模型仪表数") return "UniqueModelTagCount";
            if (key == "重复模型仪表数") return "DuplicateModelTagCount";
            return key;
        }

        private static int DataRowCount(IXLWorksheet sheet)
        {
            var last = sheet.LastRowUsed();
            return last == null ? 0 : Math.Max(0, last.RowNumber() - 1);
        }

        private static void TestNormalizer()
        {
            Equal("PGL-10605-80-L1PP", PipeNormalizer.Normalize("  ／PGL－10605－80－L1PP  ".Replace('／', '/').Replace('－', '-'), true), "normalizer");
            Equal("PGL-10605-80-L1PP", PipeNormalizer.Normalize("/pgl-10605-80-l1pp", true), "upper and slash");
            _passed++;
        }

        private static void TestConfig()
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config", "navisworks_extraction.json");
            var config = ExtractionConfig.Load(path);
            True(config.IsAllowed("a.NWC"), "NWC should be allowed");
            True(config.IsAllowed("a.rvm"), "RVM should be allowed");
            True(!config.IsAllowed("a.nwd"), "NWD should be disabled");
            _passed++;
        }

        private static void TestOutputCollision()
        {
            var directory = Path.Combine(Path.GetTempPath(), "PipeModelCheckerTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var first = OutputPathBuilder.CreateAvailableReportPath(directory, "model.nwc");
                File.WriteAllText(first, "occupied");
                var second = OutputPathBuilder.CreateAvailableReportPath(directory, "model.nwc");
                True(!string.Equals(first, second, StringComparison.OrdinalIgnoreCase), "existing report must not be overwritten");
                var comparisonFirst = OutputPathBuilder.CreateAvailableComparisonPath(directory, "model.nwc");
                File.WriteAllText(comparisonFirst, "occupied");
                var comparisonSecond = OutputPathBuilder.CreateAvailableComparisonPath(directory, "model.nwc");
                True(!string.Equals(comparisonFirst, comparisonSecond, StringComparison.OrdinalIgnoreCase), "existing comparison report must not be overwritten");
            }
            finally { Directory.Delete(directory, true); }
            _passed++;
        }

        private static void TestPidNormalizationAndParsing()
        {
            var config = LoadPidConfig();
            Equal("WG-10202-150-L1G", PidTextNormalizer.Normalize(string.Empty, "{\\C1;/ＷＧ－１０２０２－１５０－Ｌ１Ｇ\\P}", config), "MText and Unicode normalization");
            Equal("WG-10202-150-L1G", PidTextNormalizer.Normalize("  wg - 10202 - 150 - l1g  ", string.Empty, config), "internal whitespace normalization");
            Equal("WG_10202-150-L1G", PidTextNormalizer.Normalize("WG_10202-150-L1G", string.Empty, config), "underscore must be preserved");
            True(PidCandidateExtractor.TryParseNormalized("PGL-10605A-80-L1PP-A", config, out var standard), "standard pipe should parse");
            Equal("10605A", standard.Sequence, "optional sequence letter");
            Equal("A", standard.Suffix, "optional suffix");
            True(PidCandidateExtractor.TryParseNormalized("WG-20X3-L1G", config, out var special), "special pipe should parse");
            Equal("20X3", special.Bore, "special size and thickness");
            True(!PidCandidateExtractor.TryParseNormalized("WG_10202-150-L1G", config, out _), "underscore must not be converted to hyphen");

            var drawing = Drawing("synthetic.dwg", new[]
            {
                Text("PI-1234", "1"),
                Text("WG-10202-150-", "2")
            });
            var output = PidCandidateExtractor.Extract(new[] { drawing }, config);
            Equal("0", output.Candidates.Count.ToString(), "zero candidates");
            Equal("1", output.Unparsed.Count.ToString(), "near-miss audit count");
            _passed++;
        }

        private static void TestDeterministicMatching()
        {
            var pidConfig = LoadPidConfig();
            var matchingConfig = LoadMatchingConfig();
            var first = Drawing("a.dwg", new[]
            {
                Text("/PGL-10605-80-L1PP", "1"),
                Text("WG-10202-150-L1G", "2"),
                Text("WG-10105-300-PP", "3"),
                Text("PGL-99999-50-L1", "4")
            });
            var second = Drawing("b.dwg", new[] { Text("PGL-10605-80-L1PP", "5") });
            var model = Model("PGL-10605-80-L1PP", "WG-10202-40-L1G", "WG-10105-300-M1B");
            var result = PipeMatchingEngine.Compare(new[] { first, second }, model, pidConfig, matchingConfig);
            Equal("2", result.Statistics.ExactOccurrenceCount.ToString(), "synthetic exact occurrences");
            Equal("2", result.Statistics.ReviewOccurrenceCount.ToString(), "synthetic review occurrences");
            Equal("1", result.Statistics.NotFoundOccurrenceCount.ToString(), "synthetic not-found occurrences");
            Equal("4", result.Statistics.UniquePidCount.ToString(), "synthetic unique PIDs");
            var exact = result.UniquePids.Single(item => item.NormalizedText == "PGL-10605-80-L1PP");
            Equal("2", exact.OccurrenceCount.ToString(), "duplicate occurrence preservation");
            Equal("2", exact.DrawingCount.ToString(), "cross-drawing preservation");
            Equal("Bore", result.UniquePids.Single(item => item.NormalizedText == "WG-10202-150-L1G").DifferenceFields, "deterministic bore difference");
            Equal("Spec", result.UniquePids.Single(item => item.NormalizedText == "WG-10105-300-PP").DifferenceFields, "deterministic spec difference");
            Equal("2", result.ModelOnly.Count.ToString(), "synthetic model-only count");
            _passed++;
        }

        private static void TestComparisonWorkbookRoundTrip()
        {
            var directory = Path.Combine(Path.GetTempPath(), "PipeModelCheckerTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "comparison.xlsx");
            try
            {
                var pidConfig = LoadPidConfig();
                var drawing = Drawing("a.dwg", new[] { Text("WG-10202-150-L1G", "1") });
                drawing.BlockRecords.Add(InstrumentBlock("A1", "ＴＩＡ", "２０３０２", "", "", ""));
                drawing.BlockCount = drawing.BlockRecords.Count;
                var pipeResult = PipeMatchingEngine.Compare(
                    new[] { drawing },
                    Model("WG-10202-40-L1G"),
                    pidConfig,
                    LoadMatchingConfig());
                var instrumentMatching = LoadInstrumentMatchingConfig();
                instrumentMatching.Aliases = new[] { new InstrumentCodeAlias { CadCode = "TIA", ModelCodes = new[] { "TT" } } };
                var instrumentResult = InstrumentMatchingEngine.Compare(new[] { drawing }, InstrumentModel("TT-20302"), LoadInstrumentConfig(), instrumentMatching);
                var result = new CombinedComparisonResult { Success = pipeResult.Success && instrumentResult.Success, StartedAt = DateTime.Now, FinishedAt = DateTime.Now, Pipes = pipeResult, Instruments = instrumentResult };
                CombinedComparisonExcelWriter.Write(result, path, pidConfig);
                CombinedComparisonWorkbookValidator.Validate(path, result);
                True(File.Exists(path), "comparison workbook should exist");
                using (var workbook = new XLWorkbook(path))
                {
                    True(workbook.Worksheets.Contains(CombinedWorkbookSheetNames.PipeCheck), "Pipe_Check missing");
                    True(workbook.Worksheets.Contains(CombinedWorkbookSheetNames.InstrumentCheck), "Instrument_Check missing");
                    True(workbook.Worksheets.Contains(CombinedWorkbookSheetNames.CadRawAudit), "CAD_Raw_Audit missing");
                    True(workbook.Worksheet(CombinedWorkbookSheetNames.InstrumentReview).DataValidations.Any(), "instrument review dropdown validation missing");
                    foreach (var sheet in workbook.Worksheets) AssertChineseHeaders(sheet);
                }
            }
            finally { Directory.Delete(directory, true); }
            _passed++;
        }

        private static void TestInstrumentModelClassification()
        {
            var firstLeaf = Node("/PG-20302");
            firstLeaf.ParentName = "/P-1/B1";
            firstLeaf.HierarchyPath = "/SITE > /P-1/B1 > /PG-20302";
            var duplicateLeaf = Node("/PG-20302");
            duplicateLeaf.ParentName = "/P-1/B1";
            duplicateLeaf.HierarchyPath = firstLeaf.HierarchyPath;
            var shortParentLeaf = Node("/TT-20301");
            shortParentLeaf.ParentName = "/B1";
            shortParentLeaf.HierarchyPath = "/SITE > /B1 > /TT-20301";
            var container = Node("/INSTRUMENT-103");
            var assembly = Node("/R10101-INSTU-AT-10101");
            assembly.ParentName = container.Name;
            container.Children.Add(assembly);
            var result = InstrumentClassificationEngine.Classify("model.nwc", new List<ModelNodeSnapshot> { firstLeaf, duplicateLeaf, shortParentLeaf, container, assembly }, 5, LoadInstrumentConfig());
            True(result.Success, "instrument model classification should succeed");
            Equal("4", result.Instruments.Count.ToString(), "instrument model occurrence preservation");
            Equal("3", result.Statistics.UniqueInstrumentCount.ToString(), "instrument model unique count");
            Equal("1", result.Statistics.DuplicateInstrumentCount.ToString(), "instrument model duplicate tag count");
            True(result.Instruments.Any(item => item.EvidenceRule == "BRANCH_LEAF"), "branch-leaf evidence missing");
            True(result.Instruments.Any(item => item.EvidenceRule == "INSTRUMENT_CONTAINER"), "container evidence missing");
            var zeroConfig = LoadInstrumentConfig();
            zeroConfig.FailWhenNoInstruments = false;
            var zero = InstrumentClassificationEngine.Classify("empty.nwc", new List<ModelNodeSnapshot>(), 0, zeroConfig);
            True(zero.Success, "zero-instrument model should warn without failing by default");
            True(zero.Warnings.Any(item => item.Code == "NO_INSTRUMENTS_FOUND"), "zero-instrument warning missing");
            _passed++;
        }

        private static void TestInstrumentBlockMatching()
        {
            var drawing = Drawing("instrument.dwg", new CadTextRecord[0]);
            drawing.BlockRecords.Add(InstrumentBlock("A1", "ＰＧ", "２０３０２", "HH", "H", ""));
            drawing.BlockRecords.Add(InstrumentBlock("A2", "PG", "20302", "", "", ""));
            drawing.BlockRecords.Add(InstrumentBlock("A3", "", "", "", "", "M"));
            drawing.BlockRecords.Add(AuditValveBlock("A4"));
            drawing.BlockRecords.Add(InstrumentBlock("A5", "R230201", "SP", "", "", ""));
            var duplicateAttribute = InstrumentBlock("A6", "TT", "20301", "", "", "");
            duplicateAttribute.Attributes.Add(Attribute("A6", "A6X", "上", "TT"));
            drawing.BlockRecords.Add(duplicateAttribute);
            var missingAttribute = InstrumentBlock("A7", "TT", "20301", "", "", "");
            missingAttribute.Attributes.RemoveAll(item => item.Tag == "下");
            drawing.BlockRecords.Add(missingAttribute);
            drawing.BlockCount = drawing.BlockRecords.Count;
            var result = InstrumentMatchingEngine.Compare(new[] { drawing }, InstrumentModel("PG-20302"), LoadInstrumentConfig(), LoadInstrumentMatchingConfig());
            Equal("2", result.Statistics.ValidOccurrenceCount.ToString(), "valid instrument block occurrences");
            Equal("1", result.Statistics.UniqueCadTagCount.ToString(), "unique instrument tag count");
            Equal("1", result.Statistics.DuplicateCadTagCount.ToString(), "duplicate CAD instrument count");
            Equal("5", result.Statistics.UnparsedCount.ToString(), "instrument unparsed audit count");
            Equal("1", result.Statistics.MotorSymbolCount.ToString(), "motor audit count");
            Equal("1", result.Statistics.UntaggedValveCount.ToString(), "untagged valve audit count");
            Equal("2", result.Statistics.ExactOccurrenceCount.ToString(), "instrument exact occurrences");
            True(result.Unparsed.Any(item => item.ReasonCode == "INVALID_TAG_FIELDS"), "invalid fields audit missing");
            True(result.Unparsed.Any(item => item.ReasonCode == "DUPLICATE_REQUIRED_ATTRIBUTE"), "duplicate attribute audit missing");
            True(result.Unparsed.Any(item => item.ReasonCode == "MISSING_REQUIRED_ATTRIBUTE"), "missing attribute audit missing");
            _passed++;
        }

        private static void TestInstrumentAliasReview()
        {
            var drawing = Drawing("alias.dwg", new CadTextRecord[0]);
            drawing.BlockRecords.Add(InstrumentBlock("B1", "TIA", "10101", "", "", ""));
            drawing.BlockCount = 1;
            var model = InstrumentModel("TT-10101");
            var noAlias = InstrumentMatchingEngine.Compare(new[] { drawing }, model, LoadInstrumentConfig(), LoadInstrumentMatchingConfig());
            Equal("0", noAlias.Statistics.ReviewOccurrenceCount.ToString(), "same serial must not review without explicit alias");
            Equal("1", noAlias.Statistics.NotFoundOccurrenceCount.ToString(), "same serial different code should be not found");
            var aliases = new InstrumentMatchingConfig
            {
                MaxCandidatesPerInstrument = 20,
                Aliases = new[] { new InstrumentCodeAlias { CadCode = "TIA", ModelCodes = new[] { "TT" } } }
            };
            var withAlias = InstrumentMatchingEngine.Compare(new[] { drawing }, model, LoadInstrumentConfig(), aliases);
            Equal("1", withAlias.Statistics.ReviewOccurrenceCount.ToString(), "explicit alias should review");
            Equal("CODE_ALIAS_REVIEW", withAlias.Occurrences[0].Match.MatchType, "explicit alias match type");
            _passed++;
        }

        private static void TestWorkbookRoundTrip()
        {
            var directory = Path.Combine(Path.GetTempPath(), "PipeModelCheckerTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "roundtrip.xlsx");
            try
            {
                var result = new ExtractionResult
                {
                    Success = true,
                    InputFile = "model.nwc",
                    InputExtension = ".nwc",
                    InputHashBefore = "ABC",
                    InputHashAfter = "ABC",
                    SourceUnchanged = true,
                    StartedAt = DateTime.Now,
                    FinishedAt = DateTime.Now
                };
                result.Pipes.Add(new PipeRecord { ModelFile = "model.nwc", ModelItemName = "/P-1", NormalizedPipeName = "P-1", ObjectType = "PIPE", BranchCount = 1 });
                result.Branches.Add(new BranchRecord { ModelFile = "model.nwc", PipeOriginal = "/P-1", PipeNormalized = "P-1", BranchOriginal = "/P-1/B1", BranchCode = "1" });
                result.Warnings.Add(new ExtractionWarning { Severity = "WARNING", Code = "TEST", Reason = "test" });
                result.Statistics.PipeCount = 1;
                result.Statistics.UniquePipeNameCount = 1;
                result.Statistics.BranchCount = 1;
                result.Statistics.WarningCount = 1;
                ExcelReportWriter.Write(result, path);
                WorkbookValidator.Validate(path, result);
                True(File.Exists(path), "workbook should exist");
                using (var workbook = new XLWorkbook(path))
                    foreach (var sheet in workbook.Worksheets) AssertChineseHeaders(sheet);
            }
            finally { Directory.Delete(directory, true); }
            _passed++;
        }

        private static void TestZeroContainer()
        {
            var result = PipeClassificationEngine.Classify("empty.nwc", new List<ModelNodeSnapshot>
            {
                Node("/SITE/EQUIPMENT")
            }, 1, ClassificationConfig());
            True(!result.Success, "zero-container model should fail");
            True(result.Warnings.Any(warning => warning.Code == "NO_VALID_PIPE_CONTAINER"), "zero-container warning missing");
            _passed++;
        }

        private static void TestMissingBranchEvidence()
        {
            var container = Node("/SITE/PIPE");
            container.Children.Add(Node("/P-100"));
            var result = PipeClassificationEngine.Classify("no-branch.nwc", new List<ModelNodeSnapshot> { container }, 2, ClassificationConfig());
            True(!result.Success, "container without branch evidence should fail");
            True(result.Warnings.Any(warning => warning.Code == "UNCLASSIFIED_CONTAINER_CHILD"), "unclassified child warning missing");
            True(result.Warnings.Any(warning => warning.Code == "CONTAINER_WITHOUT_BRANCH_EVIDENCE"), "container evidence warning missing");
            _passed++;
        }

        private static void TestDuplicatePipeNames()
        {
            var container = Node("/SITE/PIPE");
            var first = Node("/P-100");
            first.Children.Add(Node("/P-100/B1"));
            var second = Node("/P-100");
            second.Children.Add(Node("/P-100/B2"));
            container.Children.Add(first);
            container.Children.Add(second);
            var result = PipeClassificationEngine.Classify("duplicate.nwc", new List<ModelNodeSnapshot> { container }, 5, ClassificationConfig());
            True(result.Success, "duplicate names should warn without failing extraction");
            Equal("2", result.Statistics.PipeCount.ToString(), "duplicate pipe rows");
            Equal("1", result.Statistics.UniquePipeNameCount.ToString(), "duplicate unique names");
            Equal("1", result.Statistics.DuplicateNameCount.ToString(), "duplicate count");
            True(result.Warnings.Any(warning => warning.Code == "DUPLICATE_PIPE_NAME"), "duplicate warning missing");
            _passed++;
        }

        private static ExtractionConfig ClassificationConfig()
        {
            return new ExtractionConfig
            {
                AllowedExtensions = new[] { ".nwc", ".rvm" },
                ContainerNamePatterns = new[] { "^/.+PIPE(?:-\\d+)?$" },
                BranchNamePattern = "^.+/B(?<branch>[0-9]+[A-Z]?)$",
                StripLeadingSlash = true,
                FailWhenNoValidContainer = true
            };
        }

        private static PidExtractionConfig LoadPidConfig()
        {
            return PidExtractionConfig.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config", "pid_extraction.json"));
        }

        private static MatchingRulesConfig LoadMatchingConfig()
        {
            return MatchingRulesConfig.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config", "matching_rules.json"));
        }

        private static InstrumentExtractionConfig LoadInstrumentConfig()
        {
            return InstrumentExtractionConfig.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config", "instrument_extraction.json"));
        }

        private static InstrumentMatchingConfig LoadInstrumentMatchingConfig()
        {
            return InstrumentMatchingConfig.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config", "instrument_matching.json"));
        }

        private static CadDrawingResult Drawing(string path, IEnumerable<CadTextRecord> records)
        {
            var result = new CadDrawingResult
            {
                Success = true,
                SourceFile = path,
                InputHashBefore = "ABC",
                InputHashAfter = "ABC",
                SourceUnchanged = true,
                StartedAt = DateTime.Now,
                FinishedAt = DateTime.Now
            };
            result.TextRecords.AddRange(records);
            result.TotalTextRecords = result.TextRecords.Count;
            result.TextCount = result.TextRecords.Count(item => item.EntityType == "TEXT");
            result.MTextCount = result.TextRecords.Count(item => item.EntityType == "MTEXT");
            result.AttributeCount = result.TextRecords.Count(item => item.EntityType == "ATTRIB");
            foreach (var record in result.TextRecords) record.DrawingName = path;
            return result;
        }

        private static CadTextRecord Text(string value, string handle)
        {
            return new CadTextRecord
            {
                DrawingName = "synthetic.dwg",
                LayoutName = "Model",
                EntityType = "TEXT",
                OriginalText = value,
                PlainText = value,
                Layer = "0",
                Handle = handle,
                ObjectId = "(1)"
            };
        }

        private static CadBlockRecord InstrumentBlock(string handle, string code, string serial, string topRight, string bottomRight, string middle)
        {
            var block = new CadBlockRecord
            {
                DrawingName = "instrument.dwg",
                LayoutName = "Model",
                BlockName = "*U1",
                EffectiveBlockName = "I-就地集中DCS仪表",
                Handle = handle,
                Layer = "0",
                ObjectId = "(2)"
            };
            block.Attributes.Add(Attribute(handle, handle + "1", "中", middle));
            block.Attributes.Add(Attribute(handle, handle + "2", "右下", bottomRight));
            block.Attributes.Add(Attribute(handle, handle + "3", "下", serial));
            block.Attributes.Add(Attribute(handle, handle + "4", "右上", topRight));
            block.Attributes.Add(Attribute(handle, handle + "5", "上", code));
            return block;
        }

        private static CadBlockRecord AuditValveBlock(string handle)
        {
            var block = new CadBlockRecord { DrawingName = "instrument.dwg", LayoutName = "Model", BlockName = "仪表阀门", EffectiveBlockName = "仪表阀门", Handle = handle, Layer = "0" };
            block.Attributes.Add(Attribute(handle, handle + "1", "M", "1"));
            return block;
        }

        private static CadBlockAttributeRecord Attribute(string parentHandle, string handle, string tag, string value)
        {
            return new CadBlockAttributeRecord { ParentBlockHandle = parentHandle, Handle = handle, Tag = tag, OriginalText = value, PlainText = value };
        }

        private static InstrumentExtractionResult InstrumentModel(params string[] names)
        {
            var result = new InstrumentExtractionResult
            {
                Success = true,
                InputFile = "model.nwc",
                InputExtension = ".nwc",
                InputHashBefore = "DEF",
                InputHashAfter = "DEF",
                SourceUnchanged = true,
                StartedAt = DateTime.Now,
                FinishedAt = DateTime.Now
            };
            foreach (var name in names)
            {
                var parts = name.Split('-');
                result.Instruments.Add(new ModelInstrumentOccurrence { ModelFile = "model.nwc", ModelItemName = "/" + name, CanonicalTag = name, Code = parts[0], Serial = parts[1], EvidenceRule = "BRANCH_LEAF" });
            }
            result.Statistics.InstrumentOccurrenceCount = result.Instruments.Count;
            result.Statistics.UniqueInstrumentCount = result.Instruments.Select(item => item.CanonicalTag).Distinct(StringComparer.Ordinal).Count();
            return result;
        }

        private static ExtractionResult Model(params string[] names)
        {
            var result = new ExtractionResult
            {
                Success = true,
                InputFile = "model.nwc",
                InputExtension = ".nwc",
                InputHashBefore = "DEF",
                InputHashAfter = "DEF",
                SourceUnchanged = true,
                StartedAt = DateTime.Now,
                FinishedAt = DateTime.Now
            };
            foreach (var name in names)
                result.Pipes.Add(new PipeRecord { ModelFile = "model.nwc", ModelItemName = "/" + name, NormalizedPipeName = name, ObjectType = "PIPE" });
            result.Statistics.PipeCount = result.Pipes.Count;
            result.Statistics.UniquePipeNameCount = result.Pipes.Count;
            return result;
        }

        private static ModelNodeSnapshot Node(string name)
        {
            return new ModelNodeSnapshot { Name = name, HierarchyPath = name, ParentName = string.Empty, SourceFile = "source.rvm" };
        }

        private static void Equal(string expected, string actual, string label)
        {
            if (!string.Equals(expected, actual, StringComparison.Ordinal))
                throw new InvalidOperationException($"{label}: expected '{expected}', actual '{actual}'");
        }

        private static void True(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
