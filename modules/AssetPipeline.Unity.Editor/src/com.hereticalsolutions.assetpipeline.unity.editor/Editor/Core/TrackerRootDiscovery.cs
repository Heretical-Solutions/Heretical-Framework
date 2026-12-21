using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Discovers tracker roots on disk: any folder containing a
	/// <c>.tracker-root</c> marker file is a scan root (see
	/// <see cref="AssetTracker.TryRegisterTrackerRoot"/>). Used by the editor
	/// windows so the user never registers roots by hand.
	/// </summary>
	public static class TrackerRootDiscovery
	{
		/// <summary>
		/// Finds every tracker root under <paramref name="folderPath"/>
		/// (recursive, ordinal-sorted, normalized paths). A discovered root's
		/// subtree is owned by that root — the walk never descends into nested
		/// tracker roots, mirroring <see cref="AssetTracker"/>'s own walk.
		/// </summary>
		public static List<string> Discover(string folderPath)
		{
			var result = new List<string>();

			if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath))
				return result;

			string normalizedRoot = AssetTracker.NormalizePath(folderPath);

			DiscoverRecursive(normalizedRoot, result);

			result.Sort(StringComparer.Ordinal);

			return result;
		}

		private static void DiscoverRecursive(string currentDir, List<string> result)
		{
			if (File.Exists(Path.Combine(currentDir, AssetTracker.MarkerFileName)))
			{
				result.Add(currentDir);

				return; // a root's subtree belongs to it; never look deeper
			}

			IEnumerable<string> subDirectories;

			try
			{
				subDirectories = Directory.EnumerateDirectories(currentDir);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return;
			}

			foreach (string subDirectory in subDirectories)
				DiscoverRecursive(AssetTracker.NormalizePath(subDirectory), result);
		}
	}
}
