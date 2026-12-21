using System;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Unity's player-build inclusion rules for project assets, as pure path
	/// logic (POCO, independently testable). Inputs are project-relative paths
	/// with forward slashes (<c>"Assets/Content/hero.png"</c>).
	///
	/// <para>Rules implemented (Unity special-folder semantics):</para>
	/// <list type="bullet">
	/// <item>Assets under any folder named <c>Editor</c> are editor-only and
	/// never enter a player build.</item>
	/// <item>Assets under any folder named <c>Resources</c> are always packed
	/// into a player build.</item>
	/// <item>Assets under <c>Assets/StreamingAssets</c> are always copied into
	/// a player build.</item>
	/// <item>Every other asset enters a build only when referenced from the
	/// build's scene set — that part cannot be decided from a path and is
	/// supplied to the audit by the editor glue via
	/// <c>AssetDatabase.GetDependencies</c>.</item>
	/// </list>
	///
	/// <para>Folder-name matching is ordinal-ignore-case, matching Unity's
	/// lenient special-folder handling across case-insensitive filesystems.
	/// These are audit heuristics: the report tells the user WHY each entry
	/// was judged included, so a mismatch is diagnosable rather than silent.</para>
	/// </summary>
	public static class UnityBuildInclusion
	{
		/// <summary>True when the path points inside the project's <c>Assets</c> folder.</summary>
		public static bool IsUnderAssetsFolder(string projectRelativePath)
		{
			return !string.IsNullOrEmpty(projectRelativePath)
				&& (projectRelativePath.Equals("Assets", StringComparison.OrdinalIgnoreCase)
					|| projectRelativePath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>
		/// True when any path segment below <c>Assets</c> is a folder named
		/// <c>Editor</c> — Unity excludes such assets from player builds.
		/// </summary>
		public static bool IsEditorOnly(string projectRelativePath)
		{
			return HasFolderSegment(projectRelativePath, "Editor");
		}

		/// <summary>
		/// True when any path segment below <c>Assets</c> is a folder named
		/// <c>Resources</c> — Unity always packs such assets into player builds.
		/// </summary>
		public static bool IsInResourcesFolder(string projectRelativePath)
		{
			return HasFolderSegment(projectRelativePath, "Resources");
		}

		/// <summary>
		/// True when the path is under <c>Assets/StreamingAssets</c> — Unity
		/// copies such assets into player builds verbatim.
		/// </summary>
		public static bool IsInStreamingAssets(string projectRelativePath)
		{
			if (!IsUnderAssetsFolder(projectRelativePath))
				return false;

			// Expect "Assets/StreamingAssets/...".
			int firstSlash = projectRelativePath.IndexOf('/');

			if (firstSlash < 0)
				return false;

			string remainder = projectRelativePath.Substring(firstSlash + 1);

			return remainder.Equals("StreamingAssets", StringComparison.OrdinalIgnoreCase)
				|| remainder.StartsWith("StreamingAssets/", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// True when Unity includes the asset in a player build by location
		/// alone (Resources / StreamingAssets, and not editor-only).
		/// </summary>
		public static bool IsAutoIncluded(string projectRelativePath)
		{
			if (!IsUnderAssetsFolder(projectRelativePath) || IsEditorOnly(projectRelativePath))
				return false;

			return IsInResourcesFolder(projectRelativePath)
				|| IsInStreamingAssets(projectRelativePath);
		}

		private static bool HasFolderSegment(string projectRelativePath, string folderName)
		{
			if (!IsUnderAssetsFolder(projectRelativePath))
				return false;

			string[] segments = projectRelativePath.Split('/');

			// The last segment is the file name; only folder segments count.
			for (int i = 1; i < segments.Length - 1; i++)
			{
				if (string.Equals(segments[i], folderName, StringComparison.OrdinalIgnoreCase))
					return true;
			}

			return false;
		}
	}
}
