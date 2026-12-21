using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The untracked-content auditor (spec `02_` §8 validation auditors): lists
	/// source files under tracker roots that carry no <c>.assetmeta</c> sibling.
	/// Read-only: it never scans the tracker and never mints metadata — it only
	/// enumerates the same candidate set the tracker would scan
	/// (<see cref="TrackedFileEnumerator"/>) and checks for the metadata file.
	/// </summary>
	public static class UntrackedContentAuditor
	{
		/// <summary>
		/// Runs the audit over the given tracker roots (folders containing a
		/// <c>.tracker-root</c> marker; see <see cref="TrackerRootDiscovery"/>).
		/// </summary>
		public static UntrackedContentReport Run(IReadOnlyList<string> trackerRootPaths)
		{
			var report = new UntrackedContentReport();

			if (trackerRootPaths == null)
				return report;

			var configStore = new TrackerRootConfigStore();

			for (int i = 0; i < trackerRootPaths.Count; i++)
			{
				string rootPath = AssetTracker.NormalizePath(trackerRootPaths[i]);

				TrackerRootConfig config;

				try
				{
					if (!configStore.TryLoad(rootPath, out config) || config == null)
					{
						report.Errors.Add(rootPath + ": no readable .tracker-root config.");

						continue;
					}
				}
				catch (TrackingMetadataFormatException exception)
				{
					report.Errors.Add(rootPath + ": corrupt .tracker-root config (" + exception.Message + ").");

					continue;
				}

				report.RootsAudited++;

				TrackingRules rules = BuildRules(config);

				List<string> candidates = TrackedFileEnumerator.EnumerateSourceFiles(rootPath, rules);

				report.FilesConsidered += candidates.Count;

				for (int f = 0; f < candidates.Count; f++)
				{
					string file = candidates[f];

					if (TrackedFileEnumerator.HasMetadata(file))
						continue;

					report.Entries.Add(new UntrackedContentReport.Entry
					{
						RootPath = rootPath,
						FilePath = file,
						RelativePath = GetRootRelativePath(rootPath, file),
						Note = config.AutoTrack
							? "auto-track on — next scan mints .assetmeta"
							: "auto-track OFF — needs a hand-authored .assetmeta",
					});
				}
			}

			report.Entries.Sort(CompareEntries);

			return report;
		}

		// Mirrors AssetTracker.BuildRules (private there).
		private static TrackingRules BuildRules(TrackerRootConfig config)
		{
			var rules = new TrackingRules();

			for (int i = 0; i < config.IgnorePatterns.Length; i++)
				rules.Exclude(config.IgnorePatterns[i]);

			for (int i = 0; i < config.IncludePatterns.Length; i++)
				rules.Include(config.IncludePatterns[i]);

			return rules;
		}

		private static string GetRootRelativePath(string rootPath, string filePath)
		{
			if (filePath.Length > rootPath.Length
				&& filePath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase)
				&& filePath[rootPath.Length] == '/')
			{
				return filePath.Substring(rootPath.Length + 1);
			}

			return filePath;
		}

		private static int CompareEntries(
			UntrackedContentReport.Entry a,
			UntrackedContentReport.Entry b)
		{
			return string.CompareOrdinal(a.FilePath, b.FilePath);
		}
	}
}
