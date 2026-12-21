using System.Collections.Generic;
using System.Linq;

namespace HereticalSolutions.BlockoutBrush.IO
{
    /// <summary>Extensible exporter/importer plugin registry.</summary>
    public sealed class ExporterRegistry
    {
        private readonly List<IDocumentExporter> _exporters = new List<IDocumentExporter>();
        private readonly List<IDocumentImporter> _importers = new List<IDocumentImporter>();

        public void Register(IDocumentExporter exporter) => _exporters.Add(exporter);
        public void Register(IDocumentImporter importer) => _importers.Add(importer);

        public IDocumentExporter FindExporter(string fileExtension)
            => _exporters.FirstOrDefault(e => e.FileExtension == fileExtension);

        public IDocumentImporter FindImporter(string fileExtension)
            => _importers.FirstOrDefault(i => i.FileExtension == fileExtension);

        public IReadOnlyList<IDocumentExporter> Exporters => _exporters;
        public IReadOnlyList<IDocumentImporter> Importers => _importers;
    }
}
