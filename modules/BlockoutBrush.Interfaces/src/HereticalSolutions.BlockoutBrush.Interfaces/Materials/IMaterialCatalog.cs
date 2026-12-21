using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    public struct MaterialInfo
    {
        public string Id;
        public string DisplayName;
        public string Folder;      // grouping (TEX-1)
        public string ThumbnailKey;
    }

    /// <summary>
    /// Plugin seam for material sources. Unity adapter enumerates project
    /// textures/materials; standalone adapter scans a folder.
    /// </summary>
    public interface IMaterialCatalog
    {
        IEnumerable<MaterialInfo> All { get; }
        bool TryGet(string id, out MaterialInfo info);
        IEnumerable<MaterialInfo> Search(string query, string folder = null);
    }
}
