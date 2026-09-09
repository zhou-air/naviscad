using System;
using System.Collections.Generic;
using System.IO;

namespace PipeModelChecker.Navisworks
{
    internal sealed class CommandLineOptions
    {
        public CommandLineOptions()
        {
            Inputs = new List<string>();
            Dwgs = new List<string>();
            OutputDirectory = Path.Combine(Environment.CurrentDirectory, "output");
            LogDirectory = Path.Combine(Environment.CurrentDirectory, "logs");
        }

        public List<string> Inputs { get; }
        public List<string> Dwgs { get; }
        public string ModelFile { get; private set; }
        public string OutputDirectory { get; private set; }
        public string ConfigPath { get; private set; }
        public string PidConfigPath { get; private set; }
        public string MatchingConfigPath { get; private set; }
        public string NavisConfigPath { get; private set; }
        public string InstrumentConfigPath { get; private set; }
        public string InstrumentMatchingConfigPath { get; private set; }
        public string LogDirectory { get; private set; }
        public bool ShowHelp { get; private set; }

        public static CommandLineOptions Parse(string[] args)
        {
            var options = new CommandLineOptions();
            for (var index = 0; index < args.Length; index++)
            {
                var arg = args[index];
                if (arg == "--help" || arg == "-h") { options.ShowHelp = true; continue; }
                if (arg == "--input" || arg == "-i") { options.Inputs.Add(ReadValue(args, ref index, arg)); continue; }
                if (arg == "--dwg") { options.Dwgs.Add(ReadValue(args, ref index, arg)); continue; }
                if (arg == "--model")
                {
                    if (!string.IsNullOrWhiteSpace(options.ModelFile)) throw new ArgumentException("--model 只能指定一次。");
                    options.ModelFile = ReadValue(args, ref index, arg);
                    continue;
                }
                if (arg == "--output" || arg == "-o") { options.OutputDirectory = ReadValue(args, ref index, arg); continue; }
                if (arg == "--config" || arg == "-c") { options.ConfigPath = ReadValue(args, ref index, arg); continue; }
                if (arg == "--pid-config") { options.PidConfigPath = ReadValue(args, ref index, arg); continue; }
                if (arg == "--matching-config") { options.MatchingConfigPath = ReadValue(args, ref index, arg); continue; }
                if (arg == "--navis-config") { options.NavisConfigPath = ReadValue(args, ref index, arg); continue; }
                if (arg == "--instrument-config") { options.InstrumentConfigPath = ReadValue(args, ref index, arg); continue; }
                if (arg == "--instrument-matching-config") { options.InstrumentMatchingConfigPath = ReadValue(args, ref index, arg); continue; }
                if (arg == "--logs") { options.LogDirectory = ReadValue(args, ref index, arg); continue; }
                throw new ArgumentException("未知参数：" + arg);
            }
            return options;
        }

        private static string ReadValue(string[] args, ref int index, string option)
        {
            index++;
            if (index >= args.Length || string.IsNullOrWhiteSpace(args[index]))
                throw new ArgumentException(option + " 缺少值。");
            return args[index];
        }
    }
}
