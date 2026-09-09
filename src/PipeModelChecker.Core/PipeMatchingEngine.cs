using System;
using System.Collections.Generic;
using System.Linq;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.Core
{
    public static class PipeMatchingEngine
    {
        public static ComparisonResult Compare(IList<CadDrawingResult> drawings, ExtractionResult modelResult, PidExtractionConfig pidConfig, MatchingRulesConfig matchingConfig)
        {
            var result = new ComparisonResult
            {
                StartedAt = DateTime.Now,
                ModelResult = modelResult ?? new ExtractionResult()
            };
            result.Drawings.AddRange(drawings ?? new List<CadDrawingResult>());
            var extracted = PidCandidateExtractor.Extract(result.Drawings, pidConfig);
            result.Occurrences.AddRange(extracted.Candidates);
            result.Unparsed.AddRange(extracted.Unparsed);

            var modelByName = result.ModelResult.Pipes
                .GroupBy(pipe => NormalizeModel(pipe.NormalizedPipeName, pidConfig), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
            var modelParsed = new List<Tuple<PipeRecord, ParsedPipeNumber>>();
            foreach (var pipe in result.ModelResult.Pipes)
            {
                var normalized = NormalizeModel(pipe.NormalizedPipeName, pidConfig);
                if (PidCandidateExtractor.TryParseNormalized(normalized, pidConfig, out var parsed))
                    modelParsed.Add(Tuple.Create(pipe, parsed));
            }
            var modelByIdentity = modelParsed
                .Where(pair => !string.IsNullOrWhiteSpace(IdentityKey(pair.Item2, matchingConfig.ReviewIdentityFields)))
                .GroupBy(pair => IdentityKey(pair.Item2, matchingConfig.ReviewIdentityFields), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

            foreach (var occurrence in result.Occurrences)
                ApplyMatch(occurrence, result.ModelResult.Success, modelByName, modelByIdentity, matchingConfig);

            foreach (var group in result.Occurrences.GroupBy(item => item.NormalizedText, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                var first = group.First();
                result.UniquePids.Add(new PidUniqueRecord
                {
                    NormalizedText = group.Key,
                    OriginalVariants = string.Join(" | ", group.Select(item => item.Source.OriginalText ?? string.Empty).Distinct(StringComparer.Ordinal)),
                    OccurrenceCount = group.Count(),
                    DrawingCount = group.Select(item => item.Source.DrawingName ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    DrawingFiles = string.Join(" | ", group.Select(item => item.Source.DrawingName ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase)),
                    Parsed = first.Parsed,
                    MatchType = first.MatchType,
                    Status = first.Status,
                    MatchedModelPipe = first.MatchedModelPipe,
                    CandidateModelPipes = first.CandidateModelPipes,
                    DifferenceFields = first.DifferenceFields,
                    Confidence = first.Confidence,
                    Reason = first.Reason
                });
            }

            var exactPidNames = new HashSet<string>(result.Occurrences.Where(item => item.MatchType == "EXACT").Select(item => item.NormalizedText), StringComparer.Ordinal);
            var pidByIdentity = result.UniquePids.Where(item => !string.IsNullOrWhiteSpace(IdentityKey(item.Parsed, matchingConfig.ReviewIdentityFields)))
                .GroupBy(item => IdentityKey(item.Parsed, matchingConfig.ReviewIdentityFields), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Select(item => item.NormalizedText).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
            foreach (var pipe in result.ModelResult.Pipes.OrderBy(item => item.NormalizedPipeName, StringComparer.Ordinal))
            {
                var normalized = NormalizeModel(pipe.NormalizedPipeName, pidConfig);
                if (exactPidNames.Contains(normalized)) continue;
                PidCandidateExtractor.TryParseNormalized(normalized, pidConfig, out var parsed);
                var modelIdentity = IdentityKey(parsed, matchingConfig.ReviewIdentityFields);
                var pidCandidates = !string.IsNullOrWhiteSpace(modelIdentity) && pidByIdentity.TryGetValue(modelIdentity, out var values)
                    ? string.Join(" | ", values)
                    : string.Empty;
                result.ModelOnly.Add(new ModelOnlyRecord
                {
                    ModelPipe = normalized,
                    CandidatePidPipes = pidCandidates,
                    Reason = string.IsNullOrWhiteSpace(pidCandidates) ? "模型管线没有精确 P&ID 对应项。" : "模型管线没有精确 P&ID 对应项，但存在同介质同流水号的 P&ID 候选。"
                });
            }

            AddWarnings(result);
            PopulateStatistics(result);
            result.Success = result.ModelResult.Success && result.ModelResult.SourceUnchanged &&
                             result.Drawings.Count > 0 && result.Drawings.All(item => item.Success && item.SourceUnchanged);
            result.FinishedAt = DateTime.Now;
            return result;
        }

        private static void ApplyMatch(PidCandidateOccurrence occurrence, bool modelSuccess,
            IDictionary<string, List<PipeRecord>> modelByName,
            IDictionary<string, List<Tuple<PipeRecord, ParsedPipeNumber>>> modelByIdentity,
            MatchingRulesConfig matchingConfig)
        {
            if (!modelSuccess)
            {
                occurrence.MatchType = "ERROR";
                occurrence.Status = "错误";
                occurrence.Reason = "模型读取失败，无法执行核对。";
                return;
            }

            if (modelByName.TryGetValue(occurrence.NormalizedText, out var exact))
            {
                occurrence.MatchType = "EXACT";
                occurrence.Status = "存在";
                occurrence.MatchedModelPipe = string.Join(" | ", exact.Select(item => item.NormalizedPipeName).Distinct(StringComparer.Ordinal));
                occurrence.CandidateModelPipes = occurrence.MatchedModelPipe;
                occurrence.DifferenceFields = string.Empty;
                occurrence.Confidence = 1.0;
                occurrence.Reason = "标准化编号完全一致。";
                return;
            }

            var occurrenceIdentity = IdentityKey(occurrence.Parsed, matchingConfig.ReviewIdentityFields);
            if (!string.IsNullOrWhiteSpace(occurrenceIdentity) && modelByIdentity.TryGetValue(occurrenceIdentity, out var candidates))
            {
                var limited = candidates.Take(matchingConfig.MaxCandidatesPerPipe).ToList();
                occurrence.MatchType = "FIELD_DIFFERENCE_REVIEW";
                occurrence.Status = "待确认";
                occurrence.CandidateModelPipes = string.Join(" | ", limited.Select(item => item.Item1.NormalizedPipeName).Distinct(StringComparer.Ordinal));
                occurrence.DifferenceFields = string.Join(",", limited.SelectMany(item => DifferenceFields(occurrence.Parsed, item.Item2, matchingConfig)).Distinct(StringComparer.Ordinal));
                occurrence.Reason = "介质和流水号一致，但关键字段不同；未自动认定为同一管线。";
                return;
            }

            occurrence.MatchType = "NOT_FOUND";
            occurrence.Status = "模型未找到";
            occurrence.Reason = "模型中没有完全一致项，也没有同介质同流水号候选。";
        }

        private static IEnumerable<string> DifferenceFields(ParsedPipeNumber left, ParsedPipeNumber right, MatchingRulesConfig config)
        {
            foreach (var name in config.DifferenceFields)
            {
                var leftValue = Field(left, name);
                var rightValue = Field(right, name);
                if (!string.Equals(leftValue, rightValue, StringComparison.Ordinal)) yield return name;
            }
        }

        private static string Field(ParsedPipeNumber value, string name)
        {
            if (value == null) return string.Empty;
            if (string.Equals(name, "Service", StringComparison.OrdinalIgnoreCase)) return value.Service ?? string.Empty;
            if (string.Equals(name, "Sequence", StringComparison.OrdinalIgnoreCase)) return value.Sequence ?? string.Empty;
            if (string.Equals(name, "Bore", StringComparison.OrdinalIgnoreCase)) return value.Bore ?? string.Empty;
            if (string.Equals(name, "Spec", StringComparison.OrdinalIgnoreCase)) return value.Spec ?? string.Empty;
            if (string.Equals(name, "Suffix", StringComparison.OrdinalIgnoreCase)) return value.Suffix ?? string.Empty;
            return string.Empty;
        }

        private static string IdentityKey(ParsedPipeNumber value, IEnumerable<string> fieldNames)
        {
            if (value == null || fieldNames == null) return string.Empty;
            var fields = fieldNames.Select(name => Field(value, name)).ToArray();
            return fields.Length == 0 || fields.Any(string.IsNullOrWhiteSpace) ? string.Empty : string.Join("|", fields);
        }

        private static string NormalizeModel(string value, PidExtractionConfig config)
        {
            return PidTextNormalizer.Normalize(value, value, config);
        }

        private static void AddWarnings(ComparisonResult result)
        {
            foreach (var drawing in result.Drawings.Where(item => !item.Success || !item.SourceUnchanged))
            {
                result.Warnings.Add(new ComparisonWarning
                {
                    Severity = "ERROR",
                    Code = string.IsNullOrWhiteSpace(drawing.ErrorCode) ? "CAD_EXTRACTION_ERROR" : drawing.ErrorCode,
                    SourceFile = drawing.SourceFile,
                    Reason = string.IsNullOrWhiteSpace(drawing.ErrorMessage) ? "CAD 提取失败或源哈希发生变化。" : drawing.ErrorMessage
                });
            }
            foreach (var item in result.Unparsed)
            {
                result.Warnings.Add(new ComparisonWarning
                {
                    Severity = "WARNING",
                    Code = "UNPARSED_CANDIDATE",
                    SourceFile = item.DrawingName,
                    Item = item.OriginalText,
                    Location = (item.LayoutName ?? string.Empty) + "/" + (item.Handle ?? string.Empty),
                    Reason = "文字形似多段工程编号，但未命中已配置的管线号规则。"
                });
            }
            foreach (var warning in result.ModelResult.Warnings)
            {
                result.Warnings.Add(new ComparisonWarning
                {
                    Severity = warning.Severity,
                    Code = warning.Code,
                    SourceFile = result.ModelResult.InputFile,
                    Item = warning.ModelItemName,
                    Location = warning.HierarchyPath,
                    Reason = warning.Reason
                });
            }
        }

        private static void PopulateStatistics(ComparisonResult result)
        {
            var stats = result.Statistics;
            stats.DrawingCount = result.Drawings.Count;
            stats.SuccessfulDrawingCount = result.Drawings.Count(item => item.Success);
            stats.FailedDrawingCount = result.Drawings.Count - stats.SuccessfulDrawingCount;
            stats.CadTextRecordCount = result.Drawings.Where(item => item.Success).Sum(item => item.TextRecords.Count);
            stats.CandidateOccurrenceCount = result.Occurrences.Count;
            stats.UniquePidCount = result.UniquePids.Count;
            stats.UnparsedCount = result.Unparsed.Count;
            stats.ExactOccurrenceCount = result.Occurrences.Count(item => item.MatchType == "EXACT");
            stats.ReviewOccurrenceCount = result.Occurrences.Count(item => item.MatchType == "FIELD_DIFFERENCE_REVIEW");
            stats.NotFoundOccurrenceCount = result.Occurrences.Count(item => item.MatchType == "NOT_FOUND");
            stats.ErrorOccurrenceCount = result.Occurrences.Count(item => item.MatchType == "ERROR");
            stats.ExactUniqueCount = result.UniquePids.Count(item => item.MatchType == "EXACT");
            stats.ReviewUniqueCount = result.UniquePids.Count(item => item.MatchType == "FIELD_DIFFERENCE_REVIEW");
            stats.NotFoundUniqueCount = result.UniquePids.Count(item => item.MatchType == "NOT_FOUND");
            stats.ErrorUniqueCount = result.UniquePids.Count(item => item.MatchType == "ERROR");
            stats.ModelPipeCount = result.ModelResult.Pipes.Count;
            stats.ModelOnlyCount = result.ModelOnly.Count;
            stats.WarningCount = result.Warnings.Count;
        }
    }
}
