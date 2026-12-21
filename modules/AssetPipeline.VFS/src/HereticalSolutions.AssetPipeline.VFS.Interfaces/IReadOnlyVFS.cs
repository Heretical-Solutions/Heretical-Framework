using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.AssetPipeline.VFS
{
    /// <summary>
    /// Read-only view over a virtual file system.
    /// </summary>
    public interface IReadOnlyVFS
    {
        string Name { get; }

        bool IsMounted { get; }

        IVFSHeader Header { get; }

        IVFSDentry Root { get; }

        bool FileExists(string path);

        bool DirectoryExists(string path);

        bool TryGetFile(string path, out IVFSInode inode);

        bool TryGetDentry(string path, out IVFSDentry dentry);

        IReadOnlyList<IVFSDentry> ListDirectory(string path);

        IReadOnlyList<string> GetFiles(string path, string searchPattern);

        IReadOnlyList<string> GetDirectories(string path, string searchPattern);

        /// <summary>
        /// Reads the full file contents into a new byte array.
        /// </summary>
        bool TryReadAllBytes(string path, out byte[] data);

        /// <summary>
        /// Opens a streaming read over the file. Caller disposes the stream.
        /// </summary>
        bool TryOpenRead(string path, out Stream stream);
    }
}
