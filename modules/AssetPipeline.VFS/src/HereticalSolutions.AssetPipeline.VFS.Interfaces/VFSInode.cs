using System;

namespace HereticalSolutions.AssetPipeline.VFS
{
    /// <summary>
    /// Inode for a single file inside a VFS.
    /// </summary>
    public interface IVFSInode
    {
        long Size { get; }

        int Permissions { get; }

        int Owner { get; }

        DateTime CreatedTimestamp { get; }

        DateTime ModifiedTimestamp { get; }

        long DataOffset { get; }
    }
}
