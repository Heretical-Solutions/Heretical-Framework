using ImGuiNET;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// UI content for Hello World editor demo (POCO).
	/// </summary>
	public class HelloWorldDemoContent
		: IImGuiWindowDrawable
	{
		#region IImGuiWindowDrawable

		public string WindowTitle => "Hello World Demo";

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.None;

		public void Draw(
			EImGuiRenderMode mode)
		{
			Draw();
		}

		#endregion

		#region IImGuiDrawable

		public void Draw()
		{
			ImGui.Text(
				"This is ImGui inside Unity Editor!");
		}

		#endregion
	}
}
