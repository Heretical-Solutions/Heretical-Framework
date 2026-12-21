using UnityEditor;

namespace HereticalSolutions.DearImGui.Unity
{
	public class ImGuiSDLDemoWindow
		: AImGuiSDLEditorWindow
	{
		[MenuItem("Tools/Heretical Solutions/Core/ImGui/SDL Demo")]
		public static void ShowWindow()
		{
			var wnd = GetWindow<ImGuiSDLDemoWindow>();

			wnd.titleContent = new UnityEngine.GUIContent("ImGui SDL Demo");

			wnd.Show();
		}

		protected override void OnEnable()
		{
			base.OnEnable();

			drawable = new SDLDemoContent();
		}
	}
}
