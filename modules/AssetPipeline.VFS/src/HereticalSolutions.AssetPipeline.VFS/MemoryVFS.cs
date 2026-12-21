using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.VFS
{
    /// <summary>
    /// In-memory virtual file system. The backing super block is a growable
    /// byte array; inodes and dentries live in managed structures. Files are
    /// stored contiguously in the data region; writes may compact/append.
    /// </summary>
    public class MemoryVFS : IVFS
    {
        private const string Separator = "/";

        private readonly List<VFSInode> inodes = new List<VFSInode>();

        private readonly List<VFSInode> directoryInodes = new List<VFSInode>();

        private readonly List<VFSDentry> dentries = new List<VFSDentry>();

        private byte[] dataBlob;

        private long dataLength;

        private readonly VFSHeader header;

        private VFSDentry root;

        public string Name { get; }

        public bool IsMounted { get; private set; }

        public IVFSHeader Header => header;

        IVFSDentry IReadOnlyVFS.Root => root;

        public IVFSDentry Root => root;

        public long TotalBytesUsed => dataLength;

        public long TotalCapacity => dataBlob?.LongLength ?? 0;

        public MemoryVFS(
            string name,
            long initialCapacity = 4096,
            long blockSize = 64)
        {
            Name = name ?? string.Empty;
            dataBlob = new byte[Math.Max(initialCapacity, 1)];
            header = new VFSHeader
            {
                BlockSize = Math.Max(blockSize, 1),
                TotalSize = dataBlob.LongLength,
            };

            root = new VFSDentry
            {
                Name = string.Empty,
                IsDirectory = true,
                InodeIndex = -1,
                Parent = null,
            };
            dentries.Add(root);
            header.DentryCount = dentries.Count;

            IsMounted = true;
        }

        #region Path helpers

        private static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path))
                return Separator;

            path = path.Replace('\\', '/');
            if (!path.StartsWith(Separator, StringComparison.Ordinal))
                path = Separator + path;

            while (path.Length > 1 && path.EndsWith(Separator, StringComparison.Ordinal))
                path = path.Substring(0, path.Length - 1);

            return path == string.Empty ? Separator : path;
        }

        private static IReadOnlyList<string> Split(string path)
        {
            var parts = new List<string>();
            foreach (var raw in path.Split('/'))
            {
                if (string.IsNullOrEmpty(raw))
                    continue;
                parts.Add(raw);
            }
            return parts;
        }

        #endregion

        #region Navigation

        public bool FileExists(string path)
            => TryGetFile(path, out _);

        public bool DirectoryExists(string path)
            => TryGetDentry(path, out _) && TryGetDentry(path, out var d) && d.IsDirectory;

        public bool TryGetFile(string path, out IVFSInode inode)
        {
            inode = default;
            if (!TryGetDentry(path, out var dentry) || dentry.IsDirectory)
                return false;
            if (dentry.InodeIndex < 0 || dentry.InodeIndex >= inodes.Count)
                return false;
            inode = inodes[(int)dentry.InodeIndex];
            return true;
        }

        public bool TryGetDentry(string path, out IVFSDentry dentry)
        {
            dentry = null;
            var norm = Normalize(path);
            if (norm == Separator)
            {
                dentry = root;
                return true;
            }

            var parts = Split(norm);
            var current = root;
            foreach (var part in parts)
            {
                var next = FindChild(current, part);
                if (next == null)
                    return false;
                current = next;
            }
            dentry = current;
            return true;
        }

        private static VFSDentry FindChild(IVFSDentry parent, string name)
        {
            foreach (var child in parent.Children)
            {
                if (child.Name == name)
                    return (VFSDentry)child;
            }
            return null;
        }

        public IReadOnlyList<IVFSDentry> ListDirectory(string path)
        {
            var result = new List<IVFSDentry>();
            if (!TryGetDentry(path, out var dentry) || !dentry.IsDirectory)
                return result;
            foreach (var child in dentry.Children)
                result.Add(child);
            return result;
        }

        public IReadOnlyList<string> GetFiles(string path, string searchPattern)
            => SearchEntries(path, searchPattern, true);

        public IReadOnlyList<string> GetDirectories(string path, string searchPattern)
            => SearchEntries(path, searchPattern, false);

        private IReadOnlyList<string> SearchEntries(
            string path,
            string searchPattern,
            bool files)
        {
            var result = new List<string>();
            if (!TryGetDentry(path, out var dentry) || !dentry.IsDirectory)
                return result;

            var pattern = string.IsNullOrEmpty(searchPattern) ? "*" : searchPattern;
            foreach (var child in dentry.Children)
            {
                if (child.IsDirectory == files)
                    continue;
                if (!GlobMatch(pattern, child.Name))
                    continue;
                result.Add(JoinPath(path, child.Name));
            }
            return result;
        }

        private static bool GlobMatch(string pattern, string name)
        {
            if (pattern == "*")
                return true;
            if (string.IsNullOrEmpty(pattern))
                return true;

            var regex = "^" + System.Text.RegularExpressions.Regex.Escape(pattern)
                .Replace("\\*", ".*")
                .Replace("\\?", ".") + "$";
            return System.Text.RegularExpressions.Regex.IsMatch(
                name,
                regex,
                System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        }

        private static string JoinPath(string parent, string child)
        {
            var p = Normalize(parent);
            if (p == Separator)
                return Separator + child;
            return p + Separator + child;
        }

        #endregion

        #region Read

        public bool TryReadAllBytes(string path, out byte[] data)
        {
            data = null;
            if (!TryGetFile(path, out var inode))
                return false;
            var concrete = (VFSInode)inode;
            data = new byte[concrete.Size];
            if (concrete.Size > 0)
            {
                Array.Copy(dataBlob, concrete.DataOffset, data, 0, concrete.Size);
            }
            return true;
        }

        public bool TryOpenRead(string path, out Stream stream)
        {
            stream = null;
            if (!TryGetFile(path, out var inode))
                return false;
            var concrete = (VFSInode)inode;
            stream = new VFSReadStream(dataBlob, concrete.DataOffset, concrete.Size);
            return true;
        }

        #endregion

        #region Write

        public bool TryCreateDirectory(string path, out IVFSDentry dentry)
        {
            dentry = null;
            var norm = Normalize(path);
            var parts = Split(norm);
            if (parts.Count == 0)
            {
                dentry = root;
                return true;
            }

            var current = root;
            for (int i = 0; i < parts.Count; i++)
            {
                var child = FindChild(current, parts[i]);
                if (child == null)
                {
                    var dir = new VFSDentry
                    {
                        Name = parts[i],
                        IsDirectory = true,
                        InodeIndex = -1,
                        Parent = current,
                    };
                    current.MutableChildren.Add(dir);
                    dentries.Add(dir);
                    current = dir;
                }
                else
                {
                    if (!child.IsDirectory)
                        return false;
                    current = child;
                }
            }
            dentry = current;
            header.DentryCount = dentries.Count;
            return true;
        }

        public bool TryCreateFile(string path, out IVFSInode inode)
        {
            inode = default;
            var norm = Normalize(path);
            var (parentPath, name) = SplitParent(norm);
            if (!TryCreateDirectory(parentPath, out var parentDentry))
                return false;
            if (FindChild(parentDentry, name) != null)
                return false;

            var newInode = new VFSInode
            {
                Size = 0,
                DataOffset = dataLength,
                CreatedTimestamp = DateTime.UtcNow,
                ModifiedTimestamp = DateTime.UtcNow,
            };
            inodes.Add(newInode);

            var fileDentry = new VFSDentry
            {
                Name = name,
                IsDirectory = false,
                InodeIndex = inodes.Count - 1,
                Parent = parentDentry,
            };
            ((VFSDentry)parentDentry).MutableChildren.Add(fileDentry);
            dentries.Add(fileDentry);

            header.InodeCount = inodes.Count;
            header.DentryCount = dentries.Count;
            inode = newInode;
            return true;
        }

        public bool TryWriteAllBytes(string path, byte[] data)
        {
            if (!TryGetDentry(path, out var existing) || existing.IsDirectory)
            {
                if (!TryCreateFile(path, out _))
                    return false;
            }

            if (!TryGetFile(path, out var inode))
                return false;

            var concrete = (VFSInode)inode;
            data = data ?? Array.Empty<byte>();

            EnsureCapacity(dataLength + data.Length);

            // Append at the end of the used data region; old slot becomes dead space.
            // (Simplest correct strategy; compaction deferred.)
            concrete.DataOffset = dataLength;
            concrete.Size = data.Length;
            if (data.Length > 0)
            {
                Array.Copy(data, 0, dataBlob, dataLength, data.Length);
            }
            dataLength += data.Length;
            concrete.ModifiedTimestamp = DateTime.UtcNow;
            header.TotalSize = dataBlob.LongLength;
            return true;
        }

        public bool TryOpenWrite(string path, out Stream stream)
        {
            stream = null;
            if (!TryGetFile(path, out var inode))
            {
                if (!TryCreateFile(path, out inode))
                    return false;
            }
            // Provide a stream that buffers and commits on dispose.
            stream = new VFSWriteStream(this, path);
            return true;
        }

        private void EnsureCapacity(long required)
        {
            if (dataBlob.LongLength >= required)
                return;
            long newCapacity = dataBlob.LongLength;
            while (newCapacity < required)
                newCapacity *= 2;
            var newBlob = new byte[newCapacity];
            Array.Copy(dataBlob, 0, newBlob, 0, dataLength);
            dataBlob = newBlob;
        }

        #endregion

        #region Delete / Move / Copy / Rename

        public bool TryDeleteFile(string path)
        {
            if (!TryGetDentry(path, out var dentry) || dentry.IsDirectory)
                return false;
            return RemoveDentry((VFSDentry)dentry);
        }

        public bool TryDeleteDirectory(string path, bool recursive)
        {
            if (!TryGetDentry(path, out var dentry) || !dentry.IsDirectory)
                return false;
            var dir = (VFSDentry)dentry;
            if (dir.Children.Count > 0 && !recursive)
                return false;

            if (recursive)
            {
                // Snapshot to avoid mutation during enumeration.
                var snapshot = new List<IVFSDentry>(dir.Children);
                foreach (var child in snapshot)
                {
                    var childPath = JoinPath(path, child.Name);
                    if (child.IsDirectory)
                        TryDeleteDirectory(childPath, true);
                    else
                        TryDeleteFile(childPath);
                }
            }
            return RemoveDentry(dir);
        }

        private bool RemoveDentry(VFSDentry dentry)
        {
            if (dentry == root)
                return false;
            var parent = (VFSDentry)dentry.Parent;
            if (parent == null)
                return false;
            parent.MutableChildren.Remove(dentry);
            dentries.Remove(dentry);
            header.DentryCount = dentries.Count;
            return true;
        }

        public bool TryMoveFile(string sourcePath, string destinationPath)
        {
            if (!TryGetDentry(sourcePath, out var src) || src.IsDirectory)
                return false;
            var (destParent, destName) = SplitParent(Normalize(destinationPath));
            if (!TryCreateDirectory(destParent, out var parentDentry))
                return false;
            if (FindChild(parentDentry, destName) != null)
                return false;

            var srcConcrete = (VFSDentry)src;
            ((VFSDentry)srcConcrete.Parent).MutableChildren.Remove(srcConcrete);
            srcConcrete.Parent = parentDentry;
            srcConcrete.Name = destName;
            ((VFSDentry)parentDentry).MutableChildren.Add(srcConcrete);
            return true;
        }

        public bool TryMoveDirectory(string sourcePath, string destinationPath)
        {
            if (!TryGetDentry(sourcePath, out var src) || !src.IsDirectory)
                return false;
            if (src == root)
                return false;
            var (destParent, destName) = SplitParent(Normalize(destinationPath));
            if (!TryCreateDirectory(destParent, out var parentDentry))
                return false;
            if (FindChild(parentDentry, destName) != null)
                return false;

            var srcConcrete = (VFSDentry)src;
            ((VFSDentry)srcConcrete.Parent).MutableChildren.Remove(srcConcrete);
            srcConcrete.Parent = parentDentry;
            srcConcrete.Name = destName;
            ((VFSDentry)parentDentry).MutableChildren.Add(srcConcrete);
            return true;
        }

        public bool TryCopyFile(string sourcePath, string destinationPath)
        {
            if (!TryReadAllBytes(sourcePath, out var data))
                return false;
            if (!TryCreateFile(destinationPath, out _))
                return false;
            return TryWriteAllBytes(destinationPath, data);
        }

        public bool TryRename(string path, string newName)
        {
            if (!TryGetDentry(path, out var dentry) || dentry == root)
                return false;
            var concrete = (VFSDentry)dentry;
            var parent = (VFSDentry)concrete.Parent;
            if (parent == null)
                return false;
            if (FindChild(parent, newName) != null)
                return false;
            concrete.Name = newName;
            return true;
        }

        #endregion

        #region Parent split

        private static (string parent, string name) SplitParent(string normalizedPath)
        {
            var parts = Split(normalizedPath);
            if (parts.Count == 0)
                return (Separator, string.Empty);
            var name = parts[parts.Count - 1];
            var parentParts = new List<string>();
            for (int i = 0; i < parts.Count - 1; i++)
                parentParts.Add(parts[i]);
            var parent = parentParts.Count == 0 ? Separator : Separator + string.Join(Separator, parentParts);
            return (parent, name);
        }

        #endregion

        #region Streams

        private sealed class VFSReadStream : Stream
        {
            private readonly byte[] source;
            private readonly long sourceOffset;
            private readonly long length;
            private long position;

            public VFSReadStream(byte[] source, long offset, long length)
            {
                this.source = source;
                this.sourceOffset = offset;
                this.length = length;
            }

            public override bool CanRead => true;
            public override bool CanSeek => true;
            public override bool CanWrite => false;
            public override long Length => length;

            public override long Position
            {
                get => position;
                set => position = value;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (position >= length)
                    return 0;
                int toRead = (int)Math.Min(count, length - position);
                Array.Copy(source, sourceOffset + position, buffer, offset, toRead);
                position += toRead;
                return toRead;
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                position = origin switch
                {
                    SeekOrigin.Begin => offset,
                    SeekOrigin.Current => position + offset,
                    SeekOrigin.End => length + offset,
                    _ => position,
                };
                return position;
            }

            public override void Flush() { }
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        private sealed class VFSWriteStream : MemoryStream
        {
            private readonly MemoryVFS vfs;
            private readonly string path;
            private bool committed;

            public VFSWriteStream(MemoryVFS vfs, string path)
            {
                this.vfs = vfs;
                this.path = path;
            }

            protected override void Dispose(bool disposing)
            {
                if (!committed && disposing)
                {
                    vfs.TryWriteAllBytes(path, ToArray());
                    committed = true;
                }
                base.Dispose(disposing);
            }
        }

        #endregion

        #region Introspection (for persistence)

        internal IReadOnlyList<VFSInode> Inodes => inodes;

        internal IReadOnlyList<VFSDentry> Dentries => dentries;

        internal byte[] DataBlob => dataBlob;

        internal long DataLength => dataLength;

        internal VFSDentry RootDentry => root;

        internal void SetData(byte[] blob, long length)
        {
            dataBlob = blob;
            dataLength = length;
            header.TotalSize = blob.LongLength;
        }

        internal void RebuildIndexes(
            List<VFSInode> newInodes,
            List<VFSDentry> newDentries,
            VFSDentry newRoot)
        {
            inodes.Clear();
            inodes.AddRange(newInodes);
            dentries.Clear();
            dentries.AddRange(newDentries);
            header.InodeCount = inodes.Count;
            header.DentryCount = dentries.Count;
            root = newRoot;
            RebuildParentLinks(root);
        }

        private static void RebuildParentLinks(VFSDentry node)
        {
            foreach (VFSDentry child in node.MutableChildren)
            {
                child.Parent = node;
                RebuildParentLinks(child);
            }
        }

        #endregion
    }
}
