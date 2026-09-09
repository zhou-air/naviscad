using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.Core
{
    public sealed class PidExtractionOutput
    {
        public PidExtractionOutput()
        {
            Candidates = new List<PidCandidateOccurrence>();
            Unparsed = new List<CadTextRecord>();
        }

        public List<PidCandidateOccurrence> Candidates { get; }
        public List<CadTextRecord> Unparsed { get; }
    }

    public static class PidTextNormalizer
    {
        private static readonly Regex MTextDirective = new Regex(@"\\[A-Za-z][^;]*;", RegexOptions.CultureInvariant);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.CultureInvariant);

        public static string Normalize(string plainText, string originalText, PidExtractionConfig config)
        {
            var value = !string.IsNullOrEmpty(plainText) ? plainText : originalText ?? string.Empty;
            value = value.Replace("\\P", " ").Replace("\\p", " ");
            value = MTextDirective.Replace(value, string.Empty).Replace("{", string.Empty).Replace("}", string.Empty);
            value = value.Normalize(NormalizationForm.FormKC).Trim().ToUpperInvariant();
            if (config.NormalizeUnicodeDashes)
            {
                foreach (var dash in new[] { '‐', '‑', '‒', '–', '—', '―', '﹣', '－' })
                    value = value.Replace(dash, '-');
            }
            if (config.RemoveAllWhitespace) value = Whitespace.Replace(value, string.Empty);
            if (config.StripLeadingSlash && value.StartsWith("/", StringComparison.Ordinal)) value = value.Substring(1);
            return value;
        }
    }

    public static class PidCandidateExtractor
    {
        public static PidExtractionOutput Extract(IEnumerable<CadDrawingResult> drawings, PidExtractionConfig config)
        {
            var output = new PidExtractionOutput();
            var allowed = new HashSet<string>(config.AllowedEntityTypes, StringComparer.OrdinalIgnoreCase);
            foreach (var drawing in drawings.Where(item => item != null && item.Success))
            foreach (var record in drawing.TextRecords)
            {
                if (!allowed.Contains(record.EntityType ?? string.Empty)) continue;
                var normalized = PidTextNormalizer.Normalize(record.PlainText, record.OriginalText, config);
                if (TryParseNormalized(normalized, config, out var parsed))
                {
                    output.Candidates.Add(new PidCandidateOccurrence
                    {
                        Source = record,
                        OccurrenceId = string.Join("|", record.DrawingName ?? string.Empty, record.LayoutName ?? string.Empty, record.Handle ?? string.Empty),
                        NormalizedText = normalized,
                        Parsed = parsed
                    });
                }
                else if (IsNearMiss(normalized, config))
                {
                    output.Unparsed.Add(record);
                }
            }
            return output;
        }

        public static bool TryParseNormalized(string normalized, PidExtractionConfig config, out ParsedPipeNumber parsed)
        {
            foreach (var definition in config.Patterns)
            {
                var match = Regex.Match(normalized ?? string.Empty, definition.Regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!match.Success) continue;
                parsed = new ParsedPipeNumber
                {
                    PatternId = definition.Id,
                    Normalized = normalized,
                    Service = Group(match, "service"),
                    Sequence = Group(match, "sequence"),
                    Bore = Group(match, "bore"),
                    Spec = Group(match, "spec"),
                    Suffix = Group(match, "suffix")
                };
                parsed.IdentityKey = string.IsNullOrWhiteSpace(parsed.Service) || string.IsNullOrWhiteSpace(parsed.Sequence)
                    ? string.Empty
                    : parsed.Service + "|" + parsed.Sequence;
                return true;
            }
            parsed = null;
            return false;
        }

        private static bool IsNearMiss(string normalized, PidExtractionConfig config)
        {
            if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > config.NearMissMaxLength) return false;
            if (normalized.Count(character => character == '-') < config.NearMissMinHyphenCount) return false;
            if (!normalized.Any(char.IsLetter) || !normalized.Any(char.IsDigit)) return false;
            return Regex.IsMatch(normalized, config.NearMissCharacterPattern, RegexOptions.CultureInvariant);
        }

        private static string Group(Match match, string name)
        {
            return match.Groups[name].Success ? match.Groups[name].Value.ToUpperInvariant() : string.Empty;
        }
    }
}
