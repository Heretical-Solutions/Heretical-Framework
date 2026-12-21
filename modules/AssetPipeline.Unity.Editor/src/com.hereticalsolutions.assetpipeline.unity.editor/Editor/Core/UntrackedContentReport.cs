using System;
using System.Collections.Generic;
using System.Text;

using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Report of the untracked-content audit: source files under tracker roots
	/// that carry no <c>.assetmeta</c> sibling (spec `02_` §8 validation
	/// auditor). Such files are invisible to the pipeline — they bake into no
	/// archive.
	/// </summary>
	public sealed class UntrackedContentReport
	{
		/// <summary>One untracked file.</summary>
		public sealed class Entry
		{
			/// <summary>Normalized absolute path of the tracker root.</summary>
			public string RootPath;

			/// <summary>Normalized absolute path of the untracked file.</summary>
			public string FilePath;

			/// <summary>Path relative to the tracker root.</summary>
			public string RelativePath;

			/// <summary>
			/// What would track the file: with auto-track enabled the next scan
			/// mints metadata; with auto-track disabled the file needs a
			/// hand-authored <c>.assetmeta</c>.
			/// </summary>
			public string Note;
		}

		/// <summary>Untracked files, ordinal-sorted by absolute path.</summary>
		public List<Entry> Entries = new List<Entry>();

		/// <summary>Roots that could not be audited (corrupt config etc.).</summary>
		public List<string> Errors = new List<string>();

		/// <summary>How many tracker roots were audited.</summary>
		public int RootsAudited;

		/// <summary>How many candidate source files were examined.</summary>
		public int FilesConsidered;

		/// <summary>Formats the report for display in the audit window.</summary>
		public string Format()
		{
			var builder = new StringBuilder(Entries.Count * 96 + 256);

			builder.Append("Untracked content audit\n");
			builder.Append("Roots audited: ").Append(RootsAudited)
				.Append("; source files considered: ").Append(FilesConsidered)
				.Append("; untracked: ").Append(Entries.Count).Append('\n');

			for (int i = 0; i < Errors.Count; i++)
				builder.Append("ERROR: ").Append(Errors[i]).Append('\n');

			if (Entries.Count > 0)
			{
				builder.Append('\n');

				for (int i = 0; i < Entries.Count; i++)
				{
					Entry entry = Entries[i];

					builder.Append(entry.RootPath).Append("  ::  ")
						.Append(entry.RelativePath)
						.Append("  [").Append(entry.Note).Append("]\n");
				}
			}

			return builder.ToString();
		}
	}
}
