using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PipeModelChecker.Core;

namespace PipeModelChecker.Navisworks
{
    internal static class BatchProcessor
    {
        public static BatchRunSummary Execute(IEnumerable<string> inputFiles, string outputDirectory, string configPath, string logRoot, Action<string> status)
        {
            var inputs = inputFiles.Select(Path.GetFullPath).ToList();
            var summary = new BatchRunSummary { TotalFiles = inputs.Count };
            var config = ExtractionConfig.Load(configPath);
            Directory.CreateDirectory(outputDirectory);
            var runId = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            var tempRoot = Path.Combine(Path.GetTempPath(), "PipeModelChecker");
            var runTempDirectory = Path.Combine(tempRoot, runId);
            Directory.CreateDirectory(runTempDirectory);

            using (var logger = new RunLogger(logRoot, runId))
            {
                summary.LogDirectory = logger.LogDirectory;
                logger.Info("模型管线批量导出开始。配置：" + configPath);
                try
                {
                    using (var session = new NavisworksSession())
                    {
                        for (var index = 0; index < inputs.Count; index++)
                        {
                            var input = inputs[index];
                            status?.Invoke($"[{index + 1}/{inputs.Count}] 处理：{input}");
                            var result = ProcessOne(session, input, index, runTempDirectory, config, logger);
                            var reportPath = OutputPathBuilder.CreateAvailableReportPath(outputDirectory, input);
                            ExcelReportWriter.Write(result, reportPath);
                            WorkbookValidator.Validate(reportPath, result);
                            summary.ReportFiles.Add(reportPath);

                            var message = $"{Path.GetFileName(input)}：{(result.Success ? "成功" : "失败")}，PIPE={result.Pipes.Count}，BRANCH={result.Branches.Count}，报告={reportPath}";
                            summary.Messages.Add(message);
                            status?.Invoke(message);
                            if (result.Success) summary.SucceededFiles++;
                            else summary.FailedFiles++;
                        }
                    }
                }
                finally
                {
                    try { SafeDirectory.DeleteRunDirectory(runTempDirectory, tempRoot); }
                    catch (Exception exception) { logger.Warning("本次临时目录清理失败：" + exception.Message); }
                }
                logger.Info($"模型管线批量导出结束。成功 {summary.SucceededFiles}，失败 {summary.FailedFiles}。");
            }
            return summary;
        }

        private static ExtractionResult ProcessOne(NavisworksSession session, string input, int index, string runTempDirectory, ExtractionConfig config, RunLogger logger)
        {
            var result = new ExtractionResult
            {
                InputFile = input,
                InputExtension = Path.GetExtension(input).ToLowerInvariant(),
                StartedAt = DateTime.Now
            };

            if (!File.Exists(input)) return ErrorResult(result, "INPUT_NOT_FOUND", "输入文件不存在。", logger);
            if (!config.IsAllowed(input)) return ErrorResult(result, "UNSUPPORTED_EXTENSION", "只开放已实测的 NWC/RVM；NWD/NWF 尚无样本验收。", logger);

            var hashBefore = HashUtility.ComputeSha256(input);
            var fileStage = Path.Combine(runTempDirectory, index.ToString("D3"));
            Directory.CreateDirectory(fileStage);
            var stagedFile = Path.Combine(fileStage, Path.GetFileName(input));
            File.Copy(input, stagedFile, false);
            CopyRvmSidecarIfPresent(input, fileStage);

            result = session.Extract(stagedFile, input, config, logger);
            result.InputHashBefore = hashBefore;
            result.InputHashAfter = HashUtility.ComputeSha256(input);
            result.SourceUnchanged = string.Equals(result.InputHashBefore, result.InputHashAfter, StringComparison.OrdinalIgnoreCase);
            if (!result.SourceUnchanged)
            {
                result.Success = false;
                result.Warnings.Add(new ExtractionWarning { Severity = "ERROR", Code = "SOURCE_HASH_CHANGED", Reason = "输入源文件处理前后 SHA-256 不一致。" });
                result.Statistics.WarningCount = result.Warnings.Count;
                logger.Error(input + " 源文件哈希发生变化。");
            }
            logger.Info($"{input} | Items={result.Statistics.TotalModelItems} Containers={result.Statistics.ValidContainerCount} Pipes={result.Pipes.Count} Branches={result.Branches.Count} HashUnchanged={result.SourceUnchanged}");
            return result;
        }

        private static ExtractionResult ErrorResult(ExtractionResult result, string code, string reason, RunLogger logger)
        {
            result.Success = false;
            result.FinishedAt = DateTime.Now;
            result.SourceUnchanged = true;
            result.Warnings.Add(new ExtractionWarning { Severity = "ERROR", Code = code, Reason = reason });
            result.Statistics.WarningCount = 1;
            logger.Error((result.InputFile ?? string.Empty) + "：" + reason);
            return result;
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
