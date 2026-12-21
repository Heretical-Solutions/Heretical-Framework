using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using NV2 = System.Numerics.Vector2;
using NV3 = System.Numerics.Vector3;

using HereticalSolutions.BlockoutBrush.Unity;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Material browser: folder tree from MaterialInfo.Folder,
    /// thumbnail grid, search, apply-to-selection, drag &amp; drop onto
    /// SceneView faces, eyedropper, replace-across-level
    /// and align buttons on the selected faces. All mutations
    /// route through BlockoutBrushToolMode.Commit.
    /// </summary>
    public sealed class BrushMaterialBrowserWindow : EditorWindow
    {
        public const string MaterialDragDataType = "BlockoutBrush.MaterialId";

        private sealed class FolderNode
        {
            public string Name;
            public string FullPath;
            public readonly List<FolderNode> Children = new List<FolderNode>();
        }

        private UnityMaterialCatalog _catalog;

        private string _search = string.Empty;
        private string _selectedFolder;
        private string _selectedMaterialId;

        private Vector2 _folderScroll;
        private Vector2 _gridScroll;

        private bool _eyedropper;

        private readonly List<MaterialInfo> _filtered = new List<MaterialInfo>();

        private FolderNode _folderRoot;

        [MenuItem("Tools/BlockoutBrush/Materials")]
        public static void Open()
        {
            GetWindow<BrushMaterialBrowserWindow>("Brush Materials");
        }

        private void OnEnable()
        {
            _catalog = new UnityMaterialCatalog();
            SceneView.duringSceneGui += OnSceneGUI;
            BlockoutBrushToolMode.StateChanged += Repaint;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            BlockoutBrushToolMode.StateChanged -= Repaint;
            _catalog.Invalidate();
        }

        #region IMGUI

        private void OnGUI()
        {
            var target = BlockoutBrushToolMode.ResolveTarget();

            DrawToolbar(target);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(180)))
                    DrawFolderTree();

                using (new EditorGUILayout.VerticalScope())
                    DrawGrid(target);
            }
        }

        private void DrawToolbar(BrushDocumentBehaviour target)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var search = GUILayout.TextField(_search, EditorStyles.toolbarSearchField,
                    GUILayout.Width(200));
                if (search != _search)
                {
                    _search = search;
                    Repaint();
                }

                GUILayout.FlexibleSpace();

                var eyedropper = GUILayout.Toggle(_eyedropper, "Eyedropper", EditorStyles.toolbarButton);
                if (eyedropper != _eyedropper)
                {
                    _eyedropper = eyedropper;
                    SceneView.RepaintAll();
                }

                GUI.enabled = target != null && !string.IsNullOrEmpty(_selectedMaterialId);
                if (GUILayout.Button("Apply", EditorStyles.toolbarButton, GUILayout.Width(50)))
                    ApplyToSelection(target, _selectedMaterialId);
                if (GUILayout.Button("Replace…", EditorStyles.toolbarButton, GUILayout.Width(70)))
                    ShowReplaceMenu(target);
                GUI.enabled = true;

                GUILayout.Space(8);

                GUI.enabled = target != null && SelectionFaceCount(target) > 0;
                if (GUILayout.Button("Reset rot", EditorStyles.toolbarButton))
                    AlignSelection(target, EAlignOp.ResetRotation);
                if (GUILayout.Button("Reset scale", EditorStyles.toolbarButton))
                    AlignSelection(target, EAlignOp.ResetScale);
                if (GUILayout.Button("Fit", EditorStyles.toolbarButton))
                    AlignSelection(target, EAlignOp.FitToFace);
                GUI.enabled = true;
            }
        }

        private void DrawFolderTree()
        {
            EnsureFolderTree();

            using (var scroll = new EditorGUILayout.ScrollViewScope(_folderScroll))
            {
                _folderScroll = scroll.scrollPosition;
                DrawFolderRow(null, "(all)", 0);
                foreach (var child in _folderRoot.Children)
                    DrawFolderNode(child, 0);
            }
        }

        private void DrawFolderNode(FolderNode node, int depth)
        {
            DrawFolderRow(node.FullPath, node.Name, depth);
            foreach (var child in node.Children)
                DrawFolderNode(child, depth + 1);
        }

        private void DrawFolderRow(string folder, string label, int depth)
        {
            bool selected = _selectedFolder == folder;
            var style = selected ? EditorStyles.boldLabel : EditorStyles.label;
            if (GUILayout.Toggle(selected, new string(' ', depth * 2) + label,
                    style, GUILayout.ExpandWidth(true)))
                _selectedFolder = folder;
        }

        private void DrawGrid(BrushDocumentBehaviour target)
        {
            RefreshFiltered();

            const float cell = 74f;

            using (var scroll = new EditorGUILayout.ScrollViewScope(_gridScroll))
            {
                _gridScroll = scroll.scrollPosition;

                float width = Mathf.Max(1f, position.width - 220f);
                int columns = Mathf.Max(1, (int)(width / cell));

                for (int row = 0; row * columns < _filtered.Count; row++)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int col = 0; col < columns; col++)
                        {
                            int index = row * columns + col;
                            if (index >= _filtered.Count)
                                break;
                            DrawGridCell(target, _filtered[index], cell);
                        }
                        GUILayout.FlexibleSpace();
                    }
                }
            }
        }

        private void DrawGridCell(BrushDocumentBehaviour target, MaterialInfo info, float cell)
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(cell)))
            {
                var thumbnail = Thumbnail(info);

                var content = new GUIContent(thumbnail, info.Id);
                var rect = GUILayoutUtility.GetRect(cell, cell, GUILayout.Width(cell), GUILayout.Height(cell));

                bool selected = _selectedMaterialId == info.Id;
                if (selected)
                    EditorGUI.DrawRect(rect, new Color(0.24f, 0.48f, 0.9f, 0.6f));

                if (GUI.Button(rect, content, GUIStyle.none))
                    _selectedMaterialId = info.Id;

                var dragEvent = Event.current;
                if (dragEvent.type == EventType.MouseDrag && rect.Contains(dragEvent.mousePosition))
                {
                    DragAndDrop.PrepareStartDrag();
                    DragAndDrop.SetGenericData(MaterialDragDataType, info.Id);
                    DragAndDrop.StartDrag(info.DisplayName ?? info.Id);
                    dragEvent.Use();
                }

                if (rect.Contains(dragEvent.mousePosition) && dragEvent.type == EventType.ContextClick)
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Apply to selection"), false, () =>
                        ApplyToSelection(BlockoutBrushToolMode.ResolveTarget(), info.Id));
                    menu.AddItem(new GUIContent("Replace across level…"), false, () =>
                        ShowReplaceMenu(BlockoutBrushToolMode.ResolveTarget(), info.Id));
                    menu.ShowAsContext();
                    dragEvent.Use();
                }

                EditorGUILayout.LabelField(info.DisplayName ?? info.Id,
                    EditorStyles.miniLabel, GUILayout.Width(cell));
            }
        }

        private static Texture2D Thumbnail(MaterialInfo info)
        {
            if (string.IsNullOrEmpty(info.ThumbnailKey) || info.ThumbnailKey.StartsWith("dev/"))
                return null;

            var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(info.ThumbnailKey);
            if (asset == null)
                return null;

            var preview = AssetPreview.GetAssetPreview(asset);
            return preview != null ? preview : AssetPreview.GetMiniThumbnail(asset);
        }

        #endregion

        #region Apply / replace / align (command-routed; also smoke-test entry points)

        /// <summary>
        /// Applies a material to the selected faces if any (active face), else
        /// to every face of the selected brushes. Returns the committed face
        /// count (0 = nothing done). Public for programmatic smoke tests.
        /// </summary>
        public static int ApplyToSelection(BrushDocumentBehaviour target, string materialId)
        {
            if (target == null || string.IsNullOrEmpty(materialId))
                return 0;

            var faces = SelectedFaceTargets();
            if (faces.Count == 0)
                return 0;

            BlockoutBrushToolMode.Commit(target, new SetMaterialCommand(faces, materialId),
                $"Apply {materialId}");
            return faces.Count;
        }

        /// <summary>Selected faces: the active face if set, else every face of
        /// every selected brush.</summary>
        private static List<SetMaterialCommand.FaceTarget> SelectedFaceTargets()
        {
            var faces = new List<SetMaterialCommand.FaceTarget>();
            if (BlockoutBrushToolMode.ActiveBrush != null
                && BlockoutBrushToolMode.ActiveFaceIndex >= 0
                && BlockoutBrushToolMode.ActiveFaceIndex < BlockoutBrushToolMode.ActiveBrush.Brush.Faces.Count)
            {
                faces.Add(new SetMaterialCommand.FaceTarget(
                    BlockoutBrushToolMode.ActiveBrush, BlockoutBrushToolMode.ActiveFaceIndex));
                return faces;
            }
            foreach (var node in BlockoutBrushToolMode.SelectedBrushes)
                if (node.Brush != null)
                    for (int i = 0; i < node.Brush.Faces.Count; i++)
                        faces.Add(new SetMaterialCommand.FaceTarget(node, i));
            return faces;
        }

        private int SelectionFaceCount(BrushDocumentBehaviour target)
        {
            return target == null ? 0 : SelectedFaceTargets().Count;
        }

        private void ShowReplaceMenu(BrushDocumentBehaviour target, string defaultTo = null)
        {
            if (target == null)
                return;

            var session = BlockoutBrushToolMode.GetSession(target);

            // Distinct material ids in use across the document.
            var inUse = new List<string>();
            foreach (var node in session.Document.AllNodes())
                if (node is BrushNode brushNode && brushNode.Brush != null)
                    foreach (var face in brushNode.Brush.Faces)
                        if (!inUse.Contains(face.MaterialId))
                            inUse.Add(face.MaterialId);

            var menu = new GenericMenu();
            foreach (var from in inUse)
            {
                string captured = from;
                menu.AddItem(new GUIContent($"From: {captured}"), false, () =>
                    ReplaceAcrossLevel(target, captured, defaultTo ?? _selectedMaterialId));
            }
            menu.ShowAsContext();
        }

        /// <summary>Replaces one material id with another on every face of the
        /// document. Public for programmatic smoke tests.</summary>
        public static void ReplaceAcrossLevel(BrushDocumentBehaviour target, string fromId, string toId)
        {
            if (target == null || string.IsNullOrEmpty(toId))
                return;
            var session = BlockoutBrushToolMode.GetSession(target);
            BlockoutBrushToolMode.Commit(target,
                new ReplaceMaterialCommand(session.Document, fromId, toId),
                $"Replace {fromId}");
        }

        private enum EAlignOp { ResetRotation, ResetScale, FitToFace }

        /// <summary>Align ops on the selected faces.</summary>
        private void AlignSelection(BrushDocumentBehaviour target, EAlignOp op)
        {
            var faces = SelectedFaceTargets();
            if (faces.Count == 0)
                return;

            const float textureSize = BrushMeshEmitter.DefaultTextureSize;

            var targets = new List<SetFaceUvCommand.UvTarget>();
            foreach (var face in faces)
            {
                var brushFace = face.Node.Brush.Faces[face.FaceIndex];
                var uv = brushFace.Uv;

                switch (op)
                {
                    case EAlignOp.ResetRotation:
                        uv.Rotation = 0f;
                        break;
                    case EAlignOp.ResetScale:
                        uv.Scale = NV2.One;
                        break;
                    case EAlignOp.FitToFace:
                        uv.Scale = FitScale(face.Node.Brush, face.FaceIndex, textureSize);
                        break;
                }

                targets.Add(new SetFaceUvCommand.UvTarget(face.Node, face.FaceIndex, uv));
            }

            string name = op == EAlignOp.ResetRotation ? "Reset texture rotation"
                : op == EAlignOp.ResetScale ? "Reset texture scale"
                : "Fit texture to face";

            BlockoutBrushToolMode.Commit(target, new SetFaceUvCommand(targets, name), name);
        }

        /// <summary>Fit: scale so the texture spans the polygon extents along
        /// the current U/V axes (scale = textureSize / extent).</summary>
        private static NV2 FitScale(Brush brush, int faceIndex, float textureSize)
        {
            var face = brush.Faces[faceIndex];
            foreach (var poly in WindingCache.Wind(brush))
            {
                if (!ReferenceEquals(poly.Face, face))
                    continue;

                var uAxis = new NV3(face.Uv.UAxis.X, face.Uv.UAxis.Y, face.Uv.UAxis.Z);
                var vAxis = new NV3(face.Uv.VAxis.X, face.Uv.VAxis.Y, face.Uv.VAxis.Z);

                float uMin = float.MaxValue, uMax = float.MinValue;
                float vMin = float.MaxValue, vMax = float.MinValue;
                foreach (var p in poly.Points)
                {
                    float u = NV3.Dot(p, uAxis);
                    float v = NV3.Dot(p, vAxis);
                    uMin = Mathf.Min(uMin, u); uMax = Mathf.Max(uMax, u);
                    vMin = Mathf.Min(vMin, v); vMax = Mathf.Max(vMax, v);
                }

                float extentU = uMax - uMin;
                float extentV = vMax - vMin;
                return new NV2(
                    extentU > 1e-4f ? textureSize / extentU : face.Uv.Scale.X,
                    extentV > 1e-4f ? textureSize / extentV : face.Uv.Scale.Y);
            }
            return face.Uv.Scale;
        }

        #endregion

        #region SceneView drag & drop (TEX-7) + eyedropper (TEX-8)

        private void OnSceneGUI(SceneView view)
        {
            var e = Event.current;

            // Material drop onto faces.
            if (e.type == EventType.DragUpdated || e.type == EventType.DragPerform)
            {
                var payload = DragAndDrop.GetGenericData(MaterialDragDataType) as string;
                if (payload != null)
                {
                    var target = BlockoutBrushToolMode.ResolveTarget();
                    var session = BlockoutBrushToolMode.GetSession(target);
                    if (session != null)
                    {
                        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                        if (e.type == EventType.DragPerform)
                        {
                            DragAndDrop.AcceptDrag();
                            var node = BlockoutBrushToolMode.PickBrush(session, view, e, out int faceIndex);
                            if (node != null && faceIndex >= 0)
                            {
                                BlockoutBrushToolMode.Commit(target,
                                    new SetMaterialCommand(
                                        new[] { new SetMaterialCommand.FaceTarget(node, faceIndex) },
                                        payload),
                                    $"Apply {payload}");
                            }
                        }
                        e.Use();
                        return;
                    }
                }
            }

            // Eyedropper: next click reads the face's material into the browser.
            if (_eyedropper && e.type == EventType.MouseDown && e.button == 0)
            {
                var target = BlockoutBrushToolMode.ResolveTarget();
                var session = BlockoutBrushToolMode.GetSession(target);
                if (session != null)
                {
                    var node = BlockoutBrushToolMode.PickBrush(session, view, e, out int faceIndex);
                    if (node != null && faceIndex >= 0)
                    {
                        _selectedMaterialId = node.Brush.Faces[faceIndex].MaterialId;
                        _eyedropper = false;
                        e.Use();
                        Repaint();
                    }
                }
            }
        }

        #endregion

        #region Data

        private void RefreshFiltered()
        {
            _filtered.Clear();
            foreach (var info in _catalog.Search(_search, _selectedFolder))
                _filtered.Add(info);
        }

        private void EnsureFolderTree()
        {
            if (_folderRoot != null)
                return;

            _folderRoot = new FolderNode { Name = "", FullPath = null };
            var byPath = new Dictionary<string, FolderNode>();

            foreach (var info in _catalog.All)
            {
                if (string.IsNullOrEmpty(info.Folder) || byPath.ContainsKey(info.Folder))
                    continue;

                // Build the parent chain so nested folders nest in the tree.
                var parts = info.Folder.Split('/');
                string path = parts[0];
                var parent = _folderRoot;
                for (int i = 0; i < parts.Length; i++)
                {
                    path = i == 0 ? parts[0] : path + "/" + parts[i];
                    if (!byPath.TryGetValue(path, out var node))
                    {
                        node = new FolderNode { Name = parts[i], FullPath = path };
                        byPath[path] = node;
                        parent.Children.Add(node);
                    }
                    parent = node;
                }
            }

            SortFolders(_folderRoot);
        }

        private static void SortFolders(FolderNode node)
        {
            node.Children.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (var child in node.Children)
                SortFolders(child);
        }

        #endregion
    }
}
