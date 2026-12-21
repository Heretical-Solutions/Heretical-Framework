using System;

namespace HereticalSolutions.AssetPipeline.VFS
{
    public class VFSInode : IVFSInode
    {
        public long Size { get; set; }

        public int Permissions { get; set; }

        public int Owner { get; set; }

        public DateTime CreatedTimestamp { get; set; }

        public DateTime ModifiedTimestamp { get; set; }

        public long DataOffset { get; set; }
    }
}
