using System;
using System.IO;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>
	/// Behavioral tests for the pure-managed PCM WAV decoder: CanDecode gating,
	/// 16/24/32-bit round-trips, stereo interleaving, chunk word-alignment, and
	/// every documented rejection/error path.
	/// </summary>
	[TestFixture]
	public class WavDecoderTests
	{
		private string tempDir;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "audio-core-wav-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		private string Path_(string name) => Path.Combine(tempDir, name);

		private static void WritePcmWav(string path, ushort channels, uint sampleRate, ushort bitsPerSample, int[] pcmValues)
		{
			int bytesPerSample = bitsPerSample / 8;
			int dataLength = pcmValues.Length * bytesPerSample;

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952); // RIFF
				w.Write((uint)(36 + dataLength));
				w.Write(0x57415645); // WAVE
				w.Write(0x20746D66); // "fmt "
				w.Write((uint)16);
				w.Write((ushort)1); // PCM
				w.Write(channels);
				w.Write(sampleRate);
				w.Write((uint)(sampleRate * bytesPerSample * channels));
				w.Write((ushort)(bytesPerSample * channels));
				w.Write(bitsPerSample);
				w.Write(0x61746164); // "data"
				w.Write((uint)dataLength);
				foreach (int value in pcmValues)
				{
					switch (bitsPerSample)
					{
						case 16:
							w.Write(unchecked((short)value));
							break;
						case 24:
							w.Write((byte)(value & 0xFF));
							w.Write((byte)((value >> 8) & 0xFF));
							w.Write((byte)((value >> 16) & 0xFF));
							break;
						case 32:
							w.Write(value);
							break;
					}
				}
			}
		}

		// ---------- CanDecode ----------

		[Test]
		public void CanDecode_AcceptsValidPcmWav()
		{
			string path = Path_("valid.wav");
			WritePcmWav(path, 1, 44100, 16, new[] { 0, 16384, -16384 });
			Assert.That(new WavDecoder().CanDecode(path), Is.True);
		}

		[Test]
		public void CanDecode_ExtensionIsCaseInsensitive()
		{
			string path = Path_("valid.WAV");
			WritePcmWav(path, 1, 44100, 16, new[] { 0 });
			Assert.That(new WavDecoder().CanDecode(path), Is.True);
		}

		[Test]
		public void CanDecode_RejectsWrongExtensionMissingFileAndEmptyPath()
		{
			var decoder = new WavDecoder();
			string path = Path_("valid.wav");
			WritePcmWav(path, 1, 44100, 16, new[] { 0 });

			Assert.That(decoder.CanDecode(Path_("other.mp3")), Is.False);
			Assert.That(decoder.CanDecode(Path_("missing.wav")), Is.False);
			Assert.That(decoder.CanDecode(null), Is.False);
			Assert.That(decoder.CanDecode(string.Empty), Is.False);
		}

		[Test]
		public void CanDecode_RejectsNonRiffAndNonWave()
		{
			string notRiff = Path_("not-riff.wav");
			File.WriteAllBytes(notRiff, new byte[] { (byte)'X', (byte)'X', (byte)'X', (byte)'X', 0, 0, 0, 0, (byte)'Y', (byte)'Y', (byte)'Y', (byte)'Y' });

			string notWave = Path_("not-wave.wav");
			using (var fs = new FileStream(notWave, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952);
				w.Write((uint)4);
				w.Write(0x58585858); // "XXXX" instead of "WAVE"
			}

			Assert.That(new WavDecoder().CanDecode(notRiff), Is.False);
			Assert.That(new WavDecoder().CanDecode(notWave), Is.False);
		}

		[Test]
		public void CanDecode_RejectsFloatFormatUnsupportedBitDepthAndZeroChannels()
		{
			Assert.That(CanDecodeWithFmt(3, 1, 44100, 16), Is.False, "IEEE float (format 3) must be rejected");
			Assert.That(CanDecodeWithFmt(1, 1, 44100, 8), Is.False, "8-bit must be rejected");
			Assert.That(CanDecodeWithFmt(1, 1, 44100, 64), Is.False, "64-bit must be rejected");
			Assert.That(CanDecodeWithFmt(1, 0, 44100, 16), Is.False, "zero channels must be rejected");
			Assert.That(CanDecodeWithFmt(1, 1, 0, 16), Is.False, "zero sample rate must be rejected");
		}

		private bool CanDecodeWithFmt(ushort audioFormat, ushort channels, uint sampleRate, ushort bits)
		{
			string path = Path_("fmt-" + audioFormat + "-" + channels + "-" + sampleRate + "-" + bits + ".wav");
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				int dataLength = 4;
				w.Write(0x46464952);
				w.Write((uint)(36 + dataLength));
				w.Write(0x57415645);
				w.Write(0x20746D66);
				w.Write((uint)16);
				w.Write(audioFormat);
				w.Write(channels);
				w.Write(sampleRate);
				w.Write((uint)(sampleRate * (bits / 8) * channels));
				w.Write((ushort)((bits / 8) * channels));
				w.Write(bits);
				w.Write(0x61746164);
				w.Write((uint)dataLength);
				w.Write(new byte[] { 0, 0, 0, 0 });
			}
			return new WavDecoder().CanDecode(path);
		}

		[Test]
		public void CanDecode_RejectsEmptyDataChunk()
		{
			string path = Path_("empty-data.wav");
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952);
				w.Write((uint)20);
				w.Write(0x57415645);
				w.Write(0x20746D66);
				w.Write((uint)16);
				w.Write((ushort)1);
				w.Write((ushort)1);
				w.Write((uint)44100);
				w.Write((uint)44100);
				w.Write((ushort)2);
				w.Write((ushort)16);
				w.Write(0x61746164);
				w.Write((uint)0);
			}
			Assert.That(new WavDecoder().CanDecode(path), Is.False);
		}

		// ---------- Decode round-trips ----------

		[Test]
		public void Decode_16BitMono_RoundTripsExactValues()
		{
			string path = Path_("mono16.wav");
			int[] values = { 0, 16384, -16384, 32767, -32768 };
			WritePcmWav(path, 1, 44100, 16, values);

			IBufferContent content = new WavDecoder().Decode(path);

			Assert.That(content.Samples, Has.Length.EqualTo(5));
			for (int i = 0; i < values.Length; i++)
				Assert.That(content.Samples[i], Is.EqualTo(values[i] / 32768.0f));

			Assert.That(content.Format.SampleRate, Is.EqualTo(44100));
			Assert.That(content.Format.Channels, Is.EqualTo(1));
			Assert.That(content.Format.BitDepth, Is.EqualTo(16));
			Assert.That(content.Format.DataSize, Is.EqualTo(5 * sizeof(float)));
			Assert.That(content.Duration.TotalSeconds, Is.EqualTo(5.0 / 44100.0).Within(1e-6));
		}

		[Test]
		public void Decode_24BitMono_SignExtendsAndNormalizes()
		{
			string path = Path_("mono24.wav");
			int[] values = { 0, 4194304, -4194304, 8388607, -8388608, 1 };
			WritePcmWav(path, 1, 48000, 24, values);

			IBufferContent content = new WavDecoder().Decode(path);

			Assert.That(content.Samples, Has.Length.EqualTo(6));
			Assert.That(content.Samples[1], Is.EqualTo(0.5f));
			Assert.That(content.Samples[2], Is.EqualTo(-0.5f));
			Assert.That(content.Samples[3], Is.EqualTo(8388607 / 8388608.0f));
			Assert.That(content.Samples[4], Is.EqualTo(-1.0f));
			Assert.That(content.Samples[5], Is.EqualTo(1.0f / 8388608.0f));
			Assert.That(content.Format.BitDepth, Is.EqualTo(24));
			Assert.That(content.Format.SampleRate, Is.EqualTo(48000));
		}

		[Test]
		public void Decode_32BitMono_RoundTripsExactValues()
		{
			string path = Path_("mono32.wav");
			int[] values = { 0, 1073741824, -1073741824, 2147483647, -2147483648 };
			WritePcmWav(path, 1, 44100, 32, values);

			IBufferContent content = new WavDecoder().Decode(path);

			Assert.That(content.Samples, Has.Length.EqualTo(5));
			Assert.That(content.Samples[1], Is.EqualTo(0.5f));
			Assert.That(content.Samples[2], Is.EqualTo(-0.5f));
			Assert.That(content.Samples[3], Is.EqualTo(2147483647 / 2147483648.0f));
			Assert.That(content.Samples[4], Is.EqualTo(-1.0f));
			Assert.That(content.Format.BitDepth, Is.EqualTo(32));
		}

		[Test]
		public void Decode_Stereo_InterleavesFrameMajor()
		{
			string path = Path_("stereo16.wav");
			// Frames: (L, R) = (16384, -16384), (32767, 0)
			WritePcmWav(path, 2, 44100, 16, new[] { 16384, -16384, 32767, 0 });

			IBufferContent content = new WavDecoder().Decode(path);

			Assert.That(content.Samples, Has.Length.EqualTo(4));
			Assert.That(content.Samples[0], Is.EqualTo(0.5f));
			Assert.That(content.Samples[1], Is.EqualTo(-0.5f));
			Assert.That(content.Samples[2], Is.EqualTo(32767 / 32768.0f));
			Assert.That(content.Samples[3], Is.EqualTo(0f));
			Assert.That(content.Format.Channels, Is.EqualTo(2));
			Assert.That(content.Duration.TotalSeconds, Is.EqualTo(2.0 / 44100.0).Within(1e-6));
		}

		[Test]
		public void Decode_SkipsOddSizedChunksWithWordAlignment()
		{
			string path = Path_("odd-chunks.wav");
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				// RIFF/WAVE + odd-sized "LIST" chunk (5 payload bytes + 1 pad) before fmt
				w.Write(0x46464952);
				w.Write((uint)(4 + 8 + 6 + 8 + 16 + 8 + 2));
				w.Write(0x57415645);
				w.Write(0x5453494C); // "LIST"
				w.Write((uint)5);
				w.Write(new byte[] { 1, 2, 3, 4, 5 });
				w.Write((byte)0); // word-alignment pad
				w.Write(0x20746D66);
				w.Write((uint)16);
				w.Write((ushort)1);
				w.Write((ushort)1);
				w.Write((uint)44100);
				w.Write((uint)44100);
				w.Write((ushort)2);
				w.Write((ushort)16);
				w.Write(0x61746164);
				w.Write((uint)2);
				w.Write(unchecked((short)16384));
			}

			var decoder = new WavDecoder();
			Assert.That(decoder.CanDecode(path), Is.True);
			IBufferContent content = decoder.Decode(path);
			Assert.That(content.Samples, Has.Length.EqualTo(1));
			Assert.That(content.Samples[0], Is.EqualTo(0.5f));
		}

		// ---------- Decode error paths ----------

		[Test]
		public void Decode_NullPathThrows()
		{
			var ex = Assert.Throws<ArgumentNullException>(
				() => new WavDecoder().Decode(null));
			Assert.That(ex.ParamName, Is.EqualTo("filePath"));
		}

		[Test]
		public void Decode_MissingFileThrowsBufferLoadFailed()
		{
			var ex = Assert.Throws<AudioException>(() => new WavDecoder().Decode(Path_("missing.wav")));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
		}

		[Test]
		public void Decode_NonRiffThrowsCodecNotSupported()
		{
			string path = Path_("not-riff.wav");
			File.WriteAllBytes(path, new byte[] { (byte)'X', (byte)'X', (byte)'X', (byte)'X', 0, 0, 0, 0, (byte)'Y', (byte)'Y', (byte)'Y', (byte)'Y' });

			var ex = Assert.Throws<AudioException>(() => new WavDecoder().Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.CodecNotSupported));
			Assert.That(ex.Severity, Is.EqualTo(AudioErrorSeverity.Warning));
		}

		[Test]
		public void Decode_RiffWithoutWaveTagThrowsCodecNotSupported()
		{
			string path = Path_("not-wave.wav");
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952);
				w.Write((uint)4);
				w.Write(0x58585858);
			}

			var ex = Assert.Throws<AudioException>(() => new WavDecoder().Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.CodecNotSupported));
		}

		[Test]
		public void Decode_MissingFmtChunkThrowsCodecNotSupported()
		{
			string path = Path_("no-fmt.wav");
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952);
				w.Write((uint)12);
				w.Write(0x57415645);
				w.Write(0x61746164);
				w.Write((uint)4);
				w.Write(new byte[] { 0, 0, 0, 0 });
			}

			var ex = Assert.Throws<AudioException>(() => new WavDecoder().Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.CodecNotSupported));
		}

		[Test]
		public void Decode_MissingOrEmptyDataChunkThrowsBufferLoadFailed()
		{
			string noData = Path_("no-data.wav");
			using (var fs = new FileStream(noData, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952);
				w.Write((uint)20);
				w.Write(0x57415645);
				w.Write(0x20746D66);
				w.Write((uint)16);
				w.Write((ushort)1);
				w.Write((ushort)1);
				w.Write((uint)44100);
				w.Write((uint)44100);
				w.Write((ushort)2);
				w.Write((ushort)16);
			}

			var exNoData = Assert.Throws<AudioException>(() => new WavDecoder().Decode(noData));
			Assert.That(exNoData.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));

			string emptyData = Path_("empty-data.wav");
			WritePcmWav(emptyData, 1, 44100, 16, new int[0]);
			var exEmpty = Assert.Throws<AudioException>(() => new WavDecoder().Decode(emptyData));
			Assert.That(exEmpty.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
		}

		[Test]
		public void Decode_FloatFormatThrowsCodecNotSupported()
		{
			string path = Path_("float.wav");
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952);
				w.Write((uint)(36 + 4));
				w.Write(0x57415645);
				w.Write(0x20746D66);
				w.Write((uint)16);
				w.Write((ushort)3); // IEEE float
				w.Write((ushort)1);
				w.Write((uint)44100);
				w.Write((uint)44100);
				w.Write((ushort)2);
				w.Write((ushort)16);
				w.Write(0x61746164);
				w.Write((uint)4);
				w.Write(new byte[] { 0, 0, 0, 0 });
			}

			var ex = Assert.Throws<AudioException>(() => new WavDecoder().Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.CodecNotSupported));
		}

		[Test]
		public void Decode_TruncatedDataThrowsBufferLoadFailed()
		{
			string path = Path_("truncated.wav");
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				// fmt claims 2 samples (4 bytes of data) but only 2 bytes are written
				w.Write(0x46464952);
				w.Write((uint)(36 + 4));
				w.Write(0x57415645);
				w.Write(0x20746D66);
				w.Write((uint)16);
				w.Write((ushort)1);
				w.Write((ushort)1);
				w.Write((uint)44100);
				w.Write((uint)44100);
				w.Write((ushort)2);
				w.Write((ushort)16);
				w.Write(0x61746164);
				w.Write((uint)4);
				w.Write(new byte[] { 0, 0 });
			}

			var ex = Assert.Throws<AudioException>(() => new WavDecoder().Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
			Assert.That(ex.Message, Does.Contain("Truncated"));
		}
	}
}