using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

using UnityEngine;

using HereticalSolutions.WorldStreaming;

namespace HereticalSolutions.Samples.WorldStreamingMonorail.EditorTools
{
	/// <summary>
	/// Editor menu for the level/streaming half of the world streaming
	/// monorail sample: <c>Heretical/Samples/World Streaming Monorail/…</c>.
	/// Thin shells over <see cref="MonorailManifestComposer"/> +
	/// <see cref="MonorailRigFactory"/> (both pure / engine-only logic that
	/// the headless harness exercises directly); UnityEditor is referenced
	/// only through fully-qualified names so this file can also be compiled
	/// by the non-Unity harness for API-shape verification.
	/// </summary>
	public static class MonorailStreamingMenu
	{
		/// <summary>Project-relative path of the baked streaming manifest.</summary>
		public const string ManifestPath = "Assets/Streaming/monorail.manifest.json";

		/// <summary>Project-relative path of the built scene.</summary>
		public const string ScenePath =
			"Assets/Games/Samples/World streaming monorail sample/Scenes/Monorail.unity";

		private const string RawFolder =
			"Assets/Games/Samples/World streaming monorail sample/Assets/Raw";

		/// <summary>
		/// Bakes the streaming manifest: deterministic layout → placements →
		/// 3-level HLOD cell pyramid (16/32/64 m) → versioned JSON via the
		/// framework serializer. Refuses to overwrite on validation errors.
		/// </summary>
		[UnityEditor.MenuItem("Heretical/Samples/World Streaming Monorail/Bake Streaming Manifest")]
		public static void BakeStreamingManifest()
		{
			string json = BakeStreamingManifestCore(RawFolder, out ManifestValidationResult report);

			if (!report.IsValid)
			{
				UnityEngine.Debug.LogError(
					"[MonorailStreamingMenu] Manifest validation failed with "
					+ report.Issues.Count + " issue(s) — NOT writing " + ManifestPath);

				for (int i = 0; i < report.Issues.Count; i++)
					UnityEngine.Debug.LogError("  " + report.Issues[i]);

				return;
			}

			string directory = Path.GetDirectoryName(ManifestPath);

			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
				Directory.CreateDirectory(directory);

			File.WriteAllText(ManifestPath, json);

			UnityEditor.AssetDatabase.Refresh();

			UnityEngine.Debug.Log(
				"[MonorailStreamingMenu] Baked " + ManifestPath
				+ " (" + json.Length.ToString(CultureInfo.InvariantCulture) + " chars, "
				+ report.Issues.Count + " validator warning(s))");

			for (int i = 0; i < report.Issues.Count; i++)
				UnityEngine.Debug.LogWarning("  " + report.Issues[i]);
		}

		/// <summary>
		/// The editor-free bake core (also driven by the headless harness):
		/// plan → compose → validate → serialize. Returns the canonical JSON.
		/// </summary>
		public static string BakeStreamingManifestCore(
			string rawFolder,
			out ManifestValidationResult report)
		{
			Dictionary<string, Guid> productGuids =
				MonorailLevelLayout.ReadMeshProductGuids(rawFolder);

			MonorailLevelPlan plan = MonorailLevelLayout.Generate(rawFolder, productGuids);

			return MonorailManifestComposer.BakeToJson(
				plan,
				(variant, lod) => productGuids[
					"/" + variant + ".lod" + lod.ToString(CultureInfo.InvariantCulture)]
					.ToString("D"),
				ResolveProductStats,
				out report);
		}

		/// <summary>
		/// Builds <c>Scenes/Monorail.unity</c>: the rig factory assembles the
		/// object graph (asset host + archives, streamer, camera + anchor,
		/// car + driver, light, ground) and the scene is saved via
		/// EditorSceneManager. Requires the baked manifest at runtime.
		/// </summary>
		[UnityEditor.MenuItem("Heretical/Samples/World Streaming Monorail/Build Scene")]
		public static void BuildScene()
		{
			if (!File.Exists(ManifestPath))
			{
				UnityEngine.Debug.LogWarning(
					"[MonorailStreamingMenu] " + ManifestPath
					+ " missing — baking it first.");

				BakeStreamingManifest();
			}

			UnityEditor.SceneManagement.EditorSceneManager.NewScene(
				UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
				UnityEditor.SceneManagement.NewSceneMode.Single);

			MonorailRigFactory.Rig rig = MonorailRigFactory.Build();

			string directory = Path.GetDirectoryName(ScenePath);

			if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
				Directory.CreateDirectory(directory);

			UnityEngine.SceneManagement.Scene scene = rig.Root.scene;

			UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);

			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, ScenePath);

			UnityEditor.AssetDatabase.Refresh();

			UnityEngine.Debug.Log(
				"[MonorailStreamingMenu] Built and saved " + ScenePath
				+ " — press Play to ride the monorail through the streamed city.");
		}

		private static void ResolveProductStats(
			string variant,
			int lodLevel,
			out int vertexCount,
			out int triangleCount)
		{
			MonorailAssetSpec spec = FindSpec(variant);

			ProceduralMesh mesh = MonorailAssetCatalog.BuildLods(spec)[lodLevel];

			vertexCount = mesh.VertexCount;

			triangleCount = mesh.TriangleCount;
		}

		private static MonorailAssetSpec FindSpec(string variant)
		{
			for (int i = 0; i < MonorailAssetCatalog.Assets.Length; i++)
			{
				if (string.Equals(
					MonorailAssetCatalog.Assets[i].Name,
					variant,
					StringComparison.Ordinal))
				{
					return MonorailAssetCatalog.Assets[i];
				}
			}

			throw new ArgumentException("Unknown catalog variant: " + variant);
		}
	}
}
