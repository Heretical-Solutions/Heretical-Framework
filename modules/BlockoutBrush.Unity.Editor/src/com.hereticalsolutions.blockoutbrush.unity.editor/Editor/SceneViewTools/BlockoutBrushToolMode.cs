using System;
using System.Collections.Generic;

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

using HereticalSolutions.Math.Unity;

using V3 = System.Numerics.Vector3;
using M4 = System.Numerics.Matrix4x4;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    public enum EToolSubMode
    {
        Select,
        CreateBox,
        CreateCylinder,
        CreateWedge,
        CreateStair,
        CreateArch,
        Clip,
    }

    /// <summary>Work-plane behaviour: Locked keeps a fixed axis
    /// (default XZ) regardless of camera orientation; Auto tracks the dominant
    /// camera axis (the original behaviour).</summary>
    public enum EWorkPlaneMode
    {
        Locked,
        Auto,
    }

    /// <summary>Scene preview render mode. State lives in
    /// PreviewRenderSettings (BlockoutBrush.Unity) so the runtime preview
    /// behaviour can subscribe to it.</summary>

    /// <summary>
    /// Modal SceneView tool mode (TrenchBroom idiom; NOT Unity's EditorTool —
    /// its ToolManager lifecycle fights modal drag state machines). Toggled
    /// via the toolbar overlay and hotkey B. When active, a
    /// SceneView.duringSceneGui handler consumes events, draws the
    /// grid and handle previews, and suppresses default selection.
    ///
    /// All commits are CompositeCommands on the document session's
    /// CommandStack, integrated with Unity undo via Undo.RecordObject(asset) —
    /// undo/redo restores the asset text and the session reloads from it
    /// (asset text is the single source of truth).
    /// </summary>
    [InitializeOnLoad]
    public static class BlockoutBrushToolMode
    {
        /// <summary>Per-asset editing session: parsed document + command stack.</summary>
        public sealed class Session
        {
            public BrushDocument Document;
            public readonly CommandStack Commands = new CommandStack();
            public string LastSavedText;
        }

        private enum EDragKind { None, Create, Face, Vertex, Move }

        public static bool IsActive { get; private set; }
        public static EToolSubMode SubMode { get; private set; } = EToolSubMode.CreateBox;

        // Default to a 1-unit grid (the tool is unit-scaled): the previous
        // default of 16 collapsed human-scale drags into a single grid cell,
        // committing huge uniform boxes with no visible drag feedback.
        public static readonly GridSettings Grid = new GridSettings { Power = 0 };
        public static readonly Snapper Snapper;

        // Work-plane state (per-session statics are fine per the UX pass 2
        // brief): Locked = fixed axis (default XZ, i.e. normal = Y); Auto =
        // dominant camera axis.
        public static EWorkPlaneMode WorkPlaneModeSetting = EWorkPlaneMode.Locked;
        public static int LockedWorkPlaneAxis = 1;

        /// <summary>Grid snap toggle. When off, create/select/handle drags use
        /// raw unsnapped positions (ctrl vertex snap still applies when on).</summary>
        public static bool SnapEnabled = true;

        /// <summary>Held Shift during an active drag temporarily inverts the
        /// snap toggle (Hammer idiom). Set on drag start and updated on each
        /// MouseDrag; KeyUp is not reliably delivered while a hot control is
        /// held, so the release is read off the drag event itself.</summary>
        private static bool _dragSnapInvert;

        /// <summary>Effective snapping for the current drag event.</summary>
        private static bool EffectiveSnap() => SnapEnabled != _dragSnapInvert;

        // Shape params (read from the overlay at commit time).
        public static int CylinderSides = 8;
        public static int StairSteps = 4;
        public static int ArchSegments = 6;
        public static float ArchThickness = 2f;

        /// <summary>Explicit fallback target (assignable in the overlay) when
        /// no BrushDocumentBehaviour is selected.</summary>
        public static BrushDocumentBehaviour Target;

        /// <summary>Scene preview render mode. State in
        /// PreviewRenderSettings; this cycles it and refreshes the SceneView.</summary>
        public static ERenderMode RenderMode => PreviewRenderSettings.RenderMode;

        public static void CycleRenderMode()
        {
            PreviewRenderSettings.Cycle();
            StateChanged?.Invoke();
            SceneView.RepaintAll();
        }

        // Selection state.
        public static readonly List<BrushNode> SelectedBrushes = new List<BrushNode>();
        public static BrushNode ActiveBrush;
        public static int ActiveFaceIndex = -1;

        public static event Action StateChanged;

        private static readonly Dictionary<BrushDocumentAsset, Session> _sessions
            = new Dictionary<BrushDocumentAsset, Session>();

        // Drag state machine: Idle -> Dragging(preview) -> Commit.
        private static EDragKind _dragKind = EDragKind.None;
        private static V3 _dragStart;
        private static V3 _dragCurrent;

        // Face-drag state. The drag is measured against a dedicated plane
        // through the drag origin that contains the face normal and faces the
        // camera (same idiom as the Move drag's camera-facing plane). Casting
        // onto the face plane itself is degenerate: ray∩face-plane lies ON
        // the plane, so the projected travel along the normal is always zero
        // and the face never moves.
        private static BrushNode _faceDragNode;
        private static int _faceDragIndex;
        private static V3 _faceDragOrigin;
        private static V3 _faceDragPlaneNormal;
        private static float _faceDragDelta;

        // Vertex-drag state. The drag is cast onto a plane through the vertex
        // (not the pivot-anchored work plane): corner drags use the work-plane
        // normal through the corner so an XZ drag never picks up a Y delta;
        // edge drags use the edge-perpendicular plane so a top edge moves its
        // top face up/down and its side face in/out instead of sliding on XZ.
        private static BrushNode _vertexDragNode;
        private static V3 _vertexDragOrigin;
        private static V3 _vertexDragPlaneNormal;
        private static List<int> _vertexDragFaces;
        private static V3 _vertexDragDelta;

        // Whole-brush move drag state (Hammer-style bounds-center transform
        // handle): translates every selected brush by one snapped delta.
        private static List<BrushNode> _moveDragNodes;
        private static V3 _moveDragOrigin;   // camera-facing plane the ray is cast onto
        private static V3 _moveDragPoint0;   // ray∩plane at drag start
        private static V3 _moveDragDelta;

        // Manipulation-handle drag state (PolyBrush-style handles, Stage 7 UX).
        // HandleKind.Face drags one face plane (same path as ctrl-drag);
        // Edge drags the two adjacent face planes; Corner drags all planes
        // touching the vertex (same path as the vertex drag).
        private enum EHandleKind { Face, Edge, Corner, Move }

        /// <summary>Handle hit radius in GUI pixels (Layout AddControl +
        /// MouseDown TryPickHandle).</summary>
        private const float HandlePickRadius = 16f;

        private struct ManipHandle
        {
            public int ControlId;
            public EHandleKind Kind;
            public BrushNode Node;
            public V3 Origin;
            public List<int> Faces;
        }

        private static readonly List<ManipHandle> _handles = new List<ManipHandle>();
        private static int _handleDragId;
        private static ManipHandle _handleDrag;

        // Clip state.
        private static readonly List<V3> _clipPoints = new List<V3>();
        private static EKeepSide _clipKeep = EKeepSide.Front;

        static BlockoutBrushToolMode()
        {
            Snapper = new Snapper(Grid);
            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += OnUndoRedo;

            // Scene lifecycle (Stage 7 UX pass): the static selection / drag /
            // clip state references BrushNode objects owned by per-asset
            // sessions; when the scene that owned the behaviour changes, those
            // references (and the previews they draw) go stale. Clear it all
            // on scene close/open so no ghost wires survive a scene switch.
            EditorSceneManager.sceneClosed += OnSceneClosed;
            EditorSceneManager.sceneOpened += OnSceneOpened;

            InitializePersistence();
        }

        private static void OnSceneClosed(UnityEngine.SceneManagement.Scene scene)
        {
            CancelDrag();
            ClearSelection();
            if (Target != null && Target.gameObject.scene == scene)
                Target = null;
        }

        private static void OnSceneOpened(UnityEngine.SceneManagement.Scene scene,
            OpenSceneMode mode)
        {
            CancelDrag();
            ClearSelection();
            Target = null;
            StateChanged?.Invoke();
        }

        /// <summary>Explicit save of the target document with rotating
        /// backups.</summary>
        [MenuItem("Tools/BlockoutBrush/Save Document")]
        public static void SaveDocumentMenu()
        {
            var target = ResolveTarget();
            if (target == null || target.Document == null)
            {
                Debug.LogWarning("[BlockoutBrush] No target document to save.");
                return;
            }
            SaveExplicit(target.Document);
            Debug.Log($"[BlockoutBrush] Saved {AssetDatabase.GetAssetPath(target.Document)}");
        }

        #region Target + session

        /// <summary>The currently selected BrushDocumentBehaviour, or the
        /// explicit overlay target if none is selected.</summary>
        public static BrushDocumentBehaviour ResolveTarget()
        {
            var go = Selection.activeGameObject;
            if (go != null)
            {
                var selected = go.GetComponentInParent<BrushDocumentBehaviour>();
                if (selected != null)
                    return selected;
            }
            return Target;
        }

        /// <summary>Editing session for a behaviour's asset. Reloads from the
        /// asset text whenever it changed outside the session (inspector edit,
        /// Unity undo/redo).</summary>
        public static Session GetSession(BrushDocumentBehaviour behaviour)
        {
            if (behaviour == null)
                return null;
            var asset = behaviour.Document;
            if (asset == null)
                return null;
            if (!_sessions.TryGetValue(asset, out var session) || session.LastSavedText != asset.Text)
            {
                if (session != null)
                    _changeTimes.Remove(session.Commands); // drop stale debounce state for the discarded session
                _warnedBackups.Remove(asset); // re-evaluate backup warning for the fresh session
                WarnNewerBackup(asset);
                session = new Session { Document = asset.Load(), LastSavedText = asset.Text };
                SubscribeAutosave(asset, session);
                _sessions[asset] = session;
            }
            return session;
        }

        /// <summary>Pushes a command on the session stack, records Unity undo
        /// on the asset, saves the document text back and rebuilds the
        /// preview. This is the single commit path used by every tool.</summary>
        public static void Commit(BrushDocumentBehaviour behaviour, IDocumentCommand command, string undoName)
        {
            var session = GetSession(behaviour);
            if (session == null)
                return;
            var asset = behaviour.Document;

            Undo.RecordObject(asset, undoName);
            _dirtyAssets.Add(asset);
            _changeTimes[session.Commands] = EditorApplication.timeSinceStartup;
            session.Commands.Push(command);
            asset.Save(session.Document);
            session.LastSavedText = asset.Text;

            behaviour.Rebuild();
            SceneView.RepaintAll();
            StateChanged?.Invoke();
        }

        private static void OnUndoRedo()
        {
            // Unity restored the asset text; drop sessions so the next access
            // reloads from it. Command history does not survive this bridge —
            // the asset text is authoritative.
            _sessions.Clear();
            ClearSelection();

            foreach (var behaviour in Resources.FindObjectsOfTypeAll<BrushDocumentBehaviour>())
            {
                if (behaviour == null || behaviour.Document == null)
                    continue;
                try { behaviour.Rebuild(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            SceneView.RepaintAll();
            StateChanged?.Invoke();
        }

        #endregion

        #region Mode control

        public static void Toggle() => SetActive(!IsActive);

        public static void SetActive(bool value)
        {
            if (IsActive == value)
                return;
            IsActive = value;
            CancelDrag();
            StateChanged?.Invoke();
            SceneView.RepaintAll();
        }

        public static void SetSubMode(EToolSubMode mode)
        {
            // Immediate and deterministic regardless of sub-selection state:
            // switching modes clears the face/vertex sub-selection and any
            // in-flight drag (UX pass 2: face-click path could leave the event
            // consumed, making a mode button take a second click to apply).
            SubMode = mode;
            CancelDrag();
            ClearSelection();
            StateChanged?.Invoke();
            SceneView.RepaintAll();
        }

        /// <summary>Cycles the locked work plane axis X → Y → Z (grid planes
        /// YZ → XZ → XY). Also applied while Auto mode is engaged.</summary>
        public static void CycleWorkPlane()
        {
            LockedWorkPlaneAxis = (LockedWorkPlaneAxis + 1) % 3;
            StateChanged?.Invoke();
            SceneView.RepaintAll();
        }

        /// <summary>Toggles Locked ↔ Auto work-plane tracking.</summary>
        public static void ToggleWorkPlaneMode()
        {
            WorkPlaneModeSetting = WorkPlaneModeSetting == EWorkPlaneMode.Locked
                ? EWorkPlaneMode.Auto
                : EWorkPlaneMode.Locked;
            StateChanged?.Invoke();
            SceneView.RepaintAll();
        }

        /// <summary>Toggles grid snapping for create/select/handle drags.</summary>
        public static void ToggleSnap()
        {
            SnapEnabled = !SnapEnabled;
            StateChanged?.Invoke();
            SceneView.RepaintAll();
        }

        public static void ClearSelection()
        {
            SelectedBrushes.Clear();
            ActiveBrush = null;
            ActiveFaceIndex = -1;
        }

        private static void CancelDrag()
        {
            _dragKind = EDragKind.None;
            _dragSnapInvert = false;
            _faceDragNode = null;
            _vertexDragNode = null;
            _moveDragNodes = null;
            _moveDragDelta = V3.Zero;
            _handleDragId = 0;
            _handleDrag = default;
            _clipPoints.Clear();
        }

        #endregion

        #region Shape building + create commit

        /// <summary>
        /// Builds the brushes for a create drag from snapped corners a→b on
        /// any work plane. The drag rect's smallest axis is treated as the
        /// shape's "up"; every axis is enforced to at least one grid unit.
        /// Shapes are generated in local space (Y = up) and transformed into
        /// world space. Stair/arch return multiple convex brushes.
        /// </summary>
        public static IReadOnlyList<Brush> BuildShape(EToolSubMode shape, V3 a, V3 b)
        {
            float g = Grid.Size;

            var min = V3.Min(a, b);
            var max = V3.Max(a, b);
            var size = max - min;

            // Min size: 1 grid unit per axis, extended in the drag direction.
            if (size.X < g) { if (b.X >= a.X) max.X = min.X + g; else min.X = max.X - g; }
            if (size.Y < g) { if (b.Y >= a.Y) max.Y = min.Y + g; else min.Y = max.Y - g; }
            if (size.Z < g) { if (b.Z >= a.Z) max.Z = min.Z + g; else min.Z = max.Z - g; }
            size = max - min;

            var center = (min + max) * 0.5f;

            // Work plane normal = smallest axis.
            int ny = size.X <= size.Y
                ? (size.X <= size.Z ? 0 : 2)
                : (size.Y <= size.Z ? 1 : 2);
            int nx = (ny + 1) % 3;
            int nz = (ny + 2) % 3;

            float lx = Axis(size, nx), ly = Axis(size, ny), lz = Axis(size, nz);

            // Right-handed basis: columns cX = e_nx, cY = e_ny, cZ = ±e_nz.
            var cX = Unit(nx);
            var cY = Unit(ny);
            var cZ = Unit(nz);
            if (V3.Dot(V3.Cross(cX, cY), cZ) < 0f)
                cZ = -cZ;

            var rot = new M4(
                cX.X, cY.X, cZ.X, 0f,
                cX.Y, cY.Y, cZ.Y, 0f,
                cX.Z, cY.Z, cZ.Z, 0f,
                0f, 0f, 0f, 1f);
            var place = rot * M4.CreateTranslation(center);

            try
            {
                switch (shape)
                {
                    case EToolSubMode.CreateBox:
                        return new[] { BrushFactory.Box(center, size) };

                    case EToolSubMode.CreateCylinder:
                    {
                        float radius = System.Math.Min(lx, lz) * 0.5f;
                        var brush = BrushFactory.Cylinder(new V3(0f, -ly * 0.5f, 0f) + new V3(0f, ly * 0.5f, 0f),
                            radius, ly, System.Math.Max(3, CylinderSides));
                        return new[] { brush.Transformed(place) };
                    }

                    case EToolSubMode.CreateWedge:
                        return new[] { BrushFactory.Wedge(center, size) };

                    case EToolSubMode.CreateStair:
                    {
                        int steps = System.Math.Max(1, StairSteps);
                        var brushes = BrushFactory.Stair(
                            new V3(-lx * 0.5f, -ly * 0.5f, -lz * 0.5f),
                            new V3(lx, ly / steps, lz / steps),
                            steps);
                        return TransformAll(brushes, place);
                    }

                    case EToolSubMode.CreateArch:
                    {
                        float outer = System.Math.Min(lx, lz) * 0.5f;
                        float inner = System.Math.Max(outer - ArchThickness, g * 0.25f);
                        float thickness = outer - inner;
                        // Factory arch: arc in XY, depth along Z. Rotate -90°
                        // about X so the arc lies in XZ (ground) and the depth
                        // becomes the up axis, then place.
                        var local = M4.CreateRotationX(-MathF.PI * 0.5f) * place;
                        var brushes = BrushFactory.Arch(V3.Zero, inner, thickness, ly,
                            System.Math.Max(1, ArchSegments));
                        return TransformAll(brushes, local);
                    }
                }
            }
            catch (KernelException e)
            {
                Debug.LogWarning($"[BlockoutBrush] Create {shape} rejected: {e.Message}");
            }
            return null;
        }

        private static IReadOnlyList<Brush> TransformAll(IReadOnlyList<Brush> brushes, M4 transform)
        {
            var result = new Brush[brushes.Count];
            for (int i = 0; i < brushes.Count; i++)
                result[i] = brushes[i].Transformed(transform);
            return result;
        }

        private static float Axis(V3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

        private static V3 Unit(int axis)
            => axis == 0 ? V3.UnitX : axis == 1 ? V3.UnitY : V3.UnitZ;

        /// <summary>
        /// Commit path used by the Create tools (also callable directly with
        /// synthesized drag points, e.g. by smoke tests and the 2D views).
        /// Returns the created nodes.
        /// </summary>
        public static List<BrushNode> CommitCreate(BrushDocumentBehaviour target, V3 a, V3 b, EToolSubMode shape)
        {
            var session = GetSession(target);
            if (session == null)
                return null;

            var brushes = BuildShape(shape, a, b);
            if (brushes == null || brushes.Count == 0)
                return null;

            var commands = new List<IDocumentCommand>(brushes.Count);
            var nodes = new List<BrushNode>(brushes.Count);
            for (int i = 0; i < brushes.Count; i++)
            {
                var node = new BrushNode { Name = $"{shape} {i + 1}", Brush = brushes[i] };
                commands.Add(new AddNodeCommand(session.Document.Root, node));
                nodes.Add(node);
            }

            Commit(target, new CompositeCommand($"Create {shape}", commands), $"Create {shape}");

            SelectedBrushes.Clear();
            SelectedBrushes.AddRange(nodes);
            ActiveBrush = nodes[0];
            ActiveFaceIndex = -1;
            StateChanged?.Invoke();
            return nodes;
        }

        /// <summary>Commits a brush replacement on a node (validated ops).</summary>
        public static void CommitSetBrush(BrushDocumentBehaviour target, BrushNode node, Brush newBrush, string undoName)
        {
            Commit(target, new SetBrushCommand(node, newBrush, undoName), undoName);
        }

        /// <summary>Moves a brush so its bounds' min sits at newMin.</summary>
        public static Brush MoveBrushTo(Brush brush, V3 newMin)
        {
            var bounds = Measurement.Measure(brush);
            return brush.Transformed(M4.CreateTranslation(newMin - bounds.Min));
        }

        /// <summary>Resizes a brush's bounds to newSize (keeps min corner).
        /// Returns null if the size is invalid.</summary>
        public static Brush ResizeBrush(Brush brush, V3 newSize)
        {
            var bounds = Measurement.Measure(brush);
            var oldSize = bounds.Max - bounds.Min;
            if (newSize.X <= 0f || newSize.Y <= 0f || newSize.Z <= 0f
                || oldSize.X <= 1e-6f || oldSize.Y <= 1e-6f || oldSize.Z <= 1e-6f)
                return null;

            // p' = min + s * (p - min)  →  T(-min) * S(s) * T(min)
            var scale = M4.CreateScale(new V3(
                newSize.X / oldSize.X, newSize.Y / oldSize.Y, newSize.Z / oldSize.Z));
            var transform = M4.CreateTranslation(-bounds.Min)
                * scale
                * M4.CreateTranslation(bounds.Min);
            var resized = brush.Transformed(transform);
            return ConvexityValidator.IsValid(resized) ? resized : null;
        }

        #endregion

        #region Scene GUI

        private static void OnSceneGUI(SceneView view)
        {
            HandleHotkeys(view);

            if (!IsActive)
                return;

            var e = Event.current;
            var target = ResolveTarget();

            DrawGrid(view);

            int controlId = GUIUtility.GetControlID("BlockoutBrushTool".GetHashCode(), FocusType.Passive);
            if (e.GetTypeForControl(controlId) == EventType.Layout)
                HandleUtility.AddDefaultControl(controlId); // suppress default selection

            // While a modal drag is in flight, consume Unity's built-in camera
            // navigation gestures (ctrl+LMB zoom-drag, alt+LMB orbit-drag, ctrl+
            // scroll zoom) so they can neither steal our MouseDrag events nor
            // move the camera mid-edit. Any ctrl/alt mouse-button press becomes
            // ours by default (ctrl+drag is a first-class tool gesture); the
            // handlers below release the press when it isn't meaningful.
            if (_dragKind != EDragKind.None && _handleDragId == 0)
            {
                if (e.rawType == EventType.ScrollWheel
                    || (e.rawType == EventType.MouseDown && e.button == 0 && (e.control || e.alt)))
                {
                    e.Use();
                    if (target == null)
                        return;
                }
            }

            if (target == null)
                return;

            // A faulting handler must not leave the tool stuck in a drag with
            // the hot control held (the SceneView becomes unusable until the
            // next click). Reset quietly; the exception is still logged.
            try
            {
                switch (SubMode)
                {
                    case EToolSubMode.Select:
                        DoSelect(view, target, e, controlId);
                        break;
                    case EToolSubMode.Clip:
                        DoClip(view, target, e, controlId);
                        break;
                    default:
                        DoCreate(view, target, e, controlId);
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                _dragKind = EDragKind.None;
                GUIUtility.hotControl = 0;
            }

            if (e.type == EventType.Repaint)
                DrawPreviews(view, target);
        }

        private static void HandleHotkeys(SceneView view)
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown)
                return;

            // Bindings resolve through BlockoutBrushShortcuts (UX-2 remap).
            if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ToggleToolMode, e))
            {
                Toggle();
                e.Use();
                return;
            }

            if (!IsActive)
                return;

            // Camera bookmarks (VPT-5): Ctrl+0..9 store, 0..9 restore. Plain
            // digits are unbound by default, so they don't clash with the
            // 1..7 sub-mode keys.
            if (TryHandleBookmarkHotkey(view, e))
                return;

            if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.GridDown, e))
            {
                Grid.CycleDown(); e.Use(); StateChanged?.Invoke(); view.Repaint();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.GridUp, e))
            {
                Grid.CycleUp(); e.Use(); StateChanged?.Invoke(); view.Repaint();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ModeSelect, e))
            {
                SetSubMode(EToolSubMode.Select); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ModeBox, e))
            {
                SetSubMode(EToolSubMode.CreateBox); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ModeCylinder, e))
            {
                SetSubMode(EToolSubMode.CreateCylinder); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ModeWedge, e))
            {
                SetSubMode(EToolSubMode.CreateWedge); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ModeStair, e))
            {
                SetSubMode(EToolSubMode.CreateStair); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ModeArch, e))
            {
                SetSubMode(EToolSubMode.CreateArch); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ModeClip, e)
                || (e.keyCode == KeyCode.C && !e.control && !e.alt && !e.shift))
            {
                SetSubMode(EToolSubMode.Clip); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.WorkPlaneCycle, e))
            {
                CycleWorkPlane(); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.WorkPlaneAuto, e))
            {
                ToggleWorkPlaneMode(); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ToggleSnap, e))
            {
                ToggleSnap(); e.Use();
            }
            else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.Cancel, e))
            {
                CancelDrag();
                ClearSelection();
                e.Use();
                StateChanged?.Invoke();
                view.Repaint();
            }
        }

        #endregion

        #region Work plane + snapping + grid

        /// <summary>Work plane normal. Locked (default): the fixed axis from
        /// LockedWorkPlaneAxis (default Y, i.e. the XZ ground plane), stable
        /// under camera rotation. Auto: dominant SceneView camera axis.</summary>
        public static Vector3 WorkPlaneNormal(SceneView view)
        {
            if (WorkPlaneModeSetting == EWorkPlaneMode.Locked)
                return Unit(LockedWorkPlaneAxis).ToUnity();

            var f = view.camera.transform.forward;
            float ax = Mathf.Abs(f.x), ay = Mathf.Abs(f.y), az = Mathf.Abs(f.z);
            if (ax >= ay && ax >= az) return Vector3.right;
            if (ay >= ax && ay >= az) return Vector3.up;
            return Vector3.forward;
        }

        /// <summary>Display name of the grid plane for a normal axis: 0=YZ,
        /// 1=XZ, 2=XY.</summary>
        public static string WorkPlaneName()
        {
            if (WorkPlaneModeSetting == EWorkPlaneMode.Auto)
                return "Auto";
            return LockedWorkPlaneAxis == 0 ? "YZ" : LockedWorkPlaneAxis == 1 ? "XZ" : "XY";
        }

        private static bool MouseToWorld(SceneView view, Event e, out Vector3 point)
        {
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            // Anchor the work plane at the (grid-snapped) SceneView pivot, not
            // the world origin: with the pivot off-axis, a plane through the
            // origin can lie far from the geometry, which is how clip points
            // landed "on a totally different plane".
            var normal = WorkPlaneNormal(view);
            float planeCoord = Axis(Grid.Snap(view.pivot.ToNumerics()),
                normal == Vector3.right ? 0 : normal == Vector3.up ? 1 : 2);
            var planePoint = ComposeAxis(normal, planeCoord);
            var plane = new Plane(normal, planePoint);
            if (plane.Raycast(ray, out float distance))
            {
                point = ray.GetPoint(distance);
                return true;
            }
            point = default;
            return false;
        }

        private static Vector3 ComposeAxis(Vector3 normal, float coordinate)
            => normal == Vector3.right ? new Vector3(coordinate, 0f, 0f)
                : normal == Vector3.up ? new Vector3(0f, coordinate, 0f)
                : new Vector3(0f, 0f, coordinate);

        /// <summary>Grid snap; ctrl additionally snaps to brush vertices.
        /// Honors the SnapEnabled toggle: off = raw unsnapped positions.</summary>
        private static V3 SnapPoint(BrushDocumentBehaviour target, Vector3 point, bool tryVertexSnap)
        {
                        var snapped = EffectiveSnap() ? Grid.Snap(point.ToNumerics()) : point.ToNumerics();
            if (tryVertexSnap)
            {
                var session = GetSession(target);
                var brushes = new List<Brush>();
                foreach (var node in session.Document.AllNodes())
                    if (node is BrushNode brushNode && brushNode.Brush != null)
                        brushes.Add(brushNode.Brush);
                if (Snapper.TrySnapToBrushVertex(snapped, brushes, Grid.Size * 0.25f, out var vertex))
                    snapped = vertex;
            }
            return snapped;
        }

        // The grid must read clearly against Unity's built-in SceneView grid
        // (which is a neutral gray): distinct cyan hue, much stronger alpha,
        // emphasis on every 8th line, and a small lift off the plane so it
        // never z-fights Unity's grid or on-plane geometry.
        private static readonly Color GridMinorColor = new Color(0.2f, 0.85f, 1f, 0.22f);
        private static readonly Color GridMajorColor = new Color(0.2f, 0.85f, 1f, 0.55f);
        // See-through pass (UX pass 2): the grid was invisible in shaded draw
        // mode. Drawn once more with z-test off at reduced alpha so it reads
        // through geometry without hiding the brushes.
        private static readonly Color GridMinorThroughColor = new Color(0.2f, 0.85f, 1f, 0.08f);
        private static readonly Color GridMajorThroughColor = new Color(0.2f, 0.85f, 1f, 0.22f);
        private const int GridMajorEvery = 8;

        private static void DrawGrid(SceneView view)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            DrawGridPass(view, GridMinorColor, GridMajorColor, UnityEngine.Rendering.CompareFunction.LessEqual);
            DrawGridPass(view, GridMinorThroughColor, GridMajorThroughColor, UnityEngine.Rendering.CompareFunction.Always);
        }

        private static void DrawGridPass(SceneView view, Color minor, Color major,
            UnityEngine.Rendering.CompareFunction zTest)
        {
            var previousZTest = Handles.zTest;
            Handles.zTest = zTest;

            var normal = WorkPlaneNormal(view);
            var center = Grid.Snap(view.pivot.ToNumerics());
            float size = Grid.Size;
            const int halfLines = 32;
            float extent = halfLines * size;

            // Grid lines along the two in-plane axes.
            int axisN = normal == Vector3.right ? 0 : normal == Vector3.up ? 1 : 2;
            int axisU = (axisN + 1) % 3;
            int axisV = (axisN + 2) % 3;

            float planeCoord = Axis(center, axisN) + size * 0.01f; // z-fighting lift
            for (int i = -halfLines; i <= halfLines; i++)
            {
                Handles.color = i % GridMajorEvery == 0 ? major : minor;

                float u = Axis(center, axisU) + i * size;
                float v0 = Axis(center, axisV) - extent;
                float v1 = Axis(center, axisV) + extent;
                Handles.DrawLine(Compose(axisU, u, axisV, v0, axisN, planeCoord),
                    Compose(axisU, u, axisV, v1, axisN, planeCoord));

                float v = Axis(center, axisV) + i * size;
                float u0 = Axis(center, axisU) - extent;
                float u1 = Axis(center, axisU) + extent;
                Handles.DrawLine(Compose(axisU, u0, axisV, v, axisN, planeCoord),
                    Compose(axisU, u1, axisV, v, axisN, planeCoord));
            }

            Handles.zTest = previousZTest;
        }

        private static Vector3 Compose(int axisA, float a, int axisB, float b, int axisC, float c)
        {
            var result = new float[3];
            result[axisA] = a;
            result[axisB] = b;
            result[axisC] = c;
            return new Vector3(result[0], result[1], result[2]);
        }

        #endregion

        /// <summary>
        /// Event routing for the tool's drag gestures. GetTypeForControl on a
        /// Passive-focus control id filters MouseDrag to the (focus-gated)
        /// nearest-control hit — observed live: MouseDown/MouseUp arrived but
        /// none of the 100+ MouseDrags did, so create drags committed on the
        /// press point. Pointer events are dispatched by rawType instead and
        /// gated by GUIUtility.hotControl, which every drag sets on start and
        /// clears on commit/cancel: before drag start drags are offered to the
        /// handler so it can claim one that began on its own press; while a
        /// tool drag is in flight only the holder sees them; after release
        /// (hotControl 0) drags are hidden. Layout/Repaint/MouseMove/KeyDown
        /// are not per-control and pass through unfiltered.
        /// </summary>
        private static EventType RouteEventType(Event e, int controlId)
        {
            var raw = e.rawType;
            if (raw == EventType.MouseDown || raw == EventType.MouseDrag
                || raw == EventType.MouseUp)
            {
                if (GUIUtility.hotControl == 0 || GUIUtility.hotControl == controlId)
                    return raw;
                return EventType.Ignore;
            }
            return raw;
        }

        #region Create

        private static void DoCreate(SceneView view, BrushDocumentBehaviour target, Event e, int controlId)
        {
            switch (RouteEventType(e, controlId))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && !e.alt && !e.control
                        && MouseToWorld(view, e, out var press))
                    {
                        _dragSnapInvert = e.shift;
                        _dragStart = SnapPoint(target, press, e.control);
                        _dragCurrent = _dragStart;
                        _dragKind = EDragKind.Create;
                        GUIUtility.hotControl = controlId;
                        e.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (_dragKind == EDragKind.Create && MouseToWorld(view, e, out var drag))
                    {
                        _dragSnapInvert = e.shift;
                        // Extent-based snapping: snap the drag DELTA rather than
                        // the absolute end point. Snapping both endpoints to the
                        // coarsest cell collapses sub-cell drags to zero size
                        // (which then commits as a uniform one-cell box).
                        // Ctrl keeps absolute snapping so brush-vertex snapping
                        // (GRD-3) stays exact.
                        _dragCurrent = e.control
                            ? SnapPoint(target, drag, tryVertexSnap: true)
                            : _dragStart + (EffectiveSnap()
                                ? Grid.Snap(drag.ToNumerics() - _dragStart)
                                : drag.ToNumerics() - _dragStart);
                        e.Use();
                        view.Repaint();
                    }
                    break;

                case EventType.MouseUp:
                    if (_dragKind == EDragKind.Create && e.button == 0)
                    {
                        GUIUtility.hotControl = 0;
                        _dragKind = EDragKind.None;
                        e.Use();
                        CommitCreate(target, _dragStart, _dragCurrent, SubMode);
                    }
                    break;
            }
        }

        #endregion

        #region Select

        private static void DoSelect(SceneView view, BrushDocumentBehaviour target, Event e, int controlId)
        {
            var session = GetSession(target);

            switch (RouteEventType(e, controlId))
            {
                case EventType.MouseDown:
                    if (e.button != 0)
                        break;

                    // PolyBrush-style handles: plain LMB on a face-center / edge
                    // / corner / transform handle starts a drag of the owning
                    // plane(s) — or of the whole selection for the transform
                    // handle (Node == null). Shift is allowed here: it inverts
                    // snapping during the drag (Hammer idiom); shift multi-
                    // select stays available on plain clicks away from handles.
                    _dragSnapInvert = e.shift;
                    if (!e.control && !e.alt
                        && TryPickHandle(e, out var pickedHandle)
                        && BeginHandleDrag(view, pickedHandle, e, controlId))
                    {
                        if (pickedHandle.Node != null)
                        {
                            ActiveBrush = pickedHandle.Node;
                            if (!SelectedBrushes.Contains(pickedHandle.Node))
                            {
                                SelectedBrushes.Clear();
                                SelectedBrushes.Add(pickedHandle.Node);
                            }
                            StateChanged?.Invoke();
                        }
                        e.Use();
                        break;
                    }

                    // Modifier branches are tried first and the event is consumed
                    // regardless of whether the gesture actually engages: letting
                    // ctrl+LMB fall through makes Unity eat the press as its zoom
                    // navigation gesture, which is why ctrl-drag face resize never
                    // engaged. Alt is NOT used for editing (it is Unity's orbit
                    // gesture); vertex drag moved to ctrl+shift.
                    if (e.control && e.shift)
                    {
                        // Edge/vertex drag: nearest vertex within pixel radius.
                        if (TryPickVertex(session, e, 10f, out var node, out var vertex)
                            && !LeakDetector.IsEffectivelyLocked(node))
                        {
                            _vertexDragNode = node;
                            _vertexDragOrigin = vertex;
                            _vertexDragPlaneNormal = WorkPlaneNormal(view).ToNumerics();
                            _vertexDragDelta = V3.Zero;
                            _vertexDragFaces = FacesTouching(node.Brush, vertex);
                            _dragKind = EDragKind.Vertex;
                            GUIUtility.hotControl = controlId;
                        }
                        e.Use();
                    }
                    else if (e.control)
                    {
                        // Face-drag resize: drag the face plane along its normal.
                        if (ActiveBrush != null && ActiveFaceIndex >= 0
                            && ActiveFaceIndex < ActiveBrush.Brush.Faces.Count
                            && !LeakDetector.IsEffectivelyLocked(ActiveBrush))
                        {
                        var plane = ActiveBrush.Brush.Faces[ActiveFaceIndex].Plane;
                        if (RayPlane(view, e, plane, out var p0))
                        {
                            _faceDragNode = ActiveBrush;
                            _faceDragIndex = ActiveFaceIndex;
                            _faceDragOrigin = p0;
                            _faceDragPlaneNormal = FaceDragPlaneNormal(plane.Normal, view);
                            _faceDragDelta = 0f;
                            _dragKind = EDragKind.Face;
                            GUIUtility.hotControl = controlId;
                        }
                        }
                        e.Use();
                    }
                    // Alt+LMB is Unity's orbit gesture: do NOT consume it. Camera
                    // navigation must stay live whenever no tool drag is in
                    // flight (UX pass 2: RMB orbit / MMB pan / alt orbit were
                    // dead while the tool was active).
                    break;

                case EventType.Layout:
                    HandleUtility.AddDefaultControl(controlId);
                    if (_dragKind == EDragKind.None)
                    {
                        BuildManipHandles();
                        foreach (var handle in _handles)
                            HandleUtility.AddControl(handle.ControlId,
                                HandleUtility.DistanceToCircle(handle.Origin.ToUnity(),
                                    HandlePickRadius));
                    }
                    break;

                case EventType.MouseDrag:
                    // Read the Shift state fresh per drag event (KeyUp may not
                    // arrive while a hot control is held).
                    _dragSnapInvert = e.shift;
                    if (_dragKind == EDragKind.Face)
                    {
                        // Cast onto the dedicated drag plane (contains the face
                        // normal, faces the camera) — never the face plane
                        // itself, whose intersection points all lie ON it and
                        // therefore project to zero travel along its normal.
                        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                        var dragPlane = new Plane(_faceDragPlaneNormal.ToUnity(),
                            _faceDragOrigin.ToUnity());
                        if (dragPlane.Raycast(ray, out float fDistance))
                        {
                            // Snap the travel from the plane's original distance,
                            // not from zero: plain Grid.Snap(delta) dead-zones
                            // every drag shorter than half a grid cell.
                            var plane0 = _faceDragNode.Brush.Faces[_faceDragIndex].Plane;
                            float d0 = plane0.Distance;
                            float raw = d0 + V3.Dot(
                                ray.GetPoint(fDistance).ToNumerics() - _faceDragOrigin,
                                plane0.Normal);
                            _faceDragDelta = (EffectiveSnap() ? Grid.Snap(raw) : raw) - d0;
                            e.Use();
                            view.Repaint();
                        }
                    }
                    else if (_dragKind == EDragKind.Vertex)
                    {
                        // The drag plane runs through the dragged vertex (set
                        // at drag start), so a work-plane-locked corner drag
                        // never picks up a perpendicular offset and an edge
                        // drag lives on the edge-perpendicular plane.
                        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                        var vDragPlane = new Plane(_vertexDragPlaneNormal.ToUnity(),
                            _vertexDragOrigin.ToUnity());
                        if (vDragPlane.Raycast(ray, out float vDistance))
                        {
                            var rawDelta = ray.GetPoint(vDistance).ToNumerics() - _vertexDragOrigin;
                            _vertexDragDelta = EffectiveSnap() ? Grid.Snap(rawDelta) : rawDelta;
                            e.Use();
                            view.Repaint();
                        }
                    }
                    else if (_dragKind == EDragKind.Move)
                    {
                        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                        var movePlane = new Plane(_moveDragOrigin.ToUnity(), _moveDragPoint0.ToUnity());
                        if (movePlane.Raycast(ray, out float moveDistance))
                        {
                            var rawDelta = ray.GetPoint(moveDistance).ToNumerics() - _moveDragPoint0;
                            _moveDragDelta = EffectiveSnap() ? Grid.Snap(rawDelta) : rawDelta;
                            e.Use();
                            view.Repaint();
                        }
                    }
                    break;

                case EventType.MouseMove:
                    // No hotControl assignment here: setting GUIUtility.hotControl
                    // on hover permanently disabled Unity's built-in SceneView
                    // navigation (RMB orbit / MMB pan). Handle hover is conveyed
                    // purely by AddControl + the Repaint-time color check.
                    view.Repaint();
                    break;

                case EventType.MouseUp:
                    if (e.button != 0)
                        break;

                    if (_dragKind == EDragKind.Face)
                    {
                        GUIUtility.hotControl = 0;
                        _dragKind = EDragKind.None;
                        e.Use();
                        if (System.Math.Abs(_faceDragDelta) > 1e-6f)
                        {
                            try
                            {
                                var resized = BrushOps.ExtrudeFace(
                                    _faceDragNode.Brush, _faceDragIndex, _faceDragDelta);
                                CommitSetBrush(target, _faceDragNode, resized, "Face resize");
                            }
                            catch (KernelException ex)
                            {
                                Debug.LogWarning($"[BlockoutBrush] Face resize rejected: {ex.Message}");
                            }
                        }
                        _faceDragNode = null;
                        _handleDragId = 0;
                        _handleDrag = default;
                    }
                    else if (_dragKind == EDragKind.Vertex)
                    {
                        GUIUtility.hotControl = 0;
                        _dragKind = EDragKind.None;
                        e.Use();
                        if (_vertexDragDelta.LengthSquared() > 1e-12f)
                        {
                            var moved = MovePlanes(_vertexDragNode.Brush, _vertexDragFaces, _vertexDragDelta);
                            if (moved != null)
                                CommitSetBrush(target, _vertexDragNode, moved, "Vertex move");
                            else
                                Debug.LogWarning("[BlockoutBrush] Vertex move rejected: non-convex result.");
                        }
                        _vertexDragNode = null;
                        _handleDragId = 0;
                        _handleDrag = default;
                    }
                    else if (_dragKind == EDragKind.Move)
                    {
                        GUIUtility.hotControl = 0;
                        _dragKind = EDragKind.None;
                        e.Use();
                        if (_moveDragDelta.LengthSquared() > 1e-12f && _moveDragNodes != null)
                        {
                            // One CompositeCommand translates every selected
                            // brush (single-brush selection included).
                            var translation = M4.CreateTranslation(_moveDragDelta);
                            var commands = new List<IDocumentCommand>(_moveDragNodes.Count);
                            foreach (var moveNode in _moveDragNodes)
                                commands.Add(new SetBrushCommand(moveNode,
                                    moveNode.Brush.Transformed(translation), "Move brush"));
                            Commit(target, new CompositeCommand("Move selection", commands),
                                "Move selection");
                        }
                        _moveDragNodes = null;
                        _handleDragId = 0;
                        _handleDrag = default;
                    }
                    else if (!e.alt && !e.control)
                    {
                        // Plain click: pick brush (shift adds), nearest face becomes active.
                        var picked = PickBrush(session, view, e, out int faceIndex);
                        if (picked != null)
                        {
                            if (e.shift)
                            {
                                if (!SelectedBrushes.Contains(picked))
                                    SelectedBrushes.Add(picked);
                            }
                            else
                            {
                                SelectedBrushes.Clear();
                                SelectedBrushes.Add(picked);
                            }
                            ActiveBrush = picked;
                            ActiveFaceIndex = faceIndex;
                        }
                        else if (!e.shift)
                        {
                            ClearSelection();
                        }
                        StateChanged?.Invoke();
                        view.Repaint();
                    }
                    break;
            }
        }

        /// <summary>Normal of the plane a face drag is measured against:
        /// contains the face normal and faces the camera as much as possible
        /// (the face normal projected onto the camera-facing plane). Looking
        /// straight down the face normal, in-plane cursor motion carries no
        /// extrusion meaning — fall back to a camera-facing plane so the drag
        /// still resolves.</summary>
        private static V3 FaceDragPlaneNormal(V3 faceNormal, SceneView view)
        {
            var cameraForward = view.camera.transform.forward.ToNumerics();
            // n_projected = component of the face normal facing the camera.
            var projected = faceNormal
                - V3.Dot(faceNormal, cameraForward) * cameraForward;
            if (projected.LengthSquared() < 1e-12f)
                return -cameraForward;
            // Plane containing the face normal whose surface normal is the
            // in-screen axis perpendicular to the projected normal.
            var inPlane = V3.Normalize(V3.Cross(projected, cameraForward));
            return V3.Normalize(V3.Cross(faceNormal, inPlane));
        }

        private static bool RayPlane(SceneView view, Event e, BrushPlane plane, out V3 point)
        {
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var origin = ray.origin.ToNumerics();
            var direction = ray.direction.ToNumerics();
            float denom = V3.Dot(plane.Normal, direction);
            if (MathF.Abs(denom) < 1e-6f)
            {
                point = default;
                return false;
            }
            float t = (plane.Distance - V3.Dot(plane.Normal, origin)) / denom;
            if (t < 0f)
            {
                point = default;
                return false;
            }
            point = origin + direction * t;
            return true;
        }

        /// <summary>Ray vs wound polygons; nearest hit wins. Returns the face
        /// index of the hit polygon. Public for the panels (material
        /// drop onto SceneView faces, eyedropper).</summary>
        public static BrushNode PickBrush(Session session, SceneView view, Event e, out int faceIndex)
        {
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var origin = ray.origin.ToNumerics();
            var direction = ray.direction.ToNumerics();

            BrushNode best = null;
            faceIndex = -1;
            float bestT = float.MaxValue;

            foreach (var node in session.Document.AllNodes())
            {
                if (node is not BrushNode brushNode || brushNode.Brush == null
                    || !LeakDetector.IsEffectivelyVisible(brushNode)
                    || LeakDetector.IsEffectivelyLocked(brushNode))
                    continue;

                var faces = brushNode.Brush.Faces;
                foreach (var poly in WindingCache.Wind(brushNode.Brush))
                {
                    var plane = poly.Face.Plane;
                    float denom = V3.Dot(plane.Normal, direction);
                    if (MathF.Abs(denom) < 1e-6f)
                        continue;
                    float t = (plane.Distance - V3.Dot(plane.Normal, origin)) / denom;
                    if (t < 0f || t >= bestT)
                        continue;
                    if (!PointInPolygon(poly, origin + direction * t, plane.Normal))
                        continue;
                    for (int i = 0; i < faces.Count; i++)
                        if (ReferenceEquals(faces[i], poly.Face))
                        {
                            faceIndex = i;
                            break;
                        }
                    bestT = t;
                    best = brushNode;
                }
            }
            return best;
        }

        /// <summary>Wound polygons are outward-CCW: inside iff the point is on
        /// the positive side of every edge cross product.</summary>
        private static bool PointInPolygon(FacePolygon poly, V3 point, V3 normal)
        {
            var points = poly.Points;
            for (int i = 0; i < points.Count; i++)
            {
                var edge = points[(i + 1) % points.Count] - points[i];
                if (V3.Dot(V3.Cross(edge, point - points[i]), normal) < -1e-4f)
                    return false;
            }
            return true;
        }

        private static bool TryPickVertex(Session session, Event e, float pixelRadius,
            out BrushNode node, out V3 vertex)
        {
            node = null;
            vertex = default;
            float best = pixelRadius * pixelRadius;

            foreach (var candidate in session.Document.AllNodes())
            {
                if (candidate is not BrushNode brushNode || brushNode.Brush == null
                    || !LeakDetector.IsEffectivelyVisible(brushNode)
                    || LeakDetector.IsEffectivelyLocked(brushNode))
                    continue;
                foreach (var poly in WindingCache.Wind(brushNode.Brush))
                    foreach (var point in poly.Points)
                    {
                        var gui = HandleUtility.WorldToGUIPoint(point.ToUnity());
                        float distance = ((Vector2)gui - e.mousePosition).sqrMagnitude;
                        if (distance < best)
                        {
                            best = distance;
                            node = brushNode;
                            vertex = point;
                        }
                    }
            }
            return node != null;
        }

        /// <summary>Indices of faces whose plane contains the vertex.</summary>
        private static List<int> FacesTouching(Brush brush, V3 vertex)
        {
            var result = new List<int>();
            for (int i = 0; i < brush.Faces.Count; i++)
                if (MathF.Abs(brush.Faces[i].Plane.SignedDistanceTo(vertex)) <= BrushEpsilon.Distance)
                    result.Add(i);
            return result;
        }

        /// <summary>Moves the given face planes by delta·normal; validated.
        /// Beyond convexity, the result must not collapse along any axis —
        /// a drag that flattens the brush to a plane is convexity-adjacent
        /// enough to slip past the epsilon and must never commit.</summary>
        private static Brush MovePlanes(Brush brush, List<int> faceIndices, V3 delta)
        {
            var faces = new List<BrushFace>(brush.Faces.Count);
            foreach (var f in brush.Faces)
                faces.Add(f.Clone());
            foreach (int i in faceIndices)
            {
                var plane = faces[i].Plane;
                faces[i].Plane = new BrushPlane(plane.Normal, plane.Distance + V3.Dot(plane.Normal, delta));
            }
            var moved = new Brush(faces);
            if (!ConvexityValidator.IsValid(moved))
                return null;
            var bounds = Measurement.Measure(moved);
            var size = bounds.Max - bounds.Min;
            if (size.X <= BrushEpsilon.Distance * 10f
                || size.Y <= BrushEpsilon.Distance * 10f
                || size.Z <= BrushEpsilon.Distance * 10f)
                return null;
            return moved;
        }

        #endregion

        #region Clip

        private static void DoClip(SceneView view, BrushDocumentBehaviour target, Event e, int controlId)
        {
            switch (RouteEventType(e, controlId))
            {
                case EventType.MouseDown:
                    // Click: add clip points 1 and 2; ctrl+click adds the 3rd
                    // (full 3-point plane). Points land on the pivot-anchored
                    // work plane and are drawn exactly where they were placed.
                    if (e.button == 0 && !e.alt && MouseToWorld(view, e, out var press))
                    {
                        int maxPoints = e.control ? 3 : 2;
                        if (_clipPoints.Count < maxPoints)
                        {
                            _clipPoints.Add(SnapPoint(target, press, e.control));
                            e.Use();
                            view.Repaint();
                        }
                    }
                    break;

                case EventType.KeyDown:
                    if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ClipKeepSide, e))
                    {
                        _clipKeep = _clipKeep == EKeepSide.Front ? EKeepSide.Back : EKeepSide.Front;
                        e.Use();
                        view.Repaint();
                    }
                    else if (BlockoutBrushShortcuts.Matches(BlockoutBrushShortcuts.EAction.ClipCommit, e)
                        && _clipPoints.Count >= 2)
                    {
                        e.Use();
                        CommitClip(view, target);
                    }
                    break;
            }
        }

        private static BrushPlane ClipPlane(SceneView view)
        {
            var forward = view.camera.transform.forward.ToNumerics();
            var plane = _clipPoints.Count >= 3
                ? Clipper.PlaneFrom3Points(_clipPoints[0], _clipPoints[1], _clipPoints[2])
                : Clipper.PlaneFrom2Points(_clipPoints[0], _clipPoints[1], forward);
            return _clipKeep == EKeepSide.Back ? plane.Flipped() : plane;
        }

        private static void CommitClip(SceneView view, BrushDocumentBehaviour target)
        {
            var session = GetSession(target);
            var plane = ClipPlane(view);

            // Targets: current selection, else the brush under the first clip point.
            var targets = new List<BrushNode>(SelectedBrushes);
            if (targets.Count == 0)
            {
                var ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
                var picked = PickBrush(session, view, Event.current, out _);
                if (picked != null)
                    targets.Add(picked);
            }

            var commands = new List<IDocumentCommand>();
            var newSelection = new List<BrushNode>();
            foreach (var node in targets)
            {
                var results = Clipper.Clip(node.Brush, plane, EKeepSide.Front);
                var newNodes = new List<DocumentNode>(results.Count);
                for (int i = 0; i < results.Count; i++)
                {
                    var newNode = new BrushNode
                    {
                        Name = $"{node.Name} clip {i + 1}",
                        Brush = results[i],
                    };
                    newNodes.Add(newNode);
                    newSelection.Add(newNode);
                }
                commands.Add(new ReplaceNodeCommand(node, newNodes, "Clip"));
            }

            _clipPoints.Clear();

            if (commands.Count > 0)
            {
                Commit(target, new CompositeCommand("Clip", commands), "Clip brush");
                SelectedBrushes.Clear();
                SelectedBrushes.AddRange(newSelection);
                ActiveBrush = newSelection.Count > 0 ? newSelection[0] : null;
                ActiveFaceIndex = -1;
                StateChanged?.Invoke();
            }
        }

        #endregion

        #region Preview drawing

        private static void DrawPreviews(SceneView view, BrushDocumentBehaviour target)
        {
            var session = GetSession(target);

            // Pointfiles: last leak paths as red polylines (Hammer style).
            DrawLeakPaths(view, session);

            // Wireframe render mode: preview mesh renderers are hidden, so
            // the whole document is drawn as Handles wires here.
            if (RenderMode == ERenderMode.Wireframe && session != null)
            {
                foreach (var node in session.Document.AllNodes())
                    if (node is BrushNode wireNode && wireNode.Brush != null
                        && LeakDetector.IsEffectivelyVisible(wireNode))
                        DrawBrushWire(wireNode.Brush, new Color(0.7f, 0.7f, 0.7f));
            }

            // Selection + active face.
            foreach (var node in SelectedBrushes)
                if (node.Brush != null)
                    DrawBrushWire(node.Brush, new Color(1f, 0.85f, 0.1f));

            if (ActiveBrush != null && ActiveBrush.Brush != null
                && ActiveFaceIndex >= 0 && ActiveFaceIndex < ActiveBrush.Brush.Faces.Count)
            {
                var face = ActiveBrush.Brush.Faces[ActiveFaceIndex];
                foreach (var poly in WindingCache.Wind(ActiveBrush.Brush))
                {
                    if (!ReferenceEquals(poly.Face, face))
                        continue;
                    // Fill + outline so the selected face is readable against the
                    // mesh, not just a thin wire (Stage 7 UX pass).
                    FillPolygon(poly, new Color(1f, 0.4f, 0.1f, 0.25f));
                    DrawPolygon(poly, new Color(1f, 0.4f, 0.1f), closed: true);
                    // Normal highlight.
                    var centroid = V3.Zero;
                    foreach (var p in poly.Points)
                        centroid += p;
                    centroid /= System.Math.Max(1, poly.Points.Count);
                    Handles.color = new Color(1f, 0.4f, 0.1f);
                    Handles.DrawLine(centroid.ToUnity(),
                        (centroid + face.Plane.Normal * Grid.Size).ToUnity());
                }
            }

            // PolyBrush-style manipulation handles for the active brush plus
            // the selection transform handle. Registered during Layout in
            // DoSelect (stable control IDs); drawn here during Repaint.
            if (SubMode == EToolSubMode.Select && _dragKind == EDragKind.None)
                DrawManipHandles();

            // Drag previews.
            switch (_dragKind)
            {
                case EDragKind.Create:
                {
                    var brushes = BuildShape(SubMode, _dragStart, _dragCurrent);
                    if (brushes != null)
                        foreach (var brush in brushes)
                            DrawBrushWire(brush, new Color(0.3f, 1f, 0.5f));
                    break;
                }
                case EDragKind.Face:
                {
                    try
                    {
                        var preview = BrushOps.ExtrudeFace(
                            _faceDragNode.Brush, _faceDragIndex, _faceDragDelta);
                        DrawBrushWire(preview, new Color(0.3f, 1f, 0.5f));
                    }
                    catch (KernelException)
                    {
                        DrawBrushWire(_faceDragNode.Brush, new Color(1f, 0.2f, 0.2f));
                    }
                    break;
                }
                case EDragKind.Vertex:
                {
                    var preview = MovePlanes(_vertexDragNode.Brush, _vertexDragFaces, _vertexDragDelta);
                    DrawBrushWire(preview ?? _vertexDragNode.Brush,
                        preview != null ? new Color(0.3f, 1f, 0.5f) : new Color(1f, 0.2f, 0.2f));
                    break;
                }
                case EDragKind.Move:
                {
                    if (_moveDragNodes != null)
                    {
                        var translation = M4.CreateTranslation(_moveDragDelta);
                        foreach (var moveNode in _moveDragNodes)
                            DrawBrushWire(moveNode.Brush.Transformed(translation),
                                new Color(0.3f, 1f, 0.5f));
                    }
                    break;
                }
            }

            // Clip preview.
            if (SubMode == EToolSubMode.Clip && _clipPoints.Count > 0)
            {
                Handles.color = new Color(0.2f, 0.8f, 1f);
                for (int i = 0; i < _clipPoints.Count; i++)
                {
                    Handles.DrawSolidDisc(_clipPoints[i].ToUnity(),
                        view.camera.transform.forward, Grid.Size * 0.05f);
                    if (i > 0)
                        Handles.DrawLine(_clipPoints[i - 1].ToUnity(), _clipPoints[i].ToUnity());
                }

                if (_clipPoints.Count >= 2)
                {
                    var plane = ClipPlane(view);
                    var targets = SelectedBrushes.Count > 0
                        ? SelectedBrushes
                        : new List<BrushNode>();
                    foreach (var node in targets)
                    {
                        if (node.Brush == null)
                            continue;
                        foreach (var result in Clipper.Clip(node.Brush, plane, EKeepSide.Front))
                            DrawBrushWire(result, new Color(0.2f, 0.8f, 1f));
                    }
                }
            }
        }

        /// <summary>Draws each LeakOriginNode's LastLeakPath as a red polyline
        /// plus an origin marker (Hammer pointfile style).</summary>
        public static void DrawLeakPaths(SceneView view, Session session)
        {
            if (session == null)
                return;
            // Early-out: skip the node walk when no origin has a path.
            bool anyPath = false;
            foreach (var node in session.Document.AllNodes())
                if (node is LeakOriginNode o && o.LastLeakPath != null && o.LastLeakPath.Count >= 2)
                { anyPath = true; break; }
            if (!anyPath)
                return;
            foreach (var node in session.Document.AllNodes())
            {
                if (node is not LeakOriginNode origin)
                    continue;

                Handles.color = new Color(1f, 0.1f, 0.1f);
                Handles.DrawSolidDisc(origin.Position.ToUnity(),
                    view.camera.transform.forward, Grid.Size * 0.05f);

                var path = origin.LastLeakPath;
                if (path.Count < 2)
                    continue;
                Handles.color = Color.red;
                for (int i = 0; i < path.Count - 1; i++)
                    Handles.DrawLine(path[i].ToUnity(), path[i + 1].ToUnity());
            }
        }

        #region Camera bookmarks (VPT-5)

        private const string BookmarkPrefPrefix = "BlockoutBrush.Bookmark.";

        // EditorPrefs are global per OS user — scope by project so camera
        // pivots from one project never restore in another.
        private static string BookmarkKey(int slot)
            => BookmarkPrefPrefix + Application.dataPath.GetHashCode() + "." + slot;

        private static bool TryHandleBookmarkHotkey(SceneView view, Event e)
        {
            int slot = -1;
            if (e.keyCode >= KeyCode.Alpha0 && e.keyCode <= KeyCode.Alpha9)
                slot = e.keyCode - KeyCode.Alpha0;
            else if (e.keyCode >= KeyCode.Keypad0 && e.keyCode <= KeyCode.Keypad9)
                slot = e.keyCode - KeyCode.Keypad0;
            if (slot < 0 || e.alt)
                return false;

            if (e.control)
            {
                SaveBookmark(slot, view);
                e.Use();
                return true;
            }
            // Restore requires Shift: plain digits 1-7 are sub-mode hotkeys
            // (BlockoutBrushShortcuts defaults) and must stay reachable even
            // when bookmarks are stored in those slots.
            if (e.shift && LoadBookmark(slot, view))
            {
                e.Use();
                return true;
            }
            return false;
        }

        public static void SaveBookmark(int slot, SceneView view)
        {
            var bookmark = new CameraBookmark
            {
                Pivot = view.pivot.ToNumerics(),
                Rotation = view.rotation.ToNumerics(),
                Size = view.size,
            };
            EditorPrefs.SetString(BookmarkKey(slot), bookmark.Format());
        }

        public static bool LoadBookmark(int slot, SceneView view)
        {
            if (!CameraBookmark.TryParse(
                    EditorPrefs.GetString(BookmarkKey(slot), string.Empty),
                    out var bookmark))
                return false;
            view.pivot = bookmark.Pivot.ToUnity();
            view.rotation = bookmark.Rotation.ToUnity();
            view.size = bookmark.Size;
            view.Repaint();
            return true;
        }

        #endregion

        #region Autosave + backups (IO-2)

        private const double AutosaveDebounceSeconds = 30.0;

        private static readonly HashSet<BrushDocumentAsset> _dirtyAssets
            = new HashSet<BrushDocumentAsset>();

        private static readonly HashSet<BrushDocumentAsset> _warnedBackups
            = new HashSet<BrushDocumentAsset>();

        private static readonly Dictionary<CommandStack, double> _changeTimes
            = new Dictionary<CommandStack, double>();

        private static void InitializePersistence()
        {
            EditorApplication.update += AutosaveUpdate;
        }

        private static void SubscribeAutosave(BrushDocumentAsset asset, Session session)
        {
            session.Commands.Changed += () =>
            {
                _dirtyAssets.Add(asset);
                _changeTimes[session.Commands] = EditorApplication.timeSinceStartup;
            };
        }

        private static void AutosaveUpdate()
        {
            // Live snapping state: hold Shift during a drag to temporarily
            // invert the snap toggle (Hammer idiom). Reset every frame outside
            // MouseDown/Drag handling — KeyUp is not reliably delivered with a
            // hot control, so the modifier is only read fresh per event.
            if (_dirtyAssets.Count == 0)
                return;

            double now = EditorApplication.timeSinceStartup;
            var remaining = new List<BrushDocumentAsset>();
            foreach (var asset in _dirtyAssets)
            {
                if (asset == null
                    || !_sessions.TryGetValue(asset, out var session))
                    continue;
                if (!_changeTimes.TryGetValue(session.Commands, out double lastChange)
                    || now - lastChange < AutosaveDebounceSeconds)
                {
                    remaining.Add(asset);
                    continue;
                }
                // Debounced autosave: the session already keeps asset.Text
                // authoritative, so persisting is a plain SaveAssets.
                AssetDatabase.SaveAssetIfDirty(asset);
                _changeTimes.Remove(session.Commands);
            }
            _dirtyAssets.Clear();
            foreach (var asset in remaining)
                _dirtyAssets.Add(asset);
        }

        /// <summary>Explicit save with rotating backups (bak1..bak3).</summary>
        public static void SaveExplicit(BrushDocumentAsset asset)
        {
            if (asset == null)
                return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path))
                DocumentBackups.RotateBackups(path);
            AssetDatabase.SaveAssetIfDirty(asset);
            _dirtyAssets.Remove(asset);
        }

        /// <summary>Warns (once per asset) when bak1 is newer than the asset
        /// on load — recovery is explicit, never automatic.</summary>
        private static void WarnNewerBackup(BrushDocumentAsset asset)
        {
            if (asset == null || !_warnedBackups.Add(asset))
                return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path) && DocumentBackups.HasNewerBackup(path))
            {
                Debug.LogWarning(
                    $"[BlockoutBrush] {path}.bak1 is newer than the asset. " +
                    "A previous session may not have been saved; restore the .bak manually if needed.");
            }
        }

        #endregion

        public static void DrawBrushWire(Brush brush, Color color)
        {
            foreach (var poly in WindingCache.Wind(brush))
                DrawPolygon(poly, color, closed: true);
        }

        private static void DrawPolygon(FacePolygon poly, Color color, bool closed)
        {
            var points = poly.Points;
            if (points.Count < 2)
                return;
            Handles.color = color;
            for (int i = 0; i < points.Count - 1; i++)
                Handles.DrawLine(points[i].ToUnity(), points[i + 1].ToUnity());
            if (closed)
                Handles.DrawLine(points[points.Count - 1].ToUnity(), points[0].ToUnity());
        }

        /// <summary>Fan-fill a convex wound polygon (selection highlight).</summary>
        private static void FillPolygon(FacePolygon poly, Color fill)
        {
            var points = poly.Points;
            if (points.Count < 3)
                return;
            var previous = Handles.color;
            Handles.color = fill;
            for (int i = 1; i < points.Count - 1; i++)
                Handles.DrawAAConvexPolygon(
                    points[0].ToUnity(), points[i].ToUnity(), points[i + 1].ToUnity());
            Handles.color = previous;
        }

        #region Manipulation handles (Stage 7 UX)

        /// <summary>Registers clickable handles (face centers, edge midpoints,
        /// corners, whole-brush move) in _handles. Must run during the Layout
        /// pass: GUIUtility.GetControlID allocates valid, stable control IDs
        /// only there — calling it during Repaint produced mismatched IDs that
        /// HandleUtility.AddControl could never hit-test (the face-center
        /// handle appearing inert). Called from DoSelect's Layout case.</summary>
        private static void BuildManipHandles()
        {
            _handles.Clear();

            var node = ActiveBrush;
            if (node != null && node.Brush != null
                && !LeakDetector.IsEffectivelyLocked(node))
                BuildBrushHandles(node);

            // Hammer-style transform handle at the center of the shared bounds
            // of the movable selection (skips locked nodes; single-brush move
            // is allowed even when nothing else is selected).
            var movable = new List<BrushNode>();
            foreach (var selected in SelectedBrushes)
                if (selected != null && selected.Brush != null
                    && !LeakDetector.IsEffectivelyLocked(selected))
                    movable.Add(selected);
            if (movable.Count > 0)
            {
                bool any = false;
                var min = V3.Zero;
                var max = V3.Zero;
                foreach (var selected in movable)
                {
                    var bounds = Measurement.Measure(selected.Brush);
                    min = any ? V3.Min(min, bounds.Min) : bounds.Min;
                    max = any ? V3.Max(max, bounds.Max) : bounds.Max;
                    any = true;
                }
                RegisterHandle(EHandleKind.Move, null, (min + max) * 0.5f, null);
            }
        }

        private static void BuildBrushHandles(BrushNode node)
        {
            var polys = new List<FacePolygon>(WindingCache.Wind(node.Brush));
            var faces = node.Brush.Faces;

            foreach (var poly in polys)
            {
                int faceIndex = FaceIndexOf(faces, poly.Face);
                if (faceIndex < 0)
                    continue;

                // Face-center handle.
                var centroid = V3.Zero;
                foreach (var p in poly.Points)
                    centroid += p;
                centroid /= System.Math.Max(1, poly.Points.Count);
                RegisterHandle(EHandleKind.Face, node, centroid,
                    new List<int> { faceIndex });

                var points = poly.Points;
                for (int i = 0; i < points.Count; i++)
                {
                    var a = points[i];
                    var b = points[(i + 1) % points.Count];

                    // Corner handles (vertex drag equivalent).
                    RegisterHandle(EHandleKind.Corner, node, a,
                        FacesTouching(node.Brush, a));

                    // Edge-midpoint handles: find the adjacent face sharing
                    // both endpoints.
                    int adjacent = FindAdjacentFace(polys, faces, poly.Face, a, b);
                    if (adjacent >= 0)
                        RegisterHandle(EHandleKind.Edge, node, (a + b) * 0.5f,
                            new List<int> { faceIndex, adjacent });
                }
            }
        }

        /// <summary>Draws the registered manipulation handles (Repaint pass
        /// only — registration lives in BuildManipHandles during Layout).</summary>
        private static void DrawManipHandles()
        {
            foreach (var handle in _handles)
            {
                bool isMove = handle.Kind == EHandleKind.Move;
                float size = HandleUtility.GetHandleSize(handle.Origin.ToUnity())
                    * (isMove ? 0.1f : 0.06f);
                Handles.color = GUIUtility.hotControl == handle.ControlId
                    ? new Color(1f, 0.6f, 0.1f)
                    : isMove
                        ? new Color(0.3f, 0.9f, 1f)
                        : handle.Kind == EHandleKind.Face
                            ? new Color(1f, 1f, 1f, 0.9f)
                            : new Color(1f, 1f, 1f, 0.55f);
                Handles.DrawWireCube(handle.Origin.ToUnity(), Vector3.one * size);
                if (isMove || handle.Kind == EHandleKind.Face)
                    Handles.DrawSolidDisc(handle.Origin.ToUnity(),
                        Camera.current != null ? Camera.current.transform.forward : Vector3.back,
                        size * 0.5f);
            }
        }

        private static void RegisterHandle(EHandleKind kind, BrushNode node,
            V3 origin, List<int> faceIndices)
        {
            // Deduplicate corners/edges shared by multiple polygons.
            foreach (var existing in _handles)
                if (existing.Kind == kind && existing.Node == node
                    && (existing.Origin - origin).LengthSquared() < 1e-8f)
                    return;
            _handles.Add(new ManipHandle
            {
                ControlId = GUIUtility.GetControlID(FocusType.Passive),
                Kind = kind,
                Node = node,
                Origin = origin,
                Faces = faceIndices,
            });
        }

        private static int FaceIndexOf(IReadOnlyList<BrushFace> faces, BrushFace face)
        {
            for (int i = 0; i < faces.Count; i++)
                if (ReferenceEquals(faces[i], face))
                    return i;
            return -1;
        }

        /// <summary>Index of the face (other than `exclude`) whose wound polygon
        /// contains both edge endpoints.</summary>
        private static int FindAdjacentFace(List<FacePolygon> polys,
            IReadOnlyList<BrushFace> faces, BrushFace exclude, V3 a, V3 b)
        {
            foreach (var poly in polys)
            {
                if (ReferenceEquals(poly.Face, exclude))
                    continue;
                bool hasA = false, hasB = false;
                foreach (var p in poly.Points)
                {
                    if ((p - a).LengthSquared() < 1e-8f) hasA = true;
                    if ((p - b).LengthSquared() < 1e-8f) hasB = true;
                }
                if (hasA && hasB)
                    return FaceIndexOf(faces, poly.Face);
            }
            return -1;
        }

        /// <summary>Finds a registered handle under the cursor. Radius matches
        /// the Layout-time AddControl radius; keep both generous — the previous
        /// 10–12 px was tighter than the drawn handle at close zoom and read as
        /// "face-center handles do nothing".</summary>
        private static bool TryPickHandle(Event e, out ManipHandle handle)
        {
            handle = default;
            float best = HandlePickRadius * HandlePickRadius;
            bool found = false;
            foreach (var candidate in _handles)
            {
                var gui = (Vector2)HandleUtility.WorldToGUIPoint(candidate.Origin.ToUnity());
                float distance = (gui - e.mousePosition).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    handle = candidate;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Starts a drag from a manipulation handle, reusing the
        /// face/vertex drag machinery.</summary>
        private static bool BeginHandleDrag(SceneView view, ManipHandle handle, Event e, int controlId)
        {
            switch (handle.Kind)
            {
                case EHandleKind.Face:
                {
                    var plane = handle.Node.Brush.Faces[handle.Faces[0]].Plane;
                    // The drag ray must hit the face plane in front of the
                    // camera; at glancing angles that can fail even though the
                    // face-center handle was picked cleanly. Falling back to
                    // the handle origin keeps the handle usable — only the
                    // initial travel reference shifts.
                    if (!RayPlane(view, e, plane, out var p0))
                        p0 = handle.Origin;
                    _faceDragNode = handle.Node;
                    _faceDragIndex = handle.Faces[0];
                    _faceDragOrigin = p0;
                    _faceDragPlaneNormal = FaceDragPlaneNormal(plane.Normal, view);
                    _faceDragDelta = 0f;
                    _dragKind = EDragKind.Face;
                    GUIUtility.hotControl = controlId;
                    _handleDragId = handle.ControlId;
                    _handleDrag = handle;
                    return true;
                }
                case EHandleKind.Edge:
                case EHandleKind.Corner:
                {
                    if (handle.Faces == null || handle.Faces.Count < 2)
                        return false;
                    var brush = handle.Node.Brush;
                    var normalA = brush.Faces[handle.Faces[0]].Plane.Normal;
                    var normalB = brush.Faces[handle.Faces[1]].Plane.Normal;

                    V3 dragPlaneNormal;
                    if (handle.Kind == EHandleKind.Corner)
                    {
                        // Corner (vertex) drag: translate the touching planes on
                        // the locked work plane, but through the CORNER — the
                        // old pivot-anchored work plane made an XZ drag pick up
                        // a Y offset (corner Y minus pivot Y), so corners
                        // appeared to change the box height.
                        dragPlaneNormal = WorkPlaneNormal(view).ToNumerics();
                    }
                    else
                    {
                        // Edge drag: the edge-perpendicular plane through the
                        // edge, regardless of the locked work plane. The plane
                        // faces the average of the two face normals so a drag
                        // can move either face (a top edge moves the top face
                        // up/down and/or the side face in/out) instead of being
                        // pinned to one of them.
                        var edgeDir = V3.Cross(normalA, normalB);
                        if (edgeDir.LengthSquared() < 1e-12f)
                            return false;
                        var facing = normalA + normalB;
                        dragPlaneNormal = facing.LengthSquared() > 1e-12f
                            ? V3.Cross(edgeDir, facing)
                            : V3.Cross(edgeDir, normalA);
                        if (dragPlaneNormal.LengthSquared() < 1e-12f)
                            return false;
                        dragPlaneNormal = V3.Normalize(dragPlaneNormal);
                    }

                    _vertexDragNode = handle.Node;
                    _vertexDragOrigin = handle.Origin;
                    _vertexDragPlaneNormal = dragPlaneNormal;
                    _vertexDragDelta = V3.Zero;
                    _vertexDragFaces = handle.Faces;
                    _dragKind = EDragKind.Vertex;
                    GUIUtility.hotControl = controlId;
                    _handleDragId = handle.ControlId;
                    _handleDrag = handle;
                    return true;
                }
                case EHandleKind.Move:
                {
                    // Whole-selection transform handle: drag on a camera-facing
                    // plane through the shared bounds center; delta commits as
                    // one CompositeCommand.
                    _moveDragNodes = new List<BrushNode>();
                    foreach (var selected in SelectedBrushes)
                        if (selected != null && selected.Brush != null
                            && !LeakDetector.IsEffectivelyLocked(selected))
                            _moveDragNodes.Add(selected);
                    if (_moveDragNodes.Count == 0)
                        return false;
                    var cameraForward = view.camera.transform.forward.ToNumerics();
                    _moveDragOrigin = cameraForward;
                    _moveDragPoint0 = handle.Origin;
                    _moveDragDelta = V3.Zero;
                    _dragKind = EDragKind.Move;
                    GUIUtility.hotControl = controlId;
                    _handleDragId = handle.ControlId;
                    _handleDrag = handle;
                    return true;
                }
            }
            return false;
        }

        #endregion

        #endregion
    }
}
