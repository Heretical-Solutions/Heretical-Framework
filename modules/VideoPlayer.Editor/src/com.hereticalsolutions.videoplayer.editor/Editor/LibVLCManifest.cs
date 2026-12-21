using System;
using System.Collections.Generic;

namespace HereticalSolutions.VideoPlayer.Editor
{
	/// <summary>
	/// Serializable model of <c>libvlc-manifest.json</c> (schemaVersion 1).
	/// Mirrors the FFmpeg manifest precedent; parsed with Newtonsoft.Json so
	/// dictionaries work. Field names match the JSON keys.
	/// </summary>
	[Serializable]
	public class LibVLCManifest
	{
		public int schemaVersion;

		public string note;

		public string destDir;

		public Dictionary<string, LibVLCPackageEntry> packages =
			new Dictionary<string, LibVLCPackageEntry>();

		public Dictionary<string, List<string>> expectedFiles =
			new Dictionary<string, List<string>>();

		public bool TryGetPackage(string rid, out LibVLCPackageEntry entry)
		{
			return packages.TryGetValue(rid, out entry) && entry != null;
		}

		public bool TryGetExpectedFiles(string rid, out List<string> files)
		{
			return expectedFiles.TryGetValue(rid, out files) && files != null;
		}
	}

	[Serializable]
	public class LibVLCPackageEntry
	{
		public string nugetId;     // null when no NuGet package exists (Linux)

		public string version;

		public string ridPath;     // path inside the nupkg, e.g. runtimes/win-x64/native

		public string note;

		public bool IsInstallable
		{
			get
			{
				return !string.IsNullOrEmpty(nugetId)
					&& !string.IsNullOrEmpty(version)
					&& !string.IsNullOrEmpty(ridPath);
			}
		}

		/// <summary>The flat NuGet download URL for this package.</summary>
		public string PackageUrl =>
			IsInstallable
				? $"https://api.nuget.org/v3-flatcontainer/{nugetId.ToLowerInvariant()}/{version}/{nugetId.ToLowerInvariant()}.{version}.nupkg"
				: null;
	}
}
