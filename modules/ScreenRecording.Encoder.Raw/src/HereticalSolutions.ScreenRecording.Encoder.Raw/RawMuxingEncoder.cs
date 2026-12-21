using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording.Encoder.Raw
{
	/// <summary>
	/// An <see cref="IMuxingEncoder"/> that writes an <b>uncompressed</b> RIFF/AVI
	/// container: raw video frames (BI_RGB) plus, when initialized with audio,
	/// uncompressed 16-bit PCM. It exists so the recorder can produce real output
	/// with no native or third-party codec dependency — the container is written
	/// with BCL code only.
	///
		/// Behavior notes:
		/// <list type="bullet">
		/// <item><description>Timing is <b>constant-rate</b>, not per-frame PTS: the
		/// container's frame/sample counts and each stream's rate derive from
		/// <see cref="EncoderConfig.FrameRate"/> (video) and the audio sample rate, plus the
		/// counts of delivered frames/buffers. Per-frame and per-buffer
		/// <see cref="IVideoFrame.PtsTicks"/> / <see cref="IAudioBuffer.PtsTicks"/> values are
		/// <b>not</b> represented in this backend — the uncompressed RIFF/AVI container stores
		/// raw stream lengths at a constant sample rate and has no per-frame offset table for
		/// variable timestamps. This is a deliberate deviation from the general encoder
		/// contract, which names each frame's PtsTicks as the timing source; recording that
		/// must honour real per-frame PTS needs a backend over a compressed/seekable
		/// container.</description></item>
	/// <item><description>Video frames are written interleaved with audio buffers in
	/// <c>movi</c> in the order the recorder delivers them.</description></item>
	/// <item><description><see cref="FinalizeAsync"/> writes the <c>idx1</c> index and
	/// patches every size/length field, so the file is only valid after it is awaited.</description></item>
	/// <item><description>Encode calls copy the frame/buffer bytes; ownership stays with
	/// the caller.</description></item>
	/// </list>
	/// Not thread-safe by design — the recorder drives it from a single encode loop.
	/// </summary>
	public sealed class RawMuxingEncoder
		: IMuxingEncoder
	{
		private const uint AVIF_HASINDEX = 0x00000010u;

		private const uint AVIIF_KEYFRAME = 0x00000010u;

		private readonly string outputFilePath;

		private FileStream stream;
		private BinaryWriter writer;

		private bool initialized;
		private bool hasAudio;
		private bool finalized;
		private bool disposed;

		private int width;
		private int height;
		private int frameRate;
		private int bytesPerPixel;
		private uint videoBitCount;

		private int audioSampleRate;
		private int audioChannels;

		private long moviListSizePosition;   // file offset of the movi LIST 'LIST' FourCC
		private long moviFourCcPosition;     // file offset of the movi 'movi' FourCC (idx1 offset base)

		private long avihTotalFramesPosition; // file offset of avih dwTotalFrames
		private long videoStrhLengthPosition; // file offset of video strh dwLength
		private long audioStrhLengthPosition; // file offset of audio strh dwLength (0 when no audio)

		private long videoLengthFrames;
		private long audioLengthSamples;

		private readonly List<IndexEntry> indexEntries = new List<IndexEntry>();

		public RawMuxingEncoder(string outputFilePath)
		{
			if (string.IsNullOrWhiteSpace(outputFilePath))
			{
				throw new ArgumentException("Output file path is required.", nameof(outputFilePath));
			}

			this.outputFilePath = outputFilePath;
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

			if (videoConfig.Width <= 0 || videoConfig.Height <= 0)
			{
				throw new ArgumentOutOfRangeException(
					nameof(videoConfig),
					"Video width and height must be positive.");
			}

			if (videoConfig.FrameRate <= 0)
			{
				throw new ArgumentOutOfRangeException(
					nameof(videoConfig),
					"Video frame rate must be positive.");
			}

			width = videoConfig.Width;
			height = videoConfig.Height;
			frameRate = videoConfig.FrameRate;
			bytesPerPixel = BytesPerPixel(videoConfig.PixelFormat);
			videoBitCount = (uint)(bytesPerPixel * 8);

			if (audioConfig.HasValue)
			{
				if (audioConfig.Value.SampleRate <= 0 || audioConfig.Value.Channels <= 0)
				{
					throw new ArgumentOutOfRangeException(
						nameof(audioConfig),
						"Audio sample rate and channel count must be positive.");
				}

				audioSampleRate = audioConfig.Value.SampleRate;
				audioChannels = audioConfig.Value.Channels;
				hasAudio = true;
			}

			var directory = Path.GetDirectoryName(Path.GetFullPath(outputFilePath));

			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			stream = new FileStream(outputFilePath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
			writer = new BinaryWriter(stream);

			WriteHeaders();

			initialized = true;
			finalized = false;

			return default;
		}

		private void WriteHeaders()
		{
			WriteFourCc("RIFF");
			writer.Write((uint)0); // RIFF size - patched in FinalizeAsync
			WriteFourCc("AVI ");

			long hdrlStart = stream.Position;

			byte[] hdrl = BuildHdrl(
				out long avihTotalFramesInHdrl,
				out long videoStrhLengthInHdrl,
				out long audioStrhLengthInHdrl);

			writer.Write(hdrl);

			// BuildHdrl returns hdrl-buffer-relative patch positions; hdrlStart
			// turns them into absolute file offsets.
			avihTotalFramesPosition = hdrlStart + avihTotalFramesInHdrl;
			videoStrhLengthPosition = hdrlStart + videoStrhLengthInHdrl;
			audioStrhLengthPosition = hasAudio ? hdrlStart + audioStrhLengthInHdrl : 0;

			// LIST movi.
			moviListSizePosition = stream.Position;
			WriteFourCc("LIST");
			writer.Write((uint)0); // LIST size - patched in FinalizeAsync
			moviFourCcPosition = stream.Position;
			WriteFourCc("movi");
		}

		private byte[] BuildHdrl(
			out long avihTotalFramesInHdrl,
			out long videoStrhLengthInHdrl,
			out long audioStrhLengthInHdrl)
		{
			byte[] avih = BuildAvih(out long avihTotalFramesRelative);
			byte[] videoStrl = BuildVideoStrl(out long videoStrhLengthRelative);
			byte[] audioStrl = null;
			long audioStrhLengthRelative = 0;

			if (hasAudio)
			{
				audioStrl = BuildAudioStrl(out audioStrhLengthRelative);
			}

			// The sub-builders return patch offsets WITHIN THEIR OWN SUB-ARRAYS, so
			// re-base them onto this buffer before returning: the hdrl LIST header
			// ('LIST' + size + 'hdrl') is 12 bytes and the avih chunk follows it
			// directly; each strl LIST header ('LIST' + size + 'strl') is 12 bytes
			// before its sub-array.
			const int riffHeaderSize = 12;
			long avihBase = riffHeaderSize;
			long videoStrlBase = avihBase + avih.Length + riffHeaderSize;
			long audioStrlBase = videoStrlBase + videoStrl.Length + riffHeaderSize;

			avihTotalFramesInHdrl = avihBase + avihTotalFramesRelative;
			videoStrhLengthInHdrl = videoStrlBase + videoStrhLengthRelative;
			audioStrhLengthInHdrl = audioStrl != null ? audioStrlBase + audioStrhLengthRelative : 0;

			using var buffer = new MemoryStream();
			using var bw = new BinaryWriter(buffer);

			WriteFourCc(bw, "LIST");
			bw.Write((uint)(
				4 + avih.Length
				+ 8 + 4 + videoStrl.Length
				+ (audioStrl != null ? 8 + 4 + audioStrl.Length : 0)));
			WriteFourCc(bw, "hdrl");
			bw.Write(avih);
			WriteFourCc(bw, "LIST");
			bw.Write((uint)(4 + videoStrl.Length));
			WriteFourCc(bw, "strl");
			bw.Write(videoStrl);
			if (audioStrl != null)
			{
				WriteFourCc(bw, "LIST");
				bw.Write((uint)(4 + audioStrl.Length));
				WriteFourCc(bw, "strl");
				bw.Write(audioStrl);
			}

			return buffer.ToArray();
		}

		private byte[] BuildAvih(out long totalFramesRelative)
		{
			using var buffer = new MemoryStream();
			using var bw = new BinaryWriter(buffer);

			WriteFourCc(bw, "avih");
			bw.Write((uint)56);
			bw.Write((uint)MicroSecPerFrame());
			bw.Write((uint)SuggestedBytesPerSecond());
			bw.Write((uint)0);                 // dwPaddingGranularity
			bw.Write(AVIF_HASINDEX);           // dwFlags
			totalFramesRelative = bw.BaseStream.Position;
			bw.Write((uint)0);                 // dwTotalFrames - patched
			bw.Write((uint)0);                 // dwInitialFrames
			bw.Write((uint)(hasAudio ? 2 : 1)); // dwStreams
			bw.Write((uint)SuggestedBufferSize()); // dwSuggestedBufferSize
			bw.Write((uint)width);             // dwWidth
			bw.Write((uint)height);            // dwHeight
			bw.Write((uint)0);                 // dwReserved[0]
			bw.Write((uint)0);                 // dwReserved[1]
			bw.Write((uint)0);                 // dwReserved[2]
			bw.Write((uint)0);                 // dwReserved[3]

			return buffer.ToArray();
		}

		private byte[] BuildVideoStrl(out long strhLengthRelative)
		{
			int rowSize = width * bytesPerPixel;
			int alignedRow = AlignedRowSize(rowSize, 4);

			using var buffer = new MemoryStream();
			using var bw = new BinaryWriter(buffer);

			WriteFourCc(bw, "strh");
			bw.Write((uint)56);
			WriteFourCc(bw, "vids");
			WriteFourCc(bw, "DIB ");           // fccHandler - uncompressed DIB
			bw.Write((uint)0);                 // dwFlags
			bw.Write((ushort)0);               // wPriority
			bw.Write((ushort)0);               // wLanguage
			bw.Write((uint)0);                 // dwInitialFrames
			bw.Write((uint)1);                 // dwScale
			bw.Write((uint)frameRate);         // dwRate => rate/scale = frames per second (fps)
			bw.Write((uint)0);                 // dwStart
			strhLengthRelative = bw.BaseStream.Position;
			bw.Write((uint)0);                 // dwLength - patched
			bw.Write((uint)(alignedRow * height)); // dwSuggestedBufferSize
			bw.Write(uint.MaxValue);           // dwQuality
			bw.Write((uint)0);                 // dwSampleSize
			bw.Write((short)0);                // rcFrame.left
			bw.Write((short)0);                // rcFrame.top
			bw.Write((short)width);            // rcFrame.right
			bw.Write((short)height);           // rcFrame.bottom

			// strf - BITMAPINFOHEADER.
			WriteFourCc(bw, "strf");
			bw.Write((uint)40);
			bw.Write((uint)40);                // biSize
			bw.Write((int)width);              // biWidth
			bw.Write((uint)(-height));         // biHeight (negative = top-down)
			bw.Write((ushort)1);               // biPlanes
			bw.Write((ushort)videoBitCount);   // biBitCount
			bw.Write((uint)0);                 // biCompression (BI_RGB = 0)
			bw.Write((uint)(alignedRow * height)); // biSizeImage
			bw.Write((int)0);                  // biXPelsPerMeter
			bw.Write((int)0);                  // biYPelsPerMeter
			bw.Write((uint)0);                 // biClrUsed
			bw.Write((uint)0);                 // biClrImportant

			return buffer.ToArray();
		}

		private byte[] BuildAudioStrl(out long strhLengthRelative)
		{
			ushort blockAlign = (ushort)(audioChannels * 2); // 16-bit PCM
			uint bytesPerSecond = (uint)(audioSampleRate * blockAlign);

			using var buffer = new MemoryStream();
			using var bw = new BinaryWriter(buffer);

			WriteFourCc(bw, "strh");
			bw.Write((uint)56);
			WriteFourCc(bw, "auds");
			bw.Write((uint)1);                 // fccHandler
			bw.Write((uint)0);                 // dwFlags
			bw.Write((ushort)0);               // wPriority
			bw.Write((ushort)0);               // wLanguage
			bw.Write((uint)0);                 // dwInitialFrames
			bw.Write((uint)1);                 // dwScale
			bw.Write((uint)audioSampleRate);   // dwRate
			bw.Write((uint)0);                 // dwStart
			strhLengthRelative = bw.BaseStream.Position;
			bw.Write((uint)0);                 // dwLength - patched (sample count)
			bw.Write(bytesPerSecond);          // dwSuggestedBufferSize (1 second)
			bw.Write(uint.MaxValue);           // dwQuality
			bw.Write((uint)blockAlign);        // dwSampleSize
			bw.Write((short)0);                // rcFrame.left
			bw.Write((short)0);                // rcFrame.top
			bw.Write((short)0);                // rcFrame.right
			bw.Write((short)0);                // rcFrame.bottom

			// strf - WAVEFORMATEX.
			WriteFourCc(bw, "strf");
			bw.Write((uint)18);
			bw.Write((ushort)1);               // wFormatTag = WAVE_FORMAT_PCM
			bw.Write((ushort)audioChannels);   // nChannels
			bw.Write((uint)audioSampleRate);   // nSamplesPerSec
			bw.Write(bytesPerSecond);          // nAvgBytesPerSec
			bw.Write(blockAlign);              // nBlockAlign
			bw.Write((ushort)16);              // wBitsPerSample
			bw.Write((ushort)0);               // cbSize

			return buffer.ToArray();
		}

		/// <inheritdoc/>
		public ValueTask EncodeAsync(IVideoFrame frame, CancellationToken ct)
		{
			ThrowIfNotReady();

			if (frame == null)
			{
				return default;
			}

			byte[] chunk = BuildVideoChunk(frame.Data.Span);
			WriteChunk("00db", chunk, AVIIF_KEYFRAME);

			videoLengthFrames++;

			return default;
		}

		private byte[] BuildVideoChunk(ReadOnlySpan<byte> data)
		{
			int rowSize = width * bytesPerPixel;
			int alignedRow = AlignedRowSize(rowSize, 4);
			int sourceStride = height > 0 && data.Length >= height ? data.Length / height : rowSize;
			byte[] chunk = new byte[alignedRow * height];

			for (int y = 0; y < height; y++)
			{
				int sourceOffset = y * sourceStride;

				if (sourceOffset + rowSize > data.Length)
				{
					break;
				}

				data.Slice(sourceOffset, rowSize).CopyTo(chunk.AsSpan(y * alignedRow, rowSize));
			}

			return chunk;
		}

		/// <inheritdoc/>
		public ValueTask EncodeAudioAsync(IAudioBuffer buffer, CancellationToken ct)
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

			if (buffer.Channels != audioChannels || buffer.SampleRate != audioSampleRate)
			{
				throw new InvalidOperationException(
					"Audio buffer format does not match the initialized audio stream.");
			}

			byte[] chunk = BuildAudioChunk(buffer.Samples.Span);
			WriteChunk("01wb", chunk, 0u);

			audioLengthSamples += buffer.FrameCount;

			return default;
		}

		private static byte[] BuildAudioChunk(ReadOnlySpan<float> samples)
		{
			byte[] chunk = new byte[samples.Length * 2];

			for (int i = 0; i < samples.Length; i++)
			{
				float clamped = samples[i];

				if (clamped > 1.0f)
				{
					clamped = 1.0f;
				}
				else if (clamped < -1.0f)
				{
					clamped = -1.0f;
				}

				short value = (short)Math.Round(clamped * short.MaxValue);

				BinaryPrimitives.WriteInt16LittleEndian(chunk.AsSpan(i * 2, 2), value);
			}

			return chunk;
		}

		private void WriteChunk(string fourCc, byte[] payload, uint flags)
		{
			// idx1 offsets are relative to the 'movi' FourCC — the dominant ffmpeg
			// convention, verified against FFmpeg's avienc.c (writer) and avidec.c
			// (reader) and an ffmpeg-generated file — so the first chunk lands at
			// offset 4, not 0.
			long offset = stream.Position - moviFourCcPosition;

			indexEntries.Add(new IndexEntry
			{
				ChunkId = fourCc,
				Flags = flags,
				Offset = (uint)offset,
				Size = (uint)payload.Length,
			});

			WriteFourCc(fourCc);
			writer.Write((uint)payload.Length);
			writer.Write(payload);

			if ((payload.Length & 1) != 0)
			{
				writer.Write((byte)0); // chunk padding to word boundary
			}
		}

		/// <inheritdoc/>
		public ValueTask FinalizeAsync(CancellationToken ct)
		{
			ThrowIfDisposed();

			if (!initialized || finalized)
			{
				return default;
			}

			long moviEnd = stream.Position;
			// The movi LIST size counts everything after its size field: 'movi' + chunks.
			uint moviSize = (uint)(moviEnd - (moviListSizePosition + 8));

			// idx1 - the index (16 bytes per entry).
			WriteFourCc("idx1");
			writer.Write((uint)(indexEntries.Count * 16));

			foreach (IndexEntry entry in indexEntries)
			{
				WriteFourCc(entry.ChunkId);
				writer.Write(entry.Flags);
				writer.Write(entry.Offset);
				writer.Write(entry.Size);
			}

			writer.Flush();
			long fileEnd = stream.Position;

			// Patch the size/length fields now that the file is complete.
			stream.Position = moviListSizePosition + 4; // skip the 'LIST' FourCC to its size field
			writer.Write(moviSize);

			stream.Position = avihTotalFramesPosition;
			writer.Write((uint)videoLengthFrames);

			stream.Position = videoStrhLengthPosition;
			writer.Write((uint)videoLengthFrames);

			if (hasAudio)
			{
				stream.Position = audioStrhLengthPosition;
				writer.Write((uint)audioLengthSamples);
			}

			stream.Position = 4;
			writer.Write((uint)(fileEnd - 8)); // RIFF size

			writer.Flush();
			stream.Flush();

			finalized = true;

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

			try
			{
				if (initialized && !finalized)
				{
					FinalizeAsync(CancellationToken.None).GetAwaiter().GetResult();
				}
			}
			catch
			{
				// Dispose must not throw.
			}

			writer?.Dispose();
			stream?.Dispose();
			writer = null;
			stream = null;

			return default;
		}

		private void ThrowIfDisposed()
		{
			if (disposed)
			{
				throw new ObjectDisposedException(nameof(RawMuxingEncoder));
			}
		}

		private void ThrowIfNotReady()
		{
			ThrowIfDisposed();

			if (!initialized)
			{
				throw new InvalidOperationException("Encoder is not initialized.");
			}

			if (finalized)
			{
				throw new InvalidOperationException("Encoder is already finalized.");
			}
		}

		private uint MicroSecPerFrame()
		{
			return (uint)Math.Max(1L, (long)Math.Round(1_000_000.0 / frameRate));
		}

		private uint SuggestedBytesPerSecond()
		{
			long videoBytes = (long)AlignedRowSize(width * bytesPerPixel, 4) * height * frameRate;
			long audioBytes = hasAudio ? (long)audioSampleRate * audioChannels * 2 : 0;

			return (uint)Math.Min(int.MaxValue, videoBytes + audioBytes);
		}

		private uint SuggestedBufferSize()
		{
			return (uint)(AlignedRowSize(width * bytesPerPixel, 4) * height);
		}

		private static int BytesPerPixel(PixelFormat format)
		{
			switch (format)
			{
				case PixelFormat.RGB24:
				case PixelFormat.BGR24:
					return 3;
				case PixelFormat.RGBA32:
				case PixelFormat.BGRA32:
					return 4;
				default:
					return 4;
			}
		}

		private static int AlignedRowSize(int rowSize, int alignment)
		{
			return (rowSize + (alignment - 1)) & ~(alignment - 1);
		}

		private void WriteFourCc(string fourCc)
		{
			WriteFourCc(writer, fourCc);
		}

		private static void WriteFourCc(BinaryWriter target, string value)
		{
			for (int i = 0; i < 4; i++)
			{
				target.Write(i < value.Length ? (byte)value[i] : (byte)0);
			}
		}

		private struct IndexEntry
		{
			public string ChunkId;

			public uint Flags;

			public uint Offset;

			public uint Size;
		}
	}
}
