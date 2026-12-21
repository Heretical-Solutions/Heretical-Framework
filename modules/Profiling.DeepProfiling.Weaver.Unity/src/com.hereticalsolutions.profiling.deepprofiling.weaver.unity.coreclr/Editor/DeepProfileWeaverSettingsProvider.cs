using System.Collections.Generic;

using HereticalSolutions.Profiling.DeepProfiling.Weaving;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaver
{
	/// <summary>
	/// Project Settings page for the deep-profiling IL weaver.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The weaver rewrites method bodies at compile time, so its settings have
	/// to live outside the project's runtime assemblies: the post-processor runs
	/// in Unity's IL post-processing step and cannot reference editor code. The
	/// page edits a JSON file under <c>ProjectSettings/</c>, and changing it
	/// invalidates the affected assemblies so the next compile re-weaves.
	/// </para>
	/// <para>
	/// Because weaving changes every method in scope, the page leads with the
	/// cost and the reverting story rather than presenting it as a free switch.
	/// </para>
	/// </remarks>
	internal sealed class DeepProfileWeaverSettingsProvider
		: SettingsProvider
	{
		private const string SettingsPath = "Project/Heretical Solutions/Profiling Weaver";

		private WeaverConfig settings;

		private Vector2 scroll;

		private string newAssemblyPrefix = string.Empty;

		private string newTypeExclusion = string.Empty;

		private string newNamespaceExclusion = string.Empty;

		public DeepProfileWeaverSettingsProvider(
			string path,
			SettingsScope scopes)
			: base(path, scopes)
		{
			keywords = new HashSet<string>
			{
				"Profiling", "Deep", "Profile", "Weaver", "IL", "Tracy", "Performance",
			};
		}

		[SettingsProvider]
		public static SettingsProvider CreateProvider()
		{
			return new DeepProfileWeaverSettingsProvider(SettingsPath, SettingsScope.Project);
		}

		public override void OnActivate(
			string searchContext,
			UnityEngine.UIElements.VisualElement rootElement)
		{
			settings = WeaverConfig.Load();

			base.OnActivate(searchContext, rootElement);
		}

		public override void OnGUI(
			string searchContext)
		{
			if (settings == null)
				settings = WeaverConfig.Load();

			scroll = EditorGUILayout.BeginScrollView(scroll);

			EditorGUILayout.HelpBox(
				"Rewrites every eligible method body in the selected assemblies so each one " +
				"emits a profiling range. This is the automatic equivalent of hand-placing " +
				"markers, and it is what makes newly written code visible in Tracy without " +
				"any annotation.\n\n" +
				"It rewrites IL, adds a call per method and increases capture size, so it is " +
				"off by default. Turning it back off restores the original code on the next " +
				"compile.",
				MessageType.Info);

			EditorGUILayout.Space();

			EditorGUI.BeginChangeCheck();

			bool enabled = EditorGUILayout.Toggle(
				new GUIContent(
					"Enable IL weaving",
					"Master switch. When off, no assembly is modified. " +
					"Changing this writes the setting immediately; a recompile is " +
					"needed for it to take effect."),
				settings.Enabled);

			settings.SkipDuringTestRuns = EditorGUILayout.Toggle(
				new GUIContent(
					"Skip during test runs",
					"When on (default), the weaver is skipped while Unity is compiling " +
					"test assemblies. Test code is kept free of profiling scopes, so " +
					"the Test Runner sees the original method bodies."),
				settings.SkipDuringTestRuns);

			EditorGUILayout.Space();

			DrawAssemblySection();

			EditorGUILayout.Space();

			DrawExclusionSection();

			EditorGUILayout.Space();

			DrawTuningSection();

			EditorGUILayout.Space();

			DrawDiagnosticsSection();

			bool listChanged = EditorGUI.EndChangeCheck();

			bool toggleChanged = enabled != settings.Enabled;

			settings.Enabled = enabled;

			// The master switch is written immediately. Anything else waits for
			// Apply, because the list fields are edited in place and would
			// otherwise write on every keystroke.
			if (toggleChanged)
			{
				PersistAndRecompile(enabled);
			}

			EditorGUILayout.Space();

			DrawActionButtons(listChanged && !toggleChanged);

			EditorGUILayout.EndScrollView();
		}

		private void DrawAssemblySection()
		{
			EditorGUILayout.LabelField("Assemblies", EditorStyles.boldLabel);

			EditorGUILayout.HelpBox(
				"Only assemblies whose name starts with one of these prefixes are woven. " +
				"Use \"*\" to weave everything, but prefer naming the assemblies you own: " +
				"third-party code is usually not worth the cost.",
				MessageType.None);

			for (int i = settings.AssemblyPrefixes.Count - 1; i >= 0; i--)
			{
				EditorGUILayout.BeginHorizontal();

				settings.AssemblyPrefixes[i] = EditorGUILayout.TextField(
					settings.AssemblyPrefixes[i]);

				if (GUILayout.Button("Remove", GUILayout.Width(70)))
					settings.AssemblyPrefixes.RemoveAt(i);

				EditorGUILayout.EndHorizontal();
			}

			EditorGUILayout.BeginHorizontal();

			newAssemblyPrefix = EditorGUILayout.TextField(newAssemblyPrefix);

			using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newAssemblyPrefix)))
			{
				if (GUILayout.Button("Add", GUILayout.Width(70)))
				{
					settings.AssemblyPrefixes.Add(newAssemblyPrefix.Trim());

					newAssemblyPrefix = string.Empty;
				}
			}

			EditorGUILayout.EndHorizontal();
		}

		private void DrawExclusionSection()
		{
			EditorGUILayout.LabelField("Exclusions", EditorStyles.boldLabel);

			EditorGUILayout.HelpBox(
				"Applied after the assembly filter. Excluding a namespace keeps generated code, " +
				"Burst jobs and pure-math helpers out of the capture, where range noise tends to " +
				"outweigh the signal.",
				MessageType.None);

			EditorGUILayout.LabelField("Type name prefixes", EditorStyles.miniBoldLabel);
			DrawStringList(settings.ExcludedTypePrefixes, ref newTypeExclusion);

			EditorGUILayout.Space();

			EditorGUILayout.LabelField("Namespace prefixes", EditorStyles.miniBoldLabel);
			DrawStringList(settings.ExcludedNamespacePrefixes, ref newNamespaceExclusion);
		}

		private void DrawTuningSection()
		{
			EditorGUILayout.LabelField("Tuning", EditorStyles.boldLabel);

			settings.SkipTinyMethods = EditorGUILayout.Toggle(
				new GUIContent(
					"Skip tiny methods",
					"Small methods produce more range noise than signal and cost " +
					"disproportionately to weave."),
				settings.SkipTinyMethods);

			using (new EditorGUI.DisabledScope(!settings.SkipTinyMethods))
			{
				EditorGUI.indentLevel++;

				settings.MinimumInstructionCount = EditorGUILayout.IntSlider(
					new GUIContent(
						"Minimum IL instructions",
						"Methods with fewer IL instructions than this are left alone."),
					settings.MinimumInstructionCount,
					1,
					100);

				EditorGUI.indentLevel--;
			}

			settings.MaximumInstructionCount = EditorGUILayout.IntSlider(
				new GUIContent(
					"Maximum IL instructions",
					"Very large methods are skipped to bound build time."),
				settings.MaximumInstructionCount,
				100,
				20000);

			EditorGUILayout.Space();

			settings.IncludeConstructors = EditorGUILayout.Toggle(
				new GUIContent(
					"Include constructors",
					"Constructors usually run during load and rarely matter for " +
					"interactive profiling."),
				settings.IncludeConstructors);

			settings.IncludePropertyAccessors = EditorGUILayout.Toggle(
				new GUIContent(
					"Include property accessors",
					"Getters and setters are often trivial and dominate range counts."),
				settings.IncludePropertyAccessors);
		}

		private void DrawDiagnosticsSection()
		{
			EditorGUILayout.LabelField("Diagnostics", EditorStyles.boldLabel);

			settings.VerboseDiagnostics = EditorGUILayout.Toggle(
				new GUIContent(
					"Report skipped methods",
					"Emits a warning for each method the weaver declines to process. " +
					"Useful when a method is unexpectedly missing from Tracy."),
				settings.VerboseDiagnostics);
		}

		private void DrawActionButtons(
			bool changed)
		{
			EditorGUILayout.BeginHorizontal();

			using (new EditorGUI.DisabledScope(!changed))
			{
				if (GUILayout.Button("Apply"))
				{
					Apply();
				}
			}

			if (GUILayout.Button("Revert"))
			{
				settings = WeaverConfig.Load();
			}

			if (GUILayout.Button("Reveal settings file"))
			{
				EditorUtility.RevealInFinder(
					System.IO.Path.GetFullPath(
						WeaverConfig.UnitySettingsRelativePath));
			}

			EditorGUILayout.EndHorizontal();

			EditorGUILayout.Space();

			EditorGUILayout.HelpBox(
				"Applying invalidates the affected script assemblies, which triggers a " +
				"recompile so the new settings take effect. Weaving starts on the next " +
				"compile after that.",
				MessageType.None);
		}

		private void DrawStringList(
			List<string> values,
			ref string pending)
		{
			for (int i = values.Count - 1; i >= 0; i--)
			{
				EditorGUILayout.BeginHorizontal();

				values[i] = EditorGUILayout.TextField(values[i]);

				if (GUILayout.Button("Remove", GUILayout.Width(70)))
					values.RemoveAt(i);

				EditorGUILayout.EndHorizontal();
			}

			EditorGUILayout.BeginHorizontal();

			pending = EditorGUILayout.TextField(pending);

			using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(pending)))
			{
				if (GUILayout.Button("Add", GUILayout.Width(70)))
				{
					values.Add(pending.Trim());

					pending = string.Empty;
				}
			}

			EditorGUILayout.EndHorizontal();
		}

		private void Apply()
		{
			settings.Save();

			// Force a recompile so the post-processor picks up the new settings.
			AssetDatabase.Refresh();

			if (!settings.Enabled)
			{
				Debug.Log(
					"[DeepProfileWeaver] Disabled. Assemblies are restored on the next compile.");
			}
			else
			{
				Debug.Log(
					"[DeepProfileWeaver] Enabled. Assemblies " +
					string.Join(", ", settings.AssemblyPrefixes) +
					" will be woven on the next compile.");
			}
		}

		/// <summary>
		/// Writes the master switch and asks for a recompile.
		/// </summary>
		/// <remarks>
		/// The toggle has to persist immediately: the settings page reloads from
		/// disk whenever it is activated, so a value that was only held in memory
		/// would silently revert the moment the user switched tabs. A recompile
		/// is requested because weaving happens at compile time, and the setting
		/// would otherwise appear to have no effect until the next unrelated
		/// change triggered one.
		/// </remarks>
		private void PersistAndRecompile(
			bool enabled)
		{
			settings.Enabled = enabled;

			settings.Save();

			Debug.Log(
				enabled
					? "[DeepProfileWeaver] Enabled. A recompile has been requested; " +
					  "assemblies " + string.Join(", ", settings.AssemblyPrefixes) +
					  " will be woven."
					: "[DeepProfileWeaver] Disabled. A recompile has been requested; " +
					  "original code will be restored.");

			// Requesting compilation is preferred over AssetDatabase.Refresh here:
			// it is precisely the operation needed and it does not force a full
			// asset reimport on a large project.
			UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
		}
	}
}
