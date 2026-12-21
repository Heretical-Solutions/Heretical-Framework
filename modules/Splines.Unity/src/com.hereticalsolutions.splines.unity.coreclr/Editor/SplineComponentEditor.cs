using HereticalSolutions.Splines;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.Splines.Unity.EditorTools
{
	/// <summary>
	/// Scene-view editor for <see cref="SplineComponent"/>: node position
	/// handles, tangent handles honoring modes, roll disc, insert on segment
	/// click, Ctrl+Click to append, Delete to remove, full Undo support.
	/// </summary>
	[CustomEditor(typeof(SplineComponent))]
	[CanEditMultipleObjects]
	public class SplineComponentEditor : Editor
	{
		private int _selectedNode = -1;

		private void OnEnable()
		{
			SceneView.duringSceneGui += OnSceneGUI;
		}

		private void OnDisable()
		{
			SceneView.duringSceneGui -= OnSceneGUI;
		}

		private void OnSceneGUI(SceneView sceneView)
		{
			if (targets.Length > 1)
			{
				return; // Single-object scene editing only.
			}

			var spline = (SplineComponent)target;

			if (spline.NodeCount < 1)
			{
				return;
			}

			Transform transform = spline.transform;

			Event e = Event.current;

			// --- Node position handles ---
			for (int i = 0; i < spline.NodeCount; i++)
			{
				var node = spline.GetNodeData(i);

				Vector3 worldPos = transform.TransformPoint(node.Position);

				EditorGUI.BeginChangeCheck();

				Vector3 newWorldPos = Handles.PositionHandle(
					worldPos,
					Quaternion.identity);

				if (EditorGUI.EndChangeCheck())
				{
					Undo.RecordObject(spline, "Move Spline Node");

					spline.SetNodePosition(
						i,
						transform.InverseTransformPoint(newWorldPos));

					EditorUtility.SetDirty(spline);
				}

				// Selection on click.
				if (e.type == EventType.MouseDown
					&& e.button == 0
					&& !e.control
					&& HandleUtility.DistanceToCircle(worldPos, 0.1f) < 0.01f)
				{
					_selectedNode = i;

					Repaint();
				}
			}

			// --- Tangent + roll handles for the selected node ---
			if (_selectedNode >= 0 && _selectedNode < spline.NodeCount)
			{
				DrawSelectedNodeHandles(spline, transform, _selectedNode);
			}

			// --- Insert on segment click ---
			if (e.type == EventType.MouseDown && e.button == 0 && e.shift)
			{
				// Find the nearest segment midpoint.
				int seg = FindNearestSegment(spline, transform, e.mousePosition);

				if (seg >= 0)
				{
					Undo.RecordObject(spline, "Insert Spline Node");

					int index = spline.InsertNode(seg, 0.5f);

					_selectedNode = index;

					EditorUtility.SetDirty(spline);

					e.Use();
				}
			}

			// --- Delete selected ---
			if (e.type == EventType.KeyDown
				&& e.keyCode == KeyCode.Delete
				&& _selectedNode >= 0)
			{
				Undo.RecordObject(spline, "Delete Spline Node");

				spline.RemoveNode(_selectedNode);

				_selectedNode = -1;

				EditorUtility.SetDirty(spline);

				e.Use();
			}

			// Redraw on change.
			if (GUI.changed)
			{
				HandleUtility.Repaint();
			}
		}

		private void DrawSelectedNodeHandles(
			SplineComponent spline,
			Transform transform,
			int index)
		{
			var node = spline.GetNodeData(index);

			Vector3 worldPos = transform.TransformPoint(node.Position);

			// Tangent handles (world space = position + tangent offset).
			Vector3 worldIn = transform.TransformPoint(node.Position + node.InTangent);
			Vector3 worldOut = transform.TransformPoint(node.Position + node.OutTangent);

			Handles.color = new Color(1f, 0.9f, 0.2f, 0.9f);

			Handles.DrawLine(worldPos, worldIn);
			Handles.DrawLine(worldPos, worldOut);

			// In handle.
			EditorGUI.BeginChangeCheck();
			Vector3 newWorldIn = Handles.FreeMoveHandle(
				worldIn, 0.06f, Vector3.zero, Handles.CircleHandleCap);
			if (EditorGUI.EndChangeCheck())
			{
				Undo.RecordObject(spline, "Move In Tangent");

				Vector3 localIn = transform.InverseTransformPoint(newWorldIn)
					- node.Position;

				spline.SetNodeTangents(index, localIn, node.OutTangent);

				EditorUtility.SetDirty(spline);
			}

			// Out handle.
			EditorGUI.BeginChangeCheck();
			Vector3 newWorldOut = Handles.FreeMoveHandle(
				worldOut, 0.06f, Vector3.zero, Handles.CircleHandleCap);
			if (EditorGUI.EndChangeCheck())
			{
				Undo.RecordObject(spline, "Move Out Tangent");

				Vector3 localOut = transform.InverseTransformPoint(newWorldOut)
					- node.Position;

				spline.SetNodeTangents(index, node.InTangent, localOut);

				EditorUtility.SetDirty(spline);
			}

			// Roll disc.
			EditorGUI.BeginChangeCheck();
			Quaternion rollRot = Handles.Disc(
				Quaternion.Euler(0, 0, node.RollDegrees),
				worldPos,
				transform.forward,
				0.4f,
				false,
				0.2f);
			if (EditorGUI.EndChangeCheck())
			{
				Undo.RecordObject(spline, "Rotate Roll");

				float newRoll = rollRot.eulerAngles.z;

				spline.SetNodeRoll(index, newRoll);

				EditorUtility.SetDirty(spline);
			}

			// Per-node inspector data.
			Handles.BeginGUI();

			GUILayout.BeginArea(new Rect(10, 10, 260, 130), GUI.skin.box);

			GUILayout.Label($"Node {index}", EditorStyles.boldLabel);

			EditorGUI.BeginChangeCheck();
			var mode = (ETangentMode)EditorGUILayout.EnumPopup("Tangent mode", node.InMode);
			if (EditorGUI.EndChangeCheck())
			{
				Undo.RecordObject(spline, "Change Tangent Mode");
				spline.SetNodeTangentMode(index, mode);
				EditorUtility.SetDirty(spline);
			}

			EditorGUI.BeginChangeCheck();
			float scale = EditorGUILayout.FloatField("Scale", node.Scale);
			if (EditorGUI.EndChangeCheck())
			{
				Undo.RecordObject(spline, "Change Node Scale");
				spline.SetNodeScale(index, scale);
				EditorUtility.SetDirty(spline);
			}

			GUILayout.EndArea();

			Handles.EndGUI();
		}

		private int FindNearestSegment(
			SplineComponent spline,
			Transform transform,
			Vector2 mousePosition)
		{
			// Raycast against segment midpoints (screen-space distance).
			var runtimeSpline = spline.GetSpline();

			int bestSeg = -1;
			float bestDist = 30f; // pixels

			for (int seg = 0; seg < runtimeSpline.SegmentCount; seg++)
			{
				float t = (seg + 0.5f) / runtimeSpline.SegmentCount;

				Vector3 worldPos = spline.EvaluateWorldPosition(t);

				float dist = HandleUtility.DistanceToCircle(worldPos, 0.05f);

				if (dist < bestDist)
				{
					bestDist = dist;
					bestSeg = seg;
				}
			}

			return bestSeg;
		}
	}
}
