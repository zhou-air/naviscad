using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace PipeModelChecker.Navisworks
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0) ConsoleBridge.AttachToParent();
            try
            {
                if (args.Length == 0)
                {
                    NavisworksRuntime.Configure();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new MainForm());
                    return 0;
                }

                var options = CommandLineOptions.Parse(args);
                if (options.ShowHelp)
                {
                    PrintUsage();
                    return 0;
                }

                var installDirectory = NavisworksRuntime.Configure();
                Console.WriteLine("Navisworks：" + installDirectory);
                if (options.Dwgs.Count > 0 || !string.IsNullOrWhiteSpace(options.ModelFile))
                    return RunComparison(options);
                return RunModelOnly(options);
            }
            catch (ArgumentException exception)
            {
                Console.Error.WriteLine("参数错误：" + exception.Message);
                PrintUsage();
                return 2;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("运行失败：" + exception);
                if (args.Length == 0)
                    MessageBox.Show(exception.Message, "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 3;
            }
        }

        private static int RunComparison(CommandLineOptions options)
        {
            if (options.Inputs.Count > 0) throw new ArgumentException("综合核对参数不能与旧的 --input 模式混用。");
            if (options.Dwgs.Count == 0) throw new ArgumentException("综合核对至少需要一个 --dwg。");
            if (string.IsNullOrWhiteSpace(options.ModelFile)) throw new ArgumentException("综合核对需要一份 --model NWC/RVM。");

            var pidConfig = ResolveOptionalConfig(options.PidConfigPath, "pid_extraction.json");
            var matchingConfig = ResolveOptionalConfig(options.MatchingConfigPath, "matching_rules.json");
            var navisOption = !string.IsNullOrWhiteSpace(options.NavisConfigPath) ? options.NavisConfigPath : options.ConfigPath;
            var navisConfig = ResolveOptionalConfig(navisOption, "navisworks_extraction.json");
            var instrumentConfig = ResolveOptionalConfig(options.InstrumentConfigPath, "instrument_extraction.json");
            var instrumentMatchingConfig = ResolveOptionalConfig(options.InstrumentMatchingConfigPath, "instrument_matching.json");
            var summary = ComparisonProcessor.Execute(
                options.Dwgs,
                options.ModelFile,
                Path.GetFullPath(options.OutputDirectory),
                pidConfig,
                matchingConfig,
                navisConfig,
                instrumentConfig,
                instrumentMatchingConfig,
                Path.GetFullPath(options.LogDirectory),
                Console.WriteLine);
            var pipeStats = summary.Result.Pipes.Statistics;
            var instrumentStats = summary.Result.Instruments.Statistics;
            Console.WriteLine($"管道：位置 {pipeStats.CandidateOccurrenceCount}，精确 {pipeStats.ExactOccurrenceCount}，待确认 {pipeStats.ReviewOccurrenceCount}，模型未找到 {pipeStats.NotFoundOccurrenceCount}。");
            Console.WriteLine($"仪表：位置 {instrumentStats.ValidOccurrenceCount}，精确 {instrumentStats.ExactOccurrenceCount}，待确认 {instrumentStats.ReviewOccurrenceCount}，模型未找到 {instrumentStats.NotFoundOccurrenceCount}。");
            Console.WriteLine("工作簿：" + summary.ReportPath);
            Console.WriteLine("日志：" + summary.LogDirectory);
            return summary.Success ? 0 : 1;
        }

        private static int RunModelOnly(CommandLineOptions options)
        {
            if (options.Inputs.Count == 0) throw new ArgumentException("仅导出模型管线时，至少需要一个 --input 参数。");
            if (!string.IsNullOrWhiteSpace(options.PidConfigPath) || !string.IsNullOrWhiteSpace(options.MatchingConfigPath) || !string.IsNullOrWhiteSpace(options.NavisConfigPath) || !string.IsNullOrWhiteSpace(options.InstrumentConfigPath) || !string.IsNullOrWhiteSpace(options.InstrumentMatchingConfigPath))
                throw new ArgumentException("--pid-config、--matching-config、--navis-config、--instrument-config、--instrument-matching-config 仅用于 --dwg/--model 综合核对模式。");
            var configPath = ResolveOptionalConfig(options.ConfigPath, "navisworks_extraction.json");
            var summary = BatchProcessor.Execute(options.Inputs, Path.GetFullPath(options.OutputDirectory), configPath, Path.GetFullPath(options.LogDirectory), Console.WriteLine);
            Console.WriteLine($"完成：成功 {summary.SucceededFiles}，失败 {summary.FailedFiles}，日志 {summary.LogDirectory}");
            return summary.FailedFiles == 0 ? 0 : 1;
        }

        internal static string ResolveDefaultConfigPath() => ResolveConfigPath("navisworks_extraction.json");
        internal static string ResolvePidConfigPath() => ResolveConfigPath("pid_extraction.json");
        internal static string ResolveMatchingConfigPath() => ResolveConfigPath("matching_rules.json");
        internal static string ResolveInstrumentConfigPath() => ResolveConfigPath("instrument_extraction.json");
        internal static string ResolveInstrumentMatchingConfigPath() => ResolveConfigPath("instrument_matching.json");

        private static string ResolveOptionalConfig(string supplied, string fileName)
        {
            return string.IsNullOrWhiteSpace(supplied) ? ResolveConfigPath(fileName) : Path.GetFullPath(supplied);
        }

        internal static string ResolveConfigPath(string fileName)
        {
            var besideExecutable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config", fileName);
            if (File.Exists(besideExecutable)) return besideExecutable;
            var current = Path.Combine(Environment.CurrentDirectory, "config", fileName);
            if (File.Exists(current)) return current;
            throw new FileNotFoundException("找不到默认配置 config/" + fileName + "。", besideExecutable);
        }

        private static void PrintUsage()
        {
            Console.WriteLine("综合核对：");
            Console.WriteLine("  PipeModelChecker.exe --dwg <a.dwg> [--dwg <b.dwg> ...] --model <model.nwc|model.rvm> --output <目录>");
            Console.WriteLine("  可选：--pid-config <json> --matching-config <json> --navis-config <json> --instrument-config <json> --instrument-matching-config <json> --logs <目录>");
            Console.WriteLine("仅导出模型管线（兼容 V1）：");
            Console.WriteLine("  PipeModelChecker.exe --input <model.nwc|model.rvm> [--input <更多文件>] [--output <目录>] [--config <json>] [--logs <目录>]");
            Console.WriteLine("无参数启动中文图形界面。NWD/NWF 仍明确禁用。");
        }
    }

    internal static class ConsoleBridge
    {
        private const uint AttachParentProcess = 0xFFFFFFFF;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(uint processId);

        public static void AttachToParent()
        {
            if (!AttachConsole(AttachParentProcess)) return;
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
        }
    }
}
