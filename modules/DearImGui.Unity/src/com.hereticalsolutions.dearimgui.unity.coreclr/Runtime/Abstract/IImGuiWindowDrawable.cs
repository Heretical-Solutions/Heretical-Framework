using ImGuiNET;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Interface for objects that can be drawn using ImGui.
	///
	/// Provides window configuration (title, flags) and can adapt to
	/// both fullscreen and windowed rendering modes.
	///
	/// This interface follows the POCO (Plain Old CLR Object) pattern - it should
	/// be implemented by pure C# classes without Unity dependencies.
	/// </summary>
	public interface IImGuiWindowDrawable
		: IImGuiDrawable
	{
		/// <summary>
		/// Gets title for the window.
		/// In FULLSCREEN mode: Applied to the fullscreen container.
		/// In DEFAULT mode: Used in content's Begin() call.
		/// </summary>
		string WindowTitle { get; }

		/// <summary>
		/// Gets flags for the window.
		/// In FULLSCREEN mode: Merged with fullscreen flags (NoResize, NoMove, etc.).
		/// In DEFAULT mode: Used as-is in content's Begin() call.
		/// </summary>
		ImGuiWindowFlags WindowFlags { get; }

		/// <summary>
		/// Draws the ImGui interface in the specified render mode.
		///
		/// FULLSCREEN mode (EImGuiRenderMode.FULLSCREEN):
		/// - Renderer has already created fullscreen window with your title/flags
		/// - Draw content directly, do NOT call Begin/End
		///
		/// DEFAULT mode (EImGuiRenderMode.DEFAULT):
		/// - Renderer has NOT created any window
		/// - Call Begin(WindowTitle, WindowFlags), draw content, call End()
		///
		/// This method should contain all ImGui calls needed to render the UI.
		/// </summary>
		/// <param name="mode">Render mode (DEFAULT or FULLSCREEN).</param>
		void Draw(
			EImGuiRenderMode mode);
	}
}
