using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// A simple scrollable report window for the AssetPipeline auditors.
	/// Auditors run from the menu items (<c>Heretical/Asset Pipeline/
	/// Auditors</c>) and display their formatted report here; the text is
	/// selectable and copyable to the clipboard.
	/// </summary>
	public sealed class AssetPipelineAuditWindow : EditorWindow
	{
		private string reportTitle = string.Empty;

		private string reportText = string.Empty;

		private Vector2 scroll;

		/// <summary>Shows a formatted audit report.</summary>
		public static void Show(string title, string reportText)
		{
			var window = GetWindow<AssetPipelineAuditWindow>("AssetPipeline Audit");

			window.reportTitle = title;

			window.reportText = reportText;

			window.scroll = Vector2.zero;

			window.Show();

			window.Repaint();
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField(reportTitle, EditorStyles.boldLabel);

			EditorGUILayout.BeginHorizontal();

			if (GUILayout.Button("Copy to clipboard", GUILayout.Width(130)))
				EditorGUIUtility.systemCopyBuffer = reportText;

			EditorGUILayout.EndHorizontal();

			scroll = EditorGUILayout.BeginScrollView(scroll);

			EditorGUILayout.TextArea(reportText, EditorStyles.textArea, GUILayout.ExpandHeight(true));

			EditorGUILayout.EndScrollView();
		}
	}
}
