using System;
using System.Collections.Generic;

namespace PipeModelChecker.Contracts
{
    public sealed class CadDrawingResult
    {
        public CadDrawingResult()
        {
            TextRecords = new List<CadTextRecord>();
            BlockRecords = new List<CadBlockRecord>();
        }

        public bool Success { get; set; }
        public string SourceFile { get; set; }
        public string OpenedFile { get; set; }
        public string AutoCadVersion { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime FinishedAt { get; set; }
        public int TotalLayoutEntities { get; set; }
        public int TextCount { get; set; }
        public int MTextCount { get; set; }
        public int AttributeCount { get; set; }
        public int BlockCount { get; set; }
        public int TotalTextRecords { get; set; }
        public string InputHashBefore { get; set; }
        public string InputHashAfter { get; set; }
        public bool SourceUnchanged { get; set; }
        public string ErrorCode { get; set; }
        public string ErrorMessage { get; set; }
        public List<CadTextRecord> TextRecords { get; set; }
        public List<CadBlockRecord> BlockRecords { get; set; }
    }

    public sealed class CadTextRecord
    {
        public string DrawingName { get; set; }
        public string LayoutName { get; set; }
        public string EntityType { get; set; }
        public string OriginalText { get; set; }
        public string PlainText { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public string Layer { get; set; }
        public string Handle { get; set; }
        public string BlockName { get; set; }
        public string Tag { get; set; }
        public string ParentBlockHandle { get; set; }
        public double Rotation { get; set; }
        public double TextHeight { get; set; }
        public string ObjectId { get; set; }
    }

    public sealed class CadBlockRecord
    {
        public CadBlockRecord()
        {
            Attributes = new List<CadBlockAttributeRecord>();
        }

        public string DrawingName { get; set; }
        public string LayoutName { get; set; }
        public string BlockName { get; set; }
        public string EffectiveBlockName { get; set; }
        public string Handle { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public string Layer { get; set; }
        public double Rotation { get; set; }
        public string ObjectId { get; set; }
        public List<CadBlockAttributeRecord> Attributes { get; set; }
    }

    public sealed class CadBlockAttributeRecord
    {
        public string ParentBlockHandle { get; set; }
        public string Handle { get; set; }
        public string Tag { get; set; }
        public string OriginalText { get; set; }
        public string PlainText { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
    }
}
