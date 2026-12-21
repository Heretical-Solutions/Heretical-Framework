using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// The Project Settings page for <see cref="AssetPipelineSettings"/>
	/// (Project Settings → Heretical → Asset Pipeline). Persisted to
	/// <c>ProjectSettings/AssetPipelineSettings.json</c>.
	///
	/// <para>The Q7 opt-in — <b>Exclude tracked sources from builds</b> — is
	/// deliberately off by default and labeled with its consequence: enabling
	/// it lets the build hook strip tracked source files from player builds
	/// (restored after the build), because the baked archive is the runtime
	/// source of truth.</para>
	/// </summary>
	public static class AssetPipelineSettingsProvider
	{
		private static AssetPipelineSettings settings;

		private static string loadError;

		/// <summary>Registers the settings page.</summary>
		[SettingsProvider]
		public static SettingsProvider Create()
		{
			return new SettingsProvider("Project/Heretical/Asset Pipeline", SettingsScope.Project)
			{
				label = "Asset Pipeline",
				guiHandler = OnSettingsGUI,
				keywords = new HashSet<string>(new[]
				{
					"Asset", "Pipeline", "Bake", "Tracker", "Archive",
					"Deduplication", "Exclude", "Build",
				}),
			};
		}

		private static void OnSettingsGUI(string searchContext)
		{
			if (settings == null)
				settings = AssetPipelineSettings.LoadForCurrentProject(out loadError);

			if (loadError != null)
				EditorGUILayout.HelpBox("Settings file note: " + loadError, MessageType.Warning);

			EditorGUI.BeginChangeCheck();

			bool excludeTrackedSources = EditorGUILayout.ToggleLeft(
				new GUIContent(
					"Exclude tracked sources from builds (opt-in)",
					"When enabled, the build hook strips tracked source files that Unity would also "
						+ "pack into a player build (Resources / StreamingAssets / scene-referenced). "
						+ "Files are moved out before the build and restored after. Default: OFF."),
				settings.ExcludeTrackedSourcesFromBuilds);

			string derivedCacheDirectory = EditorGUILayout.TextField(
				new GUIContent(
					"Derived cache directory",
					"Empty = Library/AssetPipeline/DerivedCache"),
				settings.DerivedCacheDirectory);

			string bakeOutputDirectory = EditorGUILayout.TextField(
				new GUIContent(
					"Bake output directory",
					"Empty = <project>/BakedAssets (outside Assets/, so archives are not Unity-imported)"),
				settings.BakeOutputDirectory);

			if (EditorGUI.EndChangeCheck())
			{
				settings.ExcludeTrackedSourcesFromBuilds = excludeTrackedSources;

				settings.DerivedCacheDirectory = derivedCacheDirectory ?? string.Empty;

				settings.BakeOutputDirectory = bakeOutputDirectory ?? string.Empty;

				settings.SaveForCurrentProject();
			}

			EditorGUILayout.Space();

			if (settings.ExcludeTrackedSourcesFromBuilds)
			{
				EditorGUILayout.HelpBox(
					"Build deduplication is ENFORCING: player builds will strip tracked sources that "
						+ "duplicate into the build (see Heretical/Asset Pipeline/Auditors/Build "
						+ "Deduplication Audit for the current list). Turn this off if the project does "
						+ "not actually ship the baked archives.",
					MessageType.Warning);
			}
			else
			{
				EditorGUILayout.HelpBox(
					"Build deduplication is report-only (the Q7 default). The audit menu item lists "
						+ "what WOULD duplicate; nothing is excluded from builds.",
					MessageType.Info);
			}
		}
	}
}
