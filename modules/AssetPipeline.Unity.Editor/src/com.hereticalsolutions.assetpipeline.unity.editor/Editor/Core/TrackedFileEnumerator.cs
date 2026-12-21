using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Enumerates the source files under a tracker root the same way
	/// <see cref="AssetTracker"/> scans them (its own walk is private): the
	/// root's include/exclude <see cref="TrackingRules"/> decide candidacy,
	/// <c>.assetmeta</c> siblings are never sources themselves, and the walk
	/// never descends into nested tracker roots. Shared by the tracker browser
	/// and the auditors so every tool sees the same candidate set.
	///
	/// <para>One deliberate divergence from the tracker's walk: the root's own
	/// <c>.tracker-root</c> marker file is never a candidate. The marker is
	/// pipeline infrastructure, not content — flagging it as untracked or
	/// baking it would be pure noise.</para>
	/// </summary>
	public static class TrackedFileEnumerator
	{
		/// <summary>
		/// All source-file candidates under <paramref name="rootPath"/>
		/// (ordinal-sorted, normalized absolute paths). When
		/// <paramref name="rules"/> is null every file is a candidate.
		/// </summary>
		public static List<string> EnumerateSourceFiles(string rootPath, TrackingRules rules)
		{
			var result = new List<string>();

			string normalizedRoot = AssetTracker.NormalizePath(rootPath);

			if (!Directory.Exists(normalizedRoot))
				return result;

			CollectFilesRecursive(normalizedRoot, normalizedRoot, rules, result);

			result.Sort(StringComparer.Ordinal);

			return result;
		}

		/// <summary>
		/// True when <paramref name="filePath"/> carries a sibling
		/// <c>.assetmeta</c> — the persistence-level definition of "tracked".
		/// Corrupt metadata still counts as tracked (the tracker will surface
		/// the corruption on its next scan).
		/// </summary>
		public static bool HasMetadata(string filePath)
		{
			return File.Exists(filePath + AssetMetadataStore.MetaExtension);
		}

		private static void CollectFilesRecursive(
			string rootPath,
			string currentDir,
			TrackingRules rules,
			List<string> result)
		{
			foreach (string file in Directory.EnumerateFiles(currentDir))
			{
				if (file.EndsWith(AssetMetadataStore.MetaExtension, StringComparison.Ordinal))
					continue;

				// The root's own marker is pipeline infrastructure, not content.
				if (string.Equals(
					AssetTracker.NormalizePath(file),
					rootPath + "/" + AssetTracker.MarkerFileName,
					StringComparison.Ordinal))
				{
					continue;
				}

				string relative = GetRootRelativePath(rootPath, file);

				if (rules != null && !rules.ShouldTrack(relative))
					continue;

				result.Add(AssetTracker.NormalizePath(file));
			}

			foreach (string directory in Directory.EnumerateDirectories(currentDir))
			{
				// Never descend into nested tracker roots.
				if (File.Exists(Path.Combine(directory, AssetTracker.MarkerFileName)))
					continue;

				string relative = GetRootRelativePath(rootPath, directory);

				if (rules != null && !rules.ShouldTrack(relative))
					continue;

				CollectFilesRecursive(rootPath, directory, rules, result);
			}
		}

		private static string GetRootRelativePath(string rootPath, string fullPath)
		{
			string normalized = AssetTracker.NormalizePath(fullPath);

			if (normalized.Length > rootPath.Length
				&& normalized.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase)
				&& normalized[rootPath.Length] == '/')
			{
				return normalized.Substring(rootPath.Length + 1);
			}

			return normalized;
		}
	}
}
