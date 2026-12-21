using UnityEngine;

using UnityEditor;

using HereticalSolutions.WorldStreaming;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// IMGUI window driving the <see cref="ManifestBaker"/> (spec §6):
	/// collects the scene renderers, re-derives the slice from the
	/// write-back assignments, bakes the manifest, shows the structured
	/// report (validator wired), and writes the versioned JSON to a
	/// user-chosen path.
	/// </summary>
	public sealed class ManifestBakerWindow : EditorWindow
	{
		private WorldSliceSettings sliceSettings = new WorldSliceSettings();

		private bool includeInactive;

		private float wideAssetFactor = 2f;

		private string outputPath = "Assets/world.streaming.json";

		private Vector2 scroll;

		private string lastReport;

		private bool lastValid;

		/// <summary>Opens the window.</summary>
		public static void Open()
		{
			var window = GetWindow<ManifestBakerWindow>();

			window.titleContent = new GUIContent("Manifest Baker");

			window.minSize = new Vector2(420f, 360f);

			window.Show();
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Slice", EditorStyles.boldLabel);

			sliceSettings.ChunkSize = EditorGUILayout.FloatField(
				new GUIContent("Chunk Size (m)", "Level-0 chunk edge length (wide-asset reference)."),
				sliceSettings.ChunkSize);

			includeInactive = EditorGUILayout.Toggle(
				new GUIContent("Include Inactive", "Also bake disabled renderers."),
				includeInactive);

			wideAssetFactor = EditorGUILayout.FloatField(
				new GUIContent("Wide-Asset Factor", "Assets whose horizontal span exceeds tile size × factor get a review hint (spec §2.1)."),
				wideAssetFactor);

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);

			using (new EditorGUILayout.HorizontalScope())
			{
				EditorGUILayout.TextField(
					new GUIContent("Manifest Path", "Versioned JSON output path."),
					outputPath);

				if (GUILayout.Button("…", GUILayout.Width(28f)))
				{
					string chosen = EditorUtility.SaveFilePanel(
						"World Streaming Manifest",
						Application.dataPath,
						"world.streaming",
						"json");

					if (!string.IsNullOrEmpty(chosen))
						outputPath = chosen;
				}
			}

			EditorGUILayout.Space();

			if (GUILayout.Button("Bake Manifest"))
				RunBake();

			EditorGUILayout.Space();

			if (!string.IsNullOrEmpty(lastReport))
			{
				EditorGUILayout.LabelField(
					"Bake Report",
					EditorStyles.boldLabel);

				scroll = EditorGUILayout.BeginScrollView(scroll);

				EditorGUILayout.HelpBox(
					lastReport,
					lastValid ? MessageType.Info : MessageType.Error);

				EditorGUILayout.EndScrollView();
			}
		}

		private void RunBake()
		{
			try
			{
				sliceSettings.Validate();
			}
			catch (System.ArgumentException exception)
			{
				EditorUtility.DisplayDialog("Manifest Baker", exception.Message, "OK");

				return;
			}

			var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

			var renderers = WorldSlicer.CollectRenderers(scene, includeInactive);

			// Bake from the write-back assignments: the manifest contains
			// EXACTLY what the StreamingCellAuthoring components carry (an
			// authoring override wins, spec §6).
			var bakeCells = ManifestBaker.BuildBakeCellsFromAssignments(
				renderers,
				in sliceSettings);

			StreamingManifest manifest = ManifestBaker.Bake(
				bakeCells,
				pyramidCells: null,
				sliceSettings.ChunkSize,
				wideAssetFactor,
				out ManifestBakeReport report);

			lastReport = report.ToString();

			lastValid = report.IsValid;

			if (!report.IsValid)
			{
				Debug.LogError(
					$"[WorldStreaming] Manifest bake INVALID — not written.\n{report}");

				Repaint();

				return;
			}

			if (string.IsNullOrEmpty(outputPath))
			{
				lastReport += "\n(no output path — manifest not written)";

				Repaint();

				return;
			}

			ManifestBaker.WriteJson(manifest, outputPath);

			lastReport += $"\nWritten: {outputPath}";

			Debug.Log(
				$"[WorldStreaming] Manifest baked: {report.CellCount} cells → {outputPath} ({report.ErrorCount} errors, {report.WarningCount} warnings)\n{report}");

			Repaint();
		}
	}
}
