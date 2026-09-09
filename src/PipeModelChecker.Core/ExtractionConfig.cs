using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PipeModelChecker.Core
{
    public sealed class ExtractionConfig
    {
        public string[] AllowedExtensions { get; set; }
        public string[] ContainerNamePatterns { get; set; }
        public string BranchNamePattern { get; set; }
        public bool StripLeadingSlash { get; set; }
        public bool FailWhenNoValidContainer { get; set; }

        public static ExtractionConfig Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("配置文件路径不能为空。", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到提取配置文件。", path);

            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var config = serializer.Deserialize<ExtractionConfig>(File.ReadAllText(path, Encoding.UTF8));
            if (config == null)
                throw new InvalidDataException("配置文件内容为空或无法解析。 " + path);
            config.Validate();
            return config;
        }

        public void Validate()
        {
            if (AllowedExtensions == null || AllowedExtensions.Length == 0)
                throw new InvalidDataException("AllowedExtensions 至少需要一个扩展名。 首版应为 .nwc 和 .rvm。");
            if (ContainerNamePatterns == null || ContainerNamePatterns.Length == 0)
                throw new InvalidDataException("ContainerNamePatterns 至少需要一条规则。");
            if (string.IsNullOrWhiteSpace(BranchNamePattern))
                throw new InvalidDataException("BranchNamePattern 不能为空。");

            foreach (var pattern in ContainerNamePatterns)
                _ = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            _ = new Regex(BranchNamePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            AllowedExtensions = AllowedExtensions
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.StartsWith(".", StringComparison.Ordinal) ? x.ToLowerInvariant() : "." + x.ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        public bool IsAllowed(string filePath)
        {
            return AllowedExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase);
        }
    }
}
