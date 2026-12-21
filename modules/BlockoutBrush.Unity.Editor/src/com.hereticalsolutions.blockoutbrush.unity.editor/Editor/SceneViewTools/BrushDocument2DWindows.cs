using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.Math.Unity;

using V3 = System.Numerics.Vector3;
using M4 = System.Numerics.Matrix4x4;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Orthographic 2D view of a BrushDocument: wireframe
    /// rendering of wound polygons on the view plane, grid, drag-rectangle
    /// box create, and drag-move of brushes on the view plane. IMGUI canvas.
    /// </summary>
    public abstract class BrushDocument2DWindow : EditorWindow
    {
        protected abstract int HorizontalAxis { get; } // 0=X 1=Y 2=Z
        protected abstract int VerticalAxis { get; }
        protected abstract string ViewName { get; }

        private float _pixelsPerUnit = 32f;
        private Vector2 _pan;
        private bool _dragging;
        private Vector2 _dragStartGui;
        private Vector2 _dragCurrentGui;
        private bool _moved;

        private static readonly Color GridColor = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color WireColor = new Color(0.7f, 0.7f, 0.7f);
        private static readonly Color SelectionColor = new Color(1f, 0.85f, 0.1f);
        private static readonly Color DragColor = new Color(0.3f, 1f, 0.5f);

        protected void OnGUI()
        {
            var target = BlockoutBrushToolMode.ResolveTarget();
            var session = BlockoutBrushToolMode.GetSession(target);

            if (session == null)
            {
                EditorGUILayout.HelpBox("No BrushDocument targeted (select a BrushDocumentBehaviour).",
                    MessageType.Info);
                return;
            }

            var canvas = new Rect(0f, 0f, position.width, position.height - 22f);

            var e = Event.current;
            HandleInput(canvas, e, target);
            Draw(canvas, session);

            // Status bar.
            GUILayout.BeginHorizontal(GUILayout.Height(20f));
            GUILayout.Label($" {ViewName}  ·  Grid {BlockoutBrushToolMode.Grid.Size:0.####}"
                + "  ·  LMB drag: create box  ·  drag brush: move", EditorStyles.miniLabel);
            GUILayout.EndHorizontal();

            if (e.type == EventType.MouseDrag || e.type == EventType.MouseUp
                || e.type == EventType.ScrollWheel)
                Repaint();
        }

        #region Input

        private void HandleInput(Rect canvas, Event e, BrushDocumentBehaviour target)
        {
            if (!canvas.Contains(e.mousePosition) && !_dragging)
                return;

            switch (e.type)
            {
                case EventType.ScrollWheel:
                    _pixelsPerUnit = Mathf.Clamp(
                        _pixelsPerUnit * (e.delta.y > 0f ? 1f / 1.1f : 1.1f), 2f, 512f);
                    e.Use();
                    break;

                case EventType.MouseDown:
                    if (e.button == 0 && canvas.Contains(e.mousePosition))
                    {
                        _dragging = true;
                        _moved = false;
                        _dragStartGui = e.mousePosition;
                        _dragCurrentGui = e.mousePosition;
                        e.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (_dragging)
                    {
                        _dragCurrentGui = e.mousePosition;
                        if ((e.mousePosition - _dragStartGui).sqrMagnitude > 9f)
                            _moved = true;
                        e.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (_dragging && e.button == 0)
                    {
                        _dragging = false;
                        e.Use();
                        if (_moved)
                            CommitDrag(target);
                        else
                        {
                            // Plain click: select brush under the cursor.
                            var picked = HitTest(session_safe(target), e.mousePosition);
                            BlockoutBrushToolMode.ClearSelection();
                            if (picked != null)
                            {
                                BlockoutBrushToolMode.SelectedBrushes.Add(picked);
                                BlockoutBrushToolMode.ActiveBrush = picked;
                            }
                        }
                    }
                    break;
            }
        }

        private static BlockoutBrushToolMode.Session session_safe(BrushDocumentBehaviour target)
            => BlockoutBrushToolMode.GetSession(target);

        /// <summary>Drag end: move an existing brush if the drag started on
        /// one; otherwise create a box in the view rect (full grid-sized
        /// extent on the off axis, anchored at the plane origin).</summary>
        private void CommitDrag(BrushDocumentBehaviour target)
        {
            var session = BlockoutBrushToolMode.GetSession(target);

            var startBrush = HitTest(session, _dragStartGui);
            if (startBrush != null && startBrush.Brush != null)
            {
                var a = GuiToWorld(_dragStartGui);
                var b = GuiToWorld(_dragCurrentGui);
                var delta = BlockoutBrushToolMode.Grid.Snap(b - a);
                if (delta.LengthSquared() > 1e-12f)
                {
                    var moved = startBrush.Brush.Transformed(M4.CreateTranslation(delta));
                    if (ConvexityValidator.IsValid(moved))
                        BlockoutBrushToolMode.CommitSetBrush(target, startBrush, moved, "Move brush");
                }
                return;
            }

            // Create: rect in view plane, off axis spans one grid unit around 0.
            var wa = BlockoutBrushToolMode.Grid.Snap(GuiToWorld(_dragStartGui));
            var wb = BlockoutBrushToolMode.Grid.Snap(GuiToWorld(_dragCurrentGui));
            BlockoutBrushToolMode.CommitCreate(target, wa, wb, EToolSubMode.CreateBox);
        }

        private BrushNode HitTest(BlockoutBrushToolMode.Session session, Vector2 gui)
        {
            if (session == null)
                return null;
            foreach (var node in session.Document.AllNodes())
            {
                if (node is not BrushNode brushNode || brushNode.Brush == null || !brushNode.Visible)
                    continue;
                foreach (var poly in WindingCache.Wind(brushNode.Brush))
                {
                    if (poly.Points.Count < 3)
                        continue;
                    var points = new Vector2[poly.Points.Count];
                    for (int i = 0; i < points.Length; i++)
                        points[i] = WorldToGui(poly.Points[i]);
                    if (PointInConvex(points, gui))
                        return brushNode;
                }
            }
            return null;
        }

        private static bool PointInConvex(Vector2[] points, Vector2 p)
        {
            bool signSet = false;
            bool sign = false;
            for (int i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Length];
                float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                if (Mathf.Abs(cross) < 1e-4f)
                    continue;
                bool current = cross > 0f;
                if (!signSet) { signSet = true; sign = current; }
                else if (current != sign)
                    return false;
            }
            return true;
        }

        #endregion

        #region Drawing

        private void Draw(Rect canvas, BlockoutBrushToolMode.Session session)
        {
            GUI.BeginClip(canvas);
            var origin = new Vector2(canvas.width * 0.5f + _pan.x, canvas.height * 0.5f + _pan.y);
            float gridSize = BlockoutBrushToolMode.Grid.Size;
            float spacing = gridSize * _pixelsPerUnit;

            // Grid (cap line count).
            if (spacing >= 4f)
            {
                Handles.color = GridColor;
                float startX = origin.x % spacing;
                for (float x = startX; x < canvas.width; x += spacing)
                    Handles.DrawLine(new Vector2(x, 0f), new Vector2(x, canvas.height));
                float startY = origin.y % spacing;
                for (float y = startY; y < canvas.height; y += spacing)
                    Handles.DrawLine(new Vector2(0f, y), new Vector2(canvas.width, y));
            }

            // Document wireframe.
            foreach (var node in session.Document.AllNodes())
            {
                if (node is not BrushNode brushNode || brushNode.Brush == null || !brushNode.Visible)
                    continue;
                bool selected = BlockoutBrushToolMode.SelectedBrushes.Contains(brushNode);
                var color = selected ? SelectionColor : WireColor;
                Handles.color = color;
                foreach (var poly in WindingCache.Wind(brushNode.Brush))
                    for (int i = 0; i < poly.Points.Count; i++)
                        Handles.DrawLine(
                            WorldToGui(poly.Points[i]) ,
                            WorldToGui(poly.Points[(i + 1) % poly.Points.Count]));
            }

            // Drag rect preview.
            if (_dragging && _moved)
            {
                Handles.color = DragColor;
                var min = Vector2.Min(_dragStartGui, _dragCurrentGui);
                var max = Vector2.Max(_dragStartGui, _dragCurrentGui);
                Handles.DrawLine(new Vector2(min.x, min.y), new Vector2(max.x, min.y));
                Handles.DrawLine(new Vector2(max.x, min.y), new Vector2(max.x, max.y));
                Handles.DrawLine(new Vector2(max.x, max.y), new Vector2(min.x, max.y));
                Handles.DrawLine(new Vector2(min.x, max.y), new Vector2(min.x, min.y));
            }

            GUI.EndClip();
        }

        #endregion

        #region Coordinates

        // GUI y grows downward; flip the vertical axis.
        private Vector2 WorldToGui(V3 world)
        {
            var origin = new Vector2(position.width * 0.5f + _pan.x,
                (position.height - 22f) * 0.5f + _pan.y);
            return origin + new Vector2(Axis(world, HorizontalAxis), -Axis(world, VerticalAxis)) * _pixelsPerUnit;
        }

        private V3 GuiToWorld(Vector2 gui)
        {
            var origin = new Vector2(position.width * 0.5f + _pan.x,
                (position.height - 22f) * 0.5f + _pan.y);
            var local = (gui - origin) / _pixelsPerUnit;
            var result = new float[3];
            result[HorizontalAxis] = local.x;
            result[VerticalAxis] = -local.y;
            return new V3(result[0], result[1], result[2]);
        }

        private static float Axis(V3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

        #endregion
    }

    /// <summary>Top view: X right, Z up (down = -Z... flipped for screen).</summary>
    public sealed class BrushDocumentTopView : BrushDocument2DWindow
    {
        protected override int HorizontalAxis => 0;
        protected override int VerticalAxis => 2;
        protected override string ViewName => "Top";

        [MenuItem("Tools/BlockoutBrush/2D View - Top")]
        public static void Open() => GetWindow<BrushDocumentTopView>("BB Top");
    }

    /// <summary>Front view: X right, Y up.</summary>
    public sealed class BrushDocumentFrontView : BrushDocument2DWindow
    {
        protected override int HorizontalAxis => 0;
        protected override int VerticalAxis => 1;
        protected override string ViewName => "Front";

        [MenuItem("Tools/BlockoutBrush/2D View - Front")]
        public static void Open() => GetWindow<BrushDocumentFrontView>("BB Front");
    }

    /// <summary>Side view: Z right, Y up.</summary>
    public sealed class BrushDocumentSideView : BrushDocument2DWindow
    {
        protected override int HorizontalAxis => 2;
        protected override int VerticalAxis => 1;
        protected override string ViewName => "Side";

        [MenuItem("Tools/BlockoutBrush/2D View - Side")]
        public static void Open() => GetWindow<BrushDocumentSideView>("BB Side");
    }
}
