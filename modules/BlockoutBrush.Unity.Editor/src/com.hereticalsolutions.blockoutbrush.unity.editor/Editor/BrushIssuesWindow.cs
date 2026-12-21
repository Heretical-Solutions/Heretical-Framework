using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.BlockoutBrush.Unity;

namespace HereticalSolutions.BlockoutBrush.Unity.Editor
{
    /// <summary>
    /// Issues panel: runs DocumentValidator on the target document,
    /// debounced revalidation on the session's CommandStack.Changed, rows with
    /// severity icon + code + node + message, click-to-focus (selects the node
    /// in the tool mode and SceneView.Frames its bounds).
    /// </summary>
    public sealed class BrushIssuesWindow : EditorWindow
    {
        private const double DebounceSeconds = 0.25;

        private readonly List<BrushIssue> _issues = new List<BrushIssue>();

        private Vector2 _scroll;

        private BlockoutBrushToolMode.Session _subscribed;

        private bool _dirty;
        private double _lastChangeTime;

        [MenuItem("Tools/BlockoutBrush/Issues")]
        public static void Open()
        {
            GetWindow<BrushIssuesWindow>("Brush Issues");
        }

        private void OnEnable()
        {
            _dirty = true;
            BlockoutBrushToolMode.StateChanged += MarkDirty;
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            BlockoutBrushToolMode.StateChanged -= MarkDirty;
            EditorApplication.update -= OnEditorUpdate;
            Unsubscribe();
        }

        private void MarkDirty()
        {
            _dirty = true;
            _lastChangeTime = EditorApplication.timeSinceStartup;
        }

        private void OnEditorUpdate()
        {
            // Keep the CommandStack subscription pointed at the live session.
            var target = BlockoutBrushToolMode.ResolveTarget();
            var session = BlockoutBrushToolMode.GetSession(target);
            if (session != _subscribed)
            {
                Unsubscribe();
                _subscribed = session;
                if (_subscribed != null)
                    _subscribed.Commands.Changed += MarkDirty;
                _dirty = true;
            }

            if (_dirty && EditorApplication.timeSinceStartup - _lastChangeTime >= DebounceSeconds)
            {
                _dirty = false;
                Revalidate(target, session);
            }
        }

        private void Unsubscribe()
        {
            if (_subscribed != null)
                _subscribed.Commands.Changed -= MarkDirty;
            _subscribed = null;
        }

        /// <summary>Revalidates the document; public for smoke tests.</summary>
        public void Revalidate(BrushDocumentBehaviour target, BlockoutBrushToolMode.Session session)
        {
            _issues.Clear();
            if (session != null)
                _issues.AddRange(DocumentValidator.Validate(session.Document,
                    BlockoutBrushToolMode.Grid));
            Repaint();
        }

        private void OnGUI()
        {
            var target = BlockoutBrushToolMode.ResolveTarget();
            var session = BlockoutBrushToolMode.GetSession(target);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField(
                    target == null ? "No target document" : target.name,
                    EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField($"{_issues.Count} issue(s)", EditorStyles.miniLabel,
                    GUILayout.Width(80));
                if (GUILayout.Button("Check leaks", EditorStyles.toolbarButton, GUILayout.Width(80)))
                    CheckLeaks(session);
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
                    Revalidate(target, session);
            }

            if (session == null)
            {
                EditorGUILayout.HelpBox(
                    "Select a BrushDocumentBehaviour in the scene to validate its document.",
                    MessageType.Info);
                return;
            }

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;
                foreach (var issue in _issues)
                    DrawRow(target, session, issue);
            }
        }

        private void DrawRow(BrushDocumentBehaviour target, BlockoutBrushToolMode.Session session, BrushIssue issue)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var icon = issue.Severity switch
                {
                    EIssueSeverity.Error => EditorGUIUtility.IconContent("console.erroricon.sml"),
                    EIssueSeverity.Warning => EditorGUIUtility.IconContent("console.warnicon.sml"),
                    _ => EditorGUIUtility.IconContent("console.infoicon.sml"),
                };
                GUILayout.Label(icon, GUILayout.Width(20), GUILayout.Height(18));

                EditorGUILayout.LabelField(issue.Code, EditorStyles.miniBoldLabel, GUILayout.Width(110));

                string nodeName = session.Document.Find(issue.NodeId)?.Name ?? issue.NodeId;
                EditorGUILayout.LabelField(nodeName, GUILayout.Width(140));

                EditorGUILayout.LabelField(issue.Message);

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Focus", EditorStyles.miniButton, GUILayout.Width(50)))
                    FocusIssue(target, session, issue);
            }
        }

        /// <summary>Runs the voxel leak check. Leak issues
        /// replace any previous LEAK* rows; leak paths are stored on the
        /// LeakOriginNodes for pointfile drawing in the SceneView. Public for
        /// smoke tests.</summary>
        public void CheckLeaks(BlockoutBrushToolMode.Session session)
        {
            if (session == null)
                return;
            _issues.RemoveAll(i => i.Code != null && i.Code.StartsWith("LEAK"));
            _issues.AddRange(LeakDetector.Check(session.Document, BlockoutBrushToolMode.Grid).Issues);
            SceneView.RepaintAll();
            Repaint();
        }

        /// <summary>Selects the issue's node in the tool mode and frames its
        /// bounds in the SceneView. Public for smoke tests.</summary>
        public static bool FocusIssue(BrushDocumentBehaviour target, BlockoutBrushToolMode.Session session, BrushIssue issue)
        {
            if (session == null)
                return false;

            var node = session.Document.Find(issue.NodeId);
            if (node is not BrushNode brushNode || brushNode.Brush == null)
                return false;

            BrushOutlinerWindow.SelectBrush(brushNode, add: false);

            var bounds = Measurement.Measure(brushNode.Brush);
            var unityBounds = new Bounds(
                new Vector3(
                    (bounds.Min.X + bounds.Max.X) * 0.5f,
                    (bounds.Min.Y + bounds.Max.Y) * 0.5f,
                    (bounds.Min.Z + bounds.Max.Z) * 0.5f),
                new Vector3(
                    bounds.Max.X - bounds.Min.X,
                    bounds.Max.Y - bounds.Min.Y,
                    bounds.Max.Z - bounds.Min.Z));

            var view = SceneView.lastActiveSceneView;
            if (view != null)
                view.Frame(unityBounds, false);
            return true;
        }
    }
}
