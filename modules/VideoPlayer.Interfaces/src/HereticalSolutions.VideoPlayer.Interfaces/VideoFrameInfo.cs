namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// Layout metadata of the latest presented frame.
	/// </summary>
	public readonly struct VideoFrameInfo
	{
		public readonly int Width;
		public readonly int Height;

		/// <summary>Row stride in bytes (Width * 4 for RGBA32, top-down).</summary>
		public readonly int StrideBytes;

		/// <summary>Monotonic frame number matching <see cref="IVideoPlayer.FrameNumber"/>.</summary>
		public readonly long FrameNumber;

		public readonly EVideoPixelFormat Format;

		public VideoFrameInfo(
			int width,
			int height,
			int strideBytes,
			long frameNumber,
			EVideoPixelFormat format)
		{
			Width = width;
			Height = height;
			StrideBytes = strideBytes;
			FrameNumber = frameNumber;
			Format = format;
		}

		/// <summary>Total byte count of one frame (StrideBytes * Height).</summary>
		public int ByteCount => StrideBytes * Height;
	}
}
