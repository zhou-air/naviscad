using System;
using System.Collections.Generic;

namespace PipeModelChecker.Core
{
    public sealed class PipeRecord
    {
        public string ModelFile { get; set; }
        public string ModelItemName { get; set; }
        public string NormalizedPipeName { get; set; }
        public string ObjectType { get; set; }
        public string Parent { get; set; }
        public string HierarchyPath { get; set; }
        public string SourceFile { get; set; }
        public string Container { get; set; }
        public int BranchCount { get; set; }
        public string ExtractionRule { get; set; }
    }

    public sealed class BranchRecord
    {
        public string ModelFile { get; set; }
        public string PipeOriginal { get; set; }
        public string PipeNormalized { get; set; }
        public string BranchOriginal { get; set; }
        public string BranchCode { get; set; }
        public string HierarchyPath { get; set; }
        public string SourceFile { get; set; }
    }

    public sealed class ExtractionWarning
    {
        public string Severity { get; set; }
        public string Code { get; set; }
        public string ModelItemName { get; set; }
        public string HierarchyPath { get; set; }
        public string Reason { get; set; }
    }

    public sealed class ExtractionStatistics
    {
        public int TotalModelItems { get; set; }
        public int CandidateContainerCount { get; set; }
        public int ValidContainerCount { get; set; }
        public int PipeCount { get; set; }
        public int UniquePipeNameCount { get; set; }
        public int BranchCount { get; set; }
        public int DuplicateNameCount { get; set; }
        public int WarningCount { get; set; }
        public long DurationMilliseconds { get; set; }
    }

    public sealed class ExtractionResult
    {
        public ExtractionResult()
        {
            Pipes = new List<PipeRecord>();
            Branches = new List<BranchRecord>();
            Warnings = new List<ExtractionWarning>();
            Statistics = new ExtractionStatistics();
        }

        public bool Success { get; set; }
        public string InputFile { get; set; }
        public string InputExtension { get; set; }
        public string InputHashBefore { get; set; }
        public string InputHashAfter { get; set; }
        public bool SourceUnchanged { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime FinishedAt { get; set; }
        public List<PipeRecord> Pipes { get; set; }
        public List<BranchRecord> Branches { get; set; }
        public List<ExtractionWarning> Warnings { get; set; }
        public ExtractionStatistics Statistics { get; set; }
    }

    public sealed class BatchRunSummary
    {
        public BatchRunSummary()
        {
            ReportFiles = new List<string>();
            Messages = new List<string>();
        }

        public int TotalFiles { get; set; }
        public int SucceededFiles { get; set; }
        public int FailedFiles { get; set; }
        public List<string> ReportFiles { get; set; }
        public List<string> Messages { get; set; }
        public string LogDirectory { get; set; }
    }
}
