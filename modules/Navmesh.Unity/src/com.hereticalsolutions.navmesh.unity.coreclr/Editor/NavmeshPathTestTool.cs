using UnityEditor;
using UnityEngine;

using HereticalSolutions.Navmesh.Unity;
using HereticalSolutions.Pathfinding.Navmesh;

namespace HereticalSolutions.Navmesh.Unity.Editor
{
	/// <summary>
	/// Scene-view path testing tool for <see cref="NavmeshSurface"/> — grab
	/// start/end handles, snap preview, find path, with readable failure reasons.
	/// One shared implementation serves every surface (it replaces the duplicated legacy
	/// editor pair and the runtime-assembly tester component).
	/// </summary>
	[System.Serializable]
	public class NavmeshPathTestTool
	{
		[SerializeField]
		private bool _enabled;

		[SerializeField]
		private bool _grabbingStart;

		[SerializeField]
		private bool _grabbingEnd;

		[SerializeField]
		private Vector3 _start;

		[SerializeField]
		private Vector3 _end;

		[SerializeField]
		private bool _hasStart;

		[SerializeField]
		private bool _hasEnd;

		[SerializeField]
		private Vector3 _snappedStart;

		[SerializeField]
		private Vector3 _snappedEnd;

		[SerializeField]
		private string _failureReason;

		private IPathResult _lastResult;

		public bool Enabled => _enabled;

		public string FailureReason => _failureReason;

		public IPathResult LastResult => _lastResult;

		/// <summary>Draws the inspector section; returns nothing.</summary>
		public void DrawInspector(NavmeshSurface surface)
		{
			EditorGUI.BeginChangeCheck();
			bool enabled = EditorGUILayout.Toggle("Path Testing", _enabled);
			if (EditorGUI.EndChangeCheck())
			{
				_enabled = enabled;
				_grabbingStart = false;
				_grabbingEnd = false;
				_lastResult = null;
				_failureReason = null;
			}

			if (!_enabled)
				return;

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button(_grabbingStart ? "Release Handle (Start)" : "Grab Handle (Start)", GUILayout.Height(22)))
			{
				_grabbingStart = !_grabbingStart;
				_grabbingEnd = false;
			}
			if (GUILayout.Button(_grabbingEnd ? "Release Handle (End)" : "Grab Handle (End)", GUILayout.Height(22)))
			{
				_grabbingEnd = !_grabbingEnd;
				_grabbingStart = false;
			}
			EditorGUILayout.EndHorizontal();

			using (new EditorGUI.DisabledScope(!_hasStart || !_hasEnd))
			{
				if (GUILayout.Button("Find Path", GUILayout.Height(22)))
					Recalculate(surface);
			}

			if (_lastResult != null)
			{
				if (_lastResult.IsSuccess)
					EditorGUILayout.HelpBox($"Path found: {_lastResult.Corners.Count} corners, length {_lastResult.Length:F2}, {_lastResult.PolygonsTraversed} polys.", MessageType.Info);
				else
					EditorGUILayout.HelpBox($"{_lastResult.Status}: {_failureReason}", MessageType.Warning);
			}
		}

		/// <summary>Scene GUI: handles, snap lines, path overlay.</summary>
		public void OnSceneGUI(NavmeshSurface surface)
		{
			if (!_enabled)
				return;

			DrawHandle(surface, ref _grabbingStart, ref _hasStart, ref _start, ref _snappedStart, new Color(0f, 1f, 0f, 1f), "Start");
			DrawHandle(surface, ref _grabbingEnd, ref _hasEnd, ref _end, ref _snappedEnd, new Color(1f, 0f, 0f, 1f), "End");

			if (_lastResult != null && _lastResult.Corners.Count >= 2)
			{
				var corners = _lastResult.Corners;
				for (int i = 1; i < corners.Count; i++)
				{
					var a = BakeToWorld(surface, corners[i - 1].Position);
					var b = BakeToWorld(surface, corners[i].Position);

					Handles.color = (!corners[i - 1].OnNavmesh || !corners[i].OnNavmesh) ? Color.yellow : Color.green;
					Handles.DrawLine(a, b);
				}
			}
		}

		private void DrawHandle(
			NavmeshSurface surface,
			ref bool grabbing,
			ref bool has,
			ref Vector3 position,
			ref Vector3 snapped,
			Color color,
			string label)
		{
			if (grabbing)
			{
				EditorGUI.BeginChangeCheck();
				var newPosition = Handles.PositionHandle(has ? position : surface.transform.position + Vector3.up * 0.5f, Quaternion.identity);
				if (EditorGUI.EndChangeCheck())
				{
					position = newPosition;
					has = true;
				}
			}
			else if (has)
			{
				Handles.color = new Color(color.r, color.g, color.b, 0.3f);
				Handles.DrawLine(position, snapped);

				Handles.color = color;
				Handles.SphereHandleCap(0, position, Quaternion.identity, 0.3f, EventType.Repaint);
				Handles.Label(position + Vector3.up * 0.4f, label);
			}

			// Snap on release.
			if (!grabbing && has)
				TrySnap(surface, position, out snapped);
		}

		private bool TrySnap(NavmeshSurface surface, Vector3 worldPosition, out Vector3 snapped)
		{
			snapped = worldPosition;

			var queryable = surface.GetOrCreateQueryable();
			if (queryable == null || !queryable.IsValid)
				return false;

			var bakePosition = surface.WorldToBake.MultiplyPoint3x4(worldPosition);

			bool ok = queryable.TrySnap(
				new System.Numerics.Vector3(bakePosition.x, bakePosition.y, bakePosition.z),
				new System.Numerics.Vector3(2f, 4f, 2f),
				out var bakeSnapped);

			if (!ok)
				return false;

			snapped = surface.BakeToWorld.MultiplyPoint3x4(new Vector3(bakeSnapped.X, bakeSnapped.Y, bakeSnapped.Z));
			return true;
		}

		private void Recalculate(NavmeshSurface surface)
		{
			_lastResult = null;
			_failureReason = null;

			var queryable = surface.GetOrCreateQueryable();
			if (queryable == null || !queryable.IsValid)
			{
				_failureReason = "No baked navmesh (or invalid). Bake first.";
				return;
			}

			var worldToBake = surface.WorldToBake;
			var start = worldToBake.MultiplyPoint3x4(_hasStart ? _start : surface.transform.position);
			var end = worldToBake.MultiplyPoint3x4(_hasEnd ? _end : surface.transform.position);

			var request = new PathRequest(
				new System.Numerics.Vector3(start.x, start.y, start.z),
				new System.Numerics.Vector3(end.x, end.y, end.z),
				new PathfindingQuerySettings());

			_lastResult = new DetourPathfinder(null).FindPath(request, queryable);

			_failureReason = _lastResult.Status switch
			{
				PathStatus.Success => null,
				PathStatus.Partial => "Only a partial path was found.",
				PathStatus.StartNotFound => "Start position could not be snapped to the navmesh.",
				PathStatus.EndNotFound => "End position could not be snapped to the navmesh.",
				PathStatus.NoPath => "No corridor connects start and end.",
				PathStatus.NotReady => "Navmesh not ready.",
				_ => "Invalid input.",
			};

			SceneView.RepaintAll();
		}

		private static Vector3 BakeToWorld(NavmeshSurface surface, System.Numerics.Vector3 position)
		{
			return surface.BakeToWorld.MultiplyPoint3x4(new Vector3(position.X, position.Y, position.Z));
		}
	}
}
