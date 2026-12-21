using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// BlockoutBrush settings: CSG backend toggle (BSP <-> Manifold).
    /// </summary>
    public sealed class BlockoutBrushSettingsWindow : EditorWindow
    {
        

        [MenuItem("Tools/BlockoutBrush/Settings")]
        public static void Open() => GetWindow<BlockoutBrushSettingsWindow>("BlockoutBrush");

        private void OnGUI()
        {
            var current = (ECsgBackendId)EditorPrefs.GetInt(CsgBackendService.BackendPrefKey, (int)ECsgBackendId.Bsp);
            var next = (ECsgBackendId)EditorGUILayout.EnumPopup("CSG Backend", current);
            if (next != current)
            {
                EditorPrefs.SetInt(CsgBackendService.BackendPrefKey, (int)next);
                Debug.Log($"[BlockoutBrush] CSG backend set to {next}.");
            }
            EditorGUILayout.HelpBox(
                "BSP (built-in, default) preserves planes and texture axes natively. " +
                "Manifold (native) is opt-in and needs the linux-x64 libmanifoldc plugin; " +
                "if it is missing the selector falls back to BSP.", MessageType.Info);
        }
    }
}
