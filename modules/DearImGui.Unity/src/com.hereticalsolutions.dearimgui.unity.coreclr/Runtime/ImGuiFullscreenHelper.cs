using System.Numerics;
using ImGuiNET;

namespace HereticalSolutions.DearImGui.Unity
{
	/// <summary>
	/// Helper for creating fullscreen ImGui windows that fill the entire canvas.
	/// Use this to wrap content that normally creates its own windows when you want
	/// a single fullscreen presentation instead.
	/// </summary>
	public static class ImGuiFullscreenHelper
	{
		/// <summary>
		/// Begins a fullscreen ImGui window with no borders, no title bar, and locked position/size.
		/// Must be paired with EndFullscreen().
		/// </summary>
		/// <param name="title">Window title (use empty string for no title bar).</param>
		/// <param name="size">Size of the canvas/viewport.</param>
		public static void BeginFullscreen(
			string title,
			Vector2 size)
		{
			// Position at top-left corner
			ImGui.SetNextWindowPos(new Vector2(
				0,
				0));

			// Fill entire canvas
			ImGui.SetNextWindowSize(size);

			// Sharp corners and no border for seamless fullscreen look
			ImGui.PushStyleVar(
				ImGuiStyleVar.WindowRounding,
				0.0f);

			ImGui.PushStyleVar(
				ImGuiStyleVar.WindowBorderSize,
				0.0f);

			// Window flags for fullscreen behavior
			ImGuiWindowFlags flags = ImGuiWindowFlags.NoResize
				| ImGuiWindowFlags.NoMove
				| ImGuiWindowFlags.NoCollapse
				| ImGuiWindowFlags.NoSavedSettings
				| ImGuiWindowFlags.NoBringToFrontOnFocus;

			bool titleIsEmpty = string.IsNullOrEmpty(title);

			if (titleIsEmpty)
			{
				flags |= ImGuiWindowFlags.NoTitleBar;
			}

			ImGui.Begin(
				titleIsEmpty ? "FullscreenRoot" : title,
				flags);
		}

		/// <summary>
		/// Begins a fullscreen ImGui window with merged flags from content.
		/// Combines content's flags with fullscreen behavior flags.
		/// Must be paired with EndFullscreen().
		/// </summary>
		/// <param name="title">Window title (use empty string for no title bar).</param>
		/// <param name="size">Size of the canvas/viewport.</param>
		/// <param name="contentFlags">Flags from content to merge with fullscreen flags.</param>
		public static void BeginFullscreen(
			string title,
			ImGuiWindowFlags contentFlags,
			Vector2 size)
		{
			// Position at top-left corner
			ImGui.SetNextWindowPos(new Vector2(
				0,
				0));

			// Fill entire canvas
			ImGui.SetNextWindowSize(size);

			// Sharp corners and no border for seamless fullscreen look
			ImGui.PushStyleVar(
				ImGuiStyleVar.WindowRounding,
				0.0f);

			ImGui.PushStyleVar(
				ImGuiStyleVar.WindowBorderSize,
				0.0f);

			// Merge content's flags with fullscreen flags
			ImGuiWindowFlags mergedFlags = contentFlags
				| ImGuiWindowFlags.NoResize
				| ImGuiWindowFlags.NoMove
				| ImGuiWindowFlags.NoCollapse
				| ImGuiWindowFlags.NoSavedSettings
				| ImGuiWindowFlags.NoBringToFrontOnFocus;

			bool titleIsEmpty = string.IsNullOrEmpty(title);

			if (titleIsEmpty)
			{
				mergedFlags |= ImGuiWindowFlags.NoTitleBar;
			}

			ImGui.Begin(
				titleIsEmpty ? "FullscreenRoot" : title,
				mergedFlags);
		}

		/// <summary>
		/// Ends a fullscreen ImGui window started with BeginFullscreen().
		/// </summary>
		public static void EndFullscreen()
		{
			ImGui.End();

			ImGui.PopStyleVar(2); // Pop WindowRounding and WindowBorderSize
		}
	}
}
