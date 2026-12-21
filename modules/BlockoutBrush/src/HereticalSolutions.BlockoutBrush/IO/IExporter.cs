using System.IO;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Extensible exporter/importer plugin seam.</summary>
    public interface IDocumentExporter
    {
        string Id { get; }                      // "map-valve220", "obj", "glb"
        string FileExtension { get; }           // ".map"
        void Export(BrushDocument document, Stream destination);
    }

    public interface IDocumentImporter
    {
        string Id { get; }
        string FileExtension { get; }
        BrushDocument Import(Stream source);
    }
}
