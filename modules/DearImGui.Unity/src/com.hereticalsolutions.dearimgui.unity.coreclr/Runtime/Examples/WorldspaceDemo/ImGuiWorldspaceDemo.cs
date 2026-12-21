namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Example worldspace ImGui renderer using IImGuiDrawable content.
	/// Demonstrates separating UI logic from renderer type.
	/// </summary>
	public class ImGuiWorldspaceDemo
		: AImGuiWorldspaceRenderer
	{
		/// <inheritdoc/>
		protected override void Awake()
		{
			base.Awake();

			// Create content instance
			drawable = new WorldspaceDemoContent(
				imguiController.IO);
		}
	}
}
