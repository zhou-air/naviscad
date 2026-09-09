using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PipeModelChecker.Core
{
    public static class PipeClassificationEngine
    {
        public static ExtractionResult Classify(string originalFile, IList<ModelNodeSnapshot> allNodes, int totalModelItems, ExtractionConfig config)
        {
            if (allNodes == null) throw new ArgumentNullException(nameof(allNodes));
            if (config == null) throw new ArgumentNullException(nameof(config));

            var result = new ExtractionResult
            {
                InputFile = originalFile,
                InputExtension = Path.GetExtension(originalFile ?? string.Empty).ToLowerInvariant()
            };
            result.Statistics.TotalModelItems = totalModelItems;

            var containerPatterns = config.ContainerNamePatterns
                .Select(pattern => new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                .ToArray();
            var branchRegex = new Regex(config.BranchNamePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var candidates = allNodes
                .Where(node => containerPatterns.Any(pattern => pattern.IsMatch(node.Name ?? string.Empty)))
                .ToList();
            result.Statistics.CandidateContainerCount = candidates.Count;

            foreach (var candidate in candidates)
            {
                var validatedChildren = new List<Tuple<ModelNodeSnapshot, List<Tuple<ModelNodeSnapshot, Match>>>>();
                foreach (var child in candidate.Children)
                {
                    var childName = child.Name ?? string.Empty;
                    var strictBranchRegex = new Regex("^" + Regex.Escape(childName) + "/B(?<branch>[0-9]+[A-Z]?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    var branches = new List<Tuple<ModelNodeSnapshot, Match>>();
                    foreach (var branch in child.Children)
                    {
                        var match = branchRegex.Match(branch.Name ?? string.Empty);
                        if (!match.Success) continue;

                        branches.Add(Tuple.Create(branch, match));
                        if (!strictBranchRegex.IsMatch(branch.Name ?? string.Empty))
                        {
                            result.Warnings.Add(Warning(
                                "WARNING",
                                "BRANCH_PREFIX_DIFFERS_FROM_PIPE",
                                branch,
                                "BRANCH 是该 PIPE 的直属子项且具有 /B 后缀，但名称前缀与父 PIPE 不完全相同；按模型层级归属并保留警告。"));
                        }
                    }

                    if (branches.Count > 0)
                    {
                        validatedChildren.Add(Tuple.Create(child, branches));
                    }
                    else
                    {
                        result.Warnings.Add(Warning(
                            "WARNING",
                            "UNCLASSIFIED_CONTAINER_CHILD",
                            child,
                            "容器直属子项没有 BRANCH 证据，未认定为 PIPE。"));
                    }
                }

                if (validatedChildren.Count == 0)
                {
                    result.Warnings.Add(Warning(
                        "WARNING",
                        "CONTAINER_WITHOUT_BRANCH_EVIDENCE",
                        candidate,
                        "名称符合容器规则，但没有任何直属子项通过 BRANCH 证据校验。"));
                    continue;
                }

                result.Statistics.ValidContainerCount++;
                foreach (var validated in validatedChildren)
                {
                    var pipeNode = validated.Item1;
                    var originalName = pipeNode.Name ?? string.Empty;
                    var normalizedName = PipeNormalizer.Normalize(originalName, config.StripLeadingSlash);
                    var sourceFile = FirstNonBlank(pipeNode.SourceFile, candidate.SourceFile);
                    if (string.IsNullOrWhiteSpace(sourceFile))
                    {
                        result.Warnings.Add(Warning(
                            "WARNING",
                            "MISSING_SOURCE_FILE",
                            pipeNode,
                            "未读取到内部属性 LcOaNodeSourceFile。"));
                    }

                    result.Pipes.Add(new PipeRecord
                    {
                        ModelFile = originalFile,
                        ModelItemName = originalName,
                        NormalizedPipeName = normalizedName,
                        ObjectType = "PIPE",
                        Parent = pipeNode.ParentName ?? string.Empty,
                        HierarchyPath = pipeNode.HierarchyPath ?? string.Empty,
                        SourceFile = sourceFile,
                        Container = candidate.Name ?? string.Empty,
                        BranchCount = validated.Item2.Count,
                        ExtractionRule = "CONTAINER_AND_BRANCH"
                    });

                    foreach (var branchPair in validated.Item2)
                    {
                        var branchNode = branchPair.Item1;
                        result.Branches.Add(new BranchRecord
                        {
                            ModelFile = originalFile,
                            PipeOriginal = originalName,
                            PipeNormalized = normalizedName,
                            BranchOriginal = branchNode.Name ?? string.Empty,
                            BranchCode = branchPair.Item2.Groups["branch"].Success ? branchPair.Item2.Groups["branch"].Value.ToUpperInvariant() : string.Empty,
                            HierarchyPath = branchNode.HierarchyPath ?? string.Empty,
                            SourceFile = FirstNonBlank(branchNode.SourceFile, sourceFile)
                        });
                    }
                }
            }

            foreach (var duplicate in result.Pipes.GroupBy(pipe => pipe.NormalizedPipeName, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
            {
                result.Warnings.Add(new ExtractionWarning
                {
                    Severity = "WARNING",
                    Code = "DUPLICATE_PIPE_NAME",
                    ModelItemName = duplicate.Key,
                    HierarchyPath = string.Join(" | ", duplicate.Select(pipe => pipe.HierarchyPath)),
                    Reason = "同一标准化管线名对应多个模型节点，未静默去重。"
                });
            }

            result.Statistics.PipeCount = result.Pipes.Count;
            result.Statistics.UniquePipeNameCount = result.Pipes.Select(pipe => pipe.NormalizedPipeName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            result.Statistics.BranchCount = result.Branches.Count;
            result.Statistics.DuplicateNameCount = result.Pipes.Count - result.Statistics.UniquePipeNameCount;

            if (result.Statistics.ValidContainerCount == 0 || result.Pipes.Count == 0)
            {
                result.Warnings.Add(new ExtractionWarning
                {
                    Severity = "ERROR",
                    Code = "NO_VALID_PIPE_CONTAINER",
                    Reason = "没有找到同时满足容器规则和 BRANCH 证据的 PIPE 容器。"
                });
                result.Success = !config.FailWhenNoValidContainer;
            }
            else
            {
                result.Success = true;
            }

            result.Statistics.WarningCount = result.Warnings.Count;
            return result;
        }

        private static ExtractionWarning Warning(string severity, string code, ModelNodeSnapshot node, string reason)
        {
            return new ExtractionWarning
            {
                Severity = severity,
                Code = code,
                ModelItemName = node?.Name ?? string.Empty,
                HierarchyPath = node?.HierarchyPath ?? string.Empty,
                Reason = reason
            };
        }

        private static string FirstNonBlank(string first, string second)
        {
            return !string.IsNullOrWhiteSpace(first) ? first : second ?? string.Empty;
        }
    }
}
