using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PipeModelChecker.Core
{
    public sealed class InstrumentExtractionConfig
    {
        public CadInstrumentBlockRule[] CadBlockRules { get; set; }
        public CadInstrumentAuditRule[] AuditOnlyBlockRules { get; set; }
        public string CodePattern { get; set; }
        public string SerialPattern { get; set; }
        public string[] ModelContainerNamePatterns { get; set; }
        public string ModelContainerChildPattern { get; set; }
        public string ModelBranchParentPattern { get; set; }
        public string ModelBranchLeafPattern { get; set; }
        public bool NormalizeUnicodeDashes { get; set; }
        public bool RemoveAllWhitespace { get; set; }
        public bool StripLeadingSlash { get; set; }
        public bool FailWhenNoInstruments { get; set; }

        public static InstrumentExtractionConfig Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("找不到仪表提取配置。", path);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var config = serializer.Deserialize<InstrumentExtractionConfig>(File.ReadAllText(path, Encoding.UTF8));
            if (config == null) throw new InvalidDataException("仪表提取配置为空。 " + path);
            config.Validate();
            return config;
        }

        public void Validate()
        {
            if (CadBlockRules == null || CadBlockRules.Length == 0)
                throw new InvalidDataException("CadBlockRules 不能为空。");
            if (AuditOnlyBlockRules == null) AuditOnlyBlockRules = new CadInstrumentAuditRule[0];
            if (ModelContainerNamePatterns == null || ModelContainerNamePatterns.Length == 0)
                throw new InvalidDataException("ModelContainerNamePatterns 不能为空。");
            Compile(CodePattern, "CodePattern");
            Compile(SerialPattern, "SerialPattern");
            Compile(ModelContainerChildPattern, "ModelContainerChildPattern");
            Compile(ModelBranchParentPattern, "ModelBranchParentPattern");
            Compile(ModelBranchLeafPattern, "ModelBranchLeafPattern");
            foreach (var pattern in ModelContainerNamePatterns) Compile(pattern, "ModelContainerNamePatterns");
            foreach (var rule in CadBlockRules)
            {
                if (rule == null || string.IsNullOrWhiteSpace(rule.Id)) throw new InvalidDataException("每条 CAD 仪表块规则必须包含 Id。");
                if (rule.BlockNamePatterns == null || rule.BlockNamePatterns.Length == 0) throw new InvalidDataException(rule.Id + " 缺少 BlockNamePatterns。");
                if (string.IsNullOrWhiteSpace(rule.CodeAttributeTag) || string.IsNullOrWhiteSpace(rule.SerialAttributeTag))
                    throw new InvalidDataException(rule.Id + " 缺少代码或序号属性 Tag。");
                foreach (var pattern in rule.BlockNamePatterns) Compile(pattern, rule.Id + ".BlockNamePatterns");
            }
            foreach (var rule in AuditOnlyBlockRules)
            {
                if (rule == null || string.IsNullOrWhiteSpace(rule.Id)) throw new InvalidDataException("每条审计块规则必须包含 Id。");
                if (rule.BlockNamePatterns == null || rule.BlockNamePatterns.Length == 0) throw new InvalidDataException(rule.Id + " 缺少 BlockNamePatterns。");
                foreach (var pattern in rule.BlockNamePatterns) Compile(pattern, rule.Id + ".BlockNamePatterns");
                if (!string.IsNullOrWhiteSpace(rule.AttributeValuePattern)) Compile(rule.AttributeValuePattern, rule.Id + ".AttributeValuePattern");
            }
        }

        private static void Compile(string pattern, string name)
        {
            if (string.IsNullOrWhiteSpace(pattern)) throw new InvalidDataException(name + " 不能为空。");
            _ = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }

    public sealed class CadInstrumentBlockRule
    {
        public string Id { get; set; }
        public string[] BlockNamePatterns { get; set; }
        public string CodeAttributeTag { get; set; }
        public string SerialAttributeTag { get; set; }
        public string TopRightAttributeTag { get; set; }
        public string BottomRightAttributeTag { get; set; }
        public string MiddleAttributeTag { get; set; }
        public string MotorMarkerValue { get; set; }
    }

    public sealed class CadInstrumentAuditRule
    {
        public string Id { get; set; }
        public string[] BlockNamePatterns { get; set; }
        public string AttributeTag { get; set; }
        public string AttributeValuePattern { get; set; }
        public string Reason { get; set; }
    }

    public sealed class InstrumentMatchingConfig
    {
        public InstrumentCodeAlias[] Aliases { get; set; }
        public int MaxCandidatesPerInstrument { get; set; }

        public static InstrumentMatchingConfig Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("找不到仪表匹配配置。", path);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var config = serializer.Deserialize<InstrumentMatchingConfig>(File.ReadAllText(path, Encoding.UTF8));
            if (config == null) throw new InvalidDataException("仪表匹配配置为空。 " + path);
            if (config.Aliases == null) config.Aliases = new InstrumentCodeAlias[0];
            if (config.MaxCandidatesPerInstrument <= 0) config.MaxCandidatesPerInstrument = 20;
            foreach (var alias in config.Aliases)
            {
                if (alias == null || string.IsNullOrWhiteSpace(alias.CadCode) || alias.ModelCodes == null || alias.ModelCodes.Length == 0)
                    throw new InvalidDataException("每条仪表代码别名必须包含 CadCode 和 ModelCodes。");
                alias.CadCode = InstrumentTextNormalizer.NormalizeToken(alias.CadCode, true, true, false);
                alias.ModelCodes = alias.ModelCodes.Select(value => InstrumentTextNormalizer.NormalizeToken(value, true, true, false))
                    .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray();
            }
            return config;
        }

        public bool IsExplicitAlias(string cadCode, string modelCode)
        {
            return Aliases.Any(alias => string.Equals(alias.CadCode, cadCode, StringComparison.Ordinal) && alias.ModelCodes.Contains(modelCode, StringComparer.Ordinal));
        }
    }

    public sealed class InstrumentCodeAlias
    {
        public string CadCode { get; set; }
        public string[] ModelCodes { get; set; }
    }

    public static class InstrumentTextNormalizer
    {
        private static readonly char[] UnicodeDashes = { '\u2010', '\u2011', '\u2012', '\u2013', '\u2014', '\u2015', '\u2212', '\uFE58', '\uFE63', '\uFF0D' };

        public static string NormalizeToken(string value, bool normalizeDashes, bool removeWhitespace, bool stripLeadingSlash)
        {
            var normalized = (value ?? string.Empty).Normalize(NormalizationForm.FormKC).Trim();
            if (normalizeDashes)
                foreach (var dash in UnicodeDashes) normalized = normalized.Replace(dash, '-');
            if (removeWhitespace) normalized = Regex.Replace(normalized, @"\s+", string.Empty, RegexOptions.CultureInvariant);
            normalized = normalized.ToUpperInvariant();
            if (stripLeadingSlash && normalized.StartsWith("/", StringComparison.Ordinal)) normalized = normalized.Substring(1);
            return normalized;
        }

        public static string NormalizeAttributeTag(string value)
        {
            return (value ?? string.Empty).Normalize(NormalizationForm.FormKC).Trim().ToUpperInvariant();
        }
    }
}
