namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Undoable mutation of a BrushDocument.</summary>
    public interface IDocumentCommand
    {
        string Description { get; }
        void Do();
        void Undo();
    }
}
