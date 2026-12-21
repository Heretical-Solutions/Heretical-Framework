using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.AssetPipeline.VFS
{
    /// <summary>
    /// Mutable virtual file system. Allows creating/deleting/moving files
    /// and directories as well as writing file contents. The backing blob
    /// grows to accommodate writes.
    /// </summary>
    public interface IVFS : IReadOnlyVFS
    {
        bool TryCreateDirectory(string path, out IVFSDentry dentry);

        bool TryCreateFile(string path, out IVFSInode inode);

        bool TryWriteAllBytes(string path, byte[] data);

        bool TryOpenWrite(string path, out Stream stream);

        bool TryDeleteFile(string path);

        bool TryDeleteDirectory(string path, bool recursive);

        bool TryMoveFile(string sourcePath, string destinationPath);

        bool TryMoveDirectory(string sourcePath, string destinationPath);

        bool TryCopyFile(string sourcePath, string destinationPath);

        bool TryRename(string path, string newName);

        long TotalBytesUsed { get; }

        long TotalCapacity { get; }
    }
}
