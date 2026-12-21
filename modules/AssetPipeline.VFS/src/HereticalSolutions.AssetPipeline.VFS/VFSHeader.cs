using System;

namespace HereticalSolutions.AssetPipeline.VFS
{
    public class VFSHeader : IVFSHeader
    {
        public long TotalSize { get; set; }

        public long BlockSize { get; set; }

        public long InodeCount { get; set; }

        public long DentryCount { get; set; }

        public long InodeRegionOffset { get; set; }

        public long DentryRegionOffset { get; set; }

        public long DataRegionOffset { get; set; }
    }
}
