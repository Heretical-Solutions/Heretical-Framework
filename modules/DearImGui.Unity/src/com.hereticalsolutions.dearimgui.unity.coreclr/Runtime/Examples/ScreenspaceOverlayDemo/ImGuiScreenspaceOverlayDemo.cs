namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Example screenspace overlay ImGui renderer using IImGuiDrawable content.
	/// </summary>
	public class ImGuiScreenspaceOverlayDemo
		: AImGuiScreenspaceOverlayRenderer
	{
		/// <inheritdoc/>
		protected override void Awake()
		{
			base.Awake();

			drawable = new ScreenspaceOverlayDemoContent(
				imguiController.IO,
				logger);
		}
	}
}
