using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using UnityEditor;
using UnityEngine;

using HereticalSolutions.AssetPipeline.Baking;
using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.Recipes;
using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The bake window (spec `02_` §8): pick tracker roots, run the headless
	/// <see cref="AssetBake"/> per VFS, inspect the report — products and
	/// sizes, cache statistics with per-bake deltas (what re-ran vs. what was a
	/// cache hit), failures, warnings (incl. orphans) — plus a read-only view
	/// of the standard per-source recipe DAG the bake executes.
	///
	/// <para>A thin client: all pipeline work happens in
	/// <see cref="EditorPipelineHost"/> / <see cref="AssetBake"/>; this window
	/// only collects inputs and renders reports.</para>
	/// </summary>
	public sealed class AssetPipelineBakeWindow : EditorWindow
	{
		private sealed class BakeResult
		{
			public string VfsPath;

			public string DestinationPath;

			public BakeReport Report;

			public string Error;

			// Deltas against the shared cache's counters before this bake.
			public long DeltaHits;

			public long DeltaMisses;

			public long DeltaStores;
		}

		private EditorPipelineHost host;

		private List<string> roots = new List<string>();

		private List<bool> rootSelected = new List<bool>();

		private Vector2 scroll;

		private bool compressTextures;

		private string compressCodec = NoneTextureCodec.CodecId;

		private string variantParameters = string.Empty;

		private string outputDirectory;

		private bool dagFoldout;

		private readonly List<BakeResult> results = new List<BakeResult>();

		private List<bool> resultFoldoutStates = new List<bool>();

		/// <summary>Opens the window.</summary>
		public static void Open()
		{
			GetWindow<AssetPipelineBakeWindow>("AssetPipeline Bake").Show();
		}

		private void OnEnable()
		{
			host = EditorAuditRunner.Host;

			outputDirectory = host.ResolveBakeOutputDirectory();

			RefreshRoots();
		}

		private void RefreshRoots()
		{
			roots = host.DiscoverAndRegisterRoots();

			rootSelected = new List<bool>(roots.Count);

			for (int i = 0; i < roots.Count; i++)
				rootSelected.Add(true);
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("AssetPipeline — Bake", EditorStyles.boldLabel);

			scroll = EditorGUILayout.BeginScrollView(scroll);

			DrawRootsSection();

			EditorGUILayout.Space();

			DrawBakeSettings();

			EditorGUILayout.Space();

			DrawRecipeDag();

			EditorGUILayout.Space();

			DrawBakeButton();

			EditorGUILayout.Space();

			DrawResults();

			EditorGUILayout.EndScrollView();
		}

		// --------------------------------------------------------------
		// Sections
		// --------------------------------------------------------------

		private void DrawRootsSection()
		{
			EditorGUILayout.LabelField("Tracker roots", EditorStyles.boldLabel);

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Re-discover", GUILayout.Width(100)))
				RefreshRoots();

			if (GUILayout.Button("All", GUILayout.Width(40)))
				SetAllSelected(true);

			if (GUILayout.Button("None", GUILayout.Width(50)))
				SetAllSelected(false);

			if (GUILayout.Button("Scan now", GUILayout.Width(80)))
			{
				host.Tracker.Scan();

				host.Tracker.Events.Clear(); // the tracker browser is the event consumer
			}

			EditorGUILayout.EndHorizontal();

			if (roots.Count == 0)
			{
				EditorGUILayout.HelpBox(
					"No tracker roots found under Assets/. Create a folder with a .tracker-root marker file.",
					MessageType.Info);

				return;
			}

			for (int i = 0; i < roots.Count; i++)
			{
				EditorGUILayout.BeginHorizontal();

				rootSelected[i] = EditorGUILayout.ToggleLeft(string.Empty, rootSelected[i], GUILayout.Width(20));

				TrackerRoot root;

				if (host.Tracker.TryRegisterTrackerRoot(roots[i], out root))
				{
					EditorGUILayout.LabelField(
						ToProjectRelative(roots[i]),
						"vfs: " + root.Config.VfsPath + "   tracked: " + root.Metadata.Count
							+ (root.Config.AutoTrack ? "   (auto-track)" : string.Empty));
				}
				else
				{
					EditorGUILayout.LabelField(ToProjectRelative(roots[i]), "(not registered)");
				}

				EditorGUILayout.EndHorizontal();
			}
		}

		private void DrawBakeSettings()
		{
			EditorGUILayout.LabelField("Bake settings", EditorStyles.boldLabel);

			EditorGUILayout.BeginHorizontal();

			outputDirectory = EditorGUILayout.TextField("Output directory", outputDirectory);

			if (GUILayout.Button("…", GUILayout.Width(24)))
			{
				string picked = EditorUtility.OpenFolderPanel("Bake output directory", outputDirectory, string.Empty);

				if (!string.IsNullOrEmpty(picked))
					outputDirectory = picked;
			}

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.LabelField("Derived cache", host.ResolveDerivedCacheDirectory(), EditorStyles.miniLabel);

			compressTextures = EditorGUILayout.Toggle("Texture compression (hint)", compressTextures);

			using (new EditorGUI.DisabledScope(!compressTextures))
				compressCodec = EditorGUILayout.TextField("  Codec", compressCodec);

			variantParameters = EditorGUILayout.TextField(
				new GUIContent("Variant parameters", "Applied to every source as the variant.emit hint"),
				variantParameters);
		}

		private void DrawRecipeDag()
		{
			dagFoldout = EditorGUILayout.Foldout(dagFoldout, "Recipe DAG (standard per-source graph)", true);

			if (!dagFoldout)
				return;

			RecipeGraph graph = StandardPipelines.BuildPerSourceGraph(
				compressTextures,
				compressCodec,
				string.IsNullOrEmpty(variantParameters) ? null : variantParameters);

			string[] order;

			try
			{
				order = graph.GetExecutionOrder();
			}
			catch (RecipeGraphException exception)
			{
				EditorGUILayout.HelpBox("Invalid recipe graph: " + exception.Message, MessageType.Error);

				return;
			}

			using (new EditorGUI.IndentLevelScope())
			{
				for (int i = 0; i < order.Length; i++)
				{
					RecipeNode node = graph.GetNode(order[i]);

					string upstreams = node.Upstreams.Length == 0
						? "—"
						: string.Join(", ", node.Upstreams);

					EditorGUILayout.LabelField(
						node.NodeId,
						"recipe " + node.Recipe.Id + " v" + node.Recipe.Version
							+ "   upstreams: " + upstreams
							+ (node.Parameters.Length > 0 ? "   [" + node.Parameters + "]" : string.Empty));
				}

				EditorGUILayout.LabelField(
					"Recipe set hash",
					"0x" + EditorPipelineHost.ComputeStandardRecipeSetHash().ToString("x16"),
					EditorStyles.miniLabel);
			}
		}

		private void DrawBakeButton()
		{
			int selectedCount = 0;

			for (int i = 0; i < rootSelected.Count; i++)
			{
				if (rootSelected[i])
					selectedCount++;
			}

			using (new EditorGUI.DisabledScope(selectedCount == 0))
			{
				if (GUILayout.Button("Bake selected roots (" + selectedCount + ")", GUILayout.Height(28)))
					RunBake();
			}
		}

		private void DrawResults()
		{
			if (results.Count == 0)
				return;

			EditorGUILayout.LabelField("Bake reports", EditorStyles.boldLabel);

			while (resultFoldoutStates.Count < results.Count)
				resultFoldoutStates.Add(true);

			for (int i = 0; i < results.Count; i++)
			{
				BakeResult result = results[i];

				string title = result.VfsPath + " — " + ResultSummary(result);

				resultFoldoutStates[i] = EditorGUILayout.Foldout(resultFoldoutStates[i], title, true);

				if (!resultFoldoutStates[i])
					continue;

				using (new EditorGUI.IndentLevelScope())
					DrawResult(result);
			}
		}

		private void DrawResult(BakeResult result)
		{
			if (result.Error != null)
			{
				EditorGUILayout.HelpBox(result.Error, MessageType.Error);

				return;
			}

			BakeReport report = result.Report;

			EditorGUILayout.LabelField("Destination", result.DestinationPath, EditorStyles.miniLabel);

			EditorGUILayout.LabelField(
				"Archive size",
				report.ArchiveBytes > 0 ? FormatBytes(report.ArchiveBytes) : "— (failed bake writes nothing)");

			// ---- incremental status: what re-ran vs. what was a cache hit ----

			EditorGUILayout.LabelField("Incremental status", EditorStyles.miniBoldLabel);

			using (new EditorGUI.IndentLevelScope())
			{
				EditorGUILayout.LabelField(
					"recipe nodes re-run (cache misses): " + result.DeltaMisses
						+ "   |   cache hits: " + result.DeltaHits
						+ "   |   products stored: " + result.DeltaStores);

				DerivedCacheStats stats = report.CacheStats;

				EditorGUILayout.LabelField(
					"cache totals — hits: " + stats.Hits + "  misses: " + stats.Misses
						+ "  stores: " + stats.Stores + "  evictions: " + stats.Evictions
						+ "  corruptions: " + stats.Corruptions
						+ "  stored: " + FormatBytes(stats.BytesStored),
					EditorStyles.miniLabel);
			}

			if (report.Failures.Count > 0)
			{
				EditorGUILayout.LabelField("Failures (" + report.Failures.Count + ")", EditorStyles.miniBoldLabel);

				using (new EditorGUI.IndentLevelScope())
				{
					for (int f = 0; f < report.Failures.Count; f++)
					{
						EditorGUILayout.LabelField(
							report.Failures[f].SourceVirtualPath,
							report.Failures[f].Exception.GetType().Name + ": "
								+ report.Failures[f].Exception.Message,
							EditorStyles.wordWrappedMiniLabel);
					}
				}
			}

			if (report.Warnings.Count > 0)
			{
				EditorGUILayout.LabelField("Warnings (" + report.Warnings.Count + ")", EditorStyles.miniBoldLabel);

				using (new EditorGUI.IndentLevelScope())
				{
					for (int w = 0; w < report.Warnings.Count; w++)
						EditorGUILayout.LabelField(report.Warnings[w], EditorStyles.wordWrappedMiniLabel);
				}
			}

			if (report.Sizes.Count > 0)
			{
				EditorGUILayout.LabelField("Products (" + report.Sizes.Count + ")", EditorStyles.miniBoldLabel);

				using (new EditorGUI.IndentLevelScope())
				{
					for (int s = 0; s < report.Sizes.Count; s++)
					{
						EditorGUILayout.LabelField(
							report.Sizes[s].Path,
							FormatBytes(report.Sizes[s].Bytes));
					}
				}
			}
		}

		// --------------------------------------------------------------
		// Bake
		// --------------------------------------------------------------

		private void RunBake()
		{
			host.Tracker.Scan();

			host.Tracker.Events.Clear();

			var selectedRoots = new List<string>();

			for (int i = 0; i < roots.Count; i++)
			{
				if (rootSelected[i])
					selectedRoots.Add(roots[i]);
			}

			Dictionary<string, string> hints = BuildHints();

			List<BakeRequest.Source> sources = host.CollectBakeSources(selectedRoots, hints);

			// Group by VFS identifier (one archive per VFS), ordinal order.
			var sourcesByVfs = new SortedDictionary<string, List<BakeRequest.Source>>(StringComparer.Ordinal);

			for (int i = 0; i < sources.Count; i++)
			{
				List<BakeRequest.Source> group;

				if (!sourcesByVfs.TryGetValue(sources[i].VfsPath, out group))
				{
					group = new List<BakeRequest.Source>();

					sourcesByVfs.Add(sources[i].VfsPath, group);
				}

				group.Add(sources[i]);
			}

			results.Clear();

			resultFoldoutStates.Clear();

			DerivedCacheStore cache = host.GetOrCreateCache();

			int index = 0;

			try
			{
				foreach (KeyValuePair<string, List<BakeRequest.Source>> pair in sourcesByVfs)
				{
					EditorUtility.DisplayProgressBar(
						"AssetPipeline bake",
						"VFS " + pair.Key + " (" + pair.Value.Count + " sources)",
						sourcesByVfs.Count == 0 ? 0f : (float)index / sourcesByVfs.Count);

					index++;

					DerivedCacheStats before = cache.Stats;

					string destination = Path.Combine(
						outputDirectory,
						SanitizeFileName(pair.Key) + ".ap3");

					try
					{
						Directory.CreateDirectory(outputDirectory);

						BakeReport report = host.BakeVfs(pair.Key, pair.Value, destination);

						DerivedCacheStats after = cache.Stats;

						results.Add(new BakeResult
						{
							VfsPath = pair.Key,
							DestinationPath = destination,
							Report = report,
							DeltaHits = after.Hits - before.Hits,
							DeltaMisses = after.Misses - before.Misses,
							DeltaStores = after.Stores - before.Stores,
						});
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);

						results.Add(new BakeResult
						{
							VfsPath = pair.Key,
							DestinationPath = destination,
							Error = exception.GetType().Name + ": " + exception.Message,
						});
					}
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}

			if (sourcesByVfs.Count == 0)
			{
				EditorUtility.DisplayDialog(
					"AssetPipeline bake",
					"No tracked sources found in the selected roots. Run the untracked-content auditor to see why files are not tracked.",
					"OK");
			}
		}

		private Dictionary<string, string> BuildHints()
		{
			var hints = new Dictionary<string, string>(StringComparer.Ordinal);

			if (compressTextures)
			{
				hints[ProcessingHintKeys.TextureCompress] = "true";

				if (!string.IsNullOrEmpty(compressCodec))
					hints[AssetBake.TextureCodecHint] = compressCodec;
			}

			if (!string.IsNullOrEmpty(variantParameters))
				hints[AssetBake.VariantParametersHint] = variantParameters;

			return hints;
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private void SetAllSelected(bool value)
		{
			for (int i = 0; i < rootSelected.Count; i++)
				rootSelected[i] = value;
		}

		private string ToProjectRelative(string absolutePath)
		{
			string normalized = absolutePath.Replace('\\', '/');

			string root = host.ProjectRootPath;

			if (normalized.Length > root.Length
				&& normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase)
				&& normalized[root.Length] == '/')
			{
				return normalized.Substring(root.Length + 1);
			}

			return normalized;
		}

		private static string ResultSummary(BakeResult result)
		{
			if (result.Error != null)
				return "ERROR";

			if (!result.Report.Success)
				return "FAILED (" + result.Report.Failures.Count + ")";

			return "OK — " + result.Report.Sizes.Count + " products, "
				+ result.DeltaMisses + " re-run, " + result.DeltaHits + " cache hits";
		}

		private static string SanitizeFileName(string name)
		{
			char[] invalid = Path.GetInvalidFileNameChars();

			var builder = new StringBuilder(name.Length);

			for (int i = 0; i < name.Length; i++)
			{
				char c = name[i];

				bool isInvalid = c == '/' || c == '\\';

				if (!isInvalid)
				{
					for (int k = 0; k < invalid.Length; k++)
					{
						if (c == invalid[k])
						{
							isInvalid = true;

							break;
						}
					}
				}

				builder.Append(isInvalid ? '_' : c);
			}

			return builder.ToString();
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes < 1024)
				return bytes + " B";

			if (bytes < 1024L * 1024)
				return (bytes / 1024.0).ToString("0.0") + " KiB";

			return (bytes / (1024.0 * 1024.0)).ToString("0.00") + " MiB";
		}
	}
}
