using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.Recipes;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The manifest-drift auditor (spec `02_` §8 validation auditors): compares
	/// a baked archive's manifest against the CURRENT tracker state and reports
	/// the drift:
	///
	/// <list type="bullet">
	/// <item><b>Missing products</b> — a tracked source of the archive's VFS
	/// has no entries in the manifest (added after the bake, or the bake never
	/// covered it).</item>
	/// <item><b>Stale products</b> — the source file's last-write time is newer
	/// than the archive's recorded creation time. The manifest does not record
	/// source content hashes, so this is a timestamp heuristic; it is exact for
	/// "edited after bake" and conservative otherwise (a touched-but-identical
	/// file reads as stale, never the other way around).</item>
	/// <item><b>Orphaned products</b> — manifest entries whose source file no
	/// longer exists in the tracker (deleted or renamed since the bake).</item>
	/// </list>
	///
	/// <para>The source→products mapping is the bake's own contract
	/// (<see cref="DescriptorEmitRecipe.RawName"/>): a source's products live
	/// under <c>"/&lt;rawName&gt;/…"</c>. Sources are matched to entries by
	/// that path prefix; two same-named sources in one VFS share a prefix, so
	/// orphan detection is per-prefix (documented heuristic).</para>
	/// </summary>
	public static class ManifestDriftAuditor
	{
		/// <summary>One currently tracked source, as audit input.</summary>
		public sealed class SourceInfo
		{
			/// <summary>Normalized absolute path of the source file.</summary>
			public string FilePath;

			/// <summary>Tracker-assigned source guid.</summary>
			public Guid Guid;

			/// <summary>Archive identifier the source bakes into.</summary>
			public string VfsPath;

			/// <summary>Path of the source inside the VFS.</summary>
			public string PathInsideVFS;

			/// <summary>Source file's last-write time, UTC ticks.</summary>
			public long LastWriteUtcTicks;
		}

		/// <summary>
		/// Runs the audit.
		/// </summary>
		/// <param name="sources">Current tracker state (all roots).</param>
		/// <param name="vfsPath">The VFS identifier to compare against (sources
		/// of other VFS identifiers are ignored).</param>
		/// <param name="manifest">The baked archive's manifest.</param>
		/// <param name="archiveName">Archive display name (header).</param>
		/// <param name="archiveCreatedUtcTicks">Archive creation time, UTC ticks
		/// (header) — the staleness baseline.</param>
		public static ManifestDriftReport Run(
			IReadOnlyList<SourceInfo> sources,
			string vfsPath,
			IReadOnlyArchiveManifest manifest,
			string archiveName,
			long archiveCreatedUtcTicks)
		{
			var report = new ManifestDriftReport
			{
				ArchiveName = archiveName ?? string.Empty,
				VfsPath = vfsPath ?? string.Empty,
			};

			if (manifest == null || sources == null || string.IsNullOrEmpty(vfsPath))
				return report;

			report.EntriesInArchive = manifest.Entries.Count;

			// ---- gather the sources of this VFS and their expected prefixes ----

			var relevant = new List<SourceInfo>();

			var expectedPrefixBySource = new List<string>();

			var knownPrefixes = new HashSet<string>(StringComparer.Ordinal);

			for (int i = 0; i < sources.Count; i++)
			{
				SourceInfo source = sources[i];

				if (!string.Equals(source.VfsPath, vfsPath, StringComparison.Ordinal))
					continue;

				string rawName = DescriptorEmitRecipe.RawName(source.PathInsideVFS);

				string prefix = "/" + rawName + "/";

				relevant.Add(source);

				expectedPrefixBySource.Add(prefix);

				knownPrefixes.Add(prefix);
			}

			report.SourcesInVfs = relevant.Count;

			// ---- missing + stale ----

			for (int i = 0; i < relevant.Count; i++)
			{
				string prefix = expectedPrefixBySource[i];

				if (prefix.Length <= 2)
					continue; // defensive: empty raw name

				bool hasProduct = false;

				for (int e = 0; e < manifest.Entries.Count; e++)
				{
					if (manifest.Entries[e].Path.StartsWith(prefix, StringComparison.Ordinal))
					{
						hasProduct = true;

						break;
					}
				}

				if (!hasProduct)
				{
					report.Missing.Add(new ManifestDriftReport.MissingProduct
					{
						SourcePath = relevant[i].FilePath,
						SourceGuid = relevant[i].Guid,
						ExpectedPathPrefix = prefix,
					});

					continue;
				}

				if (relevant[i].LastWriteUtcTicks > archiveCreatedUtcTicks)
				{
					report.Stale.Add(new ManifestDriftReport.StaleProduct
					{
						SourcePath = relevant[i].FilePath,
						Reason = "source written "
							+ new DateTime(relevant[i].LastWriteUtcTicks, DateTimeKind.Utc).ToString("u")
							+ " > archive baked "
							+ new DateTime(archiveCreatedUtcTicks, DateTimeKind.Utc).ToString("u"),
					});
				}
			}

			// ---- orphaned ----

			for (int e = 0; e < manifest.Entries.Count; e++)
			{
				ArchiveEntry entry = manifest.Entries[e];

				string prefix = SourcePrefixOf(entry.Path);

				if (prefix != null && knownPrefixes.Contains(prefix))
					continue;

				report.Orphaned.Add(new ManifestDriftReport.OrphanedProduct
				{
					EntryPath = entry.Path,
					EntryGuid = entry.Guid,
					EntryName = entry.Name,
				});
			}

			Sort(report);

			return report;
		}

		/// <summary>
		/// The source prefix ("/&lt;rawName&gt;/") of an archive entry path of
		/// the shape "/&lt;rawName&gt;/&lt;product&gt;". Null when the path does
		/// not have that shape.
		/// </summary>
		private static string SourcePrefixOf(string entryPath)
		{
			if (string.IsNullOrEmpty(entryPath) || entryPath[0] != '/')
				return null;

			int secondSlash = entryPath.IndexOf('/', 1);

			if (secondSlash <= 1)
				return null;

			return entryPath.Substring(0, secondSlash + 1);
		}

		private static void Sort(ManifestDriftReport report)
		{
			report.Missing.Sort(
				(a, b) => string.CompareOrdinal(a.SourcePath, b.SourcePath));

			report.Stale.Sort(
				(a, b) => string.CompareOrdinal(a.SourcePath, b.SourcePath));

			report.Orphaned.Sort(
				(a, b) => string.CompareOrdinal(a.EntryPath, b.EntryPath));
		}
	}
}
