using ImGuiNET;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// UI content for SDL editor demo (POCO).
	/// Shows the full ImGui demo window.
	/// </summary>
	public class SDLDemoContent
		: IImGuiDrawable
	{
		public void Draw()
		{
			// Show full ImGui demo window
			ImGui.ShowDemoWindow();
		}
	}
}
