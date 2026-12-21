using System;
using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Full undo/redo stack. All UI edits funnel through commands.</summary>
    public sealed class CommandStack
    {
        private readonly List<IDocumentCommand> _done = new List<IDocumentCommand>();
        private int _cursor = 0;

        public event Action Changed;
        public bool CanUndo => _cursor > 0;
        public bool CanRedo => _cursor < _done.Count;

        public void Push(IDocumentCommand command)
        {
            _done.RemoveRange(_cursor, _done.Count - _cursor); // drop redo tail
            command.Do();
            _done.Add(command);
            _cursor++;
            Changed?.Invoke();
        }

        public void Undo()
        {
            if (!CanUndo) return;
            _done[--_cursor].Undo();
            Changed?.Invoke();
        }

        public void Redo()
        {
            if (!CanRedo) return;
            _done[_cursor++].Do();
            Changed?.Invoke();
        }
    }

    /// <summary>Groups multiple commands into one undo step.</summary>
    public sealed class CompositeCommand : IDocumentCommand
    {
        private readonly List<IDocumentCommand> _commands;
        public string Description { get; }
        public CompositeCommand(string description, IEnumerable<IDocumentCommand> commands)
        {
            Description = description;
            _commands = new List<IDocumentCommand>(commands);
        }
        public void Do() { foreach (var c in _commands) c.Do(); }
        public void Undo() { for (int i = _commands.Count - 1; i >= 0; i--) _commands[i].Undo(); }
    }
}
