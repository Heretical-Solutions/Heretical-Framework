using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// Host-supplied texture seam for the ImGui layer. ImGui.NET consumes
	/// <see cref="IntPtr"/> texture handles natively; each host environment
	/// (DearImGui GPU renderers, the SDL editor window, Silk.NET GL hosts)
	/// supplies its own binding.
	/// </summary>
	public interface IVideoTextureSource
	{
		/// <summary>Opaque texture handle for ImGui; <see cref="IntPtr.Zero"/> when no frame is available.</summary>
		IntPtr TextureId { get; }

		int Width { get; }

		int Height { get; }

		/// <summary>Matches <see cref="IVideoPlayer.FrameNumber"/> of the uploaded frame.</summary>
		long FrameNumber { get; }

		/// <summary>False → the content draws a placeholder instead of an image.</summary>
		bool IsValid { get; }
	}
}
