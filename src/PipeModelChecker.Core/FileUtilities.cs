using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PipeModelChecker.Core
{
    public static class HashUtility
    {
        public static string ComputeSha256(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                var builder = new StringBuilder(hash.Length * 2);
                foreach (var value in hash)
                    builder.Append(value.ToString("X2"));
                return builder.ToString();
            }
        }
    }

    public static class OutputPathBuilder
    {
        public static string CreateAvailableReportPath(string outputDirectory, string inputFile)
        {
            Directory.CreateDirectory(outputDirectory);
            var stem = Path.GetFileNameWithoutExtension(inputFile);
            var preferred = Path.Combine(outputDirectory, stem + "_Navisworks_Pipes.xlsx");
            if (!File.Exists(preferred))
                return preferred;

            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var candidate = Path.Combine(outputDirectory, stem + "_Navisworks_Pipes_" + timestamp + ".xlsx");
            var suffix = 1;
            while (File.Exists(candidate))
            {
                candidate = Path.Combine(outputDirectory, stem + "_Navisworks_Pipes_" + timestamp + "_" + suffix + ".xlsx");
                suffix++;
            }
            return candidate;
        }

        public static string CreateAvailableComparisonPath(string outputDirectory, string modelFile)
        {
            Directory.CreateDirectory(outputDirectory);
            var stem = Path.GetFileNameWithoutExtension(modelFile);
            var preferred = Path.Combine(outputDirectory, stem + "_PID_Model_Check.xlsx");
            if (!File.Exists(preferred)) return preferred;
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var candidate = Path.Combine(outputDirectory, stem + "_PID_Model_Check_" + timestamp + ".xlsx");
            var suffix = 1;
            while (File.Exists(candidate))
            {
                candidate = Path.Combine(outputDirectory, stem + "_PID_Model_Check_" + timestamp + "_" + suffix + ".xlsx");
                suffix++;
            }
            return candidate;
        }
    }

    public static class SafeDirectory
    {
        public static void DeleteRunDirectory(string runDirectory, string requiredRoot)
        {
            if (string.IsNullOrWhiteSpace(runDirectory) || string.IsNullOrWhiteSpace(requiredRoot))
                throw new InvalidOperationException("临时目录校验失败：路径为空。");

            var target = Path.GetFullPath(runDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var root = Path.GetFullPath(requiredRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var prefix = root + Path.DirectorySeparatorChar;
            if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("拒绝删除不在 PipeModelChecker 临时根目录内的路径：" + target);
            if (Directory.Exists(target))
                Directory.Delete(target, true);
        }
    }
}
