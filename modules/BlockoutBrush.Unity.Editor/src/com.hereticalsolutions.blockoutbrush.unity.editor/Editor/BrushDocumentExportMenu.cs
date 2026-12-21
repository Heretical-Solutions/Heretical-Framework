using System.IO;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.BlockoutBrush.IO;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Tools/BlockoutBrush/Export… — exports the selected BrushDocumentAsset
    /// through the ExporterRegistry with all built-in exporters
    /// registered (Bmap / Valve 220 / OBJ / GLB).
    /// </summary>
    public static class BrushDocumentExportMenu
    {
        [MenuItem("Tools/BlockoutBrush/Export Selected Document…", false, 0)]
        private static void ExportSelected()
        {
            if (Selection.activeObject is not BrushDocumentAsset asset)
            {
                EditorUtility.DisplayDialog(
                    "BlockoutBrush Export",
                    "Select a BrushDocumentAsset first.",
                    "OK");
                return;
            }

            var registry = CreateRegistry();

            string path = EditorUtility.SaveFilePanel(
                "Export blockout document",
                Application.dataPath,
                asset.name,
                string.Empty);
            if (string.IsNullOrEmpty(path))
                return;

            string extension = Path.GetExtension(path).ToLowerInvariant();

            var exporter = registry.FindExporter(extension);
            if (exporter == null)
            {
                // Default to the native format when no/unknown extension.
                extension = ".bmap";
                path = Path.ChangeExtension(path, "bmap");
                exporter = registry.FindExporter(extension);
            }

            try
            {
                using var stream = File.Create(path);
                exporter.Export(asset.Load(), stream);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[BlockoutBrush] Export failed: {e}");
                EditorUtility.DisplayDialog(
                    "BlockoutBrush Export",
                    $"Export failed:\n{e.Message}",
                    "OK");
                return;
            }

            Debug.Log($"[BlockoutBrush] Exported '{asset.name}' via '{exporter.Id}' to {path}");
            EditorUtility.RevealInFinder(path);
        }

        [MenuItem("Tools/BlockoutBrush/Export Selected Document…", true)]
        private static bool ExportSelectedValidate()
            => Selection.activeObject is BrushDocumentAsset;

        public static ExporterRegistry CreateRegistry()
        {
            var registry = new ExporterRegistry();
            registry.Register(new BmapExporter());
            registry.Register(new BmapImporter());
            registry.Register(new Valve220Exporter());
            registry.Register(new MapImporter());
            registry.Register(new ObjExporter());
            registry.Register(new GlbExporter());
            return registry;
        }
    }
}
