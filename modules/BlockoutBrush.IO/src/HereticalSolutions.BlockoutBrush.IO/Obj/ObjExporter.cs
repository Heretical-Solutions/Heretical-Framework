using System.IO;
using HereticalSolutions.BlockoutBrush;
using HereticalSolutions.MeshGeneration;
using HereticalSolutions.MeshGeneration.IO;

namespace HereticalSolutions.BlockoutBrush.IO
{
    /// <summary>OBJ export via the MeshGeneration.IO fallback writer.</summary>
    public sealed class ObjExporter : IDocumentExporter
    {
        public string Id => "obj";
        public string FileExtension => ".obj";

        public void Export(BrushDocument document, Stream destination)
        {
            var builder = new MeshBuilder();
            foreach (var node in document.AllNodes())
                if (node is BrushNode b)
                    BrushMeshEmitter.AppendBrush(builder, b.Brush);
            // FallbackMeshWriters.WriteObj takes a path; adapt via temp file to
            // honor the Stream-based plugin seam.
            var tmp = Path.GetTempFileName() + ".obj";
            try
            {
                FallbackMeshWriters.WriteObj(builder.Build(), tmp);
                using var fs = File.OpenRead(tmp);
                fs.CopyTo(destination);
            }
            finally { File.Delete(tmp); }
        }
    }
}
