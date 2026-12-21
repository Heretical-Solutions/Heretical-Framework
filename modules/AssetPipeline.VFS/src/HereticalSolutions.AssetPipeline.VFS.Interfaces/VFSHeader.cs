using System;

namespace HereticalSolutions.AssetPipeline.VFS
{
    /// <summary>
    /// Header located at the top of a VFS super block.
    /// Contains metadata about the file system.
    /// </summary>
    public interface IVFSHeader
    {
        long TotalSize { get; }

        long BlockSize { get; }

        long InodeCount { get; }

        long DentryCount { get; }

        long InodeRegionOffset { get; }

        long DentryRegionOffset { get; }

        long DataRegionOffset { get; }
    }
}
