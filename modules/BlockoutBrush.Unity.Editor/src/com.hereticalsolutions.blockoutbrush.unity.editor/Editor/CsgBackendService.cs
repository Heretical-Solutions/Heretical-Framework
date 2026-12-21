using System.Collections.Generic;
using UnityEditor;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Wires the CSG backend toggle (EditorPrefs, set in the settings window)
    /// to the CsgBackendSelector. All editor CSG commands resolve through
    /// <see cref="Current"/>.
    /// </summary>
    [InitializeOnLoad]
    public static class CsgBackendService
    {
        public const string BackendPrefKey = "BlockoutBrush.CsgBackend";

        private static readonly CsgBackendSelector _selector = new CsgBackendSelector(
            new ICsgBackend[] { new BspCsgBackend(), new ManifoldCsgBackend() });

        static CsgBackendService()
        {
            _selector.Current = (ECsgBackendId)EditorPrefs.GetInt(BackendPrefKey, (int)ECsgBackendId.Bsp);
        }

        public static CsgBackendSelector Selector => _selector;

        /// <summary>Resolves the currently selected backend (falls back to BSP
        /// if the selected one is unavailable on this platform).</summary>
        public static ICsgBackend Current
        {
            get
            {
                _selector.Current = (ECsgBackendId)EditorPrefs.GetInt(BackendPrefKey, (int)ECsgBackendId.Bsp);
                try { return _selector.Resolve(_selector.Current); }
                catch (KernelException) { return _selector.Resolve(ECsgBackendId.Bsp); }
            }
        }
    }
}
