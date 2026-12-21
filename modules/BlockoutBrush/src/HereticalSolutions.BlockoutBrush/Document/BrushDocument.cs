using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    public abstract class DocumentNode
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Name = "Node";
        public GroupNode Parent;
        public bool Visible = true;
        public bool Locked = false;
    }

    public sealed class BrushNode : DocumentNode
    {
        public Brush Brush;
        /// <summary>False for detail brushes (excluded from leak-detection sealing).</summary>
        public bool Sealing = true;
    }

    /// <summary>Group / visgroup node. Layers are groups with IsLayer = true.</summary>
    public class GroupNode : DocumentNode
    {
        public bool IsLayer = false;
        public readonly List<DocumentNode> Children = new List<DocumentNode>();
    }

    /// <summary>Inside-point marker for leak detection.</summary>
    public sealed class LeakOriginNode : DocumentNode
    {
        public Vector3 Position;

        /// <summary>Pointfile polyline from the last leak check (runtime-only,
        /// not serialized; filled by LeakDetector).</summary>
        public readonly List<Vector3> LastLeakPath = new List<Vector3>();
    }

    /// <summary>
    /// Placeholder seam for the entities integration. The brush document
    /// tooling does not use it.
    /// </summary>
    public sealed class EntityNode : DocumentNode
    {
        public string ClassName = "";
        public Vector3 Position;
        public readonly Dictionary<string, string> Properties = new Dictionary<string, string>();
        public readonly List<string> BoundBrushIds = new List<string>();
    }

    /// <summary>Engine-neutral level document.</summary>
    public sealed class BrushDocument
    {
        public GroupNode Root { get; } = new GroupNode { Name = "Root" };
        public readonly Dictionary<string, string> Metadata = new Dictionary<string, string>();

        public IEnumerable<DocumentNode> AllNodes()
        {
            var stack = new Stack<DocumentNode>();
            stack.Push(Root);
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                yield return n;
                if (n is GroupNode g)
                    foreach (var c in g.Children) stack.Push(c);
            }
        }

        public DocumentNode Find(string id)
        {
            foreach (var n in AllNodes())
                if (n.Id == id) return n;
            return null;
        }
    }
}
