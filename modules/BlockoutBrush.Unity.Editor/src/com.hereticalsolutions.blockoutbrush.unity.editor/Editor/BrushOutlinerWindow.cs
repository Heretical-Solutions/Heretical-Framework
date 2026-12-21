using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.BlockoutBrush.Unity;
using HereticalSolutions.Math.Unity;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Outliner: node tree of the target document with inline
    /// rename, search + type filters, visibility/lock toggles, selection sync
    /// with BlockoutBrushToolMode.SelectedBrushes, delete and group. Every
    /// mutation routes through BlockoutBrushToolMode.Commit.
    /// </summary>
    public sealed class BrushOutlinerWindow : EditorWindow
    {
        private enum ETypeFilter { All, Brushes, Groups, Markers }

        private string _search = string.Empty;
        private ETypeFilter _typeFilter = ETypeFilter.All;

        private Vector2 _scroll;

        private readonly HashSet<string> _collapsed = new HashSet<string>();

        private string _renamingId;
        private string _renameText = string.Empty;

        [MenuItem("Tools/BlockoutBrush/Outliner")]
        public static void Open()
        {
            GetWindow<BrushOutlinerWindow>("Brush Outliner");
        }

        private void OnEnable()
        {
            BlockoutBrushToolMode.StateChanged += Repaint;
        }

        private void OnDisable()
        {
            BlockoutBrushToolMode.StateChanged -= Repaint;
        }

        private void OnGUI()
        {
            var target = BlockoutBrushToolMode.ResolveTarget();
            if (target == null)
            {
                EditorGUILayout.HelpBox(
                    "Select a BrushDocumentBehaviour in the scene to inspect its document.",
                    MessageType.Info);
                return;
            }

            var session = BlockoutBrushToolMode.GetSession(target);

            DrawToolbar(target, session);

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;
                foreach (var child in session.Document.Root.Children)
                    DrawNode(target, child, 0);
            }
        }

        private void DrawToolbar(BrushDocumentBehaviour target, BlockoutBrushToolMode.Session session)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _search = GUILayout.TextField(_search, EditorStyles.toolbarSearchField,
                    GUILayout.Width(160));
                _typeFilter = (ETypeFilter)GUILayout.Toolbar((int)_typeFilter,
                    new[] { "All", "Brushes", "Groups", "Markers" },
                    EditorStyles.toolbarButton, GUILayout.Width(220));

                GUILayout.FlexibleSpace();

                GUI.enabled = BlockoutBrushToolMode.SelectedBrushes.Count > 0;
                if (GUILayout.Button("Group", EditorStyles.toolbarButton, GUILayout.Width(50)))
                    GroupSelection(target, session);
                if (GUILayout.Button("Delete", EditorStyles.toolbarButton, GUILayout.Width(55)))
                    DeleteSelection(target);
                GUI.enabled = true;

                if (GUILayout.Button("New layer", EditorStyles.toolbarButton, GUILayout.Width(70)))
                    CreateLayer(target, session);
                if (GUILayout.Button("Leak origin", EditorStyles.toolbarButton, GUILayout.Width(75)))
                    AddLeakOriginAtPivot(target, session);
            }
        }

        private void DrawNode(BrushDocumentBehaviour target, DocumentNode node, int depth)
        {
            if (!MatchesFilter(node))
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(depth * 14f);

                bool isGroup = node is GroupNode g && g.Children.Count > 0;
                if (isGroup)
                {
                    bool expanded = !_collapsed.Contains(node.Id);
                    var foldout = GUILayout.Toggle(expanded, expanded ? "▼" : "▶",
                        EditorStyles.label, GUILayout.Width(16));
                    if (foldout != expanded)
                    {
                        if (foldout) _collapsed.Remove(node.Id);
                        else _collapsed.Add(node.Id);
                    }
                }
                else
                {
                    GUILayout.Space(16);
                }

                // Visibility / lock toggles (commands).
                var visible = GUILayout.Toggle(node.Visible, "V", EditorStyles.miniButton,
                    GUILayout.Width(20));
                if (visible != node.Visible)
                    BlockoutBrushToolMode.Commit(target,
                        new SetVisibilityCommand(new[] { node }, visible), "Toggle visibility");

                var locked = GUILayout.Toggle(node.Locked, "L", EditorStyles.miniButton,
                    GUILayout.Width(20));
                if (locked != node.Locked)
                    BlockoutBrushToolMode.Commit(target,
                        new SetLockedCommand(new[] { node }, locked), "Toggle lock");

                // Name (inline rename on double click).
                bool selected = node is BrushNode brushSel
                    && BlockoutBrushToolMode.SelectedBrushes.Contains(brushSel);

                if (_renamingId == node.Id)
                {
                    GUI.SetNextControlName("RenameField");
                    _renameText = EditorGUILayout.TextField(_renameText);
                    bool commit = Event.current.type == EventType.KeyDown
                        && (Event.current.keyCode == KeyCode.Return
                            || Event.current.keyCode == KeyCode.KeypadEnter);
                    if (commit && _renameText != node.Name)
                        BlockoutBrushToolMode.Commit(target,
                            new RenameNodeCommand(node, _renameText), "Rename node");
                    if (commit
                        || (Event.current.type == EventType.KeyDown
                            && Event.current.keyCode == KeyCode.Escape))
                        _renamingId = null;
                    EditorGUI.FocusTextInControl("RenameField");
                }
                else
                {
                    var labelRect = GUILayoutUtility.GetRect(
                        new GUIContent(node.Name),
                        selected ? EditorStyles.boldLabel : EditorStyles.label);
                    if (selected)
                        EditorGUI.DrawRect(labelRect, new Color(0.24f, 0.48f, 0.9f, 0.35f));
                    GUI.Label(labelRect, node.Name,
                        selected ? EditorStyles.boldLabel : EditorStyles.label);

                    var e = Event.current;
                    if (e.type == EventType.MouseDown && labelRect.Contains(e.mousePosition))
                    {
                        if (e.clickCount == 2)
                        {
                            _renamingId = node.Id;
                            _renameText = node.Name;
                        }
                        else if (node is BrushNode brushNode)
                        {
                            SelectBrush(brushNode, e.shift);
                        }
                        e.Use();
                    }
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField(TypeTag(node), EditorStyles.miniLabel,
                    GUILayout.Width(50));
            }

            if (node is GroupNode group && !_collapsed.Contains(node.Id))
                foreach (var child in group.Children)
                    DrawNode(target, child, depth + 1);
        }

        private bool MatchesFilter(DocumentNode node)
        {
            bool typeOk = _typeFilter switch
            {
                ETypeFilter.Brushes => node is BrushNode,
                ETypeFilter.Groups => node is GroupNode,
                ETypeFilter.Markers => node is LeakOriginNode,
                _ => true,
            };
            if (!typeOk)
                return false;

            if (!string.IsNullOrEmpty(_search))
                return node.Name != null
                    && node.Name.IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) >= 0;

            return true;
        }

        private static string TypeTag(DocumentNode node)
        {
            return node switch
            {
                BrushNode => "brush",
                GroupNode g => g.IsLayer ? "layer" : "group",
                LeakOriginNode => "marker",
                _ => "node",
            };
        }

        /// <summary>Syncs outliner clicks into the tool mode's selection.</summary>
        public static void SelectBrush(BrushNode node, bool add)
        {
            if (!add)
                BlockoutBrushToolMode.SelectedBrushes.Clear();
            if (!BlockoutBrushToolMode.SelectedBrushes.Contains(node))
                BlockoutBrushToolMode.SelectedBrushes.Add(node);
            BlockoutBrushToolMode.ActiveBrush = node;
            BlockoutBrushToolMode.ActiveFaceIndex = -1;
            SceneView.RepaintAll();
        }

        /// <summary>Deletes the selected brushes (RemoveNodeCommand).</summary>
        public static void DeleteSelection(BrushDocumentBehaviour target)
        {
            if (target == null || BlockoutBrushToolMode.SelectedBrushes.Count == 0)
                return;

            var commands = new List<IDocumentCommand>();
            foreach (var node in BlockoutBrushToolMode.SelectedBrushes)
                if (node.Parent != null)
                    commands.Add(new RemoveNodeCommand(node));

            if (commands.Count == 0)
                return;

            BlockoutBrushToolMode.Commit(target,
                new CompositeCommand("Delete selection", commands), "Delete selection");
            BlockoutBrushToolMode.ClearSelection();
        }

        /// <summary>Creates a new layer (GroupNode with IsLayer = true) at the
        /// root.</summary>
        public static void CreateLayer(BrushDocumentBehaviour target, BlockoutBrushToolMode.Session session)
        {
            if (target == null || session == null)
                return;
            var layer = new GroupNode { Name = "Layer", IsLayer = true };
            BlockoutBrushToolMode.Commit(target,
                new AddNodeCommand(session.Document.Root, layer), "New layer");
        }

        /// <summary>Adds a LeakOriginNode at the SceneView pivot (grid-snapped)
        /// via command.</summary>
        public static void AddLeakOriginAtPivot(BrushDocumentBehaviour target, BlockoutBrushToolMode.Session session)
        {
            if (target == null || session == null)
                return;
            var view = SceneView.lastActiveSceneView;
            var pivot = view != null ? view.pivot : Vector3.zero;
            var origin = new LeakOriginNode
            {
                Name = "Leak origin",
                Position = BlockoutBrushToolMode.Grid.Snap(pivot.ToNumerics()),
            };
            BlockoutBrushToolMode.Commit(target,
                new AddNodeCommand(session.Document.Root, origin), "Add leak origin");
        }

        /// <summary>Groups the selected brushes: new GroupNode added at the
        /// common parent, brushes reparented into it (one CompositeCommand).</summary>
        public static void GroupSelection(BrushDocumentBehaviour target, BlockoutBrushToolMode.Session session)
        {
            if (target == null || session == null || BlockoutBrushToolMode.SelectedBrushes.Count == 0)
                return;

            // Only group siblings sharing a parent (typical case); mixed
            // parents group under the root instead.
            GroupNode parent = BlockoutBrushToolMode.SelectedBrushes[0].Parent;
            foreach (var node in BlockoutBrushToolMode.SelectedBrushes)
                if (node.Parent != parent)
                {
                    parent = session.Document.Root;
                    break;
                }
            parent ??= session.Document.Root;

            var group = new GroupNode { Name = "Group" };
            var commands = new List<IDocumentCommand> { new AddNodeCommand(parent, group) };
            foreach (var node in BlockoutBrushToolMode.SelectedBrushes)
            {
                if (node.Parent != null)
                    commands.Add(new RemoveNodeCommand(node));
                commands.Add(new AddNodeCommand(group, node));
            }

            BlockoutBrushToolMode.Commit(target,
                new CompositeCommand("Group selection", commands), "Group selection");
        }
    }
}
