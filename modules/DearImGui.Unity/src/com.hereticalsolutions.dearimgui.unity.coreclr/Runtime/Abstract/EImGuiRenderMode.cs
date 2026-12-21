namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Render mode for ImGui content.
	/// </summary>
	public enum EImGuiRenderMode
	{
		/// <summary>
		/// Default/windowed mode: Content creates its own windows with Begin/End.
		/// </summary>
		DEFAULT,

		/// <summary>
		/// Fullscreen mode: Renderer has created a fullscreen container,
		/// content draws directly without Begin/End.
		/// </summary>
		FULLSCREEN,
	}
}
