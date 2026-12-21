using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.VFS
{
    /// <summary>
    /// Directory entry. Forms a B+ tree through parent/child links.
    /// </summary>
    public interface IVFSDentry
    {
        string Name { get; }

        long InodeIndex { get; }

        bool IsDirectory { get; }

        IVFSDentry Parent { get; }

        IReadOnlyList<IVFSDentry> Children { get; }
    }
}
