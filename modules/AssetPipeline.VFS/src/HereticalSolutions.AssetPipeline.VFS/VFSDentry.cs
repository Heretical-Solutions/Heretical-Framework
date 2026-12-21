using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.VFS
{
    public class VFSDentry : IVFSDentry
    {
        public string Name { get; set; }

        public long InodeIndex { get; set; }

        public bool IsDirectory { get; set; }

        public IVFSDentry Parent { get; set; }

        private readonly List<IVFSDentry> children = new List<IVFSDentry>();

        public IReadOnlyList<IVFSDentry> Children => children;

        public List<IVFSDentry> MutableChildren => children;
    }
}
