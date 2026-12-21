using HereticalSolutions.DearImGui.Unity;

using ImGuiNET;

using HereticalSolutions.VideoPlayer.ImGui;

namespace HereticalSolutions.VideoPlayer.Unity.ImGui
{
	/// <summary>
	/// Adapts the engine-agnostic <see cref="VideoPlayerContent"/> to
	/// DearImGui.Unity's <see cref="IImGuiWindowDrawable"/>. Translates the
	/// render mode (window chrome vs. fullscreen) and exposes the title/flags
	/// the base renderers consume.
	/// </summary>
	public sealed class ImGuiVideoPlayerDrawable
		: IImGuiWindowDrawable
	{
		private readonly VideoPlayerContent content;

		public ImGuiVideoPlayerDrawable(VideoPlayerContent content)
		{
			this.content = content;
		}

		public string WindowTitle => content.WindowTitle;

		public ImGuiWindowFlags WindowFlags => ImGuiWindowFlags.NoCollapse;

		public void Draw(EImGuiRenderMode mode)
		{
			// FULLSCREEN: the renderer already opened a fullscreen container with
			// our title/flags — draw content only. DEFAULT: open our own window.
			content.Draw(renderModeWindow: mode == EImGuiRenderMode.DEFAULT);
		}

		public void Draw()
		{
			Draw(EImGuiRenderMode.DEFAULT);
		}
	}
}
