using System;
using System.IO;
using System.Text;

namespace PipeModelChecker.Core
{
    public sealed class RunLogger : IDisposable
    {
        private readonly object _sync = new object();
        private readonly Encoding _encoding = new UTF8Encoding(false);

        public RunLogger(string logRoot, string runId)
        {
            LogDirectory = Path.Combine(Path.GetFullPath(logRoot), runId);
            Directory.CreateDirectory(LogDirectory);
            ExtractionLogPath = Path.Combine(LogDirectory, "extraction.log");
            ErrorLogPath = Path.Combine(LogDirectory, "errors.log");
            File.WriteAllText(ExtractionLogPath, string.Empty, _encoding);
            File.WriteAllText(ErrorLogPath, string.Empty, _encoding);
        }

        public string LogDirectory { get; }
        public string ExtractionLogPath { get; }
        public string ErrorLogPath { get; }

        public void Info(string message) => Write(ExtractionLogPath, "INFO", message);
        public void Warning(string message) => Write(ExtractionLogPath, "WARNING", message);
        public void Error(string message)
        {
            Write(ExtractionLogPath, "ERROR", message);
            Write(ErrorLogPath, "ERROR", message);
        }

        private void Write(string path, string level, string message)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            lock (_sync)
                File.AppendAllText(path, line, _encoding);
        }

        public void Dispose()
        {
        }
    }
}
