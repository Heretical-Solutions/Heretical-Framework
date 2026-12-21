using System;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Immutable configuration stored inside a <c>.tracker-root</c> marker file
	/// as JSON. A folder containing that marker is a scan root: the tracker
	/// watches the subtree beneath it (never descending into nested
	/// <c>.tracker-root</c> folders).
	/// </summary>
	public sealed class TrackerRootConfig
	{
		/// <summary>Creates the config. The pattern arrays are copied.</summary>
		public TrackerRootConfig(
			string name,
			string vfsPath,
			string[] ignorePatterns,
			string[] includePatterns,
			bool autoTrack)
		{
			Name = name ?? string.Empty;
			VfsPath = vfsPath ?? AssetMetadata.DefaultVfsPath;
			IgnorePatterns = ignorePatterns != null
				? (string[])ignorePatterns.Clone()
				: new string[0];
			IncludePatterns = includePatterns != null
				? (string[])includePatterns.Clone()
				: new string[0];
			AutoTrack = autoTrack;
		}

		/// <summary>Display name of the tracker root.</summary>
		public string Name { get; }

		/// <summary>
		/// Archive identifier all files under this root bake to by default
		/// (author-pinned metadata can diverge per file).
		/// </summary>
		public string VfsPath { get; }

		/// <summary>Gitignore-style exclude glob patterns.</summary>
		public string[] IgnorePatterns { get; }

		/// <summary>Gitignore-style force-include glob patterns (win over ignores).</summary>
		public string[] IncludePatterns { get; }

		/// <summary>
		/// When true, new files under the root are assigned metadata on the next
		/// scan; when false they are left untracked.
		/// </summary>
		public bool AutoTrack { get; }
	}
}
