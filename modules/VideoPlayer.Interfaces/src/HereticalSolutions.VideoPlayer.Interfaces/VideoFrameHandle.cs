using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// Opaque handle to a locked frame, returned by
	/// <see cref="IVideoPlayerBackend.TryLockLatestFrame"/>. The concrete
	/// backend defines the token; the core only passes it back to
	/// <see cref="IVideoPlayerBackend.CopyLockedFrame"/> and
	/// <see cref="IVideoPlayerBackend.UnlockFrame"/>.
	/// </summary>
	public readonly struct VideoFrameHandle
	{
		/// <summary>Backend-defined token (ring buffer index, …).</summary>
		public readonly int Token;

		public readonly int Width;
		public readonly int Height;
		public readonly int StrideBytes;

		public VideoFrameHandle(
			int token,
			int width,
			int height,
			int strideBytes)
		{
			Token = token;
			Width = width;
			Height = height;
			StrideBytes = strideBytes;
		}

		public int ByteCount => StrideBytes * Height;
	}
}
