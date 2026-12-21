using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg
{
	/// <summary>
	/// <see cref="IMuxingEncoder"/> backed by the native FFmpeg C wrapper
	/// (<c>ffmpeg_wrapper</c>). Encodes video (VP9/AV1/H.264 via the bundled LGPL
	/// build) and, when initialized with audio, muxes an AAC audio track into the
	/// same container, interleaved by shared-clock PTS.
	///
	/// Contract honoured here:
	/// <list type="bullet">
	/// <item><description>Each frame/buffer's real <see cref="IVideoFrame.PtsTicks"/> /
	/// <see cref="IAudioBuffer.PtsTicks"/> is passed straight through (the shared clock
	/// is already in the wrapper's input time base), so duration and A/V sync are
	/// correct by construction — no frame-counter fabrication.</description></item>
	/// <item><description>Encode calls are synchronous native calls; the ValueTask
	/// methods complete synchronously. <see cref="FinalizeAsync"/> is awaited by the
	/// recorder so the container trailer (MP4 moov) is written before StopAsync
	/// returns.</description></item>
	/// <item><description>Buffers are pinned only for the duration of the native call;
	/// ownership stays with the caller.</description></item>
	/// </list>
	/// Not thread-safe by design — the recorder drives it from a single encode loop.
	/// </summary>
	public sealed class FFmpegVideoEncoder
		: IMuxingEncoder
	{
		private readonly ILogger logger;
		private readonly string outputFilePath;

		private IntPtr handle = IntPtr.Zero;
		private bool initialized;
		private bool hasAudio;
		private bool finalized;
		private bool disposed;

		public FFmpegVideoEncoder(string outputFilePath, ILogger logger = null)
		{
			if (string.IsNullOrWhiteSpace(outputFilePath))
			{
				throw new ArgumentException("Output file path is required.", nameof(outputFilePath));
			}

			this.outputFilePath = outputFilePath;
			this.logger = logger;
		}

		/// <inheritdoc/>
		public ValueTask InitializeAsync(EncoderConfig config, CancellationToken ct)
		{
			return InitializeInternal(config, null, ct);
		}

		/// <inheritdoc/>
		public ValueTask InitializeAsync(
			EncoderConfig videoConfig,
			AudioEncoderConfig audioConfig,
			CancellationToken ct)
		{
			return InitializeInternal(videoConfig, audioConfig, ct);
		}

		private ValueTask InitializeInternal(
			EncoderConfig videoConfig,
			AudioEncoderConfig? audioConfig,
			CancellationToken ct)
		{
			ThrowIfDisposed();

			if (initialized)
			{
				throw new InvalidOperationException("Encoder is already initialized.");
			}

			// Validate the native environment (ABI + encoders) before creating.
			FFmpegEnvironment.Validate();

			var native = new FFmpegWrapperNative.NativeEncoderConfig
			{
				Width = videoConfig.Width,
				Height = videoConfig.Height,
				Framerate = videoConfig.FrameRate,
				Bitrate = videoConfig.Bitrate,
				Codec = MapCodec(videoConfig.Codec),
				PixelFormat = MapPixelFormat(videoConfig.PixelFormat),
			};

			if (audioConfig.HasValue)
			{
				var nativeAudio = new FFmpegWrapperNative.NativeAudioEncoderConfig
				{
					SampleRate = audioConfig.Value.SampleRate,
					Channels = audioConfig.Value.Channels,
					Codec = MapAudioCodec(audioConfig.Value.Codec),
					BitrateKbps = audioConfig.Value.BitrateKbps,
				};

				handle = FFmpegWrapperNative.ffmpeg_mux_encoder_create(
					outputFilePath, ref native, ref nativeAudio);

				hasAudio = true;
			}
			else
			{
				handle = FFmpegWrapperNative.ffmpeg_encoder_create(outputFilePath, ref native);
				hasAudio = false;
			}

			if (handle == IntPtr.Zero)
			{
				throw new InvalidOperationException(
					$"Failed to create FFmpeg encoder for '{outputFilePath}': {FFmpegWrapperNative.GetLastError()}");
			}

			initialized = true;
			finalized = false;

			logger?.Log($"[FFmpegVideoEncoder] Initialized ({videoConfig.Codec}" +
				(hasAudio ? " + audio" : string.Empty) + $") -> {outputFilePath}");

			return default;
		}

		/// <inheritdoc/>
		public unsafe ValueTask EncodeAsync(IVideoFrame frame, CancellationToken ct)
		{
			ThrowIfNotReady();

			if (frame == null)
			{
				return default;
			}

			using (MemoryHandle pin = frame.Data.Pin())
			{
				int result = FFmpegWrapperNative.ffmpeg_encoder_encode_frame(
					handle,
					new IntPtr(pin.Pointer),
					frame.PtsTicks);

				if (result < 0)
				{
					throw new InvalidOperationException(
						$"Failed to encode video frame: {FFmpegWrapperNative.GetLastError()}");
				}
			}

			return default;
		}

		/// <inheritdoc/>
		public unsafe ValueTask EncodeAudioAsync(IAudioBuffer buffer, CancellationToken ct)
		{
			ThrowIfNotReady();

			if (!hasAudio)
			{
				throw new InvalidOperationException(
					"Encoder was not initialized with audio; cannot encode audio.");
			}

			if (buffer == null)
			{
				return default;
			}

			using (MemoryHandle pin = buffer.Samples.Pin())
			{
				int result = FFmpegWrapperNative.ffmpeg_mux_encode_audio(
					handle,
					new IntPtr(pin.Pointer),
					buffer.FrameCount,
					buffer.PtsTicks);

				if (result < 0)
				{
					throw new InvalidOperationException(
						$"Failed to encode audio buffer: {FFmpegWrapperNative.GetLastError()}");
				}
			}

			return default;
		}

		/// <inheritdoc/>
		public ValueTask FinalizeAsync(CancellationToken ct)
		{
			ThrowIfDisposed();

			if (!initialized || finalized || handle == IntPtr.Zero)
			{
				return default;
			}

			// Writes the container trailer (MP4 moov). Must complete before the
			// output file is considered valid.
			int result = FFmpegWrapperNative.ffmpeg_encoder_finalize(handle);

			if (result < 0)
			{
				throw new InvalidOperationException(
					$"Failed to finalize FFmpeg encoder: {FFmpegWrapperNative.GetLastError()}");
			}

			finalized = true;

			logger?.Log($"[FFmpegVideoEncoder] Finalized -> {outputFilePath}");

			return default;
		}

		/// <inheritdoc/>
		public ValueTask DisposeAsync()
		{
			if (disposed)
			{
				return default;
			}

			disposed = true;

			if (handle != IntPtr.Zero)
			{
				// Best-effort finalize so a dropped recording still yields a valid file.
				if (initialized && !finalized)
				{
					try
					{
						FFmpegWrapperNative.ffmpeg_encoder_finalize(handle);
					}
					catch
					{
						// Dispose must not throw.
					}
				}

				FFmpegWrapperNative.ffmpeg_encoder_destroy(handle);
				handle = IntPtr.Zero;
			}

			return default;
		}

		private void ThrowIfDisposed()
		{
			if (disposed)
			{
				throw new ObjectDisposedException(nameof(FFmpegVideoEncoder));
			}
		}

		private void ThrowIfNotReady()
		{
			ThrowIfDisposed();

			if (!initialized || handle == IntPtr.Zero)
			{
				throw new InvalidOperationException("Encoder is not initialized.");
			}

			if (finalized)
			{
				throw new InvalidOperationException("Encoder is already finalized.");
			}
		}

		private static FFmpegWrapperNative.NativeVideoCodec MapCodec(VideoCodec codec)
		{
			switch (codec)
			{
				case VideoCodec.H264: return FFmpegWrapperNative.NativeVideoCodec.H264;
				case VideoCodec.H265: return FFmpegWrapperNative.NativeVideoCodec.H265;
				case VideoCodec.VP8: return FFmpegWrapperNative.NativeVideoCodec.VP8;
				case VideoCodec.AV1: return FFmpegWrapperNative.NativeVideoCodec.AV1;
				case VideoCodec.VP9:
				default: return FFmpegWrapperNative.NativeVideoCodec.VP9;
			}
		}

		private static FFmpegWrapperNative.NativePixelFormat MapPixelFormat(
			PixelFormat format)
		{
			switch (format)
			{
				case PixelFormat.RGB24: return FFmpegWrapperNative.NativePixelFormat.RGB24;
				case PixelFormat.BGR24: return FFmpegWrapperNative.NativePixelFormat.BGR24;
				case PixelFormat.BGRA32: return FFmpegWrapperNative.NativePixelFormat.BGRA;
				case PixelFormat.RGBA32:
				default: return FFmpegWrapperNative.NativePixelFormat.RGBA;
			}
		}

		private static FFmpegWrapperNative.NativeAudioCodec MapAudioCodec(
			AudioCodec codec)
		{
			switch (codec)
			{
				case AudioCodec.MP3: return FFmpegWrapperNative.NativeAudioCodec.MP3;
				case AudioCodec.Opus: return FFmpegWrapperNative.NativeAudioCodec.Opus;
				case AudioCodec.Vorbis: return FFmpegWrapperNative.NativeAudioCodec.Vorbis;
				case AudioCodec.PCM: return FFmpegWrapperNative.NativeAudioCodec.PCM;
				case AudioCodec.FLAC: return FFmpegWrapperNative.NativeAudioCodec.FLAC;
				case AudioCodec.AAC:
				default: return FFmpegWrapperNative.NativeAudioCodec.AAC;
			}
		}
	}
}
