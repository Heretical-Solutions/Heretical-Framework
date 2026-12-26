using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Baking;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;
using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// The sample's asset-pipeline driver: generates the procedural meshes,
	/// exports every LOD as FBX-ASCII, tracks the raw folder with
	/// <see cref="AssetTracker"/>, and bakes per-category archives
	/// (<c>houses.ap3</c>, <c>trees.ap3</c>, <c>roads.ap3</c>,
	/// <c>landmarks.ap3</c>, <c>monorail.ap3</c>) with <see cref="AssetBake"/>.
	///
	/// <para>Pure C# — no UnityEngine references — so the headless EditMode
	/// fixture exercises exactly the code path the editor menu invokes.</para>
	/// </summary>
	public static class MonorailPipeline
	{
		/// <summary>FBX file extension (lowercase, with dot).</summary>
		public const string FbxExtension = ".fbx";

		/// <summary>Archive file extension.</summary>
		public const string ArchiveExtension = ".ap3";

		/// <summary>The importer registry carrying the sample's FBX importer.</summary>
		public static AssetImporterRegistry CreateImporterRegistry()
		{
			var registry = new AssetImporterRegistry();

			registry.Register(new MonorailFbxAsciiImporter());

			registry.FallbackImporter = new RawImporter();

			return registry;
		}

		/// <summary>
		/// Generates all catalog assets at all LOD levels and writes them as
		/// FBX-ASCII into <paramref name="rawFolder"/> as
		/// <c>&lt;asset&gt;.lod&lt;n&gt;.fbx</c>. Returns the written file paths
		/// in deterministic (catalog, then LOD) order.
		/// </summary>
		public static string[] GenerateAndExportRaw(string rawFolder)
		{
			Directory.CreateDirectory(rawFolder);

			var written = new List<string>(
				MonorailAssetCatalog.Assets.Length * MonorailAssetCatalog.LodCount);

			for (int i = 0; i < MonorailAssetCatalog.Assets.Length; i++)
			{
				MonorailAssetSpec spec = MonorailAssetCatalog.Assets[i];

				ProceduralMesh[] lods = MonorailAssetCatalog.BuildLods(spec);

				for (int lod = 0; lod < lods.Length; lod++)
				{
					string fileName = spec.Name + ".lod" + lod + FbxExtension;

					string filePath = Path.Combine(rawFolder, fileName);

					string text = FbxAsciiWriter.WriteModel(
						spec.Name + ".lod" + lod,
						lods[lod].ToVertexArray(),
						lods[lod].ToColorArray(),
						FbxAsciiWriter.EncodeTrianglePolygonIndices(
							SequentialIndices(lods[lod].VertexCount)));

					File.WriteAllText(filePath, text, new UTF8Encoding(false));

					written.Add(filePath);
				}
			}

			return written.ToArray();
		}

		/// <summary>
		/// Registers <paramref name="rawFolder"/> as a tracker root (minting the
		/// <c>.tracker-root</c> marker when missing), scans it, and returns the
		/// tracker with every <c>.fbx</c> file tracked.
		/// </summary>
		public static AssetTracker TrackRawFolder(string rawFolder)
		{
			Directory.CreateDirectory(rawFolder);

			string marker = Path.Combine(rawFolder, AssetTracker.MarkerFileName);

			if (!File.Exists(marker))
				File.WriteAllText(marker, string.Empty);

			var tracker = new AssetTracker();

			TrackerRoot root;

			if (!tracker.TryRegisterTrackerRoot(rawFolder, out root))
				throw new InvalidOperationException("Failed to register tracker root: '" + rawFolder + "'.");

			tracker.SetRules(
				rawFolder,
				new TrackingRules().Include("*" + FbxExtension));

			tracker.Scan();

			return tracker;
		}

		/// <summary>
		/// Bakes every tracked <c>.fbx</c> under <paramref name="rawFolder"/>
		/// into per-category archives inside <paramref name="bakedFolder"/>.
		/// Categories come from the catalog (assets missing from disk are
		/// skipped silently — bake only what was generated).
		/// </summary>
		/// <returns>
		/// Category name → <see cref="BakeReport"/> for each archive written.
		/// </returns>
		public static Dictionary<string, BakeReport> BakeCategories(
			string rawFolder,
			string bakedFolder,
			AssetTracker tracker)
		{
			Directory.CreateDirectory(bakedFolder);

			AssetImporterRegistry importers = CreateImporterRegistry();

			var bake = new AssetBake(importers, null);

			ulong recipeHash = StandardPipelines.ComputeRecipeSetHash(new IRecipe[]
			{
				new ImportSplitRecipe(),
				new MaterialResolveRecipe(),
				new SceneComposeRecipe(),
				new DescriptorEmitRecipe(),
			});

			var reports = new Dictionary<string, BakeReport>(StringComparer.Ordinal);

			for (int c = 0; c < MonorailAssetCatalog.Categories.Length; c++)
			{
				string category = MonorailAssetCatalog.Categories[c];

				var request = new BakeRequest
				{
					ArchiveName = category,
					RecipeContentHash = recipeHash,
					CreatedUtcTicks = DateTime.UtcNow.Ticks,
					ReadSourceBytes = File.ReadAllBytes,
				};

				for (int i = 0; i < MonorailAssetCatalog.Assets.Length; i++)
				{
					MonorailAssetSpec spec = MonorailAssetCatalog.Assets[i];

					if (!string.Equals(spec.Category, category, StringComparison.Ordinal))
						continue;

					for (int lod = 0; lod < MonorailAssetCatalog.LodCount; lod++)
					{
						string fileName = spec.Name + ".lod" + lod + FbxExtension;

						string filePath = Path.Combine(rawFolder, fileName);

						if (!File.Exists(filePath))
							continue;

						AssetMetadata metadata = tracker.GetMetadata(filePath);

						if (metadata == null)
						{
							throw new InvalidOperationException(
								"Source is not tracked: '" + filePath + "'. Run TrackRawFolder first.");
						}

						request.Sources.Add(new BakeRequest.Source
						{
							FilePath = filePath,
							VirtualPath = "/" + fileName,
							Guid = metadata.Guid,
							VfsPath = metadata.VfsPath,
						});
					}
				}

				if (request.Sources.Count == 0)
					continue;

				string destination = Path.Combine(bakedFolder, category + ArchiveExtension);

				reports[category] = bake.Bake(request, destination);
			}

			return reports;
		}

		/// <summary>
		/// Runs the whole stage: generate → export FBX → track → bake.
		/// </summary>
		public static Dictionary<string, BakeReport> GenerateTrackAndBake(
			string rawFolder,
			string bakedFolder)
		{
			GenerateAndExportRaw(rawFolder);

			AssetTracker tracker = TrackRawFolder(rawFolder);

			return BakeCategories(rawFolder, bakedFolder, tracker);
		}

		private static int[] SequentialIndices(int vertexCount)
		{
			var indices = new int[vertexCount];

			for (int i = 0; i < vertexCount; i++)
				indices[i] = i;

			return indices;
		}
	}
}
