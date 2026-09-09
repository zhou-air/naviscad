using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using PipeModelChecker.Contracts;
using PipeModelChecker.Core;

namespace PipeModelChecker.Navisworks
{
    internal static class CadCoreConsoleRunner
    {
        private const int ProcessTimeoutMilliseconds = 180000;

        public static CadDrawingResult Extract(string inputFile, int index, string runDirectory, string logDirectory, RunLogger logger, Action<string> status)
        {
            var source = Path.GetFullPath(inputFile);
            var started = DateTime.Now;
            var result = new CadDrawingResult { SourceFile = source, StartedAt = started, SourceUnchanged = true };
            string hashBefore = null;

            try
            {
                if (!File.Exists(source))
                    return Fail(result, "INPUT_NOT_FOUND", "DWG 文件不存在。", logger);
                if (!string.Equals(Path.GetExtension(source), ".dwg", StringComparison.OrdinalIgnoreCase))
                    return Fail(result, "UNSUPPORTED_DWG_EXTENSION", "CAD 输入只允许 DWG；原文件未被打开。", logger);

                hashBefore = HashUtility.ComputeSha256(source);
                var stage = Path.Combine(runDirectory, "cad", index.ToString("D3"));
                var pluginStage = Path.Combine(stage, "cad-plugin");
                Directory.CreateDirectory(pluginStage);
                var stagedDwg = Path.Combine(stage, Path.GetFileName(source));
                File.Copy(source, stagedDwg, false);

                var pluginSource = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cad-plugin", "PipeModelChecker.AutoCAD.V0.dll");
                var contractsSource = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cad-plugin", "PipeModelChecker.Contracts.dll");
                if (!File.Exists(pluginSource) || !File.Exists(contractsSource))
                    return Fail(result, "CAD_PLUGIN_NOT_FOUND", "程序发布目录缺少 cad-plugin，无法调用 AutoCAD 官方 API。", logger);

                var pluginDll = Path.Combine(pluginStage, Path.GetFileName(pluginSource));
                File.Copy(pluginSource, pluginDll, false);
                File.Copy(contractsSource, Path.Combine(pluginStage, Path.GetFileName(contractsSource)), false);

                var jsonPath = Path.Combine(stage, "cad-scan.json");
                var scriptPath = Path.Combine(stage, "cad-scan.scr");
                var trustedBackupPath = Path.Combine(stage, "trusted-before.txt");
                var restoredSentinelPath = Path.Combine(stage, "trusted-restored.txt");
                File.WriteAllLines(scriptPath, BuildMainScript(pluginDll, trustedBackupPath, restoredSentinelPath), Encoding.ASCII);

                var coreConsole = AutoCadRuntime.LocateCoreConsole();
                status?.Invoke("AutoCAD 只读提取：" + source);
                var processResult = RunProcess(coreConsole, stagedDwg, scriptPath, source, jsonPath);
                var consoleLog = Path.Combine(logDirectory, "cad_" + index.ToString("D3") + "_" + SafeFileName(Path.GetFileNameWithoutExtension(source)) + ".log");
                File.WriteAllText(consoleLog, processResult.Output, new UTF8Encoding(false));

                var trustWasChanged = File.Exists(trustedBackupPath);
                var profileRestored = File.Exists(restoredSentinelPath) || !trustWasChanged;
                if (!profileRestored && trustWasChanged)
                {
                    logger.Warning("AutoCAD 后台进程未写入配置恢复标记，正在恢复 TRUSTEDPATHS 与 FILEDIA：" + source);
                    profileRestored = TryRestoreAutoCadProfile(coreConsole, stagedDwg, stage, trustedBackupPath, restoredSentinelPath, consoleLog, logger);
                }

                if (processResult.TimedOut)
                    return Fail(result, "AUTOCAD_TIMEOUT", "AutoCAD Core Console 超时，已终止该后台进程。", logger, hashBefore, source);
                if (!profileRestored)
                    return Fail(result, "AUTOCAD_PROFILE_RESTORE_FAILED", "AutoCAD 临时 TRUSTEDPATHS/FILEDIA 未能确认恢复。", logger, hashBefore, source);
                if (processResult.ExitCode != 0)
                    return Fail(result, "AUTOCAD_EXIT_ERROR", "AutoCAD Core Console 返回代码 " + processResult.ExitCode + "。详见 " + consoleLog, logger, hashBefore, source);
                if (!File.Exists(jsonPath))
                    return Fail(result, "CAD_JSON_NOT_CREATED", "AutoCAD 扫描未生成 JSON。详见 " + consoleLog, logger, hashBefore, source);

                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
                result = serializer.Deserialize<CadDrawingResult>(File.ReadAllText(jsonPath, Encoding.UTF8));
                if (result == null) throw new InvalidDataException("AutoCAD 扫描 JSON 为空。");
                result.TextRecords = result.TextRecords ?? new List<CadTextRecord>();
                result.BlockRecords = result.BlockRecords ?? new List<CadBlockRecord>();
                result.SourceFile = source;
                result.OpenedFile = stagedDwg;
                result.InputHashBefore = hashBefore;
                result.InputHashAfter = HashUtility.ComputeSha256(source);
                result.SourceUnchanged = string.Equals(result.InputHashBefore, result.InputHashAfter, StringComparison.OrdinalIgnoreCase);
                result.TotalTextRecords = result.TextRecords.Count;
                result.FinishedAt = result.FinishedAt == default(DateTime) ? DateTime.Now : result.FinishedAt;
                if (!result.SourceUnchanged)
                {
                    result.Success = false;
                    result.ErrorCode = "SOURCE_HASH_CHANGED";
                    result.ErrorMessage = "DWG 源文件处理前后 SHA-256 不一致。";
                }
                logger.Info($"CAD {source} | TEXT={result.TextCount} MTEXT={result.MTextCount} ATTRIB={result.AttributeCount} BLOCKS={result.BlockCount} Total={result.TextRecords.Count} HashUnchanged={result.SourceUnchanged}");
                return result;
            }
            catch (Exception exception)
            {
                return Fail(result, "CAD_EXTRACTION_ERROR", exception.Message, logger, hashBefore, source);
            }
        }

        private static IEnumerable<string> BuildMainScript(string pluginDll, string backupPath, string restoredPath)
        {
            var trustedDirectory = ToLispPath(Path.GetDirectoryName(pluginDll));
            return new[]
            {
                "(setq pmcOldTrusted (getvar \"TRUSTEDPATHS\"))",
                "(setq pmcOldFileDia (getvar \"FILEDIA\"))",
                "(setq pmcBackup (open \"" + ToLispPath(backupPath) + "\" \"w\"))",
                "(if pmcBackup (progn (write-line pmcOldTrusted pmcBackup) (write-line (itoa pmcOldFileDia) pmcBackup) (close pmcBackup)))",
                "(setvar \"TRUSTEDPATHS\" (strcat pmcOldTrusted \";" + EscapeLisp(trustedDirectory) + "\"))",
                "(setvar \"FILEDIA\" 0)", "NETLOAD", pluginDll,
                "PMC_CAD_SCAN",
                "(setvar \"FILEDIA\" pmcOldFileDia)",
                "(setvar \"TRUSTEDPATHS\" pmcOldTrusted)",
                "(setq pmcRestored (open \"" + ToLispPath(restoredPath) + "\" \"w\"))",
                "(if pmcRestored (progn (write-line \"RESTORED\" pmcRestored) (close pmcRestored)))",
                "QUIT"
            };
        }

        private static bool TryRestoreAutoCadProfile(string executable, string stagedDwg, string stage, string backupPath, string restoredPath, string consoleLog, RunLogger logger)
        {
            try
            {
                var savedValues = File.ReadAllLines(backupPath, Encoding.Default);
                if (savedValues.Length < 2 || !int.TryParse(savedValues[1], out var originalFileDia))
                    throw new InvalidDataException("AutoCAD 配置备份不完整，缺少 FILEDIA 原值。");
                var originalTrustedPaths = savedValues[0];
                var recoveryScript = Path.Combine(stage, "restore-trusted.scr");
                File.WriteAllLines(recoveryScript, new[]
                {
                    "(setvar \"FILEDIA\" " + originalFileDia + ")",
                    "(setvar \"TRUSTEDPATHS\" \"" + EscapeLisp(originalTrustedPaths.Replace('\\', '/')) + "\")",
                    "(setq pmcRestored (open \"" + ToLispPath(restoredPath) + "\" \"w\"))",
                    "(if pmcRestored (progn (write-line \"RECOVERED\" pmcRestored) (close pmcRestored)))",
                    "QUIT"
                }, Encoding.ASCII);
                var recovery = RunProcess(executable, stagedDwg, recoveryScript, string.Empty, string.Empty);
                File.AppendAllText(consoleLog, Environment.NewLine + "--- TRUSTEDPATHS RECOVERY ---" + Environment.NewLine + recovery.Output, new UTF8Encoding(false));
                return !recovery.TimedOut && recovery.ExitCode == 0 && File.Exists(restoredPath);
            }
            catch (Exception exception)
            {
                logger.Error("AutoCAD TRUSTEDPATHS/FILEDIA 恢复检查失败：" + exception.Message);
                return false;
            }
        }

        private static ProcessResult RunProcess(string executable, string stagedDwg, string scriptPath, string source, string jsonPath)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = "/i " + Quote(stagedDwg) + " /s " + Quote(scriptPath) + " /l en-US /product ACAD",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Unicode,
                StandardErrorEncoding = Encoding.Unicode
            };
            if (!string.IsNullOrWhiteSpace(source)) startInfo.EnvironmentVariables["PIPEMODELCHECKER_CAD_SOURCE"] = source;
            if (!string.IsNullOrWhiteSpace(jsonPath)) startInfo.EnvironmentVariables["PIPEMODELCHECKER_CAD_OUTPUT"] = jsonPath;
            var output = new StringBuilder();
            using (var process = new Process { StartInfo = startInfo })
            {
                process.OutputDataReceived += (sender, args) => { if (args.Data != null) output.AppendLine(args.Data); };
                process.ErrorDataReceived += (sender, args) => { if (args.Data != null) output.AppendLine(args.Data); };
                if (!process.Start()) throw new InvalidOperationException("无法启动 AutoCAD Core Console。");
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                var exited = process.WaitForExit(ProcessTimeoutMilliseconds);
                if (!exited)
                {
                    try { process.Kill(); }
                    catch { }
                    process.WaitForExit();
                    return new ProcessResult { TimedOut = true, ExitCode = -1, Output = output.ToString() };
                }
                process.WaitForExit();
                return new ProcessResult { ExitCode = process.ExitCode, Output = output.ToString() };
            }
        }

        private static CadDrawingResult Fail(CadDrawingResult result, string code, string message, RunLogger logger, string hashBefore = null, string source = null)
        {
            result = result ?? new CadDrawingResult();
            result.Success = false;
            result.ErrorCode = code;
            result.ErrorMessage = message;
            result.FinishedAt = DateTime.Now;
            if (!string.IsNullOrWhiteSpace(hashBefore)) result.InputHashBefore = hashBefore;
            if (!string.IsNullOrWhiteSpace(source) && File.Exists(source))
            {
                result.InputHashAfter = HashUtility.ComputeSha256(source);
                result.SourceUnchanged = string.Equals(result.InputHashBefore, result.InputHashAfter, StringComparison.OrdinalIgnoreCase);
            }
            logger.Error((result.SourceFile ?? source ?? string.Empty) + " | " + code + " | " + message);
            return result;
        }

        private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";
        private static string ToLispPath(string value) => EscapeLisp(Path.GetFullPath(value).Replace('\\', '/'));
        private static string EscapeLisp(string value) => (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static string SafeFileName(string value)
        {
            foreach (var invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            return value;
        }

        private sealed class ProcessResult
        {
            public int ExitCode { get; set; }
            public bool TimedOut { get; set; }
            public string Output { get; set; }
        }
    }
}
