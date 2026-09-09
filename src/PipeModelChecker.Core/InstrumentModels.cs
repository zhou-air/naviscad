using System;
using System.Collections.Generic;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.Core
{
    public sealed class ParsedInstrumentTag
    {
        public string CanonicalTag { get; set; }
        public string Code { get; set; }
        public string Serial { get; set; }
    }

    public sealed class InstrumentMatchResult
    {
        public string MatchType { get; set; }
        public string Status { get; set; }
        public string MatchedModelInstrument { get; set; }
        public string CandidateModelInstruments { get; set; }
        public string DifferenceFields { get; set; }
        public double? Confidence { get; set; }
        public string Reason { get; set; }
    }

    public sealed class CadInstrumentOccurrence
    {
        public CadBlockRecord Source { get; set; }
        public string OccurrenceId { get; set; }
        public string RuleId { get; set; }
        public string RawCode { get; set; }
        public string RawSerial { get; set; }
        public string TopRight { get; set; }
        public string BottomRight { get; set; }
        public string Middle { get; set; }
        public ParsedInstrumentTag Parsed { get; set; }
        public InstrumentMatchResult Match { get; set; }
    }

    public sealed class InstrumentUniqueRecord
    {
        public string CanonicalTag { get; set; }
        public string OriginalVariants { get; set; }
        public int OccurrenceCount { get; set; }
        public int DrawingCount { get; set; }
        public string DrawingFiles { get; set; }
        public ParsedInstrumentTag Parsed { get; set; }
        public int ModelOccurrenceCount { get; set; }
        public InstrumentMatchResult Match { get; set; }
    }

    public sealed class InstrumentUnparsedRecord
    {
        public CadBlockRecord Source { get; set; }
        public string RuleId { get; set; }
        public string RawCode { get; set; }
        public string RawSerial { get; set; }
        public string TopRight { get; set; }
        public string BottomRight { get; set; }
        public string Middle { get; set; }
        public string ReasonCode { get; set; }
        public string Reason { get; set; }
    }

    public sealed class ModelInstrumentOccurrence
    {
        public string ModelFile { get; set; }
        public string ModelItemName { get; set; }
        public string CanonicalTag { get; set; }
        public string Code { get; set; }
        public string Serial { get; set; }
        public string Parent { get; set; }
        public string HierarchyPath { get; set; }
        public string SourceFile { get; set; }
        public string Container { get; set; }
        public string EvidenceRule { get; set; }
    }

    public sealed class InstrumentExtractionWarning
    {
        public string Severity { get; set; }
        public string Code { get; set; }
        public string ModelItemName { get; set; }
        public string HierarchyPath { get; set; }
        public string Reason { get; set; }
    }

    public sealed class InstrumentExtractionStatistics
    {
        public int TotalModelItems { get; set; }
        public int CandidateContainerCount { get; set; }
        public int InstrumentOccurrenceCount { get; set; }
        public int UniqueInstrumentCount { get; set; }
        public int DuplicateInstrumentCount { get; set; }
        public int WarningCount { get; set; }
        public long DurationMilliseconds { get; set; }
    }

    public sealed class InstrumentExtractionResult
    {
        public InstrumentExtractionResult()
        {
            Instruments = new List<ModelInstrumentOccurrence>();
            Warnings = new List<InstrumentExtractionWarning>();
            Statistics = new InstrumentExtractionStatistics();
        }

        public bool Success { get; set; }
        public string InputFile { get; set; }
        public string InputExtension { get; set; }
        public string InputHashBefore { get; set; }
        public string InputHashAfter { get; set; }
        public bool SourceUnchanged { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime FinishedAt { get; set; }
        public List<ModelInstrumentOccurrence> Instruments { get; set; }
        public List<InstrumentExtractionWarning> Warnings { get; set; }
        public InstrumentExtractionStatistics Statistics { get; set; }
    }

    public sealed class CombinedModelExtractionResult
    {
        public CombinedModelExtractionResult()
        {
            Pipes = new ExtractionResult();
            Instruments = new InstrumentExtractionResult();
        }

        public ExtractionResult Pipes { get; set; }
        public InstrumentExtractionResult Instruments { get; set; }
    }

    public sealed class InstrumentModelOnlyRecord
    {
        public string ModelInstrument { get; set; }
        public int ModelOccurrenceCount { get; set; }
        public string CandidateCadInstruments { get; set; }
        public string Reason { get; set; }
    }

    public sealed class InstrumentComparisonWarning
    {
        public string Severity { get; set; }
        public string Code { get; set; }
        public string SourceFile { get; set; }
        public string Item { get; set; }
        public string Location { get; set; }
        public string Reason { get; set; }
    }

    public sealed class InstrumentComparisonStatistics
    {
        public int DrawingCount { get; set; }
        public int SuccessfulDrawingCount { get; set; }
        public int FailedDrawingCount { get; set; }
        public int CadBlockCount { get; set; }
        public int InstrumentCandidateBlockCount { get; set; }
        public int ValidOccurrenceCount { get; set; }
        public int UniqueCadTagCount { get; set; }
        public int DuplicateCadTagCount { get; set; }
        public int UnparsedCount { get; set; }
        public int MotorSymbolCount { get; set; }
        public int UntaggedValveCount { get; set; }
        public int InvalidBlockCount { get; set; }
        public int ExactOccurrenceCount { get; set; }
        public int ReviewOccurrenceCount { get; set; }
        public int NotFoundOccurrenceCount { get; set; }
        public int ErrorOccurrenceCount { get; set; }
        public int ExactUniqueCount { get; set; }
        public int ReviewUniqueCount { get; set; }
        public int NotFoundUniqueCount { get; set; }
        public int ErrorUniqueCount { get; set; }
        public int ModelOccurrenceCount { get; set; }
        public int UniqueModelTagCount { get; set; }
        public int DuplicateModelTagCount { get; set; }
        public int ModelOnlyCount { get; set; }
        public int WarningCount { get; set; }
    }

    public sealed class InstrumentComparisonResult
    {
        public InstrumentComparisonResult()
        {
            Drawings = new List<CadDrawingResult>();
            Occurrences = new List<CadInstrumentOccurrence>();
            UniqueInstruments = new List<InstrumentUniqueRecord>();
            Unparsed = new List<InstrumentUnparsedRecord>();
            ModelOnly = new List<InstrumentModelOnlyRecord>();
            Warnings = new List<InstrumentComparisonWarning>();
            Statistics = new InstrumentComparisonStatistics();
            ModelResult = new InstrumentExtractionResult();
        }

        public bool Success { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime FinishedAt { get; set; }
        public InstrumentExtractionResult ModelResult { get; set; }
        public List<CadDrawingResult> Drawings { get; set; }
        public List<CadInstrumentOccurrence> Occurrences { get; set; }
        public List<InstrumentUniqueRecord> UniqueInstruments { get; set; }
        public List<InstrumentUnparsedRecord> Unparsed { get; set; }
        public List<InstrumentModelOnlyRecord> ModelOnly { get; set; }
        public List<InstrumentComparisonWarning> Warnings { get; set; }
        public InstrumentComparisonStatistics Statistics { get; set; }
    }

    public sealed class CombinedComparisonResult
    {
        public bool Success { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime FinishedAt { get; set; }
        public ComparisonResult Pipes { get; set; }
        public InstrumentComparisonResult Instruments { get; set; }
    }
}
