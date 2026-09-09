using System;
using System.Collections.Generic;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.Core
{
    public sealed class ParsedPipeNumber
    {
        public string PatternId { get; set; }
        public string Normalized { get; set; }
        public string Service { get; set; }
        public string Sequence { get; set; }
        public string Bore { get; set; }
        public string Spec { get; set; }
        public string Suffix { get; set; }
        public string IdentityKey { get; set; }
    }

    public sealed class PidCandidateOccurrence
    {
        public CadTextRecord Source { get; set; }
        public string OccurrenceId { get; set; }
        public string NormalizedText { get; set; }
        public ParsedPipeNumber Parsed { get; set; }
        public string MatchType { get; set; }
        public string Status { get; set; }
        public string MatchedModelPipe { get; set; }
        public string CandidateModelPipes { get; set; }
        public string DifferenceFields { get; set; }
        public double? Confidence { get; set; }
        public string Reason { get; set; }
    }

    public sealed class PidUniqueRecord
    {
        public string NormalizedText { get; set; }
        public string OriginalVariants { get; set; }
        public int OccurrenceCount { get; set; }
        public int DrawingCount { get; set; }
        public string DrawingFiles { get; set; }
        public ParsedPipeNumber Parsed { get; set; }
        public string MatchType { get; set; }
        public string Status { get; set; }
        public string MatchedModelPipe { get; set; }
        public string CandidateModelPipes { get; set; }
        public string DifferenceFields { get; set; }
        public double? Confidence { get; set; }
        public string Reason { get; set; }
    }

    public sealed class ModelOnlyRecord
    {
        public string ModelPipe { get; set; }
        public string CandidatePidPipes { get; set; }
        public string Reason { get; set; }
    }

    public sealed class ComparisonWarning
    {
        public string Severity { get; set; }
        public string Code { get; set; }
        public string SourceFile { get; set; }
        public string Item { get; set; }
        public string Location { get; set; }
        public string Reason { get; set; }
    }

    public sealed class ComparisonStatistics
    {
        public int DrawingCount { get; set; }
        public int SuccessfulDrawingCount { get; set; }
        public int FailedDrawingCount { get; set; }
        public int CadTextRecordCount { get; set; }
        public int CandidateOccurrenceCount { get; set; }
        public int UniquePidCount { get; set; }
        public int UnparsedCount { get; set; }
        public int ExactOccurrenceCount { get; set; }
        public int ReviewOccurrenceCount { get; set; }
        public int NotFoundOccurrenceCount { get; set; }
        public int ErrorOccurrenceCount { get; set; }
        public int ExactUniqueCount { get; set; }
        public int ReviewUniqueCount { get; set; }
        public int NotFoundUniqueCount { get; set; }
        public int ErrorUniqueCount { get; set; }
        public int ModelPipeCount { get; set; }
        public int ModelOnlyCount { get; set; }
        public int WarningCount { get; set; }
    }

    public sealed class ComparisonResult
    {
        public ComparisonResult()
        {
            Drawings = new List<CadDrawingResult>();
            Occurrences = new List<PidCandidateOccurrence>();
            UniquePids = new List<PidUniqueRecord>();
            Unparsed = new List<CadTextRecord>();
            ModelOnly = new List<ModelOnlyRecord>();
            Warnings = new List<ComparisonWarning>();
            Statistics = new ComparisonStatistics();
        }

        public bool Success { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime FinishedAt { get; set; }
        public ExtractionResult ModelResult { get; set; }
        public List<CadDrawingResult> Drawings { get; set; }
        public List<PidCandidateOccurrence> Occurrences { get; set; }
        public List<PidUniqueRecord> UniquePids { get; set; }
        public List<CadTextRecord> Unparsed { get; set; }
        public List<ModelOnlyRecord> ModelOnly { get; set; }
        public List<ComparisonWarning> Warnings { get; set; }
        public ComparisonStatistics Statistics { get; set; }
    }

    public sealed class ComparisonRunSummary
    {
        public bool Success { get; set; }
        public string ReportPath { get; set; }
        public string LogDirectory { get; set; }
        public CombinedComparisonResult Result { get; set; }
    }
}
