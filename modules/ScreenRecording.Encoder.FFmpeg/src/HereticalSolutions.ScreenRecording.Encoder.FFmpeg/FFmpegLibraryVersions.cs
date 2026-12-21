namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg
{
	/// <summary>
	/// A set of FFmpeg library versions, one per library. Values are raw FFmpeg
	/// version integers encoded as (major &lt;&lt; 16 | minor &lt;&lt; 8 | micro);
	/// the ABI-relevant component is the major (see <see cref="MajorOf"/>).
	/// </summary>
	public readonly struct FFmpegLibraryVersions
	{
		public FFmpegLibraryVersions(
			int avcodec,
			int avformat,
			int avutil,
			int swscale,
			int swresample)
		{
			AvCodec = avcodec;
			AvFormat = avformat;
			AvUtil = avutil;
			SwScale = swscale;
			SwResample = swresample;
		}

		public int AvCodec { get; }

		public int AvFormat { get; }

		public int AvUtil { get; }

		public int SwScale { get; }

		public int SwResample { get; }

		/// <summary>
		/// FFmpeg encodes its version as (major &lt;&lt; 16 | minor &lt;&lt; 8 | micro).
		/// The ABI-relevant component is the major soname.
		/// </summary>
		public static int MajorOf(int version)
		{
			return version >> 16;
		}

		public override string ToString()
		{
			return $"avcodec {MajorOf(AvCodec)}, avformat {MajorOf(AvFormat)}, " +
				$"avutil {MajorOf(AvUtil)}, swscale {MajorOf(SwScale)}, " +
				$"swresample {MajorOf(SwResample)}";
		}
	}
}
