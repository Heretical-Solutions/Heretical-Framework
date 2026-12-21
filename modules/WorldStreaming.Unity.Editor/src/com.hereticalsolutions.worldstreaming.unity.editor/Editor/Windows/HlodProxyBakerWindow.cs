using System.Collections.Generic;

using UnityEngine;

using UnityEditor;

namespace HereticalSolutions.WorldStreaming.Unity.Editor
{
	/// <summary>
	/// IMGUI window driving the <see cref="HlodProxyBaker"/> (spec §6):
	/// slices the scene, builds the pyramid, merges child geometry per
	/// node into proxy meshes/prefabs, applies the refusal rule and bakes
	/// the manifest (with the pyramid cells and rewired parent links) to a
	/// user-chosen path. Shows the delta report.
	/// </summary>
	public sealed class HlodProxyBakerWindow : EditorWindow
	{
		private WorldSliceSettings sliceSettings = new WorldSliceSettings();

		private HlodProxyBakeSettings proxySettings = new HlodProxyBakeSettings();

		private bool includeInactive;

		private string proxyFolder = "Assets/WorldStreamingProxies";

		private string outputPath = "Assets/world.streaming.json";

		private Vector2 scroll;

		private string lastReport;

		/// <summary>Opens the window.</summary>
		public static void Open()
		{
			var window = GetWindow<HlodProxyBakerWindow>();

			window.titleContent = new GUIContent("HLOD Proxy Baker");

			window.minSize = new Vector2(460f, 400f);

			window.Show();
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Slice", EditorStyles.boldLabel);

			sliceSettings.ChunkSize = EditorGUILayout.FloatField(
				new GUIContent("Chunk Size (m)", "Level-0 chunk edge length (pyramid tiles are 2^level × this)."),
				sliceSettings.ChunkSize);

			includeInactive = EditorGUILayout.Toggle(
				new GUIContent("Include Inactive", "Also bake disabled renderers."),
				includeInactive);

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Proxies", EditorStyles.boldLabel);

			proxySettings.MaxProxyToChildTriangleFactor = EditorGUILayout.FloatField(
				new GUIContent("Max Proxy/Child Tris", "Refusal rule: a proxy exceeding children triangles × this factor is refused (spec §6)."),
				proxySettings.MaxProxyToChildTriangleFactor);

			proxySettings.TilePrefix = EditorGUILayout.TextField(
				new GUIContent("Tile Prefix", "Pyramid tile keys are \"{prefix}_L{level}_{x}_{z}\"."),
				proxySettings.TilePrefix);

			proxyFolder = EditorGUILayout.TextField(
				new GUIContent("Proxy Folder", "Project folder for the proxy prefabs."),
				proxyFolder);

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
						"World Streaming Manifest (HLOD)",
						Application.dataPath,
						"world.streaming",
						"json");

					if (!string.IsNullOrEmpty(chosen))
						outputPath = chosen;
				}
			}

			EditorGUILayout.Space();

			if (GUILayout.Button("Bake HLOD Proxies + Manifest"))
				RunBake();

			EditorGUILayout.Space();

			if (!string.IsNullOrEmpty(lastReport))
			{
				EditorGUILayout.LabelField("Bake Report", EditorStyles.boldLabel);

				scroll = EditorGUILayout.BeginScrollView(scroll);

				EditorGUILayout.HelpBox(lastReport, MessageType.None);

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
				EditorUtility.DisplayDialog("HLOD Proxy Baker", exception.Message, "OK");

				return;
			}

			var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

			var renderers = WorldSlicer.CollectRenderers(scene, includeInactive);

			WorldSliceResult slice = WorldSlicer.Slice(in sliceSettings, renderers);

			var effectiveParents = new Dictionary<string, string>(
				System.StringComparer.Ordinal);

			List<ManifestBakeCell> pyramidCells = HlodProxyBaker.Bake(
				slice,
				renderers,
				in sliceSettings,
				in proxySettings,
				proxyFolder,
				effectiveParents,
				out HlodProxyReport proxyReport);

			var bakeCells = ManifestBaker.BuildBakeCells(
				slice,
				renderers,
				effectiveParents);

			var manifest = ManifestBaker.Bake(
				bakeCells,
				pyramidCells,
				sliceSettings.ChunkSize,
				wideAssetFactor: 2f,
				out ManifestBakeReport manifestReport);

			var builder = new System.Text.StringBuilder();

			builder.AppendLine(proxyReport.ToString());

			builder.AppendLine();

			builder.AppendLine(manifestReport.ToString());

			lastReport = builder.ToString();

			if (!manifestReport.IsValid)
			{
				Debug.LogError(
					$"[WorldStreaming] HLOD bake INVALID — not written.\n{lastReport}");

				Repaint();

				return;
			}

			if (!string.IsNullOrEmpty(outputPath))
			{
				ManifestBaker.WriteJson(manifest, outputPath);

				lastReport += $"\nWritten: {outputPath}";
			}

			Debug.Log(
				$"[WorldStreaming] HLOD bake: {proxyReport.NodesAccepted}/{proxyReport.NodesTotal} proxies accepted → {outputPath}\n{lastReport}");

			Repaint();
		}
	}
}
