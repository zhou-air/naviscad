using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PipeModelChecker.Core
{
    public sealed class PidExtractionConfig
    {
        public string[] AllowedEntityTypes { get; set; }
        public bool StripLeadingSlash { get; set; }
        public bool RemoveAllWhitespace { get; set; }
        public bool NormalizeUnicodeDashes { get; set; }
        public int NearMissMinHyphenCount { get; set; }
        public int NearMissMaxLength { get; set; }
        public string NearMissCharacterPattern { get; set; }
        public PidPatternConfig[] Patterns { get; set; }

        public static PidExtractionConfig Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("找不到 P&ID 提取配置。", path);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var config = serializer.Deserialize<PidExtractionConfig>(File.ReadAllText(path, Encoding.UTF8));
            if (config == null) throw new InvalidDataException("P&ID 提取配置为空。 " + path);
            config.Validate();
            return config;
        }

        public void Validate()
        {
            if (AllowedEntityTypes == null || AllowedEntityTypes.Length == 0)
                throw new InvalidDataException("AllowedEntityTypes 不能为空。");
            if (Patterns == null || Patterns.Length == 0)
                throw new InvalidDataException("Patterns 不能为空。");
            if (NearMissMaxLength <= 0) NearMissMaxLength = 64;
            if (NearMissMinHyphenCount <= 0) NearMissMinHyphenCount = 2;
            if (string.IsNullOrWhiteSpace(NearMissCharacterPattern))
                throw new InvalidDataException("NearMissCharacterPattern 不能为空。");
            _ = new Regex(NearMissCharacterPattern, RegexOptions.CultureInvariant);
            foreach (var pattern in Patterns)
            {
                if (string.IsNullOrWhiteSpace(pattern.Id) || string.IsNullOrWhiteSpace(pattern.Regex))
                    throw new InvalidDataException("每条 P&ID 规则都必须包含 Id 和 Regex。");
                _ = new Regex(pattern.Regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            AllowedEntityTypes = AllowedEntityTypes.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.ToUpperInvariant()).Distinct().ToArray();
        }
    }

    public sealed class PidPatternConfig
    {
        public string Id { get; set; }
        public string Regex { get; set; }
    }

    public sealed class MatchingRulesConfig
    {
        public string[] ReviewIdentityFields { get; set; }
        public string[] DifferenceFields { get; set; }
        public int MaxCandidatesPerPipe { get; set; }

        public static MatchingRulesConfig Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("找不到匹配配置。", path);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var config = serializer.Deserialize<MatchingRulesConfig>(File.ReadAllText(path, Encoding.UTF8));
            if (config == null) throw new InvalidDataException("匹配配置为空。 " + path);
            if (config.ReviewIdentityFields == null || config.ReviewIdentityFields.Length == 0)
                throw new InvalidDataException("ReviewIdentityFields 不能为空。");
            if (config.DifferenceFields == null || config.DifferenceFields.Length == 0)
                throw new InvalidDataException("DifferenceFields 不能为空。");
            if (config.MaxCandidatesPerPipe <= 0) config.MaxCandidatesPerPipe = 20;
            return config;
        }
    }
}
