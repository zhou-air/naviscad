using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.Core
{
    public static class InstrumentMatchingEngine
    {
        public static InstrumentComparisonResult Compare(IList<CadDrawingResult> drawings, InstrumentExtractionResult modelResult, InstrumentExtractionConfig extractionConfig, InstrumentMatchingConfig matchingConfig)
        {
            var result = new InstrumentComparisonResult
            {
                StartedAt = DateTime.Now,
                ModelResult = modelResult ?? new InstrumentExtractionResult()
            };
            result.Drawings.AddRange(drawings ?? new List<CadDrawingResult>());
            var extracted = ExtractCad(result.Drawings, extractionConfig);
            result.Occurrences.AddRange(extracted.Occurrences);
            result.Unparsed.AddRange(extracted.Unparsed);

            var modelByTag = result.ModelResult.Instruments
                .GroupBy(item => item.CanonicalTag, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
            var modelBySerial = result.ModelResult.Instruments
                .GroupBy(item => item.Serial, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

            foreach (var occurrence in result.Occurrences)
                ApplyMatch(occurrence, result.ModelResult.Success, modelByTag, modelBySerial, matchingConfig);

            foreach (var group in result.Occurrences.GroupBy(item => item.Parsed.CanonicalTag, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                var first = group.First();
                result.UniqueInstruments.Add(new InstrumentUniqueRecord
                {
                    CanonicalTag = group.Key,
                    OriginalVariants = string.Join(" | ", group.Select(item => (item.RawCode ?? string.Empty) + "-" + (item.RawSerial ?? string.Empty)).Distinct(StringComparer.Ordinal)),
                    OccurrenceCount = group.Count(),
                    DrawingCount = group.Select(item => item.Source.DrawingName ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    DrawingFiles = string.Join(" | ", group.Select(item => item.Source.DrawingName ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase)),
                    Parsed = first.Parsed,
                    ModelOccurrenceCount = modelByTag.TryGetValue(group.Key, out var modelRows) ? modelRows.Count : 0,
                    Match = CopyMatch(first.Match)
                });
            }

            var exactCadTags = new HashSet<string>(result.Occurrences.Where(item => item.Match.MatchType == "EXACT").Select(item => item.Parsed.CanonicalTag), StringComparer.Ordinal);
            var cadBySerial = result.UniqueInstruments.GroupBy(item => item.Parsed.Serial, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
            foreach (var modelGroup in result.ModelResult.Instruments.GroupBy(item => item.CanonicalTag, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                if (exactCadTags.Contains(modelGroup.Key)) continue;
                var model = modelGroup.First();
                var candidates = cadBySerial.TryGetValue(model.Serial, out var cadRows)
                    ? cadRows.Where(item => matchingConfig.IsExplicitAlias(item.Parsed.Code, model.Code)).Select(item => item.CanonicalTag).Distinct(StringComparer.Ordinal).ToArray()
                    : new string[0];
                result.ModelOnly.Add(new InstrumentModelOnlyRecord
                {
                    ModelInstrument = modelGroup.Key,
                    ModelOccurrenceCount = modelGroup.Count(),
                    CandidateCadInstruments = string.Join(" | ", candidates),
                    Reason = candidates.Length == 0 ? "模型仪表没有精确 P&ID 对应项。" : "模型仪表没有精确 P&ID 对应项，但存在显式代码别名候选。"
                });
            }

            AddWarnings(result);
            PopulateStatistics(result, extracted.InstrumentCandidateBlockCount);
            result.Success = result.ModelResult.Success && result.ModelResult.SourceUnchanged &&
                             result.Drawings.Count > 0 && result.Drawings.All(item => item.Success && item.SourceUnchanged);
            result.FinishedAt = DateTime.Now;
            return result;
        }

        private static InstrumentCadExtractionOutput ExtractCad(IEnumerable<CadDrawingResult> drawings, InstrumentExtractionConfig config)
        {
            var output = new InstrumentCadExtractionOutput();
            var codePattern = Compile(config.CodePattern);
            var serialPattern = Compile(config.SerialPattern);
            foreach (var drawing in drawings.Where(item => item.Success))
            foreach (var block in drawing.BlockRecords ?? new List<CadBlockRecord>())
            {
                var blockName = string.IsNullOrWhiteSpace(block.EffectiveBlockName) ? block.BlockName : block.EffectiveBlockName;
                var auditRule = config.AuditOnlyBlockRules.FirstOrDefault(rule => MatchesName(blockName, rule.BlockNamePatterns));
                if (auditRule != null)
                {
                    var matchingAttributes = Attributes(block, auditRule.AttributeTag);
                    var auditMatches = matchingAttributes.Count == 1 &&
                                       (string.IsNullOrWhiteSpace(auditRule.AttributeValuePattern) || Compile(auditRule.AttributeValuePattern).IsMatch(NormalizeValue(matchingAttributes[0], config)));
                    output.Unparsed.Add(new InstrumentUnparsedRecord
                    {
                        Source = block,
                        RuleId = auditRule.Id,
                        ReasonCode = auditMatches ? auditRule.Id : "AUDIT_BLOCK_ATTRIBUTE_MISMATCH",
                        Reason = auditMatches ? (auditRule.Reason ?? "该块没有可用于模型核对的确定性位号字段，仅作审计。") : "块名命中审计规则，但属性数量或值不符合配置；未自动猜测。"
                    });
                    continue;
                }

                var rule = config.CadBlockRules.FirstOrDefault(item => MatchesName(blockName, item.BlockNamePatterns));
                if (rule == null) continue;
                output.InstrumentCandidateBlockCount++;
                var codeAttributes = Attributes(block, rule.CodeAttributeTag);
                var serialAttributes = Attributes(block, rule.SerialAttributeTag);
                var rawCode = codeAttributes.Count == 1 ? Value(codeAttributes[0]) : string.Empty;
                var rawSerial = serialAttributes.Count == 1 ? Value(serialAttributes[0]) : string.Empty;
                var topRight = OptionalValue(block, rule.TopRightAttributeTag);
                var bottomRight = OptionalValue(block, rule.BottomRightAttributeTag);
                var middle = OptionalValue(block, rule.MiddleAttributeTag);
                var normalizedCode = InstrumentTextNormalizer.NormalizeToken(rawCode, config.NormalizeUnicodeDashes, config.RemoveAllWhitespace, false);
                var normalizedSerial = InstrumentTextNormalizer.NormalizeToken(rawSerial, config.NormalizeUnicodeDashes, config.RemoveAllWhitespace, false);
                var normalizedMiddle = InstrumentTextNormalizer.NormalizeToken(middle, config.NormalizeUnicodeDashes, config.RemoveAllWhitespace, false);

                if (codeAttributes.Count > 1 || serialAttributes.Count > 1)
                {
                    AddUnparsed(output, block, rule.Id, rawCode, rawSerial, topRight, bottomRight, middle, "DUPLICATE_REQUIRED_ATTRIBUTE", "代码或序号属性在同一块内出现多次；未按顺序猜测。 ");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(normalizedCode) && string.IsNullOrWhiteSpace(normalizedSerial) &&
                    string.Equals(normalizedMiddle, InstrumentTextNormalizer.NormalizeToken(rule.MotorMarkerValue, true, true, false), StringComparison.Ordinal))
                {
                    AddUnparsed(output, block, rule.Id, rawCode, rawSerial, topRight, bottomRight, middle, "MOTOR_SYMBOL", "块为电机符号，没有仪表位号，不参与核对。");
                    continue;
                }
                if (codeAttributes.Count == 0 || serialAttributes.Count == 0 || string.IsNullOrWhiteSpace(normalizedCode) || string.IsNullOrWhiteSpace(normalizedSerial))
                {
                    AddUnparsed(output, block, rule.Id, rawCode, rawSerial, topRight, bottomRight, middle, "MISSING_REQUIRED_ATTRIBUTE", "仪表代码或数字序号缺失。");
                    continue;
                }
                if (!codePattern.IsMatch(normalizedCode) || !serialPattern.IsMatch(normalizedSerial))
                {
                    AddUnparsed(output, block, rule.Id, rawCode, rawSerial, topRight, bottomRight, middle, "INVALID_TAG_FIELDS", "仪表代码或数字序号不符合配置格式；未交换字段或自动纠正。");
                    continue;
                }

                output.Occurrences.Add(new CadInstrumentOccurrence
                {
                    Source = block,
                    OccurrenceId = BlockId(block),
                    RuleId = rule.Id,
                    RawCode = rawCode,
                    RawSerial = rawSerial,
                    TopRight = topRight,
                    BottomRight = bottomRight,
                    Middle = middle,
                    Parsed = new ParsedInstrumentTag { Code = normalizedCode, Serial = normalizedSerial, CanonicalTag = normalizedCode + "-" + normalizedSerial },
                    Match = new InstrumentMatchResult()
                });
            }
            output.Occurrences = output.Occurrences.OrderBy(item => item.Source.DrawingName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Source.LayoutName, StringComparer.OrdinalIgnoreCase).ThenByDescending(item => item.Source.Y).ThenBy(item => item.Source.X).ThenBy(item => item.Source.Handle, StringComparer.Ordinal).ToList();
            output.Unparsed = output.Unparsed.OrderBy(item => item.Source.DrawingName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Source.LayoutName, StringComparer.OrdinalIgnoreCase).ThenByDescending(item => item.Source.Y).ThenBy(item => item.Source.X).ThenBy(item => item.Source.Handle, StringComparer.Ordinal).ToList();
            return output;
        }

        private static void ApplyMatch(CadInstrumentOccurrence occurrence, bool modelSuccess,
            IDictionary<string, List<ModelInstrumentOccurrence>> modelByTag,
            IDictionary<string, List<ModelInstrumentOccurrence>> modelBySerial,
            InstrumentMatchingConfig config)
        {
            var match = occurrence.Match;
            if (!modelSuccess)
            {
                match.MatchType = "ERROR";
                match.Status = "错误";
                match.Reason = "模型读取失败，无法执行仪表核对。";
                return;
            }
            if (modelByTag.TryGetValue(occurrence.Parsed.CanonicalTag, out var exact))
            {
                match.MatchType = "EXACT";
                match.Status = "存在";
                match.MatchedModelInstrument = occurrence.Parsed.CanonicalTag;
                match.CandidateModelInstruments = string.Join(" | ", exact.Select(item => item.CanonicalTag).Distinct(StringComparer.Ordinal));
                match.DifferenceFields = string.Empty;
                match.Confidence = 1.0;
                match.Reason = "标准化仪表代码和序号完全一致。";
                return;
            }
            var aliases = modelBySerial.TryGetValue(occurrence.Parsed.Serial, out var sameSerial)
                ? sameSerial.Where(item => config.IsExplicitAlias(occurrence.Parsed.Code, item.Code)).GroupBy(item => item.CanonicalTag, StringComparer.Ordinal).Select(group => group.First()).Take(config.MaxCandidatesPerInstrument).ToList()
                : new List<ModelInstrumentOccurrence>();
            if (aliases.Count > 0)
            {
                match.MatchType = "CODE_ALIAS_REVIEW";
                match.Status = "待确认";
                match.CandidateModelInstruments = string.Join(" | ", aliases.Select(item => item.CanonicalTag));
                match.DifferenceFields = "Code";
                match.Reason = "数字序号相同，且代码组合明确列在仪表别名配置中；未自动认定为同一仪表。";
                return;
            }
            match.MatchType = "NOT_FOUND";
            match.Status = "模型未找到";
            match.Reason = "模型中没有完全一致项，也没有显式代码别名候选。";
        }

        private static void AddWarnings(InstrumentComparisonResult result)
        {
            foreach (var drawing in result.Drawings.Where(item => !item.Success || !item.SourceUnchanged))
                result.Warnings.Add(new InstrumentComparisonWarning { Severity = "ERROR", Code = string.IsNullOrWhiteSpace(drawing.ErrorCode) ? "CAD_EXTRACTION_ERROR" : drawing.ErrorCode, SourceFile = drawing.SourceFile, Reason = string.IsNullOrWhiteSpace(drawing.ErrorMessage) ? "CAD 提取失败或源哈希发生变化。" : drawing.ErrorMessage });
            foreach (var item in result.Unparsed)
                result.Warnings.Add(new InstrumentComparisonWarning { Severity = "WARNING", Code = item.ReasonCode, SourceFile = item.Source.DrawingName, Item = item.Source.EffectiveBlockName, Location = (item.Source.LayoutName ?? string.Empty) + "/" + (item.Source.Handle ?? string.Empty), Reason = item.Reason });
            foreach (var group in result.Occurrences.GroupBy(item => item.Parsed.CanonicalTag, StringComparer.Ordinal).Where(group => group.Count() > 1))
                result.Warnings.Add(new InstrumentComparisonWarning { Severity = "WARNING", Code = "DUPLICATE_CAD_INSTRUMENT", Item = group.Key, Reason = "同一标准化仪表位号在 CAD 中出现 " + group.Count() + " 次；全部位置均已保留。" });
            foreach (var warning in result.ModelResult.Warnings)
                result.Warnings.Add(new InstrumentComparisonWarning { Severity = warning.Severity, Code = warning.Code, SourceFile = result.ModelResult.InputFile, Item = warning.ModelItemName, Location = warning.HierarchyPath, Reason = warning.Reason });
        }

        private static void PopulateStatistics(InstrumentComparisonResult result, int candidateBlockCount)
        {
            var stats = result.Statistics;
            stats.DrawingCount = result.Drawings.Count;
            stats.SuccessfulDrawingCount = result.Drawings.Count(item => item.Success);
            stats.FailedDrawingCount = result.Drawings.Count - stats.SuccessfulDrawingCount;
            stats.CadBlockCount = result.Drawings.Where(item => item.Success).Sum(item => (item.BlockRecords ?? new List<CadBlockRecord>()).Count);
            stats.InstrumentCandidateBlockCount = candidateBlockCount;
            stats.ValidOccurrenceCount = result.Occurrences.Count;
            stats.UniqueCadTagCount = result.UniqueInstruments.Count;
            stats.DuplicateCadTagCount = result.UniqueInstruments.Count(item => item.OccurrenceCount > 1);
            stats.UnparsedCount = result.Unparsed.Count;
            stats.MotorSymbolCount = result.Unparsed.Count(item => item.ReasonCode == "MOTOR_SYMBOL");
            stats.UntaggedValveCount = result.Unparsed.Count(item => item.ReasonCode == "UNTAGGED_INSTRUMENT_VALVE");
            stats.InvalidBlockCount = result.Unparsed.Count - stats.MotorSymbolCount - stats.UntaggedValveCount;
            stats.ExactOccurrenceCount = result.Occurrences.Count(item => item.Match.MatchType == "EXACT");
            stats.ReviewOccurrenceCount = result.Occurrences.Count(item => item.Match.MatchType == "CODE_ALIAS_REVIEW");
            stats.NotFoundOccurrenceCount = result.Occurrences.Count(item => item.Match.MatchType == "NOT_FOUND");
            stats.ErrorOccurrenceCount = result.Occurrences.Count(item => item.Match.MatchType == "ERROR");
            stats.ExactUniqueCount = result.UniqueInstruments.Count(item => item.Match.MatchType == "EXACT");
            stats.ReviewUniqueCount = result.UniqueInstruments.Count(item => item.Match.MatchType == "CODE_ALIAS_REVIEW");
            stats.NotFoundUniqueCount = result.UniqueInstruments.Count(item => item.Match.MatchType == "NOT_FOUND");
            stats.ErrorUniqueCount = result.UniqueInstruments.Count(item => item.Match.MatchType == "ERROR");
            stats.ModelOccurrenceCount = result.ModelResult.Instruments.Count;
            stats.UniqueModelTagCount = result.ModelResult.Instruments.Select(item => item.CanonicalTag).Distinct(StringComparer.Ordinal).Count();
            stats.DuplicateModelTagCount = result.ModelResult.Instruments.GroupBy(item => item.CanonicalTag, StringComparer.Ordinal).Count(group => group.Count() > 1);
            stats.ModelOnlyCount = result.ModelOnly.Count;
            stats.WarningCount = result.Warnings.Count;
        }

        private static void AddUnparsed(InstrumentCadExtractionOutput output, CadBlockRecord block, string ruleId, string rawCode, string rawSerial, string topRight, string bottomRight, string middle, string code, string reason)
        {
            output.Unparsed.Add(new InstrumentUnparsedRecord { Source = block, RuleId = ruleId, RawCode = rawCode, RawSerial = rawSerial, TopRight = topRight, BottomRight = bottomRight, Middle = middle, ReasonCode = code, Reason = reason });
        }

        private static List<CadBlockAttributeRecord> Attributes(CadBlockRecord block, string tag)
        {
            var normalizedTag = InstrumentTextNormalizer.NormalizeAttributeTag(tag);
            return (block.Attributes ?? new List<CadBlockAttributeRecord>()).Where(item => InstrumentTextNormalizer.NormalizeAttributeTag(item.Tag) == normalizedTag).ToList();
        }

        private static string OptionalValue(CadBlockRecord block, string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return string.Empty;
            return string.Join(" | ", Attributes(block, tag).Select(Value));
        }

        private static string Value(CadBlockAttributeRecord attribute) => attribute?.PlainText ?? attribute?.OriginalText ?? string.Empty;
        private static string NormalizeValue(CadBlockAttributeRecord attribute, InstrumentExtractionConfig config) => InstrumentTextNormalizer.NormalizeToken(Value(attribute), config.NormalizeUnicodeDashes, config.RemoveAllWhitespace, false);
        private static bool MatchesName(string value, IEnumerable<string> patterns)
        {
            var normalized = InstrumentTextNormalizer.NormalizeToken(value, true, false, false);
            return patterns.Any(pattern => Compile(pattern).IsMatch(normalized));
        }
        private static Regex Compile(string pattern) => new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static string BlockId(CadBlockRecord block) => string.Join("|", block.DrawingName ?? string.Empty, block.LayoutName ?? string.Empty, block.Handle ?? string.Empty);

        private static InstrumentMatchResult CopyMatch(InstrumentMatchResult source)
        {
            return new InstrumentMatchResult { MatchType = source.MatchType, Status = source.Status, MatchedModelInstrument = source.MatchedModelInstrument, CandidateModelInstruments = source.CandidateModelInstruments, DifferenceFields = source.DifferenceFields, Confidence = source.Confidence, Reason = source.Reason };
        }

        private sealed class InstrumentCadExtractionOutput
        {
            public InstrumentCadExtractionOutput()
            {
                Occurrences = new List<CadInstrumentOccurrence>();
                Unparsed = new List<InstrumentUnparsedRecord>();
            }
            public int InstrumentCandidateBlockCount { get; set; }
            public List<CadInstrumentOccurrence> Occurrences { get; set; }
            public List<InstrumentUnparsedRecord> Unparsed { get; set; }
        }
    }
}
