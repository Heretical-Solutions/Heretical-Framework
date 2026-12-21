using HereticalSolutions.DearImGui.Unity;

using ImGuiNET;

using HereticalSolutions.AnimationRetargeting.ImGui;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// Adapts the engine-free <see cref="WorkbenchDraw"/> content to
	/// DearImGui.Unity's <see cref="IImGuiWindowDrawable"/>:
	/// translates the render mode into the content's window-chrome flag
	/// and exposes the title/flags the base host consumes.
	/// </summary>
	public sealed class WorkbenchDrawableAdapter
		: IImGuiWindowDrawable
	{
		private readonly WorkbenchDraw _content;

		private readonly WorkbenchState _state;

		private readonly IWorkbenchCommands _commands;

		public WorkbenchDrawableAdapter(
			WorkbenchDraw content,
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			_content = content;
			_state = state;
			_commands = commands;
		}

		/// <inheritdoc/>
		public string WindowTitle
		{
			get => WorkbenchDraw.WINDOW_TITLE;
		}

		/// <inheritdoc/>
		public ImGuiWindowFlags WindowFlags
		{
			get => ImGuiWindowFlags.NoCollapse;
		}

		/// <inheritdoc/>
		public void Draw(EImGuiRenderMode mode)
		{
			// FULLSCREEN: the host already opened a fullscreen container
			// with our title/flags — draw content only. DEFAULT: the
			// content opens its own window.
			_content.Draw(
				_state,
				_commands,
				renderModeWindow: mode == EImGuiRenderMode.DEFAULT);
		}

		/// <inheritdoc/>
		public void Draw()
		{
			Draw(EImGuiRenderMode.DEFAULT);
		}
	}
}
