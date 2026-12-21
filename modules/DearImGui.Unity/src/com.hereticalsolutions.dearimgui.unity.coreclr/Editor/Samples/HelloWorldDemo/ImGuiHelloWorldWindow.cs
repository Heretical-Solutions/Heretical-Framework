using UnityEditor;

namespace HereticalSolutions.DearImGui.Unity
{
	public class ImGuiHelloWorldWindow
		: AImGuiSDLEditorWindow
	{
		[MenuItem("Tools/Heretical Solutions/Core/ImGui/Hello World")]
		public static void ShowWindow()
		{
			var wnd = GetWindow<ImGuiHelloWorldWindow>();

			wnd.titleContent = new UnityEngine.GUIContent("ImGui Hello World");

			wnd.Show();
		}

		protected override void OnEnable()
		{
			base.OnEnable();

			drawable = new HelloWorldDemoContent();
		}
	}
}
