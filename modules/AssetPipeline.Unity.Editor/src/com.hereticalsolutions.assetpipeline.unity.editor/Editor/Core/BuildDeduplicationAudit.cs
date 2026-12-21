using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The build-deduplication audit core (spec `05_` Q7). Report-only mode is
	/// always available: <see cref="Run"/> lists the tracked sources that
	/// would duplicate into a player build. Enforcing is a separate, explicit
	/// decision: <see cref="ComputeExclusions"/> returns the strip list ONLY
	/// when <see cref="AssetPipelineSettings.ExcludeTrackedSourcesFromBuilds"/>
	/// is enabled — nothing is ever excluded unless the user opted in.
	///
	/// <para>"Tracked" is the persistence-level definition: the file carries a
	/// sibling <c>.assetmeta</c>. This keeps the report-mode menu item and the
	/// enforcing build hook consistent and read-only (no tracker scan, no
	/// metadata mutation, no hashing).</para>
	///
	/// <para>"Would enter a player build" combines the path-decidable rules
	/// (<see cref="UnityBuildInclusion"/>: Resources / StreamingAssets, minus
	/// Editor folders) with the scene-dependency set supplied by the editor
	/// glue (<c>AssetDatabase.GetDependencies</c> over the enabled build
	/// scenes).</para>
	/// </summary>
	public static class BuildDeduplicationAudit
	{
		/// <summary>
		/// Runs the report.
		/// </summary>
		/// <param name="projectRootPath">Project root (the folder containing <c>Assets</c>).</param>
		/// <param name="trackedFilePaths">
		/// Absolute paths of tracked source files (files carrying a sibling
		/// <c>.assetmeta</c>). Non-existing files (stale metadata) are ignored.
		/// </param>
		/// <param name="sceneIncludedRelativePaths">
		/// Project-relative paths Unity includes via the enabled build scenes'
		/// dependency graph. May be null.
		/// </param>
		/// <param name="exclusionEnabled">
		/// Snapshot of the opt-in setting, recorded in the report.
		/// </param>
		public static BuildDeduplicationReport Run(
			string projectRootPath,
			IReadOnlyList<string> trackedFilePaths,
			IReadOnlyCollection<string> sceneIncludedRelativePaths,
			bool exclusionEnabled)
		{
			var report = new BuildDeduplicationReport
			{
				ExclusionEnabled = exclusionEnabled,
			};

			if (string.IsNullOrEmpty(projectRootPath) || trackedFilePaths == null)
				return report;

			string normalizedProjectRoot = AssetTracker.NormalizePath(projectRootPath);

			var sceneIncluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			if (sceneIncludedRelativePaths != null)
			{
				foreach (string path in sceneIncludedRelativePaths)
				{
					if (!string.IsNullOrEmpty(path))
						sceneIncluded.Add(NormalizeRelative(path));
				}
			}

			var metadataStore = new AssetMetadataStore();

			for (int i = 0; i < trackedFilePaths.Count; i++)
			{
				string absolutePath = AssetTracker.NormalizePath(trackedFilePaths[i]);

				if (!File.Exists(absolutePath))
					continue; // stale .assetmeta for a deleted file

				string relative = ToProjectRelative(normalizedProjectRoot, absolutePath);

				if (relative == null || !UnityBuildInclusion.IsUnderAssetsFolder(relative))
					continue; // tracked content outside Assets/ is never packed by Unity

				report.TrackedFilesConsidered++;

				if (UnityBuildInclusion.IsEditorOnly(relative))
					continue;

				string inclusionReason = GetInclusionReason(relative, sceneIncluded);

				if (inclusionReason == null)
					continue;

				Guid guid = Guid.Empty;

				string vfsPath = AssetMetadata.DefaultVfsPath;

				string pathInsideVFS = string.Empty;

				// Corrupt metadata must not sink the audit — the file is still
				// tracked (the tracker surfaces the corruption on its next scan).
				AssetMetadata metadata;

				try
				{
					if (metadataStore.TryLoad(absolutePath, out metadata) && metadata != null)
					{
						guid = metadata.Guid;
						vfsPath = metadata.VfsPath;
						pathInsideVFS = metadata.PathInsideVFS;
					}
				}
				catch (TrackingMetadataFormatException)
				{
					// keep defaults
				}

				var entry = new BuildDeduplicationReport.Entry
				{
					ProjectRelativePath = relative,
					Guid = guid,
					VfsPath = vfsPath,
					PathInsideVFS = pathInsideVFS,
					InclusionReason = inclusionReason,
				};

				try
				{
					entry.SizeBytes = new FileInfo(absolutePath).Length;
				}
				catch (IOException)
				{
					entry.SizeBytes = 0;
				}

				report.TotalDuplicateBytes += entry.SizeBytes;

				report.Entries.Add(entry);
			}

			report.Entries.Sort(CompareEntries);

			return report;
		}

		/// <summary>
		/// The Q7 decision table: the project-relative paths the build hook may
		/// strip. When <paramref name="settings"/> is null or
		/// <see cref="AssetPipelineSettings.ExcludeTrackedSourcesFromBuilds"/>
		/// is false, the result is EMPTY — report-only mode never excludes
		/// anything.
		/// </summary>
		public static IReadOnlyList<string> ComputeExclusions(
			AssetPipelineSettings settings,
			BuildDeduplicationReport report)
		{
			if (settings == null
				|| !settings.ExcludeTrackedSourcesFromBuilds
				|| report == null)
			{
				return new string[0];
			}

			var result = new string[report.Entries.Count];

			for (int i = 0; i < report.Entries.Count; i++)
				result[i] = report.Entries[i].ProjectRelativePath;

			return result;
		}

		private static string GetInclusionReason(
			string projectRelativePath,
			HashSet<string> sceneIncluded)
		{
			if (UnityBuildInclusion.IsInStreamingAssets(projectRelativePath))
				return "StreamingAssets";

			if (UnityBuildInclusion.IsInResourcesFolder(projectRelativePath))
				return "Resources folder";

			if (sceneIncluded.Contains(projectRelativePath))
				return "referenced by build scenes";

			return null;
		}

		private static string ToProjectRelative(string normalizedProjectRoot, string absolutePath)
		{
			if (absolutePath.Length > normalizedProjectRoot.Length
				&& absolutePath.StartsWith(normalizedProjectRoot, StringComparison.OrdinalIgnoreCase)
				&& absolutePath[normalizedProjectRoot.Length] == '/')
			{
				return absolutePath.Substring(normalizedProjectRoot.Length + 1);
			}

			return null;
		}

		private static string NormalizeRelative(string path)
		{
			return path.Replace('\\', '/').TrimStart('/');
		}

		private static int CompareEntries(
			BuildDeduplicationReport.Entry a,
			BuildDeduplicationReport.Entry b)
		{
			return string.CompareOrdinal(a.ProjectRelativePath, b.ProjectRelativePath);
		}
	}
}
