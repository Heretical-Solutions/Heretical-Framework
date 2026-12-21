using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

using HereticalSolutions.Math.Unity;

using V3 = System.Numerics.Vector3;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// SceneView toolbar overlay for the BlockoutBrush tool mode: toggle +
    /// sub-mode strip (TrenchBroom defaults 1..7 / C), per-shape params, and
    /// the numeric position/size bar for the active selection.
    /// </summary>
    [Overlay(typeof(SceneView), "heretical.blockoutbrush", "BlockoutBrush", defaultDisplay = false)]
    public sealed class BlockoutBrushOverlay : Overlay
    {
        private IMGUIContainer _imgui;

        public override VisualElement CreatePanelContent()
        {
            _imgui = new IMGUIContainer(OnOverlayGUI);
            BlockoutBrushToolMode.StateChanged += Repaint;
            return _imgui;
        }

        public override void OnWillBeDestroyed()
        {
            BlockoutBrushToolMode.StateChanged -= Repaint;
            base.OnWillBeDestroyed();
        }

        private void Repaint() => _imgui?.MarkDirtyRepaint();

        private void OnOverlayGUI()
        {
            EditorGUILayout.BeginHorizontal();

            var active = BlockoutBrushToolMode.IsActive;
            var toggled = GUILayout.Toggle(active, "Blockout", EditorStyles.toolbarButton,
                GUILayout.Width(64));
            if (toggled != active)
                BlockoutBrushToolMode.SetActive(toggled);

            using (new EditorGUI.DisabledScope(!active))
            {
                var mode = BlockoutBrushToolMode.SubMode;
                ModeButton(EToolSubMode.Select, "Sel", mode, 32);
                ModeButton(EToolSubMode.CreateBox, "Box", mode, 32);
                ModeButton(EToolSubMode.CreateCylinder, "Cyl", mode, 30);
                ModeButton(EToolSubMode.CreateWedge, "Wdg", mode, 34);
                ModeButton(EToolSubMode.CreateStair, "Stair", mode, 36);
                ModeButton(EToolSubMode.CreateArch, "Arch", mode, 36);
                ModeButton(EToolSubMode.Clip, "Clip", mode, 32);

                GUILayout.Label($"Grid {BlockoutBrushToolMode.Grid.Size:0.####}",
                    EditorStyles.miniLabel, GUILayout.Width(52));

                // Work plane (UX pass 2): Locked axis shown as YZ/XZ/XY,
                // Auto tracks the camera. Click cycles the axis; the Mode
                // button toggles Locked ↔ Auto.
                if (GUILayout.Button($"Plane {BlockoutBrushToolMode.WorkPlaneName()}",
                    EditorStyles.toolbarButton, GUILayout.Width(70)))
                    BlockoutBrushToolMode.CycleWorkPlane();
                bool isAuto = BlockoutBrushToolMode.WorkPlaneModeSetting
                    == EWorkPlaneMode.Auto;
                var autoToggled = GUILayout.Toggle(isAuto, "Auto",
                    EditorStyles.toolbarButton, GUILayout.Width(38));
                if (autoToggled != isAuto)
                    BlockoutBrushToolMode.ToggleWorkPlaneMode();

                // Snap toggle: shows the grid size while on so the snapping
                // behaviour is discoverable; hold Shift during any drag to
                // temporarily invert it (Hammer idiom).
                string snapLabel = BlockoutBrushToolMode.SnapEnabled
                    ? $"Snap {BlockoutBrushToolMode.Grid.Size:0.####}"
                    : "Snap Off";
                var snap = GUILayout.Toggle(BlockoutBrushToolMode.SnapEnabled,
                    new GUIContent(snapLabel, "Toggle grid snapping (G). Hold Shift during a drag to invert."),
                    EditorStyles.toolbarButton, GUILayout.Width(64));
                if (snap != BlockoutBrushToolMode.SnapEnabled)
                    BlockoutBrushToolMode.ToggleSnap();

                // Render mode cycle (VPT-4): Textured -> Flat -> Wireframe.
                string renderLabel = BlockoutBrushToolMode.RenderMode switch
                {
                    ERenderMode.Flat => "Flat",
                    ERenderMode.Wireframe => "Wire",
                    _ => "Tex",
                };
                if (GUILayout.Button(renderLabel, EditorStyles.toolbarButton, GUILayout.Width(40)))
                    BlockoutBrushToolMode.CycleRenderMode();
            }

            EditorGUILayout.EndHorizontal();

            if (!active)
                return;

            // Target: selected behaviour, else explicit assignment.
            var target = BlockoutBrushToolMode.ResolveTarget();
            EditorGUILayout.BeginHorizontal();
            var assigned = (BrushDocumentBehaviour)EditorGUILayout.ObjectField(
                BlockoutBrushToolMode.Target, typeof(BrushDocumentBehaviour),
                true, GUILayout.Width(180));
            if (assigned != BlockoutBrushToolMode.Target)
                BlockoutBrushToolMode.Target = assigned;
            if (target == null)
                GUILayout.Label("No BrushDocument targeted", EditorStyles.miniLabel);
            else
                GUILayout.Label(target.name, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            if (target == null)
                return;

            // Per-shape params.
            switch (BlockoutBrushToolMode.SubMode)
            {
                case EToolSubMode.CreateCylinder:
                    IntField("Sides", ref BlockoutBrushToolMode.CylinderSides, 3, 64);
                    break;
                case EToolSubMode.CreateStair:
                    IntField("Steps", ref BlockoutBrushToolMode.StairSteps, 1, 32);
                    break;
                case EToolSubMode.CreateArch:
                    IntField("Segments", ref BlockoutBrushToolMode.ArchSegments, 1, 32);
                    FloatField("Thickness", ref BlockoutBrushToolMode.ArchThickness,
                        BlockoutBrushToolMode.Grid.Size * 0.25f, 1024f);
                    break;
                case EToolSubMode.Clip:
                    GUILayout.Label("Click 2 pts (ctrl: 3rd) · Tab keep side · Enter commit · Esc cancel",
                        EditorStyles.miniLabel);
                    break;
            }

            // Numeric bar (GEO-8): position/size of the active selection.
            if (BlockoutBrushToolMode.SubMode == EToolSubMode.Select
                && BlockoutBrushToolMode.ActiveBrush != null
                && BlockoutBrushToolMode.ActiveBrush.Brush != null)
            {
                var brush = BlockoutBrushToolMode.ActiveBrush.Brush;
                var bounds = Measurement.Measure(brush);

                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                var min = EditorGUILayout.Vector3Field("Pos", bounds.Min.ToUnity(),
                    GUILayout.MinWidth(220));
                var size = EditorGUILayout.Vector3Field("Size", (bounds.Max - bounds.Min).ToUnity(),
                    GUILayout.MinWidth(220));
                if (EditorGUI.EndChangeCheck())
                {
                    var newMin = min.ToNumerics();
                    var newSize = size.ToNumerics();

                    Brush edited = null;
                    if (newMin != bounds.Min)
                        edited = BlockoutBrushToolMode.MoveBrushTo(brush, newMin);
                    else if (newSize != bounds.Max - bounds.Min)
                        edited = BlockoutBrushToolMode.ResizeBrush(brush, newSize);

                    if (edited != null)
                        BlockoutBrushToolMode.CommitSetBrush(
                            target, BlockoutBrushToolMode.ActiveBrush, edited, "Numeric transform");
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private static void ModeButton(EToolSubMode mode, string label, EToolSubMode current, float width)
        {
            // Deterministic single-click switch (UX pass 2): tint the current
            // mode instead of relying on Toggle state, and call SetSubMode
            // unconditionally — it cancels drags, clears the face/vertex
            // sub-selection and repaints even when the mode is unchanged.
            var previousBackground = GUI.backgroundColor;
            if (current == mode)
                GUI.backgroundColor = new Color(0.65f, 0.85f, 1f);
            bool pressed = GUILayout.Toggle(current == mode, label, EditorStyles.toolbarButton,
                GUILayout.Width(width));
            GUI.backgroundColor = previousBackground;
            // Toggle returns the checked state, which is true for the current
            // mode every repaint — only switch on an actual GUI change.
            if (GUI.changed && pressed && current != mode)
                BlockoutBrushToolMode.SetSubMode(mode);
        }

        private static void IntField(string label, ref int value, int min, int max)
        {
            EditorGUILayout.BeginHorizontal();
            int next = EditorGUILayout.IntField(label, value, GUILayout.Width(180));
            value = Mathf.Clamp(next, min, max);
            EditorGUILayout.EndHorizontal();
        }

        private static void FloatField(string label, ref float value, float min, float max)
        {
            EditorGUILayout.BeginHorizontal();
            float next = EditorGUILayout.FloatField(label, value, GUILayout.Width(180));
            value = Mathf.Clamp(next, min, max);
            EditorGUILayout.EndHorizontal();
        }
    }
}
