using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Processing;
using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

namespace HereticalSolutions.AssetPipeline.Baking
{
	/// <summary>
	/// Headless bake entry point: tracked sources → import → recipes →
	/// derived cache → asset-pipeline archive. A plain static/POCO API — no
	/// editor UI; an editor window is a thin client of this class.
	///
	/// <para>Failure model: every failing source is recorded
	/// (typed <see cref="RecipeException"/> / <see cref="AssetImporterException"/>),
	/// the bake continues the other sources, and ALL failures are reported at the
	/// end. A failed bake writes NOTHING — the destination is only created after
	/// a fully successful finalize (atomic temp-file + move for file targets).</para>
	///
	/// <para>Determinism: sources are processed in
	/// ordinal path order, fragments are merged deterministically, the writer is
	/// deterministic, and the creation timestamp is explicit — same inputs
	/// produce byte-identical archives.</para>
	/// </summary>
	public sealed class AssetBake
	{
		/// <summary>Per-source hint key selecting the texture codec.</summary>
		public const string TextureCodecHint = "texture.compress.codec";

		/// <summary>Per-source hint key carrying the <c>variant.emit</c> parameter string.</summary>
		public const string VariantParametersHint = "variant.emit";

		private readonly AssetImporterRegistry importers;

		private readonly DerivedCacheStore cache;

		private readonly IRecipeGuidDeriver guidDeriver;

		/// <summary>Creates the baker.</summary>
		/// <param name="importers">The importer registry (required; should carry a fallback slot).</param>
		/// <param name="cache">Derived cache (null = cacheless bake, everything reruns).</param>
		/// <param name="guidDeriver">Deterministic guid deriver (default: the MD5 derivation).</param>
		public AssetBake(
			AssetImporterRegistry importers,
			DerivedCacheStore cache = null,
			IRecipeGuidDeriver guidDeriver = null)
		{
			this.importers = importers ?? throw new ArgumentNullException(nameof(importers));
			this.cache = cache;
			this.guidDeriver = guidDeriver ?? SubAssetGuidDeriver.Instance;
		}

		/// <summary>
		/// Bakes to a file path. The archive is written to a temp sibling and
		/// moved over the destination only on full success — a failed bake leaves
		/// any previous archive untouched (no partial archives).
		/// </summary>
		public BakeReport Bake(BakeRequest request, string destinationPath)
		{
			if (request == null)
				throw new ArgumentNullException(nameof(request));

			if (string.IsNullOrEmpty(destinationPath))
				throw new ArgumentException("Destination path must not be null or empty.", nameof(destinationPath));

			string temporary = destinationPath + ".tmp-" + Guid.NewGuid().ToString("N");

			BakeReport report;

			try
			{
				using (FileStream destination = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
				{
					report = BakeToStream(request, destination);
				}

				if (!report.Success)
				{
					File.Delete(temporary);

					return report;
				}

				if (File.Exists(destinationPath))
					File.Delete(destinationPath);

				File.Move(temporary, destinationPath);

				report.ArchiveBytes = new FileInfo(destinationPath).Length;

				return report;
			}
			finally
			{
				// Belt and braces: never leave the temp file behind on failure.
				if (File.Exists(temporary))
				{
					try { File.Delete(temporary); }
					catch (IOException) { }
				}
			}
		}

		/// <summary>
		/// Bakes to a seekable stream (the headless entry point for in-memory /
		/// CI usage). Nothing is written when the bake fails.
		/// </summary>
		public BakeReport Bake(BakeRequest request, Stream destination)
		{
			if (destination == null)
				throw new ArgumentNullException(nameof(destination));

			return BakeToStream(request, destination);
		}

		/// <summary>
		/// Bakes and throws <see cref="BakeFailedException"/> when any source
		/// failed. Convenience for CI hosts that want exceptions over reports.
		/// </summary>
		public BakeReport BakeAndThrow(BakeRequest request, string destinationPath)
		{
			BakeReport report = Bake(request, destinationPath);

			if (!report.Success)
				throw new BakeFailedException(report);

			return report;
		}

		// ------------------------------------------------------------------
		// Pipeline
		// ------------------------------------------------------------------

		private BakeReport BakeToStream(BakeRequest request, Stream destination)
		{
			var report = new BakeReport();

			if (request.ReadSourceBytes == null)
				throw new ArgumentException("BakeRequest.ReadSourceBytes is required.", nameof(request));

			// ---- deterministic source order ----

			List<BakeRequest.Source> sources = new List<BakeRequest.Source>(request.Sources);

			sources.Sort(CompareSources);

			// ---- import + recipes per source (failures isolated per branch) ----

			var fragments = new List<IManifestFragmentDto>();

			var payloadByPath = new Dictionary<string, byte[]>(StringComparer.Ordinal);

			var productNameByPath = new Dictionary<string, string>(StringComparer.Ordinal);

			var executor = new RecipeExecutor(cache, guidDeriver);

			for (int i = 0; i < sources.Count; i++)
			{
				BakeRequest.Source source = sources[i];

				byte[] bytes;

				try
				{
					bytes = request.ReadSourceBytes(source.FilePath);
				}
				catch (Exception exception)
				{
					report.Failures.Add(new BakeReport.SourceFailure
					{
						SourceVirtualPath = source.VirtualPath,
						Exception = exception,
					});

					continue;
				}

				if (bytes == null)
				{
					report.Failures.Add(new BakeReport.SourceFailure
					{
						SourceVirtualPath = source.VirtualPath,
						Exception = new InvalidOperationException(
							"Source byte reader returned null for '" + source.FilePath + "'."),
					});

					continue;
				}

				var importSource = new ImportSource(
					source.VirtualPath,
					new MemoryStream(bytes, false),
					source.Guid);

				IImportedDocument document;

				try
				{
					document = importers.Import(importSource, null);
				}
				catch (Exception exception)
				{
					report.Failures.Add(new BakeReport.SourceFailure
					{
						SourceVirtualPath = source.VirtualPath,
						Exception = exception,
					});

					continue;
				}

				RecipeGraph graph = BuildGraphFor(source);

				RecipeExecutor.ExecutionResult execution = executor.Execute(graph, importSource, document, null);

				if (!execution.Success)
				{
					for (int f = 0; f < execution.Failures.Count; f++)
					{
						report.Failures.Add(new BakeReport.SourceFailure
						{
							SourceVirtualPath = source.VirtualPath,
							Exception = execution.Failures[f].Exception,
						});
					}

					continue;
				}

				CollectProducts(source, execution.Products, fragments, payloadByPath, productNameByPath);
			}

			if (report.Failures.Count > 0)
			{
				report.Success = false;

				SnapshotCacheStats(report);

				return report;
			}

			// ---- manifest: merge fragments, validate ----

			ArchiveManifestPlan plan;

			try
			{
				plan = ArchiveManifestBuilder.Build(fragments);
			}
			catch (BakeValidationException validation)
			{
				report.Failures.Add(new BakeReport.SourceFailure
				{
					SourceVirtualPath = "<manifest>",
					Exception = validation,
				});

				report.Success = false;

				SnapshotCacheStats(report);

				return report;
			}

			// Orphan products: entries with no dependency edges in or out are
			// informational (top-level assets are usually orphans); report them.
			CollectOrphans(plan, report);

			// ---- archive emission (deterministic; writer re-validates) ----

			var writer = new ArchiveWriter();

			writer.RecipeContentHash = request.RecipeContentHash;

			for (int i = 0; i < plan.Entries.Length; i++)
			{
				ManifestEntryRecord entry = plan.Entries[i];

				byte[] payload;

				if (!payloadByPath.TryGetValue(entry.Path, out payload))
				{
					// A fragment entry with no product payload is a pipeline bug —
					// fail the bake loudly instead of emitting a hollow archive.
					report.Failures.Add(new BakeReport.SourceFailure
					{
						SourceVirtualPath = "<manifest>",
						Exception = new BakeValidationException(new[]
						{
							"Manifest entry '" + entry.Path + "' has no product payload.",
						}),
					});

					report.Success = false;

					SnapshotCacheStats(report);

					return report;
				}

				writer.AddEntry(
					entry.Guid,
					entry.Name,
					entry.TypeTag,
					AssetLinkTags.VFSLink,
					entry.Path,
					payload);

				report.Sizes.Add(new BakeReport.SizeEntry
				{
					Path = entry.Path,
					Bytes = entry.EstimatedBytes,
				});
			}

			for (int i = 0; i < plan.Chainlinks.Length; i++)
				writer.AddChainlink(plan.Chainlinks[i].Name, plan.Chainlinks[i].Variants);

			AddDependencyEdges(writer, plan);

			writer.Finalize(destination, request.ArchiveName, request.CreatedUtcTicks);

			report.Success = true;

			report.ArchiveBytes = destination.CanSeek ? destination.Length : 0;

			SnapshotCacheStats(report);

			return report;
		}

		private RecipeGraph BuildGraphFor(BakeRequest.Source source)
		{
			bool compress = HasHint(source, ProcessingHintKeys.TextureCompress, "true");

			string codec = GetHint(source, TextureCodecHint);

			string variantParameters = GetHint(source, VariantParametersHint);

			return StandardPipelines.BuildPerSourceGraph(compress, codec, variantParameters);
		}

		private static bool HasHint(BakeRequest.Source source, string key, string expected)
		{
			if (source.Hints == null)
				return false;

			string value;

			return source.Hints.TryGetValue(key, out value)
				&& string.Equals(value, expected, StringComparison.Ordinal);
		}

		private static string GetHint(BakeRequest.Source source, string key)
		{
			if (source.Hints == null)
				return null;

			string value;

			source.Hints.TryGetValue(key, out value);

			return value;
		}

		private static void CollectProducts(
			BakeRequest.Source source,
			IReadOnlyList<Product> products,
			List<IManifestFragmentDto> fragments,
			Dictionary<string, byte[]> payloadByPath,
			Dictionary<string, string> productNameByPath)
		{
			string sourceBaseName = DescriptorEmitRecipe.RawName(source.VirtualPath);

			for (int i = 0; i < products.Count; i++)
			{
				Product product = products[i];

				if (product.Dto != null && product.Dto.Kind == EDtoKind.ManifestFragment)
				{
					fragments.Add((IManifestFragmentDto)product.Dto);

					continue;
				}

				string path = "/" + sourceBaseName + "/" + product.Name;

				payloadByPath[path] = product.Data;

				productNameByPath[path] = product.Name;
			}
		}

		private static void CollectOrphans(ArchiveManifestPlan plan, BakeReport report)
		{
			var hasOutgoing = new HashSet<Guid>();

			var hasIncoming = new HashSet<Guid>();

			for (int i = 0; i < plan.Dependencies.Length; i++)
			{
				hasOutgoing.Add(plan.Dependencies[i].From);

				hasIncoming.Add(plan.Dependencies[i].To);
			}

			for (int i = 0; i < plan.Entries.Length; i++)
			{
				Guid guid = plan.Entries[i].Guid;

				if (!hasOutgoing.Contains(guid) && !hasIncoming.Contains(guid))
				{
					report.Warnings.Add(
						"Orphan: entry '" + plan.Entries[i].Path + "' (" + guid
						+ ") has no dependency edges in or out.");
				}
			}

			report.Warnings.Sort(StringComparer.Ordinal);
		}

		private static void AddDependencyEdges(ArchiveWriter writer, ArchiveManifestPlan plan)
		{
			// Collapse (from, to) records into the writer's from → guid[] shape.
			for (int i = 0; i < plan.Dependencies.Length;)
			{
				Guid from = plan.Dependencies[i].From;

				int end = i + 1;

				while (end < plan.Dependencies.Length
					&& plan.Dependencies[end].From == from)
				{
					end++;
				}

				var targets = new Guid[end - i];

				for (int t = i; t < end; t++)
					targets[t - i] = plan.Dependencies[t].To;

				writer.AddDependencyEdge(from, targets);

				i = end;
			}
		}

		private void SnapshotCacheStats(BakeReport report)
		{
			if (cache != null)
				report.CacheStats = cache.Stats;
		}

		private static int CompareSources(BakeRequest.Source a, BakeRequest.Source b)
		{
			return string.CompareOrdinal(a.VirtualPath, b.VirtualPath);
		}
	}
}
