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
	public interface IImGuiDrawable
	{
		void Draw();
	}
}
