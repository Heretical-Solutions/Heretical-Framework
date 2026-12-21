using System;
using System.Collections.Generic;
using System.IO;

using UnityEditor;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Tracking;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The Unity-editor glue between the AssetPipeline editor POCO core and
	/// the live project: owns the shared <see cref="EditorPipelineHost"/> (one
	/// tracker per project — guid minting is never raced between windows),
	/// gathers editor-side inputs (<c>AssetDatabase</c> scene dependencies) for
	/// the auditors, and runs the audits.
	/// </summary>
	public static class EditorAuditRunner
	{
		private static EditorPipelineHost host;

		/// <summary>
		/// The shared host for the current project (lazy; rebuilt after domain
		/// reload — tracker roots are re-discovered and re-registered on first
		/// use, which is idempotent).
		/// </summary>
		public static EditorPipelineHost Host
		{
			get
			{
				if (host == null)
				{
					host = EditorPipelineHost.ForCurrentProject();

					host.DiscoverAndRegisterRoots();
				}

				return host;
			}
		}

		/// <summary>
		/// Every tracked source file under <c>Assets/</c> (persistence-level
		/// definition: the file carries a sibling <c>.assetmeta</c>). Read-only
		/// — no tracker scan, no hashing, no minting.
		/// </summary>
		public static List<string> CollectTrackedFilesUnderAssets(EditorPipelineHost pipelineHost)
		{
			var result = new List<string>();

			List<string> roots = TrackerRootDiscovery.Discover(pipelineHost.AssetsRootPath);

			for (int i = 0; i < roots.Count; i++)
			{
				List<string> files = TrackedFileEnumerator.EnumerateSourceFiles(roots[i], null);

				for (int f = 0; f < files.Count; f++)
				{
					if (TrackedFileEnumerator.HasMetadata(files[f]))
						result.Add(files[f]);
				}
			}

			result.Sort(StringComparer.Ordinal);

			return result;
		}

		/// <summary>
		/// The project-relative dependency set of the enabled build scenes
		/// (<c>AssetDatabase.GetDependencies</c>, recursive). Assets in this set
		/// enter the player build even outside Resources/StreamingAssets.
		/// </summary>
		public static HashSet<string> CollectSceneIncludedPaths()
		{
			var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

			var enabledScenes = new List<string>();

			for (int i = 0; i < scenes.Length; i++)
			{
				if (scenes[i].enabled && !string.IsNullOrEmpty(scenes[i].path))
					enabledScenes.Add(scenes[i].path);
			}

			if (enabledScenes.Count == 0)
				return result;

			string[] dependencies = AssetDatabase.GetDependencies(enabledScenes.ToArray(), true);

			for (int i = 0; i < dependencies.Length; i++)
				result.Add(dependencies[i].Replace('\\', '/'));

			return result;
		}

		/// <summary>
		/// Runs the build-deduplication audit (Q7) against the live project.
		/// Report-only always; the report records the current enforcing setting.
		/// </summary>
		public static BuildDeduplicationReport RunDeduplicationAudit(
			EditorPipelineHost pipelineHost,
			AssetPipelineSettings settings)
		{
			return BuildDeduplicationAudit.Run(
				pipelineHost.ProjectRootPath,
				CollectTrackedFilesUnderAssets(pipelineHost),
				CollectSceneIncludedPaths(),
				settings.ExcludeTrackedSourcesFromBuilds);
		}

		/// <summary>
		/// Runs the untracked-content auditor over every tracker root under
		/// <c>Assets/</c>.
		/// </summary>
		public static UntrackedContentReport RunUntrackedContentAudit(EditorPipelineHost pipelineHost)
		{
			return UntrackedContentAuditor.Run(
				TrackerRootDiscovery.Discover(pipelineHost.AssetsRootPath));
		}

		/// <summary>
		/// Runs the manifest-drift auditor: the baked archive's manifest vs. the
		/// CURRENT tracker state. Performs a tracker scan first (that's the
		/// tracker's purpose — metadata is minted for auto-tracked newcomers),
		/// drains the change queue, then compares. The archive's recorded
		/// header name is used as the VFS identifier to compare against.
		/// </summary>
		public static ManifestDriftReport RunManifestDriftAudit(
			EditorPipelineHost pipelineHost,
			string archivePath)
		{
			using (FileArchive archive = new FileArchive(ArchiveLocator.FromFile(archivePath)))
			{
				pipelineHost.DiscoverAndRegisterRoots();

				pipelineHost.Tracker.Scan();

				pipelineHost.Tracker.Events.Clear(); // the audit is not an event consumer

				var sources = new List<ManifestDriftAuditor.SourceInfo>();

				IReadOnlyList<TrackerRoot> roots = pipelineHost.Tracker.TrackerRoots;

				for (int i = 0; i < roots.Count; i++)
				{
					List<string> files = TrackedFileEnumerator.EnumerateSourceFiles(
						roots[i].Path,
						roots[i].Rules);

					for (int f = 0; f < files.Count; f++)
					{
						AssetMetadata metadata = pipelineHost.Tracker.GetMetadata(files[f]);

						if (metadata == null)
							continue;

						sources.Add(new ManifestDriftAuditor.SourceInfo
						{
							FilePath = files[f],
							Guid = metadata.Guid,
							VfsPath = metadata.VfsPath,
							PathInsideVFS = metadata.PathInsideVFS,
							LastWriteUtcTicks = File.GetLastWriteTimeUtc(files[f]).Ticks,
						});
					}
				}

				return ManifestDriftAuditor.Run(
					sources,
					archive.Info.Name,
					archive.Manifest,
					archive.Info.Name,
					archive.Info.CreatedUtcTicks);
			}
		}
	}
}
