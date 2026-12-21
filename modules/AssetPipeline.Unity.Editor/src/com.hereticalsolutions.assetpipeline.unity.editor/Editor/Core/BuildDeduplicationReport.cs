using System;
using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The result of a build-deduplication audit (spec `05_` Q7): the
	/// tracked source files that Unity would ALSO pack into a player build,
	/// i.e. content that would be duplicated next to its baked archive product.
	/// </summary>
	public sealed class BuildDeduplicationReport
	{
		/// <summary>One duplicating tracked source.</summary>
		public sealed class Entry
		{
			/// <summary>Project-relative path ("Assets/...") with forward slashes.</summary>
			public string ProjectRelativePath;

			/// <summary>Tracker-assigned guid from the file's <c>.assetmeta</c>.</summary>
			public Guid Guid;

			/// <summary>Archive identifier the file bakes into.</summary>
			public string VfsPath;

			/// <summary>Path of the baked payload inside the archive.</summary>
			public string PathInsideVFS;

			/// <summary>Source file size in bytes.</summary>
			public long SizeBytes;

			/// <summary>
			/// Why Unity would include the file in a player build
			/// ("Resources folder", "StreamingAssets", "referenced by build scenes").
			/// </summary>
			public string InclusionReason;
		}

		/// <summary>Duplicating tracked sources, ordinal-sorted by path.</summary>
		public List<Entry> Entries = new List<Entry>();

		/// <summary>Tracked sources under <c>Assets/</c> that were examined.</summary>
		public int TrackedFilesConsidered;

		/// <summary>
		/// Snapshot of <see cref="AssetPipelineSettings.ExcludeTrackedSourcesFromBuilds"/>
		/// at audit time (informational; the audit itself never excludes).
		/// </summary>
		public bool ExclusionEnabled;

		/// <summary>Sum of <see cref="Entry.SizeBytes"/> over all entries.</summary>
		public long TotalDuplicateBytes;

		/// <summary>Formats the report for display in the audit window.</summary>
		public string Format()
		{
			var builder = new StringBuilder(Entries.Count * 96 + 256);

			builder.Append("Build deduplication audit (Q7)\n");
			builder.Append("Enforcing setting (ExcludeTrackedSourcesFromBuilds): ")
				.Append(ExclusionEnabled ? "ENABLED — the build hook strips these files"
					: "disabled — report only, nothing is excluded")
				.Append('\n');
			builder.Append("Tracked sources considered: ").Append(TrackedFilesConsidered).Append('\n');
			builder.Append("Duplicating into player builds: ").Append(Entries.Count)
				.Append(" (").Append(TotalDuplicateBytes).Append(" bytes)\n");

			if (Entries.Count > 0)
			{
				builder.Append('\n');

				for (int i = 0; i < Entries.Count; i++)
				{
					Entry entry = Entries[i];

					builder.Append(entry.ProjectRelativePath)
						.Append("  [").Append(entry.InclusionReason).Append(']')
						.Append("  vfs:").Append(entry.VfsPath)
						.Append("  ").Append(entry.SizeBytes).Append(" B\n");
				}
			}

			return builder.ToString();
		}
	}
}
