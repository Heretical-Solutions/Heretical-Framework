using System.IO;

namespace HereticalSolutions.AssetPipeline.VFS
{
    /// <summary>
    /// Serializes and deserializes a VFS to/from an archive file on disk
    /// or a stream. The archive layout is: header, inode region,
    /// dentry region, data region — all packed into one blob.
    /// </summary>
    public interface IVFSPersistence
    {
        void Save(IVFS vfs, string path);

        void Save(IVFS vfs, Stream output);

        IVFS Load(string path, string vfsName = null);

        IVFS Load(Stream input, string vfsName = null);
    }
}
