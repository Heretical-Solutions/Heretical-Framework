using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Baking;
using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;
using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The editor-side session over the AssetPipeline POCO APIs (spec `02_`
	/// §8: "everything a thin client over bake/runtime APIs"). One host per
	/// project: it owns the shared <see cref="AssetTracker"/> (single tracker
	/// instance, so guid minting is never raced by two windows), the default
	/// importer registry, the settings, and the derived-cache store, and turns
	/// tracker state into <see cref="BakeRequest"/>s for
	/// <see cref="AssetBake"/>.
	///
	/// <para>Pure POCO — no UnityEngine/UnityEditor references — so the EditMode
	/// tests and the standalone runner exercise the same code the windows
	/// drive. The Unity glue (<c>EditorAuditRunner</c>) constructs it with the
	/// current project root.</para>
	/// </summary>
	public sealed class EditorPipelineHost
	{
		private readonly AssetTracker tracker;

		private readonly AssetImporterRegistry importers;

		private DerivedCacheStore cache;

		private AssetPipelineSettings settings;

		/// <summary>Creates the host for a project root.</summary>
		public EditorPipelineHost(string projectRootPath)
		{
			ProjectRootPath = AssetTracker.NormalizePath(projectRootPath);

			AssetsRootPath = ProjectRootPath + "/Assets";

			tracker = new AssetTracker(projectRootPath: ProjectRootPath);

			importers = CreateDefaultImporters();

			string error;

			settings = AssetPipelineSettings.Load(
				Path.Combine(ProjectRootPath, "ProjectSettings"),
				out error);

			SettingsLoadError = error;
		}

		/// <summary>Normalized absolute project root path.</summary>
		public string ProjectRootPath { get; }

		/// <summary>Normalized absolute path of the project's <c>Assets</c> folder.</summary>
		public string AssetsRootPath { get; }

		/// <summary>The shared tracker.</summary>
		public AssetTracker Tracker
		{
			get { return tracker; }
		}

		/// <summary>The default importer registry (Raw fallback, Text, PPM).</summary>
		public AssetImporterRegistry Importers
		{
			get { return importers; }
		}

		/// <summary>The settings as loaded at host creation / last reload.</summary>
		public AssetPipelineSettings Settings
		{
			get { return settings; }
		}

		/// <summary>Non-null when the settings file could not be read cleanly.</summary>
		public string SettingsLoadError { get; private set; }

		/// <summary>Creates the host for the project the current process runs in.</summary>
		public static EditorPipelineHost ForCurrentProject()
		{
			return new EditorPipelineHost(Directory.GetCurrentDirectory());
		}

		/// <summary>Reloads the settings from disk.</summary>
		public void ReloadSettings()
		{
			string error;

			settings = AssetPipelineSettings.Load(
				Path.Combine(ProjectRootPath, "ProjectSettings"),
				out error);

			SettingsLoadError = error;
		}

		/// <summary>
		/// The shared derived-cache store (lazy; rooted at the configured or
		/// default cache directory). One store per host so consecutive bakes
		/// accumulate comparable cache statistics.
		/// </summary>
		public DerivedCacheStore GetOrCreateCache()
		{
			if (cache == null)
				cache = new DerivedCacheStore(ResolveDerivedCacheDirectory());

			return cache;
		}

		/// <summary>
		/// The effective derived-cache directory (setting override or the
		/// default <c>Library/AssetPipeline/DerivedCache</c> — machine-local,
		/// never version-controlled).
		/// </summary>
		public string ResolveDerivedCacheDirectory()
		{
			if (!string.IsNullOrEmpty(settings.DerivedCacheDirectory))
				return Path.GetFullPath(settings.DerivedCacheDirectory);

			return Path.Combine(ProjectRootPath, "Library", "AssetPipeline", "DerivedCache");
		}

		/// <summary>
		/// The effective bake output directory (setting override or the default
		/// <c>&lt;project&gt;/BakedAssets</c> — deliberately OUTSIDE
		/// <c>Assets/</c> so baked archives are not Unity-imported).
		/// </summary>
		public string ResolveBakeOutputDirectory()
		{
			if (!string.IsNullOrEmpty(settings.BakeOutputDirectory))
				return Path.GetFullPath(settings.BakeOutputDirectory);

			return Path.Combine(ProjectRootPath, "BakedAssets");
		}

		/// <summary>
		/// Discovers tracker roots under <c>Assets/</c> and registers any new
		/// ones with the shared tracker. Returns the registered roots.
		/// </summary>
		public List<string> DiscoverAndRegisterRoots()
		{
			List<string> discovered = TrackerRootDiscovery.Discover(AssetsRootPath);

			for (int i = 0; i < discovered.Count; i++)
			{
				TrackerRoot root;

				tracker.TryRegisterTrackerRoot(discovered[i], out root);
			}

			return discovered;
		}

		/// <summary>
		/// Collects bake sources from the given tracker roots: every tracked
		/// file (has metadata) becomes a <see cref="BakeRequest.Source"/> keyed
		/// by its tracker identity (guid, VFS coordinates). Untracked files are
		/// skipped — run the untracked-content auditor to surface them.
		/// </summary>
		/// <param name="rootPaths">Normalized tracker root paths.</param>
		/// <param name="globalHints">
		/// Hints applied to every source (texture compression toggle, codec,
		/// variant parameters). May be null.
		/// </param>
		public List<BakeRequest.Source> CollectBakeSources(
			IEnumerable<string> rootPaths,
			IReadOnlyDictionary<string, string> globalHints)
		{
			var result = new List<BakeRequest.Source>();

			if (rootPaths == null)
				return result;

			var distinctRoots = new List<string>();

			var seenRoots = new HashSet<string>(StringComparer.Ordinal);

			foreach (string rootPath in rootPaths)
			{
				string normalized = AssetTracker.NormalizePath(rootPath);

				if (seenRoots.Add(normalized))
					distinctRoots.Add(normalized);
			}

			distinctRoots.Sort(StringComparer.Ordinal);

			for (int i = 0; i < distinctRoots.Count; i++)
			{
				string rootPath = distinctRoots[i];

				TrackerRoot root;

				if (!tracker.TryRegisterTrackerRoot(rootPath, out root))
					continue;

				List<string> files = TrackedFileEnumerator.EnumerateSourceFiles(rootPath, root.Rules);

				for (int f = 0; f < files.Count; f++)
				{
					AssetMetadata metadata = tracker.GetMetadata(files[f]);

					if (metadata == null)
						continue; // untracked file — auditor territory, not the bake's

					result.Add(new BakeRequest.Source
					{
						FilePath = files[f],
						VirtualPath = metadata.PathInsideVFS,
						Guid = metadata.Guid,
						VfsPath = metadata.VfsPath,
						Hints = globalHints,
					});
				}
			}

			return result;
		}

		/// <summary>
		/// Bakes one VFS: builds the request (deterministic source order is the
		/// bake's own concern) and runs <see cref="AssetBake"/> with the shared
		/// derived cache. The archive is atomic (temp file + move on success).
		/// </summary>
		/// <returns>The bake report; the archive path that was (or would have
		/// been) written via <paramref name="destinationPath"/>.</returns>
		public BakeReport BakeVfs(
			string vfsPath,
			List<BakeRequest.Source> sources,
			string destinationPath)
		{
			var request = new BakeRequest
			{
				ArchiveName = vfsPath,
				CreatedUtcTicks = DateTime.UtcNow.Ticks,
				RecipeContentHash = ComputeStandardRecipeSetHash(),
				ReadSourceBytes = File.ReadAllBytes,
			};

			for (int i = 0; i < sources.Count; i++)
				request.Sources.Add(sources[i]);

			var bake = new AssetBake(importers, GetOrCreateCache());

			return bake.Bake(request, destinationPath);
		}

		/// <summary>
		/// The default importer registry: Text and PPM probed, Raw as the
		/// explicit fallback (spec `03_` §3; Assimp deferred per the recorded
		/// Stage 6 deviation).
		/// </summary>
		public static AssetImporterRegistry CreateDefaultImporters()
		{
			var registry = new AssetImporterRegistry();

			registry.Register(new TextImporter());
			registry.Register(new PpmImporter());

			registry.FallbackImporter = new RawImporter();

			return registry;
		}

		/// <summary>
		/// The recipe-set content hash recorded in archive headers (spec `02_`
		/// §3.1) for the standard built-in recipe set.
		/// </summary>
		public static ulong ComputeStandardRecipeSetHash()
		{
			return StandardPipelines.ComputeRecipeSetHash(new IRecipe[]
			{
				new ImportSplitRecipe(),
				new TextureCompressRecipe(),
				new MaterialResolveRecipe(),
				new SceneComposeRecipe(),
				new DescriptorEmitRecipe(),
				new VariantEmitRecipe(),
			});
		}
	}
}
