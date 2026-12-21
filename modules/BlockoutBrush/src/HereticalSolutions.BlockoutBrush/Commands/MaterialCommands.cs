using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Sets a material id on a list of faces. Face indices identify the
    /// target faces inside each node's brush; material ids are the undo state.
    /// </summary>
    public sealed class SetMaterialCommand : IDocumentCommand
    {
        public readonly struct FaceTarget
        {
            public readonly BrushNode Node;
            public readonly int FaceIndex;
            public FaceTarget(BrushNode node, int faceIndex) { Node = node; FaceIndex = faceIndex; }
        }

        private readonly List<FaceTarget> _targets;
        private readonly string _materialId;
        private string[] _oldIds;

        public string Description => $"Set material {_materialId}";

        public SetMaterialCommand(IEnumerable<FaceTarget> targets, string materialId)
        {
            _targets = new List<FaceTarget>(targets);
            _materialId = materialId;
        }

        public void Do()
        {
            _oldIds = new string[_targets.Count];
            for (int i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                _oldIds[i] = t.Node.Brush.Faces[t.FaceIndex].MaterialId;
                t.Node.Brush.Faces[t.FaceIndex].MaterialId = _materialId;
            }
        }

        public void Undo()
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                t.Node.Brush.Faces[t.FaceIndex].MaterialId = _oldIds[i];
            }
        }
    }

    /// <summary>Sets the UV axes on a list of faces.</summary>
    public sealed class SetFaceUvCommand : IDocumentCommand
    {
        public readonly struct UvTarget
        {
            public readonly BrushNode Node;
            public readonly int FaceIndex;
            public readonly UvAxes Uv;
            public UvTarget(BrushNode node, int faceIndex, UvAxes uv)
            {
                Node = node; FaceIndex = faceIndex; Uv = uv;
            }
        }

        private readonly List<UvTarget> _targets;
        private UvAxes[] _oldUvs;

        public string Description { get; }

        public SetFaceUvCommand(IEnumerable<UvTarget> targets, string description = "Set face UV")
        {
            _targets = new List<UvTarget>(targets);
            Description = description;
        }

        public void Do()
        {
            _oldUvs = new UvAxes[_targets.Count];
            for (int i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                _oldUvs[i] = t.Node.Brush.Faces[t.FaceIndex].Uv;
                t.Node.Brush.Faces[t.FaceIndex].Uv = t.Uv;
            }
        }

        public void Undo()
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                t.Node.Brush.Faces[t.FaceIndex].Uv = _oldUvs[i];
            }
        }
    }

    /// <summary>Renames a document node.</summary>
    public sealed class RenameNodeCommand : IDocumentCommand
    {
        private readonly DocumentNode _node;
        private readonly string _newName;
        private string _oldName;

        public string Description => $"Rename to {_newName}";

        public RenameNodeCommand(DocumentNode node, string newName)
        {
            _node = node; _newName = newName;
        }

        public void Do() { _oldName = _node.Name; _node.Name = _newName; }
        public void Undo() { _node.Name = _oldName; }
    }

    /// <summary>Sets the Visible flag on a list of nodes.</summary>
    public sealed class SetVisibilityCommand : IDocumentCommand
    {
        private readonly List<DocumentNode> _nodes;
        private readonly bool _visible;
        private bool[] _old;

        public string Description => _visible ? "Show node" : "Hide node";

        public SetVisibilityCommand(IEnumerable<DocumentNode> nodes, bool visible)
        {
            _nodes = new List<DocumentNode>(nodes);
            _visible = visible;
        }

        public void Do()
        {
            _old = new bool[_nodes.Count];
            for (int i = 0; i < _nodes.Count; i++)
            {
                _old[i] = _nodes[i].Visible;
                _nodes[i].Visible = _visible;
            }
        }

        public void Undo()
        {
            for (int i = 0; i < _nodes.Count; i++)
                _nodes[i].Visible = _old[i];
        }
    }

    /// <summary>Sets the Locked flag on a list of nodes.</summary>
    public sealed class SetLockedCommand : IDocumentCommand
    {
        private readonly List<DocumentNode> _nodes;
        private readonly bool _locked;
        private bool[] _old;

        public string Description => _locked ? "Lock node" : "Unlock node";

        public SetLockedCommand(IEnumerable<DocumentNode> nodes, bool locked)
        {
            _nodes = new List<DocumentNode>(nodes);
            _locked = locked;
        }

        public void Do()
        {
            _old = new bool[_nodes.Count];
            for (int i = 0; i < _nodes.Count; i++)
            {
                _old[i] = _nodes[i].Locked;
                _nodes[i].Locked = _locked;
            }
        }

        public void Undo()
        {
            for (int i = 0; i < _nodes.Count; i++)
                _nodes[i].Locked = _old[i];
        }
    }

    /// <summary>Replaces one material id with another on every face.</summary>
    public sealed class ReplaceMaterialCommand : IDocumentCommand
    {
        private readonly BrushDocument _document;
        private readonly string _fromId;
        private readonly string _toId;

        private readonly List<BrushFace> _changed = new List<BrushFace>();

        public string Description => $"Replace {_fromId} with {_toId}";

        public ReplaceMaterialCommand(BrushDocument document, string fromId, string toId)
        {
            _document = document; _fromId = fromId; _toId = toId;
        }

        public void Do()
        {
            _changed.Clear();
            foreach (var node in _document.AllNodes())
            {
                if (node is not BrushNode brushNode || brushNode.Brush == null)
                    continue;
                foreach (var face in brushNode.Brush.Faces)
                    if (face.MaterialId == _fromId)
                    {
                        _changed.Add(face);
                        face.MaterialId = _toId;
                    }
            }
        }

        public void Undo()
        {
            foreach (var face in _changed)
                face.MaterialId = _fromId;
            _changed.Clear();
        }
    }
}
