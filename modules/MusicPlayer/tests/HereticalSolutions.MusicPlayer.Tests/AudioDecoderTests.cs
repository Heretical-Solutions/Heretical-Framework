using System;
using System.IO;
using System.Text;
using HereticalSolutions.MusicPlayer.Audio;
using NUnit.Framework;
using Silk.NET.OpenAL;

namespace HereticalSolutions.MusicPlayer.Tests
{
	/// <summary>
	/// Decoder suite: WAV decoding is exercised end-to-end on synthesized PCM
	/// payloads (format mapping, byte-level sample round-trip, chunk skipping,
	/// and every malformed-header guard). OGG/MP3 guard paths are pinned for
	/// the missing-file case; no real MP3/OGG payload is in test scope
	/// (generating valid payloads requires encoders outside the test scope —
	/// Audio.Core decoder-test precedent).
	/// </summary>
	[TestFixture]
	public class AudioDecoderTests
	{
		private string tempDirectory;

		[SetUp]
		public void Setup()
		{
			tempDirectory = Path.Combine(
				Path.GetTempPath(),
				"musicplayer-decoder-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(tempDirectory);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDirectory))
			{
				Directory.Delete(tempDirectory, true);
			}
		}

		private string WriteWav(
			string fileName,
			short[] samples16Bit,
			byte[] samples8Bit,
			int channels,
			int sampleRate)
		{
			string path = Path.Combine(tempDirectory, fileName);

			bool is16Bit = samples16Bit != null;
			int bitsPerSample = is16Bit ? 16 : 8;
			byte[] pcm = is16Bit ? Pcm16ToBytes(samples16Bit) : samples8Bit;

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var writer = new BinaryWriter(fs))
			{
				// RIFF header.
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(36 + pcm.Length); // file size - 8.
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));

				// fmt chunk (PCM, 16-byte canonical body).
				writer.Write(Encoding.ASCII.GetBytes("fmt "));
				writer.Write(16);
				writer.Write((short)1); // PCM.
				writer.Write((short)channels);
				writer.Write(sampleRate);
				writer.Write(sampleRate * channels * bitsPerSample / 8); // byte rate.
				writer.Write((short)(channels * bitsPerSample / 8)); // block align.
				writer.Write((short)bitsPerSample);

				// data chunk.
				writer.Write(Encoding.ASCII.GetBytes("data"));
				writer.Write(pcm.Length);
				writer.Write(pcm);
			}

			return path;
		}

		private static byte[] Pcm16ToBytes(short[] samples)
		{
			byte[] bytes = new byte[samples.Length * 2];

			for (int i = 0; i < samples.Length; i++)
			{
				bytes[i * 2] = (byte)(samples[i] & 0xFF);
				bytes[i * 2 + 1] = (byte)((samples[i] >> 8) & 0xFF);
			}

			return bytes;
		}

		#region WAV happy paths

		[Test]
		public void DecodeWavFile_16BitStereo_MapsFormatAndSamples()
		{
			// 10 interleaved frames: L = [0, 32767], R = [-32768, 100], ...
			short[] samples = new short[20];

			for (int frame = 0; frame < 10; frame++)
			{
				samples[frame * 2] = (short)((frame * 1000) % 32767);
				samples[frame * 2 + 1] = (short)(-(frame * 500));
			}

			string path = WriteWav("stereo16.wav", samples, null, 2, 44100);

			AudioFormatInfo info = AudioDecoder.DecodeWavFile(path);

			Assert.That(info.Format, Is.EqualTo(BufferFormat.Stereo16));
			Assert.That(info.BitsPerSample, Is.EqualTo(16));
			Assert.That(info.Channels, Is.EqualTo(2));
			Assert.That(info.SampleRate, Is.EqualTo(44100));
			Assert.That(info.Data.Length, Is.EqualTo(40));

			byte[] expected = Pcm16ToBytes(samples);

			Assert.That(info.Data, Is.EqualTo(expected));
		}

		[TestCase(1, 8, BufferFormat.Mono8)]
		[TestCase(1, 16, BufferFormat.Mono16)]
		[TestCase(2, 8, BufferFormat.Stereo8)]
		[TestCase(2, 16, BufferFormat.Stereo16)]
		public void DecodeWavFile_ChannelBitDepthMatrix_MapsAllFourFormats(
			int channels,
			int bitsPerSample,
			BufferFormat expectedFormat)
		{
			int frames = 8;
			string path;

			if (bitsPerSample == 16)
			{
				short[] samples = new short[frames * channels];

				for (int i = 0; i < samples.Length; i++)
				{
					samples[i] = (short)(i * 111 - 5000);
				}

				path = WriteWav("matrix16.wav", samples, null, channels, 22050);
			}
			else
			{
				byte[] samples = new byte[frames * channels];

				for (int i = 0; i < samples.Length; i++)
				{
					samples[i] = (byte)(i * 7);
				}

				path = WriteWav("matrix8.wav", null, samples, channels, 22050);
			}

			AudioFormatInfo info = AudioDecoder.DecodeWavFile(path);

			Assert.That(info.Format, Is.EqualTo(expectedFormat));
			Assert.That(info.BitsPerSample, Is.EqualTo(bitsPerSample));
			Assert.That(info.Channels, Is.EqualTo(channels));
			Assert.That(info.SampleRate, Is.EqualTo(22050));
			Assert.That(info.Data.Length, Is.EqualTo(frames * channels * bitsPerSample / 8));
		}

		[Test]
		public void DecodeWavFile_ListChunkBeforeData_IsSkipped()
		{
			short[] samples = new short[] { 100, -100, 200, -200 };
			string path = Path.Combine(tempDirectory, "list.wav");

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var writer = new BinaryWriter(fs))
			{
				byte[] pcm = Pcm16ToBytes(samples);

				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(44 + 12 + pcm.Length); // 36 + LIST(8+4) + data(8) + pcm.
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));

				writer.Write(Encoding.ASCII.GetBytes("fmt "));
				writer.Write(16);
				writer.Write((short)1);
				writer.Write((short)1);
				writer.Write(44100);
				writer.Write(88200);
				writer.Write((short)2);
				writer.Write((short)16);

				// Non-data chunk between fmt and data; the decoder must skip it.
				writer.Write(Encoding.ASCII.GetBytes("LIST"));
				writer.Write(4);
				writer.Write(Encoding.ASCII.GetBytes("INFO"));

				writer.Write(Encoding.ASCII.GetBytes("data"));
				writer.Write(pcm.Length);
				writer.Write(pcm);
			}

			AudioFormatInfo info = AudioDecoder.DecodeWavFile(path);

			Assert.That(info.Format, Is.EqualTo(BufferFormat.Mono16));
			Assert.That(info.Data, Is.EqualTo(Pcm16ToBytes(samples)));
		}

		[Test]
		public void DecodeWavFile_8BitDataIsPassedThroughVerbatim()
		{
			// 8-bit PCM is unsigned in WAV; the decoder must not reinterpret it.
			byte[] samples = new byte[] { 0, 64, 128, 255 };
			string path = WriteWav("mono8.wav", null, samples, 1, 8000);

			AudioFormatInfo info = AudioDecoder.DecodeWavFile(path);

			Assert.That(info.Format, Is.EqualTo(BufferFormat.Mono8));
			Assert.That(info.Data, Is.EqualTo(samples));
		}

		#endregion

		#region WAV guard paths

		[Test]
		public void DecodeWavFile_MissingRiffHeader_Throws()
		{
			string path = Path.Combine(tempDirectory, "bad-riff.wav");
			File.WriteAllBytes(path, new byte[] { 0x58, 0x46, 0x46, 0x46, 0, 0, 0, 0 });

			Exception exception = Assert.Catch<Exception>(
				() => AudioDecoder.DecodeWavFile(path));

			Assert.That(exception.Message, Does.Contain("Invalid WAV file - RIFF header not found"));
		}

		[Test]
		public void DecodeWavFile_MissingWaveTag_Throws()
		{
			string path = Path.Combine(tempDirectory, "bad-wave.wav");

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var writer = new BinaryWriter(fs))
			{
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(4);
				writer.Write(Encoding.ASCII.GetBytes("AVI "));
			}

			Exception exception = Assert.Catch<Exception>(
				() => AudioDecoder.DecodeWavFile(path));

			Assert.That(exception.Message, Does.Contain("WAVE format not found"));
		}

		[Test]
		public void DecodeWavFile_MissingFmtChunk_Throws()
		{
			// data chunk first: the scanner never sees an fmt chunk.
			string path = Path.Combine(tempDirectory, "bad-fmt.wav");

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var writer = new BinaryWriter(fs))
			{
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(20);
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));

				writer.Write(Encoding.ASCII.GetBytes("data"));
				writer.Write(4);
				writer.Write(new byte[] { 1, 2, 3, 4 });
			}

			Exception exception = Assert.Catch<Exception>(
				() => AudioDecoder.DecodeWavFile(path));

			Assert.That(exception.Message, Does.Contain("fmt chunk not found"));
		}

		[Test]
		public void DecodeWavFile_NonPcmFormatTag_Throws()
		{
			string path = Path.Combine(tempDirectory, "float.wav");

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var writer = new BinaryWriter(fs))
			{
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(36);
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));

				writer.Write(Encoding.ASCII.GetBytes("fmt "));
				writer.Write(16);
				writer.Write((short)3); // IEEE float, not PCM.
				writer.Write((short)1);
				writer.Write(44100);
				writer.Write(176400);
				writer.Write((short)4);
				writer.Write((short)32);

				writer.Write(Encoding.ASCII.GetBytes("data"));
				writer.Write(0);
			}

			Exception exception = Assert.Catch<Exception>(
				() => AudioDecoder.DecodeWavFile(path));

			Assert.That(exception.Message, Does.Contain("Only PCM WAV files are supported"));
		}

		[Test]
		public void DecodeWavFile_NoDataChunk_Throws()
		{
			string path = Path.Combine(tempDirectory, "no-data.wav");

			using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
			using (var writer = new BinaryWriter(fs))
			{
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(48); // 4 (WAVE) + 24 (fmt) + 20 (LIST).
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));

				writer.Write(Encoding.ASCII.GetBytes("fmt "));
				writer.Write(16);
				writer.Write((short)1);
				writer.Write((short)1);
				writer.Write(44100);
				writer.Write(88200);
				writer.Write((short)2);
				writer.Write((short)16);

				writer.Write(Encoding.ASCII.GetBytes("LIST"));
				writer.Write(12);
				writer.Write(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 });
			}

			Exception exception = Assert.Catch<Exception>(
				() => AudioDecoder.DecodeWavFile(path));

			Assert.That(exception.Message, Does.Contain("data chunk not found"));
		}

		[Test]
		public void DecodeWavFile_MissingFile_Throws()
		{
			string missing = Path.Combine(tempDirectory, "does-not-exist.wav");

			Assert.Throws<FileNotFoundException>(
				() => AudioDecoder.DecodeWavFile(missing));
		}

		#endregion

		#region OGG/MP3 guard paths

		[Test]
		public void DecodeOggFile_MissingFile_Throws()
		{
			string missing = Path.Combine(tempDirectory, "does-not-exist.ogg");

			Assert.Catch<Exception>(() => AudioDecoder.DecodeOggFile(missing));
		}

		[Test]
		public void DecodeMp3File_MissingFile_Throws()
		{
			string missing = Path.Combine(tempDirectory, "does-not-exist.mp3");

			Assert.Throws<FileNotFoundException>(
				() => AudioDecoder.DecodeMp3File(missing));
		}

		#endregion
	}
}