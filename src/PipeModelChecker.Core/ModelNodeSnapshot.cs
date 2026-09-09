using System.Collections.Generic;

namespace PipeModelChecker.Core
{
    public sealed class ModelNodeSnapshot
    {
        public ModelNodeSnapshot()
        {
            Children = new List<ModelNodeSnapshot>();
        }

        public string Name { get; set; }
        public string ParentName { get; set; }
        public string HierarchyPath { get; set; }
        public string SourceFile { get; set; }
        public List<ModelNodeSnapshot> Children { get; set; }
    }
}
