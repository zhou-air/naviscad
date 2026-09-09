using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PipeModelChecker.Core
{
    public static class InstrumentClassificationEngine
    {
        public static InstrumentExtractionResult Classify(string originalFile, IList<ModelNodeSnapshot> allNodes, int totalModelItems, InstrumentExtractionConfig config)
        {
            var result = new InstrumentExtractionResult
            {
                Success = true,
                InputFile = originalFile,
                InputExtension = System.IO.Path.GetExtension(originalFile).ToLowerInvariant(),
                StartedAt = DateTime.Now
            };
            result.Statistics.TotalModelItems = totalModelItems;
            var nodes = allNodes ?? new List<ModelNodeSnapshot>();
            var containerPatterns = config.ModelContainerNamePatterns.Select(Compile).ToArray();
            var containerChildPattern = Compile(config.ModelContainerChildPattern);
            var branchParentPattern = Compile(config.ModelBranchParentPattern);
            var branchLeafPattern = Compile(config.ModelBranchLeafPattern);

            foreach (var container in nodes.Where(node => containerPatterns.Any(pattern => pattern.IsMatch(NormalizeNodeName(node.Name, config)))))
            {
                result.Statistics.CandidateContainerCount++;
                foreach (var child in container.Children)
                {
                    var match = containerChildPattern.Match(NormalizeNodeName(child.Name, config));
                    if (!match.Success)
                    {
                        result.Warnings.Add(Warning("WARNING", "UNPARSED_INSTRUMENT_CONTAINER_CHILD", child, "仪表容器直属子项未命中 CODE-SERIAL 尾部规则，未自动猜测。"));
                        continue;
                    }
                    Add(result, originalFile, child, container.Name, "INSTRUMENT_CONTAINER", match, config);
                }
            }

            foreach (var node in nodes)
            {
                if (node.Children.Count != 0) continue;
                if (!branchParentPattern.IsMatch(NormalizeNodeName(node.ParentName, config))) continue;
                var match = branchLeafPattern.Match(NormalizeNodeName(node.Name, config));
                if (!match.Success) continue;
                Add(result, originalFile, node, string.Empty, "BRANCH_LEAF", match, config);
            }

            result.Instruments.Sort((left, right) =>
            {
                var byTag = string.Compare(left.CanonicalTag, right.CanonicalTag, StringComparison.Ordinal);
                return byTag != 0 ? byTag : string.Compare(left.HierarchyPath, right.HierarchyPath, StringComparison.Ordinal);
            });
            result.Statistics.InstrumentOccurrenceCount = result.Instruments.Count;
            result.Statistics.UniqueInstrumentCount = result.Instruments.Select(item => item.CanonicalTag).Distinct(StringComparer.Ordinal).Count();
            result.Statistics.DuplicateInstrumentCount = result.Instruments.GroupBy(item => item.CanonicalTag, StringComparer.Ordinal).Count(group => group.Count() > 1);
            if (result.Instruments.Count == 0)
            {
                result.Warnings.Add(new InstrumentExtractionWarning { Severity = config.FailWhenNoInstruments ? "ERROR" : "WARNING", Code = "NO_INSTRUMENTS_FOUND", Reason = "模型中没有找到同时满足结构与名称规则的仪表。" });
                if (config.FailWhenNoInstruments) result.Success = false;
            }
            result.Statistics.WarningCount = result.Warnings.Count;
            result.FinishedAt = DateTime.Now;
            return result;
        }

        private static void Add(InstrumentExtractionResult result, string modelFile, ModelNodeSnapshot node, string container, string evidence, Match match, InstrumentExtractionConfig config)
        {
            var code = InstrumentTextNormalizer.NormalizeToken(match.Groups["code"].Value, config.NormalizeUnicodeDashes, config.RemoveAllWhitespace, false);
            var serial = InstrumentTextNormalizer.NormalizeToken(match.Groups["serial"].Value, config.NormalizeUnicodeDashes, config.RemoveAllWhitespace, false);
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(serial)) return;
            var canonical = code + "-" + serial;
            result.Instruments.Add(new ModelInstrumentOccurrence
            {
                ModelFile = modelFile,
                ModelItemName = node.Name,
                CanonicalTag = canonical,
                Code = code,
                Serial = serial,
                Parent = node.ParentName,
                HierarchyPath = node.HierarchyPath,
                SourceFile = node.SourceFile,
                Container = container,
                EvidenceRule = evidence
            });
        }

        private static string NormalizeNodeName(string value, InstrumentExtractionConfig config)
        {
            return InstrumentTextNormalizer.NormalizeToken(value, config.NormalizeUnicodeDashes, config.RemoveAllWhitespace, false);
        }

        private static Regex Compile(string pattern)
        {
            return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static InstrumentExtractionWarning Warning(string severity, string code, ModelNodeSnapshot node, string reason)
        {
            return new InstrumentExtractionWarning { Severity = severity, Code = code, ModelItemName = node?.Name, HierarchyPath = node?.HierarchyPath, Reason = reason };
        }
    }
}
