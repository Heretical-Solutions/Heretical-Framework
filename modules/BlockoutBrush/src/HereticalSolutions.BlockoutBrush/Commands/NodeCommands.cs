using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    public sealed class AddNodeCommand : IDocumentCommand
    {
        private readonly GroupNode _parent;
        private readonly DocumentNode _node;
        public string Description => $"Add {_node.Name}";
        public AddNodeCommand(GroupNode parent, DocumentNode node) { _parent = parent; _node = node; }
        public void Do() { _parent.Children.Add(_node); _node.Parent = _parent; }
        public void Undo() { _parent.Children.Remove(_node); _node.Parent = null; }
    }

    public sealed class RemoveNodeCommand : IDocumentCommand
    {
        private readonly GroupNode _parent;
        private readonly DocumentNode _node;
        private int _index;
        public string Description => $"Remove {_node.Name}";
        public RemoveNodeCommand(DocumentNode node) { _node = node; _parent = node.Parent; }
        public void Do() { _index = _parent.Children.IndexOf(_node); _parent.Children.RemoveAt(_index); }
        public void Undo() { _parent.Children.Insert(_index, _node); }
    }

    /// <summary>Replaces one node with N nodes (e.g. CSG/clip 1->N results).</summary>
    public sealed class ReplaceNodeCommand : IDocumentCommand
    {
        private readonly GroupNode _parent;
        private readonly DocumentNode _old;
        private readonly List<DocumentNode> _newNodes;
        private int _index;
        public string Description { get; }
        public ReplaceNodeCommand(DocumentNode oldNode, IEnumerable<DocumentNode> newNodes, string description)
        {
            _old = oldNode; _parent = oldNode.Parent;
            _newNodes = new List<DocumentNode>(newNodes);
            Description = description;
        }
        public void Do()
        {
            _index = _parent.Children.IndexOf(_old);
            _parent.Children.RemoveAt(_index);
            for (int i = 0; i < _newNodes.Count; i++)
            {
                _parent.Children.Insert(_index + i, _newNodes[i]);
                _newNodes[i].Parent = _parent;
            }
        }
        public void Undo()
        {
            foreach (var n in _newNodes) { _parent.Children.Remove(n); n.Parent = null; }
            _parent.Children.Insert(_index, _old);
        }
    }

    /// <summary>Swaps a BrushNode's brush (CSG output, transform, clip...).</summary>
    public sealed class SetBrushCommand : IDocumentCommand
    {
        private readonly BrushNode _node;
        private readonly Brush _newBrush;
        private Brush _oldBrush;
        public string Description { get; }
        public SetBrushCommand(BrushNode node, Brush newBrush, string description = "Edit brush")
        {
            _node = node; _newBrush = newBrush; Description = description;
        }
        public void Do() { _oldBrush = _node.Brush; _node.Brush = _newBrush; }
        public void Undo() { _node.Brush = _oldBrush; }
    }
}
