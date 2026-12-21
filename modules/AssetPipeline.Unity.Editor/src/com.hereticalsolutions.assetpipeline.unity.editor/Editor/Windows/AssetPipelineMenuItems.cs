using System;
using System.Text;

using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Menu items for the AssetPipeline editor tooling
	/// (<c>Heretical/Asset Pipeline/…</c>): the three browsers, the
	/// validation auditors (untracked content, manifest drift, build
	/// deduplication) and the project settings page.
	/// </summary>
	public static class AssetPipelineMenuItems
	{
		/// <summary>Opens the bake window.</summary>
		[MenuItem("Heretical/Asset Pipeline/Bake Window")]
		public static void OpenBakeWindow()
		{
			AssetPipelineBakeWindow.Open();
		}

		/// <summary>Opens the tracker browser.</summary>
		[MenuItem("Heretical/Asset Pipeline/Tracker Browser")]
		public static void OpenTrackerBrowser()
		{
			AssetTrackerWindow.Open();
		}

		/// <summary>Opens the archive browser.</summary>
		[MenuItem("Heretical/Asset Pipeline/Archive Browser")]
		public static void OpenArchiveBrowser()
		{
			ArchiveBrowserWindow.Open();
		}

		/// <summary>
		/// Runs the untracked-content auditor (files under tracker roots
		/// without <c>.assetmeta</c>) and shows the report.
		/// </summary>
		[MenuItem("Heretical/Asset Pipeline/Auditors/Untracked Content Audit")]
		public static void RunUntrackedContentAudit()
		{
			try
			{
				UntrackedContentReport report =
					EditorAuditRunner.RunUntrackedContentAudit(EditorAuditRunner.Host);

				AssetPipelineAuditWindow.Show("Untracked content audit", report.Format());
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);

				EditorUtility.DisplayDialog("Untracked content audit", FormatException(exception), "OK");
			}
		}

		/// <summary>
		/// Runs the manifest-drift auditor: pick a baked archive, compare its
		/// manifest against the current tracker state (missing/stale/orphaned
		/// products), show the report.
		/// </summary>
		[MenuItem("Heretical/Asset Pipeline/Auditors/Manifest Drift Audit…")]
		public static void RunManifestDriftAudit()
		{
			string archivePath = EditorUtility.OpenFilePanel(
				"Open the baked archive to audit",
				string.Empty,
				"ap3");

			if (string.IsNullOrEmpty(archivePath))
				return;

			try
			{
				ManifestDriftReport report =
					EditorAuditRunner.RunManifestDriftAudit(EditorAuditRunner.Host, archivePath);

				AssetPipelineAuditWindow.Show(
					"Manifest drift audit — " + report.ArchiveName,
					report.Format());
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);

				EditorUtility.DisplayDialog("Manifest drift audit", FormatException(exception), "OK");
			}
		}

		/// <summary>
		/// Runs the build-deduplication audit (Q7) in report-only mode: lists
		/// tracked sources that would duplicate into a player build
		/// alongside their archive product. Always available; nothing is ever
		/// excluded by this menu item.
		/// </summary>
		[MenuItem("Heretical/Asset Pipeline/Auditors/Build Deduplication Audit")]
		public static void RunBuildDeduplicationAudit()
		{
			try
			{
				string error;

				AssetPipelineSettings settings =
					AssetPipelineSettings.LoadForCurrentProject(out error);

				BuildDeduplicationReport report = EditorAuditRunner.RunDeduplicationAudit(
					EditorAuditRunner.Host,
					settings);

				var text = new StringBuilder(report.Format());

				if (error != null)
					text.Insert(0, "Settings note: " + error + "\n\n");

				AssetPipelineAuditWindow.Show("Build deduplication audit (report only)", text.ToString());
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);

				EditorUtility.DisplayDialog("Build deduplication audit", FormatException(exception), "OK");
			}
		}

		/// <summary>Opens the AssetPipeline project settings page.</summary>
		[MenuItem("Heretical/Asset Pipeline/Settings…")]
		public static void OpenSettings()
		{
			SettingsService.OpenProjectSettings("Project/Heretical/Asset Pipeline");
		}

		private static string FormatException(Exception exception)
		{
			return exception.GetType().Name + ": " + exception.Message;
		}
	}
}
