using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.ScreenRecording;
using HereticalSolutions.ScreenRecording.Encoder.Raw;

using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Encoder.Raw.Tests
{
	/// <summary>
	/// Headless byte-level tests for the uncompressed RIFF/AVI encoder: the tests
	/// write a real file and parse its container structure, so a structurally wrong
	/// container fails here rather than silently. The parser walks the file's chunk
	/// structure independently and reads the patched header numbers (frame/sample
	/// counts, stream rates) at their spec-defined positions, so a patch landing on
	/// the wrong offset fails instead of passing circularly.
	/// </summary>
	[TestFixture]
	public class RawMuxingEncoderTests
	{
		private string directory;

		[SetUp]
		public void SetUp()
		{
			directory = Path.Combine(Path.GetTempPath(), "rawenc-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
		}

		[TearDown]
		public void TearDown()
		{
			try
			{
				Directory.Delete(directory, recursive: true);
			}
			catch
			{
			}
		}

		private string PathFor(string name) => Path.Combine(directory, name);

		private static EncoderConfig VideoConfig(
			int width = 4,
			int height = 4,
			int fps = 30,
			PixelFormat format = PixelFormat.BGRA32)
		{
			return new EncoderConfig(width, height, fps, VideoCodec.VP9, format, 0, false, 0);
		}

		[Test]
		public async Task VideoOnly_WritesAStructurallyCorrectRiffAviContainer()
		{
			string path = PathFor("video.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(VideoConfig(), CancellationToken.None);

			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 333_333), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 666_666), CancellationToken.None);

			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			byte[] bytes = File.ReadAllBytes(path);
			Avi parsed = Avi.Parse(bytes);

			Assert.AreEqual("RIFF", parsed.RiffFourCc);
			Assert.AreEqual("AVI ", parsed.Form);
			Assert.AreEqual(bytes.Length - 8, parsed.RiffSize, "The RIFF size must cover the whole file minus the 8-byte RIFF header.");
			Assert.AreEqual(1, parsed.StreamCount, "A video-only file must declare a single stream.");
			Assert.AreEqual("vids", parsed.VideoStreamType);
			Assert.AreEqual(3, parsed.VideoFrameChunkCount, "Three encoded frames must produce three 00db chunks.");
			Assert.AreEqual(3, parsed.IndexEntries.Count, "Every chunk must be indexed in idx1.");
			Assert.IsTrue(File.Exists(path));
		}

		[Test]
		public async Task VideoChunkPayload_IsDwordAlignedAndMatchesFrameBytes()
		{
			string path = PathFor("align.avi");

			// 3x3 RGB24 => row = 9 bytes; AVI rows must pad to 12 (4-byte alignment).
			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(VideoConfig(3, 3, 30, PixelFormat.RGB24), CancellationToken.None);

			byte[] pixels = new byte[3 * 9];
			for (int i = 0; i < pixels.Length; i++)
			{
				pixels[i] = (byte)(i + 1);
			}

			await encoder.EncodeAsync(new Frame(3, 3, PixelFormat.RGB24, stride: 9, pts: 0, data: pixels), CancellationToken.None);
			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			Avi parsed = Avi.Parse(File.ReadAllBytes(path));

			Assert.AreEqual(1, parsed.VideoFrameChunkCount);
			Assert.AreEqual(12 * 3, parsed.VideoChunkSizes[0], "Each RGB24 row must be padded to a 4-byte boundary (3 rows x 12 bytes).");
			Assert.AreEqual(24, parsed.VideoBitmapBitCount, "RGB24 must map to a 24-bit BI_RGB bitmap.");
			Assert.AreEqual("DIB ", parsed.VideoHandler);
		}

		[Test]
		public async Task VideoAudio_WritesTwoStreamsAndInterleavedChunks()
		{
			string path = PathFor("av.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(
				VideoConfig(),
				new AudioEncoderConfig(48_000, 2, AudioCodec.PCM, 0),
				CancellationToken.None);

			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);
			await encoder.EncodeAudioAsync(new Buffer(48_000, 2, frameCount: 160, pts: 0), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 333_333), CancellationToken.None);
			await encoder.EncodeAudioAsync(new Buffer(48_000, 2, frameCount: 160, pts: 3_333_333), CancellationToken.None);

			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			Avi parsed = Avi.Parse(File.ReadAllBytes(path));

			Assert.AreEqual(2, parsed.StreamCount, "A video+audio file must declare two streams.");
			Assert.AreEqual("vids", parsed.VideoStreamType);
			Assert.AreEqual("auds", parsed.AudioStreamType);
			Assert.AreEqual(2, parsed.VideoFrameChunkCount);
			Assert.AreEqual(2, parsed.AudioChunkCount, "Each audio buffer must produce one 01wb chunk.");
			Assert.AreEqual(1, parsed.WaveFormatTag, "Audio must be uncompressed PCM (WAVE_FORMAT_PCM = 1).");
			Assert.AreEqual(2, parsed.AudioChannels);
			Assert.AreEqual(48_000u, parsed.AudioSampleRate);
			Assert.AreEqual(16, parsed.AudioBitsPerSample);
			Assert.AreEqual(4, parsed.AudioBlockAlign, "Stereo 16-bit PCM must have a 4-byte block align.");
			Assert.AreEqual(320u * 2, parsed.AudioChunkSizes[0], "160 stereo frames at 16-bit must be 640 bytes.");
		}

		[Test]
		public async Task IndexEntries_PointAtRealChunkOffsetsAndSizes()
		{
			string path = PathFor("idx.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(VideoConfig(), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 333_333), CancellationToken.None);
			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			Avi parsed = Avi.Parse(File.ReadAllBytes(path));

			Assert.AreEqual(2, parsed.MoviChunkCount);
			Assert.AreEqual(2, parsed.IndexEntries.Count);

			// Non-circular base check: idx1 offsets are relative to the 'movi'
			// FourCC (the dominant ffmpeg convention), so the first chunk — which
			// sits directly after the 'movi' FourCC — must carry offset 4.
			Assert.AreEqual(4u, parsed.IndexEntries[0].Offset, "The first movi chunk sits directly after the 'movi' FourCC, so its idx1 offset must be 4.");

			foreach (IndexEntry entry in parsed.IndexEntries)
			{
				Assert.AreEqual(0u, entry.Offset & 1u, "Index offsets must be word aligned.");
				long absolute = parsed.MoviFourCcPosition + entry.Offset;
				Assert.AreEqual(entry.ChunkId, Avi.FourCcAt(parsed.Bytes, absolute), "The index entry must name the chunk at its offset.");
				Assert.AreEqual(entry.Size, Avi.UInt32At(parsed.Bytes, absolute + 4), "The index entry size must match the chunk header size.");
				Assert.AreEqual(0x10u, entry.Flags, "Video chunks must be flagged as key frames.");
				Assert.IsTrue(
					parsed.MoviChunks.Any(chunk => chunk.Id == entry.ChunkId && chunk.Position == absolute && chunk.Size == entry.Size),
					"Each index entry must resolve to a chunk walked independently from the movi LIST structure.");
			}
		}

		[Test]
		public async Task HeaderLengthPatches_LandOnTheirRealAvihAndStrhFields()
		{
			string path = PathFor("patch.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(VideoConfig(), CancellationToken.None);

			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 333_333), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 666_666), CancellationToken.None);

			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			Avi parsed = Avi.Parse(File.ReadAllBytes(path));

			// Read back the patched header numbers at their spec-defined positions
			// (found by walking the container, not by re-deriving the writer's patch
			// positions): a patch landing on the wrong offset leaves these at 0.
			Assert.AreEqual(3u, parsed.AvihTotalFrames, "avih.dwTotalFrames must be patched to the encoded frame count.");
			Assert.AreEqual(3u, parsed.VideoStrhLength, "The video strh.dwLength must be patched to the encoded frame count.");

			// The neighbouring avih cells must keep their real values: a mis-based
			// dwTotalFrames patch clobbers dwMaxBytesPerSec, and a mis-based
			// strh.dwLength patch clobbers dwInitialFrames.
			Assert.AreEqual(1920u, parsed.AvihMaxBytesPerSec, "avih.dwMaxBytesPerSec must survive the dwTotalFrames patch (16-byte aligned rows x 4 rows x 30 fps).");
			Assert.AreEqual(0u, parsed.AvihInitialFrames, "avih.dwInitialFrames must survive the strh.dwLength patch.");
		}

		[Test]
		public async Task AudioHeaderLengthPatches_LandOnTheirRealStrhFieldsWithoutColliding()
		{
			string path = PathFor("patchav.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(
				VideoConfig(),
				new AudioEncoderConfig(48_000, 2, AudioCodec.PCM, 0),
				CancellationToken.None);

			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);
			await encoder.EncodeAudioAsync(new Buffer(48_000, 2, frameCount: 160, pts: 0), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 333_333), CancellationToken.None);
			await encoder.EncodeAudioAsync(new Buffer(48_000, 2, frameCount: 160, pts: 3_333_333), CancellationToken.None);

			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			Avi parsed = Avi.Parse(File.ReadAllBytes(path));

			Assert.AreEqual(2u, parsed.AvihTotalFrames, "avih.dwTotalFrames must be patched to the encoded frame count.");
			Assert.AreEqual(2u, parsed.VideoStrhLength, "The video strh.dwLength must be patched at the video strh's real offset.");
			Assert.AreEqual(320u, parsed.AudioStrhLength, "The audio strh.dwLength must be patched at the audio strh's real offset (2 x 160-sample buffers).");
			Assert.AreNotEqual(parsed.VideoStrhLength, parsed.AudioStrhLength, "The two dwLength patches must land on distinct strh chunks, not collide in one cell.");
		}

		[Test]
		public async Task VideoStreamRate_ReadsBackAsFramesPerSecond()
		{
			string path = PathFor("rate.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(VideoConfig(4, 4, 25), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);
			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			Avi parsed = Avi.Parse(File.ReadAllBytes(path));

			Assert.AreEqual(1u, parsed.VideoStrhScale);
			Assert.AreEqual(25u, parsed.VideoStrhRate);
			Assert.AreEqual(
				25.0,
				(double)parsed.VideoStrhRate / parsed.VideoStrhScale,
				"The video strh rate/scale must equal the configured frame rate (frames per second).");
		}

		[Test]
		public async Task AudioStreamRate_ReadsBackAsSamplesPerSecond()
		{
			string path = PathFor("rateav.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(
				VideoConfig(),
				new AudioEncoderConfig(48_000, 2, AudioCodec.PCM, 0),
				CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);
			await encoder.FinalizeAsync(CancellationToken.None);
			await encoder.DisposeAsync();

			Avi parsed = Avi.Parse(File.ReadAllBytes(path));

			Assert.AreEqual(1u, parsed.AudioStrhScale);
			Assert.AreEqual(48_000u, parsed.AudioStrhRate);
			Assert.AreEqual(
				48_000.0,
				(double)parsed.AudioStrhRate / parsed.AudioStrhScale,
				"The audio strh rate/scale must equal the configured sample rate (samples per second).");
		}

		[Test]
		public async Task EncodeBeforeInitialize_Throws()
		{
			var encoder = new RawMuxingEncoder(PathFor("x.avi"));

			Assert.ThrowsAsync<InvalidOperationException>(async () =>
				await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None));

			await encoder.DisposeAsync();
		}

		[Test]
		public async Task FinalizeTwice_IsIdempotent()
		{
			string path = PathFor("idem.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(VideoConfig(), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);

			await encoder.FinalizeAsync(CancellationToken.None);
			long afterFirst = new FileInfo(path).Length;

			await encoder.FinalizeAsync(CancellationToken.None);
			long afterSecond = new FileInfo(path).Length;

			Assert.AreEqual(afterFirst, afterSecond, "A second finalize must not append another index.");
			await encoder.DisposeAsync();
		}

		[Test]
		public async Task DisposeWithoutFinalize_ProducesAValidFinalizedFile()
		{
			string path = PathFor("drop.avi");

			var encoder = new RawMuxingEncoder(path);
			await encoder.InitializeAsync(VideoConfig(), CancellationToken.None);
			await encoder.EncodeAsync(new Frame(4, 4, PixelFormat.BGRA32, stride: 16, pts: 0), CancellationToken.None);

			await encoder.DisposeAsync();

			Assert.DoesNotThrow(() => Avi.Parse(File.ReadAllBytes(path)), "Dispose must finalize a dropped recording into a valid file.");
		}

		[Test]
		public async Task EncodeAudioWithoutAudioStream_Throws()
		{
			var encoder = new RawMuxingEncoder(PathFor("naudio.avi"));
			await encoder.InitializeAsync(VideoConfig(), CancellationToken.None);

			Assert.ThrowsAsync<InvalidOperationException>(async () =>
				await encoder.EncodeAudioAsync(new Buffer(48_000, 2, 160, 0), CancellationToken.None));

			await encoder.DisposeAsync();
		}

		[Test]
		public async Task AudioFormatMismatch_Throws()
		{
			var encoder = new RawMuxingEncoder(PathFor("mismatch.avi"));
			await encoder.InitializeAsync(
				VideoConfig(),
				new AudioEncoderConfig(48_000, 2, AudioCodec.PCM, 0),
				CancellationToken.None);

			Assert.ThrowsAsync<InvalidOperationException>(async () =>
				await encoder.EncodeAudioAsync(new Buffer(44_100, 1, 160, 0), CancellationToken.None));

			await encoder.DisposeAsync();
		}

		[Test]
		public void Constructor_RejectsEmptyPath()
		{
			Assert.Throws<ArgumentException>(() => new RawMuxingEncoder("  "));
		}

		[Test]
		public void Factory_RejectsEmptyPathAndCreatesNewInstances()
		{
			var factory = new RawMuxingEncoderFactory();

			Assert.Throws<ArgumentException>(() => factory.Create(null));

			IMuxingEncoder first = factory.Create(PathFor("a.avi"));
			IMuxingEncoder second = factory.Create(PathFor("b.avi"));

			Assert.IsInstanceOf<RawMuxingEncoder>(first);
			Assert.IsInstanceOf<RawMuxingEncoder>(second);
			Assert.AreNotSame(first, second, "Each Create call must return a fresh encoder.");
		}

		[Test]
		public void Factory_IsAssignableToTheContract()
		{
			Assert.IsTrue(typeof(IMuxingEncoderFactory).IsAssignableFrom(typeof(RawMuxingEncoderFactory)));
			Assert.IsTrue(typeof(IMuxingEncoder).IsAssignableFrom(typeof(RawMuxingEncoder)));
		}

		[Test]
		public void Capabilities_ReportNoCompressedCodecHonestly()
		{
			var caps = new RawRecordingCapabilities();

			Assert.IsTrue(caps.IsSupported);
			Assert.IsTrue(caps.SupportsPause);
			Assert.AreEqual(0, caps.Codecs.Count, "The uncompressed backend implements no compressed codec, so the codec list must be empty.");
			CollectionAssert.Contains(caps.AudioCodecs, AudioCodec.PCM);
			CollectionAssert.DoesNotContain(caps.AudioCodecs, AudioCodec.AAC);
			CollectionAssert.DoesNotContain(caps.AudioCodecs, AudioCodec.Opus);
			CollectionAssert.AreEquivalent(
				new[] { RecordingMode.VideoOnly, RecordingMode.VideoAudio },
				caps.Modes);
			Assert.AreEqual(0, caps.Sources.Count, "This backend is not a capture source.");
			Assert.IsFalse(caps.CanCaptureScreen);
			Assert.IsFalse(caps.CanCaptureAudio);
			StringAssert.Contains("Uncompressed", caps.Implementation);
			StringAssert.Contains("no compressed video codec", caps.Limitations);
		}

		private sealed class Frame : IVideoFrame
		{
			private readonly byte[] data;

			public Frame(int width, int height, PixelFormat format, int stride, long pts, byte[] data = null)
			{
				Width = width;
				Height = height;
				Format = format;
				StrideBytes = stride;
				PtsTicks = pts;
				this.data = data ?? new byte[stride * height];
			}

			public int Width { get; }

			public int Height { get; }

			public PixelFormat Format { get; }

			public int StrideBytes { get; }

			public long PtsTicks { get; }

			public TimeBase TimeBase => TimeBase.Default;

			public ReadOnlyMemory<byte> Data => data;

			public void Dispose()
			{
			}
		}

		private sealed class Buffer : IAudioBuffer
		{
			public Buffer(int sampleRate, int channels, int frameCount, long pts)
			{
				SampleRate = sampleRate;
				Channels = channels;
				FrameCount = frameCount;
				PtsTicks = pts;
				Samples = new float[frameCount * channels];
			}

			public int SampleRate { get; }

			public int Channels { get; }

			public int FrameCount { get; }

			public long PtsTicks { get; }

			public TimeBase TimeBase => TimeBase.Default;

			public ReadOnlyMemory<float> Samples { get; }

			public void Dispose()
			{
			}
		}

		private readonly struct IndexEntry
		{
			public IndexEntry(string chunkId, uint flags, uint offset, uint size)
			{
				ChunkId = chunkId;
				Flags = flags;
				Offset = offset;
				Size = size;
			}

			public readonly string ChunkId;

			public readonly uint Flags;

			public readonly uint Offset;

			public readonly uint Size;
		}

		private sealed class Avi
		{
			public byte[] Bytes;

			public string RiffFourCc;

			public uint RiffSize;

			public string Form;

			public int StreamCount;

			public string VideoStreamType;

			public string AudioStreamType;

			public string VideoHandler;

			public int VideoBitmapBitCount;

			public int VideoFrameChunkCount;

			public int AudioChunkCount;

			public int MoviChunkCount;

			public long MoviFourCcPosition;

			public int WaveFormatTag;

			public int AudioChannels;

			public uint AudioSampleRate;

			public int AudioBitsPerSample;

			public int AudioBlockAlign;

			public uint AvihMaxBytesPerSec;

			public uint AvihTotalFrames;

			public uint AvihInitialFrames;

			public uint VideoStrhScale;

			public uint VideoStrhRate;

			public uint VideoStrhLength;

			public uint AudioStrhScale;

			public uint AudioStrhRate;

			public uint AudioStrhLength;

			public readonly List<uint> VideoChunkSizes = new List<uint>();

			public readonly List<uint> AudioChunkSizes = new List<uint>();

			public readonly List<(string Id, long Position, uint Size)> MoviChunks = new List<(string, long, uint)>();

			public readonly List<IndexEntry> IndexEntries = new List<IndexEntry>();

			public static string FourCcAt(byte[] bytes, long offset)
			{
				return Encoding.ASCII.GetString(bytes, (int)offset, 4);
			}

			public static uint UInt32At(byte[] bytes, long offset)
			{
				return BitConverter.ToUInt32(bytes, (int)offset);
			}

			public static Avi Parse(byte[] bytes)
			{
				var avi = new Avi { Bytes = bytes };

				avi.RiffFourCc = FourCcAt(bytes, 0);
				Assert.AreEqual("RIFF", avi.RiffFourCc);
				avi.RiffSize = UInt32At(bytes, 4);
				avi.Form = FourCcAt(bytes, 8);

				long moviListStart = -1;

				// Walk top-level chunks: hdrl LIST, movi LIST, idx1.
				long pos = 12;
				while (pos + 8 <= bytes.Length)
				{
					string id = FourCcAt(bytes, pos);
					uint size = UInt32At(bytes, pos + 4);

					if (id == "LIST")
					{
						string listType = FourCcAt(bytes, pos + 8);

						if (listType == "hdrl")
						{
							ParseHdrl(bytes, pos + 12, pos + 8 + size, avi);
						}
						else if (listType == "movi")
						{
							moviListStart = pos;
							avi.MoviFourCcPosition = pos + 8;
							ParseMovi(bytes, pos + 12, pos + 8 + size, avi);
						}
					}
					else if (id == "idx1")
					{
						Assert.GreaterOrEqual(moviListStart, 0, "idx1 must follow a movi LIST.");
						ParseIdx1(bytes, pos + 8, pos + 8 + size, avi);
					}

					pos = pos + 8 + size + (size & 1);
				}

				return avi;
			}

			private static void ParseHdrl(byte[] bytes, long start, long end, Avi avi)
			{
				long pos = start;
				while (pos + 8 <= end)
				{
					string id = FourCcAt(bytes, pos);
					uint size = UInt32At(bytes, pos + 4);

					if (id == "avih")
					{
						// avih data layout (spec offsets from the chunk's data start):
						// dwMicroSecPerFrame +0, dwMaxBytesPerSec +4, dwPaddingGranularity +8,
						// dwFlags +12, dwTotalFrames +16, dwInitialFrames +20, dwStreams +24.
						long data = pos + 8;
						avi.AvihMaxBytesPerSec = UInt32At(bytes, data + 4);
						avi.AvihTotalFrames = UInt32At(bytes, data + 16);
						avi.AvihInitialFrames = UInt32At(bytes, data + 20);
						avi.StreamCount = (int)UInt32At(bytes, data + 24);
					}
					else if (id == "LIST")
					{
						string type = FourCcAt(bytes, pos + 8);
						if (type == "strl")
						{
							ParseStrl(bytes, pos + 12, pos + 8 + size, avi);
						}
					}

					pos = pos + 8 + size + (size & 1);
				}
			}

			private static void ParseStrl(byte[] bytes, long start, long end, Avi avi)
			{
				string streamType = null;
				long pos = start;
				long strfPos = -1;
				uint strfSize = 0;

				while (pos + 8 <= end)
				{
					string id = FourCcAt(bytes, pos);
					uint size = UInt32At(bytes, pos + 4);

					if (id == "strh")
					{
						streamType = FourCcAt(bytes, pos + 8);

						// strh data layout (spec offsets from the chunk's data start):
						// fccType +0, fccHandler +4, dwFlags +8, wPriority +12, wLanguage +14,
						// dwInitialFrames +16, dwScale +20, dwRate +24, dwStart +28, dwLength +32.
						long data = pos + 8;
						uint scale = UInt32At(bytes, data + 20);
						uint rate = UInt32At(bytes, data + 24);
						uint length = UInt32At(bytes, data + 32);

						if (streamType == "vids")
						{
							avi.VideoStrhScale = scale;
							avi.VideoStrhRate = rate;
							avi.VideoStrhLength = length;
						}
						else if (streamType == "auds")
						{
							avi.AudioStrhScale = scale;
							avi.AudioStrhRate = rate;
							avi.AudioStrhLength = length;
						}
					}
					else if (id == "strf")
					{
						strfPos = pos + 8;
						strfSize = size;
					}

					pos = pos + 8 + size + (size & 1);
				}

				if (streamType == "vids")
				{
					avi.VideoStreamType = streamType;
					if (strfPos >= 0)
					{
						avi.VideoBitmapBitCount = BitConverter.ToUInt16(bytes, (int)strfPos + 14);
					}
					// handler sits at strh+8+4.
					avi.VideoHandler = FourCcAt(bytes, start + 8 + 4);
				}
				else if (streamType == "auds")
				{
					avi.AudioStreamType = streamType;
					if (strfPos >= 0)
					{
						avi.WaveFormatTag = BitConverter.ToUInt16(bytes, (int)strfPos + 0);
						avi.AudioChannels = BitConverter.ToUInt16(bytes, (int)strfPos + 2);
						avi.AudioSampleRate = BitConverter.ToUInt32(bytes, (int)strfPos + 4);
						avi.AudioBlockAlign = BitConverter.ToUInt16(bytes, (int)strfPos + 12);
						avi.AudioBitsPerSample = BitConverter.ToUInt16(bytes, (int)strfPos + 14);
					}
				}
			}

			private static void ParseMovi(byte[] bytes, long start, long end, Avi avi)
			{
				long pos = start;
				while (pos + 8 <= end)
				{
					string id = FourCcAt(bytes, pos);
					uint size = UInt32At(bytes, pos + 4);

					if (id == "00db")
					{
						avi.VideoFrameChunkCount++;
						avi.VideoChunkSizes.Add(size);
					}
					else if (id == "01wb")
					{
						avi.AudioChunkCount++;
						avi.AudioChunkSizes.Add(size);
					}

					avi.MoviChunks.Add((id, pos, size));
					avi.MoviChunkCount++;
					pos = pos + 8 + size + (size & 1);
				}
			}

			private static void ParseIdx1(byte[] bytes, long start, long end, Avi avi)
			{
				long pos = start;
				while (pos + 16 <= end)
				{
					string chunkId = FourCcAt(bytes, pos);
					uint flags = UInt32At(bytes, pos + 4);
					uint offset = UInt32At(bytes, pos + 8);
					uint size = UInt32At(bytes, pos + 12);

					avi.IndexEntries.Add(new IndexEntry(chunkId, flags, offset, size));
					pos += 16;
				}
			}
		}
	}
}
