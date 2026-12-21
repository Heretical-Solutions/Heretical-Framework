using System;
using System.Collections.Generic;

using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

using UnityEngine;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The enforcing half of the build-deduplication audit (spec `05_` Q7).
	/// STRICTLY opt-in: when
	/// <see cref="AssetPipelineSettings.ExcludeTrackedSourcesFromBuilds"/> is
	/// false (the default), <see cref="OnPreprocessBuild"/> does nothing —
	/// nothing is ever excluded unless the user turned the setting on.
	///
	/// <para>When enabled: the audit runs against the live project, the
	/// duplicating tracked sources (file + <c>.meta</c> + <c>.assetmeta</c>)
	/// are moved into the stash (<see cref="BuildExclusionStash"/>) before the
	/// build collects assets, and restored in <see cref="OnPostprocessBuild"/>.
	/// A failure mid-exclusion restores everything and fails the build — a
	/// half-stashed project never enters a build. A crash mid-build is
	/// recovered on the next editor load via the persisted move list
	/// (<see cref="RecoverAfterCrash"/>).</para>
	/// </summary>
	public sealed class BuildDeduplicationBuildHook : IPreprocessBuildWithReport, IPostprocessBuildWithReport
	{
		/// <summary>Runs early so exclusions land before asset collection.</summary>
		public int callbackOrder
		{
			get { return -10000; }
		}

		/// <inheritdoc/>
		public void OnPreprocessBuild(BuildReport report)
		{
			string projectRoot = System.IO.Directory.GetCurrentDirectory();

			// Safety: a previous build may have crashed mid-exclusion.
			if (BuildExclusionStash.HasPendingExclusions(projectRoot))
			{
				Debug.LogWarning(
					"[AssetPipeline] Found a stale build-exclusion stash — restoring before this build.");

				BuildExclusionStash.Restore(projectRoot);
			}

			string settingsError;

			AssetPipelineSettings settings =
				AssetPipelineSettings.LoadForCurrentProject(out settingsError);

			if (settingsError != null)
			{
				Debug.LogWarning(
					"[AssetPipeline] Settings: " + settingsError + " — build deduplication is report-only.");
			}

			// Q7: nothing is ever excluded unless explicitly opted in.
			if (!settings.ExcludeTrackedSourcesFromBuilds)
				return;

			BuildDeduplicationReport auditReport =
				EditorAuditRunner.RunDeduplicationAudit(EditorAuditRunner.Host, settings);

			IReadOnlyList<string> exclusions =
				BuildDeduplicationAudit.ComputeExclusions(settings, auditReport);

			if (exclusions.Count == 0)
				return;

			try
			{
				BuildExclusionStash.Apply(projectRoot, exclusions);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);

				throw new BuildFailedException(
					"[AssetPipeline] Build deduplication failed to exclude tracked sources ("
						+ exception.Message + "). The project was restored; the build is aborted.");
			}

			AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

			Debug.Log(
				"[AssetPipeline] Build deduplication: excluded " + exclusions.Count
					+ " tracked source file(s) from this build ("
					+ auditReport.TotalDuplicateBytes + " bytes of duplicates; restored after the build).");
		}

		/// <inheritdoc/>
		public void OnPostprocessBuild(BuildReport report)
		{
			RestoreAndRefresh();
		}

		/// <summary>
		/// Crash recovery: a persisted move list means a build died between
		/// preprocess and postprocess — put the files back on the next editor
		/// load. No manifest → no-op.
		/// </summary>
		[InitializeOnLoadMethod]
		private static void RecoverAfterCrash()
		{
			string projectRoot = System.IO.Directory.GetCurrentDirectory();

			if (!BuildExclusionStash.HasPendingExclusions(projectRoot))
				return;

			Debug.LogWarning(
				"[AssetPipeline] Recovering tracked sources excluded by a build that did not finish.");

			RestoreAndRefresh();
		}

		private static void RestoreAndRefresh()
		{
			string projectRoot = System.IO.Directory.GetCurrentDirectory();

			if (!BuildExclusionStash.HasPendingExclusions(projectRoot))
				return;

			try
			{
				int restored = BuildExclusionStash.Restore(projectRoot);

				Debug.Log("[AssetPipeline] Build deduplication: restored " + restored + " file(s).");
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}

			AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
		}
	}
}
