using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Moves tracked source files out of <c>Assets/</c> for the duration of
	/// a player build and restores them afterwards — the enforcing half of the
	/// build-deduplication audit (spec `05_` Q7). Only ever invoked when
	/// <see cref="AssetPipelineSettings.ExcludeTrackedSourcesFromBuilds"/> is
	/// enabled; the decision WHAT to move is
	/// <see cref="BuildDeduplicationAudit.ComputeExclusions"/>.
	///
	/// <para>Mechanics: each excluded file is moved (with its <c>.meta</c> and
	/// <c>.assetmeta</c> siblings, so guid and tracking identity survive) into
	/// <c>Library/AssetPipeline/BuildExclusions/&lt;index&gt;/</c>; the move
	/// list is persisted to <c>exclusions.json</c> so a crash mid-build can be
	/// recovered on the next editor load. <see cref="Restore"/> is idempotent
	/// and safe to call when nothing is stashed.</para>
	///
	/// <para>Pure POCO (no Unity APIs): the Unity build hook calls
	/// <c>AssetDatabase.Refresh</c> around it. The stash lives in
	/// <c>Library/</c>, which Unity never imports, so stashed files truly drop
	/// out of the build.</para>
	/// </summary>
	public static class BuildExclusionStash
	{
		/// <summary>Stash directory, relative to the project root.</summary>
		public const string StashDirectoryRelative = "Library/AssetPipeline/BuildExclusions";

		/// <summary>Move-list manifest file name inside the stash directory.</summary>
		public const string ManifestFileName = "exclusions.json";

		private const int ManifestVersion = 1;

		/// <summary>The move-list manifest path for a project.</summary>
		public static string GetManifestPath(string projectRootPath)
		{
			return Path.Combine(
				CombineRelative(projectRootPath, StashDirectoryRelative),
				ManifestFileName);
		}

		/// <summary>True when a previous <see cref="Apply"/> has not been restored.</summary>
		public static bool HasPendingExclusions(string projectRootPath)
		{
			return File.Exists(GetManifestPath(projectRootPath));
		}

		/// <summary>
		/// Moves the given project-relative files (plus <c>.meta</c> and
		/// <c>.assetmeta</c> siblings) into the stash and persists the move
		/// list. On any failure everything already moved is restored and the
		/// exception propagates — a half-stashed state is never left behind.
		/// </summary>
		public static void Apply(string projectRootPath, IReadOnlyList<string> projectRelativePaths)
		{
			if (string.IsNullOrEmpty(projectRootPath))
				throw new ArgumentException("Project root must not be null or empty.", nameof(projectRootPath));

			if (projectRelativePaths == null || projectRelativePaths.Count == 0)
				return;

			if (HasPendingExclusions(projectRootPath))
			{
				throw new InvalidOperationException(
					"Build exclusion stash is already populated (" + GetManifestPath(projectRootPath)
					+ ") — restore it first (a previous build may have crashed).");
			}

			string normalizedRoot = NormalizeRoot(projectRootPath);

			string stashRoot = CombineRelative(normalizedRoot, StashDirectoryRelative);

			var applied = new List<Dictionary<string, object>>();

			try
			{
				for (int i = 0; i < projectRelativePaths.Count; i++)
				{
					string relative = projectRelativePaths[i].Replace('\\', '/').TrimStart('/');

					string absolute = normalizedRoot + "/" + relative;

					// The source file itself is mandatory: the exclusion list
					// comes from a fresh audit, so a missing file means the
					// project changed under the build — fail loudly.
					if (!File.Exists(absolute))
					{
						throw new FileNotFoundException(
							"Tracked source to exclude does not exist: '" + absolute + "'.",
							absolute);
					}

					string stashDir = Path.Combine(stashRoot, i.ToString());

					Directory.CreateDirectory(stashDir);

					var movedFiles = new List<object>();

					MoveIfExists(absolute, stashDir, movedFiles);
					MoveIfExists(absolute + ".meta", stashDir, movedFiles);
					MoveIfExists(absolute + ".assetmeta", stashDir, movedFiles);

					applied.Add(new Dictionary<string, object>
					{
						{ "path", relative },
						{ "files", movedFiles },
					});
				}

				WriteManifest(stashRoot, applied);
			}
			catch
			{
				// Never leave a half-stashed state: put back what moved (the
				// manifest does not exist yet at this point — restore from the
				// in-memory move list), drop the stash, then let the caller
				// fail the build.
				RestoreApplied(normalizedRoot, stashRoot, applied);

				try
				{
					if (Directory.Exists(stashRoot))
						Directory.Delete(stashRoot, true);
				}
				catch (IOException)
				{
				}

				throw;
			}
		}

		/// <summary>
		/// Restores every stashed file to its recorded project-relative path
		/// and removes the manifest. Idempotent: no manifest → no-op. Returns
		/// the number of source files restored.
		/// </summary>
		public static int Restore(string projectRootPath)
		{
			string normalizedRoot = NormalizeRoot(projectRootPath);

			string stashRoot = CombineRelative(normalizedRoot, StashDirectoryRelative);

			string manifestPath = Path.Combine(stashRoot, ManifestFileName);

			if (!File.Exists(manifestPath))
				return 0;

			string json = File.ReadAllText(manifestPath, Encoding.UTF8);

			Dictionary<string, object> manifest = EditorJson.ParseObject(json);

			List<object> entries;

			object entriesValue;

			if (!manifest.TryGetValue("entries", out entriesValue)
				|| (entries = entriesValue as List<object>) == null)
			{
				throw new FormatException(
					"Build exclusion manifest is malformed: " + manifestPath);
			}

			int restored = 0;

			// Reverse order: unwinding is the mirror image of applying.
			for (int i = entries.Count - 1; i >= 0; i--)
			{
				Dictionary<string, object> entry = entries[i] as Dictionary<string, object>;

				if (entry == null)
					continue;

				string relative = entry.TryGetValue("path", out object pathValue)
					? pathValue as string
					: null;

				List<object> files = entry.TryGetValue("files", out object filesValue)
					? filesValue as List<object>
					: null;

				if (string.IsNullOrEmpty(relative) || files == null)
					continue;

				string targetDirectory = Path.GetDirectoryName(normalizedRoot + "/" + relative);

				Directory.CreateDirectory(targetDirectory);

				for (int f = 0; f < files.Count; f++)
				{
					string fileName = files[f] as string;

					if (string.IsNullOrEmpty(fileName))
						continue;

					string stashed = Path.Combine(stashRoot, i.ToString(), fileName);

					if (!File.Exists(stashed))
						continue;

					string target = Path.Combine(targetDirectory, fileName);

					if (File.Exists(target))
						File.Delete(target);

					File.Move(stashed, target);

					restored++;
				}
			}

			File.Delete(manifestPath);

			if (Directory.Exists(stashRoot))
				Directory.Delete(stashRoot, true);

			return restored;
		}

		private static void MoveIfExists(string absolute, string stashDir, List<object> movedFiles)
		{
			if (!File.Exists(absolute))
				return;

			string fileName = Path.GetFileName(absolute);

			string stashed = Path.Combine(stashDir, fileName);

			if (File.Exists(stashed))
				File.Delete(stashed);

			File.Move(absolute, stashed);

			movedFiles.Add(fileName);
		}

		private static void RestoreApplied(
			string normalizedRoot,
			string stashRoot,
			List<Dictionary<string, object>> applied)
		{
			for (int i = applied.Count - 1; i >= 0; i--)
			{
				Dictionary<string, object> entry = applied[i];

				string relative = entry.TryGetValue("path", out object pathValue)
					? pathValue as string
					: null;

				List<object> files = entry.TryGetValue("files", out object filesValue)
					? filesValue as List<object>
					: null;

				if (string.IsNullOrEmpty(relative) || files == null)
					continue;

				string targetDirectory = Path.GetDirectoryName(normalizedRoot + "/" + relative);

				try
				{
					Directory.CreateDirectory(targetDirectory);

					for (int f = 0; f < files.Count; f++)
					{
						string fileName = files[f] as string;

						if (string.IsNullOrEmpty(fileName))
							continue;

						string stashed = Path.Combine(stashRoot, i.ToString(), fileName);

						if (!File.Exists(stashed))
							continue;

						string target = Path.Combine(targetDirectory, fileName);

						if (File.Exists(target))
							File.Delete(target);

						File.Move(stashed, target);
					}
				}
				catch (IOException)
				{
					// Best effort on the failure path — the original exception
					// is the one that propagates.
				}
			}
		}

		private static void WriteManifest(string stashRoot, List<Dictionary<string, object>> applied)
		{
			Directory.CreateDirectory(stashRoot);

			var manifest = new Dictionary<string, object>
			{
				{ "version", (long)ManifestVersion },
				{ "entries", applied },
			};

			var builder = new StringBuilder(256);

			EditorJson.AppendValue(builder, manifest);

			string manifestPath = Path.Combine(stashRoot, ManifestFileName);

			string temporary = manifestPath + ".tmp";

			File.WriteAllText(temporary, builder.ToString(), new UTF8Encoding(false));

			if (File.Exists(manifestPath))
				File.Delete(manifestPath);

			File.Move(temporary, manifestPath);
		}

		private static string NormalizeRoot(string projectRootPath)
		{
			return Path.GetFullPath(projectRootPath).Replace('\\', '/').TrimEnd('/');
		}

		private static string CombineRelative(string normalizedRoot, string relative)
		{
			return Path.Combine(normalizedRoot, relative.Replace('/', Path.DirectorySeparatorChar));
		}
	}
}
