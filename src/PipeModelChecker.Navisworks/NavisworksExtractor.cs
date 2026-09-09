using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Controls;
using PipeModelChecker.Core;

namespace PipeModelChecker.Navisworks
{
    internal sealed class NavisworksSession : IDisposable
    {
        private readonly DocumentControl _documentControl;
        private bool _initialized;

        public NavisworksSession()
        {
            ApplicationControl.ApplicationType = ApplicationType.SingleDocument;
            ApplicationControl.Initialize();
            _initialized = true;
            ApplicationControl.CloseFileAfterLoad = true;
            _documentControl = new DocumentControl();
            _documentControl.SetAsMainDocument();
        }

        public ExtractionResult Extract(string stagedFile, string originalFile, ExtractionConfig config, RunLogger logger)
        {
            var result = new ExtractionResult
            {
                InputFile = originalFile,
                InputExtension = System.IO.Path.GetExtension(originalFile).ToLowerInvariant(),
                StartedAt = DateTime.Now
            };
            var watch = Stopwatch.StartNew();

            try
            {
                logger.Info("Navisworks TryOpenFile: " + stagedFile);
                if (!_documentControl.Document.TryOpenFile(stagedFile))
                    throw new InvalidOperationException("Navisworks TryOpenFile 返回 false。");

                var allItems = _documentControl.Document.Models.RootItemDescendantsAndSelf.ToList();
                var snapshotMap = new Dictionary<ModelItem, ModelNodeSnapshot>();
                foreach (var root in allItems.Where(item => item.Parent == null))
                    CreateSnapshotTree(root, snapshotMap);
                foreach (var item in allItems)
                    CreateSnapshotTree(item, snapshotMap);
                var snapshots = snapshotMap.Values.ToList();
                var classified = PipeClassificationEngine.Classify(originalFile, snapshots, allItems.Count, config);
                classified.StartedAt = result.StartedAt;
                result = classified;
            }
            catch (Exception exception)
            {
                logger.Error(originalFile + " 提取失败：" + exception);
                result.Warnings.Add(new ExtractionWarning
                {
                    Severity = "ERROR",
                    Code = "EXTRACTION_ERROR",
                    Reason = exception.Message
                });
                result.Success = false;
            }
            finally
            {
                watch.Stop();
                result.FinishedAt = DateTime.Now;
                result.Statistics.DurationMilliseconds = watch.ElapsedMilliseconds;
                result.Statistics.WarningCount = result.Warnings.Count;
            }
            return result;
        }

        public CombinedModelExtractionResult ExtractCombined(string stagedFile, string originalFile, ExtractionConfig pipeConfig, InstrumentExtractionConfig instrumentConfig, RunLogger logger)
        {
            var started = DateTime.Now;
            var watch = Stopwatch.StartNew();
            var combined = new CombinedModelExtractionResult
            {
                Pipes = NewPipeResult(originalFile, started),
                Instruments = NewInstrumentResult(originalFile, started)
            };
            try
            {
                logger.Info("Navisworks TryOpenFile (combined): " + stagedFile);
                if (!_documentControl.Document.TryOpenFile(stagedFile))
                    throw new InvalidOperationException("Navisworks TryOpenFile 返回 false。");

                var allItems = _documentControl.Document.Models.RootItemDescendantsAndSelf.ToList();
                var snapshotMap = new Dictionary<ModelItem, ModelNodeSnapshot>();
                foreach (var root in allItems.Where(item => item.Parent == null)) CreateSnapshotTree(root, snapshotMap);
                foreach (var item in allItems) CreateSnapshotTree(item, snapshotMap);
                var snapshots = snapshotMap.Values.ToList();
                combined.Pipes = PipeClassificationEngine.Classify(originalFile, snapshots, allItems.Count, pipeConfig);
                combined.Instruments = InstrumentClassificationEngine.Classify(originalFile, snapshots, allItems.Count, instrumentConfig);
                combined.Pipes.StartedAt = started;
                combined.Instruments.StartedAt = started;
            }
            catch (Exception exception)
            {
                logger.Error(originalFile + " 综合模型提取失败：" + exception);
                combined.Pipes = NewPipeResult(originalFile, started);
                combined.Pipes.Warnings.Add(new ExtractionWarning { Severity = "ERROR", Code = "EXTRACTION_ERROR", Reason = exception.Message });
                combined.Pipes.Success = false;
                combined.Instruments = NewInstrumentResult(originalFile, started);
                combined.Instruments.Warnings.Add(new InstrumentExtractionWarning { Severity = "ERROR", Code = "EXTRACTION_ERROR", Reason = exception.Message });
                combined.Instruments.Success = false;
            }
            finally
            {
                watch.Stop();
                var finished = DateTime.Now;
                combined.Pipes.FinishedAt = finished;
                combined.Pipes.Statistics.DurationMilliseconds = watch.ElapsedMilliseconds;
                combined.Pipes.Statistics.WarningCount = combined.Pipes.Warnings.Count;
                combined.Instruments.FinishedAt = finished;
                combined.Instruments.Statistics.DurationMilliseconds = watch.ElapsedMilliseconds;
                combined.Instruments.Statistics.WarningCount = combined.Instruments.Warnings.Count;
            }
            return combined;
        }

        private static ExtractionResult NewPipeResult(string originalFile, DateTime started)
        {
            return new ExtractionResult { InputFile = originalFile, InputExtension = System.IO.Path.GetExtension(originalFile).ToLowerInvariant(), StartedAt = started };
        }

        private static InstrumentExtractionResult NewInstrumentResult(string originalFile, DateTime started)
        {
            return new InstrumentExtractionResult { InputFile = originalFile, InputExtension = System.IO.Path.GetExtension(originalFile).ToLowerInvariant(), StartedAt = started };
        }

        private static ModelNodeSnapshot CreateSnapshotTree(ModelItem item, IDictionary<ModelItem, ModelNodeSnapshot> snapshotMap)
        {
            if (snapshotMap.TryGetValue(item, out var existing)) return existing;
            var snapshot = new ModelNodeSnapshot
            {
                Name = item?.DisplayName ?? string.Empty,
                ParentName = item?.Parent?.DisplayName ?? string.Empty,
                HierarchyPath = item == null ? string.Empty : GetHierarchyPath(item),
                SourceFile = GetInternalProperty(item, "LcOaNodeSourceFile") ?? string.Empty
            };
            snapshotMap[item] = snapshot;
            if (item != null)
            {
                foreach (var child in item.Children)
                    snapshot.Children.Add(CreateSnapshotTree(child, snapshotMap));
            }
            return snapshot;
        }

        private static string GetHierarchyPath(ModelItem item)
        {
            var parts = new Stack<string>();
            var current = item;
            var guard = 0;
            while (current != null && guard < 256)
            {
                parts.Push(current.DisplayName ?? string.Empty);
                current = current.Parent;
                guard++;
            }
            return string.Join(" > ", parts);
        }

        private static string GetInternalProperty(ModelItem item, string propertyName)
        {
            if (item == null) return null;
            foreach (var category in item.PropertyCategories)
            foreach (var property in category.Properties)
            {
                if (!string.Equals(Convert.ToString(property.Name), propertyName, StringComparison.Ordinal))
                    continue;
                try { return property.Value.ToDisplayString(); }
                catch { return null; }
            }
            return null;
        }

        public void Dispose()
        {
            _documentControl?.Dispose();
            if (_initialized)
            {
                ApplicationControl.Terminate();
                _initialized = false;
            }
        }
    }
}
