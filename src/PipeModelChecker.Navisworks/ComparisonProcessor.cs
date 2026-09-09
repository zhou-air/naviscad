using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PipeModelChecker.Contracts;
using PipeModelChecker.Core;

namespace PipeModelChecker.Navisworks
{
    internal static class ComparisonProcessor
    {
        public static ComparisonRunSummary Execute(
            IEnumerable<string> drawingFiles,
            string modelFile,
            string outputDirectory,
            string pidConfigPath,
            string matchingConfigPath,
            string navisConfigPath,
            string instrumentConfigPath,
            string instrumentMatchingConfigPath,
            string logRoot,
            Action<string> status)
        {
            var drawings = drawingFiles.Select(Path.GetFullPath).ToList();
            var model = Path.GetFullPath(modelFile);
            var pidConfig = PidExtractionConfig.Load(pidConfigPath);
            var matchingConfig = MatchingRulesConfig.Load(matchingConfigPath);
            var navisConfig = ExtractionConfig.Load(navisConfigPath);
            var instrumentConfig = InstrumentExtractionConfig.Load(instrumentConfigPath);
            var instrumentMatchingConfig = InstrumentMatchingConfig.Load(instrumentMatchingConfigPath);
            Directory.CreateDirectory(outputDirectory);

            var runId = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            var tempRoot = Path.Combine(Path.GetTempPath(), "PipeModelChecker");
            var runDirectory = Path.Combine(tempRoot, runId);
            Directory.CreateDirectory(runDirectory);
            var started = DateTime.Now;

            using (var logger = new RunLogger(logRoot, runId))
            {
                logger.Info("综合核对开始。DWG=" + drawings.Count + "，Model=" + model);
                logger.Info("配置：PID=" + pidConfigPath + " | Matching=" + matchingConfigPath + " | Navisworks=" + navisConfigPath + " | Instrument=" + instrumentConfigPath + " | InstrumentMatching=" + instrumentMatchingConfigPath);
                try
                {
                    var cadResults = new List<CadDrawingResult>();
                    for (var index = 0; index < drawings.Count; index++)
                    {
                        status?.Invoke($"[{index + 1}/{drawings.Count}] 读取 DWG：{drawings[index]}");
                        cadResults.Add(CadCoreConsoleRunner.Extract(drawings[index], index, runDirectory, logger.LogDirectory, logger, status));
                    }

                    status?.Invoke("读取 Navisworks 模型：" + model);
                    var modelResult = ExtractModel(model, runDirectory, navisConfig, instrumentConfig, logger);
                    status?.Invoke($"模型读取完成：PIPE={modelResult.Pipes.Pipes.Count}，BRANCH={modelResult.Pipes.Branches.Count}，仪表位置={modelResult.Instruments.Instruments.Count}，仪表唯一={modelResult.Instruments.Statistics.UniqueInstrumentCount}");

                    var pipeComparison = PipeMatchingEngine.Compare(cadResults, modelResult.Pipes, pidConfig, matchingConfig);
                    var instrumentComparison = InstrumentMatchingEngine.Compare(cadResults, modelResult.Instruments, instrumentConfig, instrumentMatchingConfig);
                    var comparison = new CombinedComparisonResult
                    {
                        Pipes = pipeComparison,
                        Instruments = instrumentComparison,
                        StartedAt = started,
                        FinishedAt = DateTime.Now,
                        Success = pipeComparison.Success && instrumentComparison.Success
                    };
                    var reportPath = OutputPathBuilder.CreateAvailableComparisonPath(Path.GetFullPath(outputDirectory), model);
                    status?.Invoke("生成综合工作簿：" + reportPath);
                    CombinedComparisonExcelWriter.Write(comparison, reportPath, pidConfig);
                    CombinedComparisonWorkbookValidator.Validate(reportPath, comparison);

                    logger.Info($"综合核对完成。Success={comparison.Success} PipeOccurrences={pipeComparison.Statistics.CandidateOccurrenceCount} PipeUnique={pipeComparison.Statistics.UniquePidCount} PipeExact={pipeComparison.Statistics.ExactOccurrenceCount} PipeReview={pipeComparison.Statistics.ReviewOccurrenceCount} PipeNotFound={pipeComparison.Statistics.NotFoundOccurrenceCount} InstrumentOccurrences={instrumentComparison.Statistics.ValidOccurrenceCount} InstrumentUnique={instrumentComparison.Statistics.UniqueCadTagCount} InstrumentExact={instrumentComparison.Statistics.ExactOccurrenceCount} InstrumentReview={instrumentComparison.Statistics.ReviewOccurrenceCount} InstrumentNotFound={instrumentComparison.Statistics.NotFoundOccurrenceCount}");
                    logger.Info("工作簿重开验证通过：" + reportPath);
                    return new ComparisonRunSummary
                    {
                        Success = comparison.Success,
                        ReportPath = reportPath,
                        LogDirectory = logger.LogDirectory,
                        Result = comparison
                    };
                }
                finally
                {
                    try { SafeDirectory.DeleteRunDirectory(runDirectory, tempRoot); }
                    catch (Exception exception) { logger.Warning("本次临时目录清理失败：" + exception.Message); }
                }
            }
        }

        private static CombinedModelExtractionResult ExtractModel(string source, string runDirectory, ExtractionConfig config, InstrumentExtractionConfig instrumentConfig, RunLogger logger)
        {
            var result = NewCombinedModelResult(source);
            if (!File.Exists(source)) return ModelError(result, "INPUT_NOT_FOUND", "模型文件不存在。", logger);
            if (!config.IsAllowed(source)) return ModelError(result, "UNSUPPORTED_EXTENSION", "综合核对只允许已验收的 NWC/RVM；NWD/NWF 仍未开放。", logger);

            var hashBefore = HashUtility.ComputeSha256(source);
            try
            {
                var modelStage = Path.Combine(runDirectory, "model");
                Directory.CreateDirectory(modelStage);
                var stagedFile = Path.Combine(modelStage, Path.GetFileName(source));
                File.Copy(source, stagedFile, false);
                CopyRvmSidecarIfPresent(source, modelStage);
                using (var session = new NavisworksSession())
                    result = session.ExtractCombined(stagedFile, source, config, instrumentConfig, logger);
            }
            catch (Exception exception)
            {
                result = ModelError(result, "EXTRACTION_ERROR", exception.Message, logger);
            }

            var hashAfter = HashUtility.ComputeSha256(source);
            result.Pipes.InputHashBefore = hashBefore;
            result.Pipes.InputHashAfter = hashAfter;
            result.Pipes.SourceUnchanged = string.Equals(hashBefore, hashAfter, StringComparison.OrdinalIgnoreCase);
            result.Instruments.InputHashBefore = hashBefore;
            result.Instruments.InputHashAfter = hashAfter;
            result.Instruments.SourceUnchanged = result.Pipes.SourceUnchanged;
            if (!result.Pipes.SourceUnchanged)
            {
                result.Pipes.Success = false;
                result.Pipes.Warnings.Add(new ExtractionWarning { Severity = "ERROR", Code = "SOURCE_HASH_CHANGED", Reason = "模型源文件处理前后 SHA-256 不一致。" });
                result.Pipes.Statistics.WarningCount = result.Pipes.Warnings.Count;
                result.Instruments.Success = false;
                result.Instruments.Warnings.Add(new InstrumentExtractionWarning { Severity = "ERROR", Code = "SOURCE_HASH_CHANGED", Reason = "模型源文件处理前后 SHA-256 不一致。" });
                result.Instruments.Statistics.WarningCount = result.Instruments.Warnings.Count;
            }
            logger.Info($"MODEL {source} | PipeSuccess={result.Pipes.Success} InstrumentSuccess={result.Instruments.Success} Items={result.Pipes.Statistics.TotalModelItems} PipeContainers={result.Pipes.Statistics.ValidContainerCount} Pipes={result.Pipes.Pipes.Count} Branches={result.Pipes.Branches.Count} InstrumentOccurrences={result.Instruments.Instruments.Count} InstrumentUnique={result.Instruments.Statistics.UniqueInstrumentCount} HashUnchanged={result.Pipes.SourceUnchanged}");
            return result;
        }

        private static CombinedModelExtractionResult ModelError(CombinedModelExtractionResult result, string code, string reason, RunLogger logger)
        {
            result.Pipes.Success = false;
            result.Pipes.FinishedAt = DateTime.Now;
            result.Pipes.Warnings.Add(new ExtractionWarning { Severity = "ERROR", Code = code, Reason = reason });
            result.Pipes.Statistics.WarningCount = result.Pipes.Warnings.Count;
            result.Instruments.Success = false;
            result.Instruments.FinishedAt = DateTime.Now;
            result.Instruments.Warnings.Add(new InstrumentExtractionWarning { Severity = "ERROR", Code = code, Reason = reason });
            result.Instruments.Statistics.WarningCount = result.Instruments.Warnings.Count;
            logger.Error((result.Pipes.InputFile ?? string.Empty) + " | " + code + " | " + reason);
            return result;
        }

        private static CombinedModelExtractionResult NewCombinedModelResult(string source)
        {
            var started = DateTime.Now;
            return new CombinedModelExtractionResult
            {
                Pipes = new ExtractionResult { InputFile = source, InputExtension = Path.GetExtension(source).ToLowerInvariant(), StartedAt = started, SourceUnchanged = true },
                Instruments = new InstrumentExtractionResult { InputFile = source, InputExtension = Path.GetExtension(source).ToLowerInvariant(), StartedAt = started, SourceUnchanged = true }
            };
        }

        private static void CopyRvmSidecarIfPresent(string input, string stageDirectory)
        {
            if (!string.Equals(Path.GetExtension(input), ".rvm", StringComparison.OrdinalIgnoreCase)) return;
            foreach (var extension in new[] { ".att", ".ATT" })
            {
                var sidecar = Path.ChangeExtension(input, extension);
                if (!File.Exists(sidecar)) continue;
                File.Copy(sidecar, Path.Combine(stageDirectory, Path.GetFileName(sidecar)), false);
                break;
            }
        }
    }
}
