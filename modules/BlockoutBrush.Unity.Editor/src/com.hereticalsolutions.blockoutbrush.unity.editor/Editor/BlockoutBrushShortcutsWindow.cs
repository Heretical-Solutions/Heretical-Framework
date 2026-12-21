using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Shortcut remap window: lists the tool mode bindings, "Remap"
    /// captures the next key press, changes persist via EditorPrefs.
    /// </summary>
    public sealed class BlockoutBrushShortcutsWindow : EditorWindow
    {
        private BlockoutBrushShortcuts.EAction? _capturing;

        private Vector2 _scroll;

        [MenuItem("Tools/BlockoutBrush/Shortcuts")]
        public static void Open()
        {
            GetWindow<BlockoutBrushShortcutsWindow>("Brush Shortcuts");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("BlockoutBrush shortcuts", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                _capturing.HasValue
                    ? $"Press a key for {_capturing.Value} (Escape cancels)."
                    : "Click Remap, then press the new key.",
                MessageType.Info);

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;

                foreach (var pair in BlockoutBrushShortcuts.Bindings)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(pair.Key.ToString(), GUILayout.Width(140));
                        EditorGUILayout.LabelField(pair.Value.ToString());
                        GUI.enabled = !_capturing.HasValue;
                        if (GUILayout.Button("Remap", GUILayout.Width(70)))
                            _capturing = pair.Key;
                        GUI.enabled = true;
                    }
                }
            }

            if (GUILayout.Button("Reset to defaults"))
            {
                BlockoutBrushShortcuts.ResetToDefaults();
                _capturing = null;
            }

            if (_capturing.HasValue && Event.current.type == EventType.KeyDown)
            {
                var e = Event.current;
                if (e.keyCode == KeyCode.Escape)
                {
                    _capturing = null;
                }
                else if (e.keyCode != KeyCode.None)
                {
                    BlockoutBrushShortcuts.SetBinding(
                        _capturing.Value,
                        new BlockoutBrushShortcuts.Binding(e.keyCode, e.control, e.shift, e.alt));
                    _capturing = null;
                }
                e.Use();
                Repaint();
            }
        }
    }
}
