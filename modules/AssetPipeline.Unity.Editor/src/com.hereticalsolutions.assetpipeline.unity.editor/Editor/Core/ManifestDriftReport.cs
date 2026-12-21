using System;
using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Report of the manifest-drift audit (spec `02_` §8 validation auditors):
	/// the difference between a baked archive's manifest and the CURRENT
	/// tracker state — products that should exist but don't (missing), products
	/// whose source changed after the bake (stale), and products whose source
	/// is gone (orphaned).
	/// </summary>
	public sealed class ManifestDriftReport
	{
		/// <summary>A tracked source with no products in the manifest.</summary>
		public sealed class MissingProduct
		{
			/// <summary>Normalized absolute path of the source file.</summary>
			public string SourcePath;

			/// <summary>Tracker-assigned source guid.</summary>
			public Guid SourceGuid;

			/// <summary>The archive path prefix the source's products bake under.</summary>
			public string ExpectedPathPrefix;
		}

		/// <summary>A tracked source whose content changed after the bake.</summary>
		public sealed class StaleProduct
		{
			/// <summary>Normalized absolute path of the source file.</summary>
			public string SourcePath;

			/// <summary>Why the product is considered stale.</summary>
			public string Reason;
		}

		/// <summary>A manifest entry whose source no longer exists in the tracker.</summary>
		public sealed class OrphanedProduct
		{
			/// <summary>Archive path of the orphaned entry.</summary>
			public string EntryPath;

			/// <summary>Entry guid.</summary>
			public Guid EntryGuid;

			/// <summary>Entry name.</summary>
			public string EntryName;
		}

		/// <summary>Sources without products, ordinal-sorted by path.</summary>
		public List<MissingProduct> Missing = new List<MissingProduct>();

		/// <summary>Sources whose products are older than the source, ordinal-sorted.</summary>
		public List<StaleProduct> Stale = new List<StaleProduct>();

		/// <summary>Entries without a current source, ordinal-sorted by path.</summary>
		public List<OrphanedProduct> Orphaned = new List<OrphanedProduct>();

		/// <summary>The audited archive's display name (header).</summary>
		public string ArchiveName = string.Empty;

		/// <summary>The VFS identifier the audit compared against.</summary>
		public string VfsPath = string.Empty;

		/// <summary>How many current tracker sources bake into this VFS.</summary>
		public int SourcesInVfs;

		/// <summary>How many entries the archive manifest carries.</summary>
		public int EntriesInArchive;

		/// <summary>True when no drift of any kind was found.</summary>
		public bool IsClean
		{
			get { return Missing.Count == 0 && Stale.Count == 0 && Orphaned.Count == 0; }
		}

		/// <summary>Formats the report for display in the audit window.</summary>
		public string Format()
		{
			var builder = new StringBuilder(512);

			builder.Append("Manifest drift audit\n");
			builder.Append("Archive: ").Append(ArchiveName)
				.Append("   VFS: ").Append(VfsPath).Append('\n');
			builder.Append("Sources in VFS: ").Append(SourcesInVfs)
				.Append("; archive entries: ").Append(EntriesInArchive).Append('\n');
			builder.Append("Missing products: ").Append(Missing.Count)
				.Append("; stale products: ").Append(Stale.Count)
				.Append("; orphaned products: ").Append(Orphaned.Count).Append('\n');

			AppendSection(builder, "MISSING (tracked source has no product in the archive)", Missing,
				delegate (MissingProduct item)
				{
					return item.SourcePath + "  (expects " + item.ExpectedPathPrefix + "*)";
				});

			AppendSection(builder, "STALE (source modified after the bake)", Stale,
				delegate (StaleProduct item)
				{
					return item.SourcePath + "  (" + item.Reason + ")";
				});

			AppendSection(builder, "ORPHANED (archive product without a current source)", Orphaned,
				delegate (OrphanedProduct item)
				{
					return item.EntryPath + "  (" + item.EntryName + ", " + item.EntryGuid.ToString("N") + ")";
				});

			if (IsClean)
				builder.Append("\nNo drift detected.\n");

			return builder.ToString();
		}

		private static void AppendSection<T>(
			StringBuilder builder,
			string title,
			List<T> items,
			Func<T, string> format)
		{
			if (items.Count == 0)
				return;

			builder.Append('\n').Append(title).Append('\n');

			for (int i = 0; i < items.Count; i++)
				builder.Append("  ").Append(format(items[i])).Append('\n');
		}
	}
}
