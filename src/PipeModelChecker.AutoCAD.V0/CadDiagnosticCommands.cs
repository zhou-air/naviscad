using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using PipeModelChecker.Contracts;

namespace PipeModelChecker.AutoCAD.V0
{
    public sealed class CadDiagnosticCommands
    {
        [CommandMethod("PMC_CAD_SCAN", CommandFlags.Session)]
        public void ScanCurrentDrawing()
        {
            ExecuteScan();
        }

        [CommandMethod("PMC_V0_SCAN", CommandFlags.Session)]
        public void ScanCurrentDrawingV0Alias()
        {
            ExecuteScan();
        }

        private static void ExecuteScan()
        {
            var document = Application.DocumentManager.MdiActiveDocument;
            if (document == null) throw new InvalidOperationException("没有活动 DWG 文档。");
            var outputPath = Environment.GetEnvironmentVariable("PIPEMODELCHECKER_CAD_OUTPUT")
                             ?? Environment.GetEnvironmentVariable("PIPEMODELCHECKER_V0_OUTPUT");
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new InvalidOperationException("未设置 PIPEMODELCHECKER_CAD_OUTPUT 环境变量。");

            var originalSource = Environment.GetEnvironmentVariable("PIPEMODELCHECKER_CAD_SOURCE");
            var report = new CadDrawingResult
            {
                Success = true,
                SourceFile = string.IsNullOrWhiteSpace(originalSource) ? document.Name : originalSource,
                OpenedFile = document.Name,
                StartedAt = DateTime.Now,
                AutoCadVersion = Application.Version.ToString()
            };

            var database = document.Database;
            using (var transaction = database.TransactionManager.StartTransaction())
            {
                var blockTable = (BlockTable)transaction.GetObject(database.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId blockTableRecordId in blockTable)
                {
                    var record = (BlockTableRecord)transaction.GetObject(blockTableRecordId, OpenMode.ForRead);
                    if (!record.IsLayout) continue;
                    var layout = (Layout)transaction.GetObject(record.LayoutId, OpenMode.ForRead);
                    foreach (ObjectId entityId in record)
                    {
                        var entity = transaction.GetObject(entityId, OpenMode.ForRead, false) as Entity;
                        if (entity == null) continue;
                        report.TotalLayoutEntities++;

                        if (entity is MText mtext)
                        {
                            report.TextRecords.Add(CreateMTextRecord(report.SourceFile, layout.LayoutName, mtext));
                            report.MTextCount++;
                        }
                        else if (entity is DBText text && !(entity is AttributeDefinition))
                        {
                            report.TextRecords.Add(CreateTextRecord(report.SourceFile, layout.LayoutName, text, "TEXT", string.Empty, string.Empty, string.Empty));
                            report.TextCount++;
                        }
                        else if (entity is BlockReference blockReference)
                        {
                            var blockName = GetRawBlockName(transaction, blockReference);
                            var effectiveBlockName = GetEffectiveBlockName(transaction, blockReference);
                            var blockHandle = blockReference.Handle.ToString();
                            var block = new CadBlockRecord
                            {
                                DrawingName = report.SourceFile,
                                LayoutName = layout.LayoutName,
                                BlockName = blockName,
                                EffectiveBlockName = effectiveBlockName,
                                Handle = blockHandle,
                                X = blockReference.Position.X,
                                Y = blockReference.Position.Y,
                                Layer = blockReference.Layer,
                                Rotation = blockReference.Rotation,
                                ObjectId = blockReference.ObjectId.ToString()
                            };
                            foreach (ObjectId attributeId in blockReference.AttributeCollection)
                            {
                                var attribute = transaction.GetObject(attributeId, OpenMode.ForRead, false) as AttributeReference;
                                if (attribute == null) continue;
                                report.TextRecords.Add(CreateTextRecord(report.SourceFile, layout.LayoutName, attribute, "ATTRIB", effectiveBlockName, attribute.Tag, blockHandle));
                                block.Attributes.Add(new CadBlockAttributeRecord
                                {
                                    ParentBlockHandle = blockHandle,
                                    Handle = attribute.Handle.ToString(),
                                    Tag = attribute.Tag ?? string.Empty,
                                    OriginalText = attribute.TextString ?? string.Empty,
                                    PlainText = attribute.TextString ?? string.Empty,
                                    X = attribute.Position.X,
                                    Y = attribute.Position.Y
                                });
                                report.AttributeCount++;
                            }
                            report.BlockRecords.Add(block);
                            report.BlockCount++;
                        }
                    }
                }
                // Intentionally no Commit and no SaveAs: all database access is read-only.
            }

            report.TotalTextRecords = report.TextRecords.Count;
            report.FinishedAt = DateTime.Now;
            var fullOutput = Path.GetFullPath(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullOutput));
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
            File.WriteAllText(fullOutput, serializer.Serialize(report), new UTF8Encoding(false));
            document.Editor.WriteMessage($"\nPMC_CAD_SCAN_OK TEXT={report.TextCount} MTEXT={report.MTextCount} ATTRIB={report.AttributeCount} BLOCKS={report.BlockCount} OUTPUT={fullOutput}\n");
        }

        private static CadTextRecord CreateTextRecord(string sourceFile, string layoutName, DBText text, string entityType, string blockName, string tag, string parentBlockHandle)
        {
            return new CadTextRecord
            {
                DrawingName = sourceFile,
                LayoutName = layoutName,
                EntityType = entityType,
                OriginalText = text.TextString ?? string.Empty,
                PlainText = text.TextString ?? string.Empty,
                X = text.Position.X,
                Y = text.Position.Y,
                Layer = text.Layer,
                Handle = text.Handle.ToString(),
                BlockName = blockName ?? string.Empty,
                Tag = tag ?? string.Empty,
                ParentBlockHandle = parentBlockHandle ?? string.Empty,
                Rotation = text.Rotation,
                TextHeight = text.Height,
                ObjectId = text.ObjectId.ToString()
            };
        }

        private static CadTextRecord CreateMTextRecord(string sourceFile, string layoutName, MText text)
        {
            return new CadTextRecord
            {
                DrawingName = sourceFile,
                LayoutName = layoutName,
                EntityType = "MTEXT",
                OriginalText = text.Contents ?? string.Empty,
                PlainText = text.Text ?? string.Empty,
                X = text.Location.X,
                Y = text.Location.Y,
                Layer = text.Layer,
                Handle = text.Handle.ToString(),
                BlockName = string.Empty,
                Tag = string.Empty,
                Rotation = text.Rotation,
                TextHeight = text.TextHeight,
                ObjectId = text.ObjectId.ToString()
            };
        }

        private static string GetRawBlockName(Transaction transaction, BlockReference reference)
        {
            return GetBlockTableRecordName(transaction, reference.BlockTableRecord);
        }

        private static string GetEffectiveBlockName(Transaction transaction, BlockReference reference)
        {
            try
            {
                var id = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
                return GetBlockTableRecordName(transaction, id);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string GetBlockTableRecordName(Transaction transaction, ObjectId id)
        {
            try { return ((BlockTableRecord)transaction.GetObject(id, OpenMode.ForRead)).Name; }
            catch { return string.Empty; }
        }
    }
}
