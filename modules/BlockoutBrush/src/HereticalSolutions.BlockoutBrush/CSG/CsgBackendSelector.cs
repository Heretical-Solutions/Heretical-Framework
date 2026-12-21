using System;
using System.Collections.Generic;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Default selector over all registered backends. The host
    /// persists <see cref="Current"/> (EditorPrefs in Unity).</summary>
    public sealed class CsgBackendSelector : ICsgBackendSelector
    {
        private readonly Dictionary<ECsgBackendId, ICsgBackend> _backends
            = new Dictionary<ECsgBackendId, ICsgBackend>();

        public ECsgBackendId Current { get; set; } = ECsgBackendId.Bsp;

        public CsgBackendSelector(IEnumerable<ICsgBackend> backends)
        {
            foreach (var b in backends) _backends[b.Id] = b;
        }

        public ICsgBackend Resolve(ECsgBackendId id)
        {
            if (!_backends.TryGetValue(id, out var backend))
                throw new KernelException($"CSG backend not registered: {id}");
            if (!backend.IsAvailable)
                throw new KernelException($"CSG backend unavailable on this platform: {backend.DisplayName}");
            return backend;
        }

        public IReadOnlyCollection<ICsgBackend> All => _backends.Values;
    }
}
