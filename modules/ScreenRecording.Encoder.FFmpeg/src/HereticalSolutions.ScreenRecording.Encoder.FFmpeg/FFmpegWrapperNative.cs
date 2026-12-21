using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg
{
	/// <summary>
	/// Low-level P/Invoke bindings for the custom FFmpeg C wrapper
	/// (<c>ffmpeg_wrapper</c> native library), which wraps FFmpeg 8.x
	/// (libavcodec/libavformat/libavutil/libswscale/libswresample).
	///
	/// The surface covers the version exports (ABI validation), the
	/// encoder-availability probe, and the encoding entry points consumed by
	/// <see cref="FFmpegVideoEncoder"/>.
	/// </summary>
	internal static class FFmpegWrapperNative
	{
		internal const string LibraryName = "ffmpeg_wrapper";

		#region Version exports

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern IntPtr ffmpeg_wrapper_version();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_wrapper_avcodec_version();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_wrapper_avformat_version();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_wrapper_avutil_version();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_wrapper_swscale_version();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_wrapper_swresample_version();

		internal static string GetWrapperVersion()
		{
			return PtrToString(ffmpeg_wrapper_version());
		}

		#endregion

		#region Encoder availability probe

		/// <summary>
		/// Returns 1 if the named encoder (e.g. "libvpx-vp9", "libsvtav1",
		/// "libopenh264") is registered in the loaded FFmpeg build, else 0.
		/// Maps to <c>avcodec_find_encoder_by_name</c> in the wrapper.
		/// </summary>
		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		internal static extern int ffmpeg_wrapper_has_encoder(
			[MarshalAs(UnmanagedType.LPStr)] string encoderName);

		#endregion

		#region Error handling

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		private static extern IntPtr ffmpeg_wrapper_get_last_error();

		internal static string GetLastError()
		{
			return PtrToString(ffmpeg_wrapper_get_last_error());
		}

		#endregion

		#region Encoding entry points

		internal enum NativeVideoCodec
		{
			H264 = 0,
			H265 = 1,
			VP8 = 2,
			VP9 = 3,
			AV1 = 4,
		}

		internal enum NativePixelFormat
		{
			RGB24 = 0,
			RGBA = 1,
			BGR24 = 2,
			BGRA = 3,
		}

		internal enum NativeAudioCodec
		{
			AAC = 0,
			MP3 = 1,
			Opus = 2,
			Vorbis = 3,
			PCM = 4,
			FLAC = 5,
		}

		[StructLayout(LayoutKind.Sequential)]
		internal struct NativeEncoderConfig
		{
			public int Width;
			public int Height;
			public int Framerate;
			public int Bitrate;
			public NativeVideoCodec Codec;
			public NativePixelFormat PixelFormat;
		}

		[StructLayout(LayoutKind.Sequential)]
		internal struct NativeAudioEncoderConfig
		{
			public int SampleRate;
			public int Channels;
			public NativeAudioCodec Codec;
			public int BitrateKbps;
		}

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		internal static extern IntPtr ffmpeg_encoder_create(
			[MarshalAs(UnmanagedType.LPStr)] string outputPath,
			ref NativeEncoderConfig config);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		internal static extern IntPtr ffmpeg_mux_encoder_create(
			[MarshalAs(UnmanagedType.LPStr)] string outputPath,
			ref NativeEncoderConfig videoConfig,
			ref NativeAudioEncoderConfig audioConfig);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_encoder_encode_frame(
			IntPtr encoder,
			IntPtr frameData,
			long pts);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_mux_encode_audio(
			IntPtr encoder,
			IntPtr samples,
			int numSamplesPerChannel,
			long pts);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern int ffmpeg_encoder_finalize(IntPtr encoder);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		internal static extern void ffmpeg_encoder_destroy(IntPtr encoder);

		#endregion

		private static string PtrToString(IntPtr ptr)
		{
			return ptr == IntPtr.Zero
				? string.Empty
				: (Marshal.PtrToStringAnsi(ptr) ?? string.Empty);
		}
	}
}
