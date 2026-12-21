using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.MSDF.Unity.ImGui.Editor
{
	/// <summary>
	/// Editor host for the MSDF atlas inspector. Picks the currently selected
	/// <see cref="MSDFFontAsset"/> (or the first one in the project) as the content's font.
	/// </summary>
	public class MSDFAtlasInspectorWindow : HereticalSolutions.DearImGui.Unity.AImGuiSDLEditorWindow
	{
		[MenuItem("Tools/Heretical Solutions/MSDF/Atlas Inspector")]
		public static void ShowWindow()
		{
			var wnd = GetWindow<MSDFAtlasInspectorWindow>();
			wnd.titleContent = new GUIContent("MSDF Atlas Inspector");
			wnd.Show();
		}

		protected override void OnEnable()
		{
			base.OnEnable();
			drawable = new MSDFAtlasInspectorContent(ResolveFont());
		}

		private static HereticalSolutions.MSDF.IReadOnlyMSDFFont ResolveFont()
		{
			var selected = Selection.activeObject as MSDFFontAsset;
			if (selected != null)
				return selected.Font;

			foreach (string guid in AssetDatabase.FindAssets("t:HereticalSolutions.MSDF.Unity.MSDFFontAsset"))
			{
				var asset = AssetDatabase.LoadAssetAtPath<MSDFFontAsset>(
					AssetDatabase.GUIDToAssetPath(guid));
				if (asset != null && asset.Font != null)
					return asset.Font;
			}
			return null;
		}
	}
}
