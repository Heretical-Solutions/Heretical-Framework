namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Example screenspace camera ImGui renderer using IImGuiDrawable content.
	/// </summary>
	public class ImGuiScreenspaceCameraDemo
		: AImGuiScreenspaceCameraRenderer
	{
		/// <inheritdoc/>
		protected override void Awake()
		{
			base.Awake();

			drawable = new ScreenspaceCameraDemoContent(
				imguiController.IO);
		}
	}
}
