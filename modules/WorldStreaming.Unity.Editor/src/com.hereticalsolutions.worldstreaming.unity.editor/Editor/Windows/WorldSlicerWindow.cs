using UnityEngine;

using UnityEditor;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// IMGUI window driving the <see cref="WorldSlicer"/> (spec §6
	/// WorldSlicer): chunk size + origin, uniform-grid / quadtree-on-density
	/// toggle, write-back onto <see cref="StreamingCellAuthoring"/>
	/// components. Never moves objects.
	/// </summary>
	public sealed class WorldSlicerWindow : EditorWindow
	{
		private WorldSliceSettings settings = new WorldSliceSettings();

		private bool includeInactive;

		private bool writeBack = true;

		private Vector2 scroll;

		private string lastSummary;

		/// <summary>Opens the window.</summary>
		public static void Open()
		{
			var window = GetWindow<WorldSlicerWindow>();

			window.titleContent = new GUIContent("World Slicer");

			window.minSize = new Vector2(360f, 300f);

			window.Show();
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Grid", EditorStyles.boldLabel);

			settings.ChunkSize = EditorGUILayout.FloatField(
				new GUIContent("Chunk Size (m)", "Level-0 chunk edge length."),
				settings.ChunkSize);

			System.Numerics.Vector3 origin = settings.Origin;

			Vector3 newOrigin = EditorGUILayout.Vector3Field(
				new GUIContent("Origin", "World-space grid origin (cell minima align to it)."),
				new Vector3(origin.X, origin.Y, origin.Z));

			settings.Origin = new System.Numerics.Vector3(
				newOrigin.x, newOrigin.y, newOrigin.z);

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Density", EditorStyles.boldLabel);

			settings.UseQuadtree = EditorGUILayout.Toggle(
				new GUIContent("Quadtree On Density", "Subdivide over-dense tiles into 4 XZ children."),
				settings.UseQuadtree);

			using (new EditorGUI.DisabledScope(!settings.UseQuadtree))
			{
				settings.MaxAssignmentsPerCell = EditorGUILayout.IntField(
					new GUIContent("Max Assignments / Cell", "Subdivision threshold."),
					settings.MaxAssignmentsPerCell);

				settings.MaxQuadtreeDepth = EditorGUILayout.IntSlider(
					new GUIContent("Max Depth", "Maximum subdivision depth."),
					settings.MaxQuadtreeDepth, 0, 8);
			}

			settings.GridPrefix = EditorGUILayout.TextField(
				new GUIContent("Key Prefix", "Cell keys are \"{prefix}_L{level}_{x}_{y}_{z}\"."),
				settings.GridPrefix);

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Scope", EditorStyles.boldLabel);

			includeInactive = EditorGUILayout.Toggle(
				new GUIContent("Include Inactive", "Also slice disabled renderers."),
				includeInactive);

			writeBack = EditorGUILayout.Toggle(
				new GUIContent("Write Assignments", "Persist the assignment onto StreamingCellAuthoring components (undoable)."),
				writeBack);

			EditorGUILayout.Space();

			using (new EditorGUILayout.HorizontalScope())
			{
				if (GUILayout.Button("Slice Active Scene"))
					RunSlice();

				using (new EditorGUI.DisabledScope(!writeBack))
				{
					if (GUILayout.Button("Clear Assignments"))
						RunClear();
				}
			}

			EditorGUILayout.Space();

			if (!string.IsNullOrEmpty(lastSummary))
			{
				EditorGUILayout.LabelField("Last Slice", EditorStyles.boldLabel);

				scroll = EditorGUILayout.BeginScrollView(scroll);

				EditorGUILayout.HelpBox(lastSummary, MessageType.None);

				EditorGUILayout.EndScrollView();
			}
		}

		private void RunSlice()
		{
			string error = ValidateSettings();

			if (error != null)
			{
				EditorUtility.DisplayDialog("World Slicer", error, "OK");

				return;
			}

			var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

			var renderers = WorldSlicer.CollectRenderers(scene, includeInactive);

			WorldSliceResult result = WorldSlicer.Slice(in settings, renderers);

			int written = 0;

			if (writeBack)
				written = WorldSlicer.WriteAssignments(result, renderers);

			var builder = new System.Text.StringBuilder();

			builder.AppendLine(
				$"Scene: {scene.name} · renderers: {renderers.Count} ({result.OverriddenItemCount} overridden)");

			builder.AppendLine(
				$"Cells: {result.Cells.Count} · assignments: {result.AssignmentCount}");

			builder.AppendLine(
				writeBack
					? $"Write-back: {written} component updates"
					: "Write-back disabled (preview only)");

			builder.AppendLine();

			int shown = System.Math.Min(result.Cells.Count, 64);

			for (int i = 0; i < shown; i++)
			{
				WorldSliceCell cell = result.Cells[i];

				builder.AppendLine(
					$"  {cell.Key}: {cell.ItemIndices.Count} items{(cell.Flags != StreamingCellFlags.None ? $" [{cell.Flags}]" : string.Empty)}");
			}

			if (result.Cells.Count > shown)
				builder.AppendLine($"  … {result.Cells.Count - shown} more");

			lastSummary = builder.ToString();

			Debug.Log(
				$"[WorldStreaming] Sliced '{scene.name}': {result.Cells.Count} cells, {result.AssignmentCount} assignments, {written} write-back updates");

			Repaint();
		}

		private void RunClear()
		{
			var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

			var renderers = WorldSlicer.CollectRenderers(scene, includeInactive);

			int cleared = WorldSlicer.ClearAssignments(renderers);

			lastSummary = $"Cleared assignments on {cleared} components.";

			Debug.Log(
				$"[WorldStreaming] Cleared slice assignments on {cleared} components in '{scene.name}'");

			Repaint();
		}

		private string ValidateSettings()
		{
			try
			{
				settings.Validate();
			}
			catch (System.ArgumentException exception)
			{
				return exception.Message;
			}

			return null;
		}
	}
}
