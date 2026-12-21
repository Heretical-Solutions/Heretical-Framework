using System;
using System.IO;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>Decoder that only claims a private test extension, used to pin Register dispatch.</summary>
	public class CustomTestDecoder : IDecoder
	{
		public int CanDecodeCount { get; private set; }
		public int DecodeCount { get; private set; }

		public bool CanDecode(string filePath)
		{
			CanDecodeCount++;
			return !string.IsNullOrEmpty(filePath)
				&& string.Equals(Path.GetExtension(filePath), ".custtest", StringComparison.OrdinalIgnoreCase)
				&& File.Exists(filePath);
		}

		public IBufferContent Decode(string filePath)
		{
			DecodeCount++;
			return new CustomContent();
		}

		private class CustomContent : IBufferContent
		{
			public float[] Samples => new float[] { 0.25f };
			public BufferFormat Format => new BufferFormat { SampleRate = 1, Channels = 1, BitDepth = 16, DataSize = 4 };
			public TimeSpan Duration => TimeSpan.Zero;
		}
	}

	/// <summary>
	/// Decoder dispatch tests: extension gating, first-capable dispatch, custom registration,
	/// and the no-decoder error path.
	/// </summary>
	[TestFixture]
	public class DecoderFactoryTests
	{
		private string tempDir;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "audio-core-factory-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		private string Path_(string name) => Path.Combine(tempDir, name);

		private static void WriteMinimalWav(string path)
		{
			using (var fs = new FileStream(path, FileMode.Create))
			using (var w = new BinaryWriter(fs))
			{
				w.Write(0x46464952);
				w.Write((uint)44);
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
				w.Write((uint)2);
				w.Write(unchecked((short)16384));
			}
		}

		[Test]
		public void CanDecode_DispatchesByBuiltinExtension()
		{
			string wav = Path_("sound.wav");
			WriteMinimalWav(wav);
			string mp3 = Path_("sound.mp3");
			File.WriteAllBytes(mp3, new byte[] { 0xFF, 0xFB, 0x90, 0x00 });
			string ogg = Path_("sound.ogg");
			File.WriteAllBytes(ogg, new byte[] { 0x4F, 0x67, 0x67, 0x53 });

			Assert.That(DecoderFactory.CanDecode(wav), Is.True);
			Assert.That(DecoderFactory.CanDecode(mp3), Is.True);
			Assert.That(DecoderFactory.CanDecode(ogg), Is.True);
		}

		[Test]
		public void CanDecode_RejectsUnknownExtensionMissingFileAndEmptyPath()
		{
			Assert.That(DecoderFactory.CanDecode(Path_("sound.xyz")), Is.False);
			Assert.That(DecoderFactory.CanDecode(Path_("missing.wav")), Is.False);
			Assert.That(DecoderFactory.CanDecode(null), Is.False);
			Assert.That(DecoderFactory.CanDecode(string.Empty), Is.False);
		}

		[Test]
		public void Decode_RoutesWavToBuiltinWavDecoder()
		{
			string wav = Path_("sound.wav");
			WriteMinimalWav(wav);

			IBufferContent content = DecoderFactory.Decode(wav);

			Assert.That(content.Samples, Has.Length.EqualTo(1));
			Assert.That(content.Samples[0], Is.EqualTo(0.5f));
			Assert.That(content.Format.BitDepth, Is.EqualTo(16));
		}

		[Test]
		public void Decode_UnsupportedExtensionThrowsCodecNotSupported()
		{
			string path = Path_("sound.xyz");
			File.WriteAllBytes(path, new byte[] { 1, 2, 3 });

			var ex = Assert.Throws<AudioException>(() => DecoderFactory.Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.CodecNotSupported));
			Assert.That(ex.Message, Does.Contain("No decoder available"));
		}

		[Test]
		public void Decode_NullOrEmptyPathThrows()
		{
			var ex = Assert.Throws<ArgumentNullException>(
				() => DecoderFactory.Decode(null));
			Assert.That(ex.ParamName, Is.EqualTo("filePath"));
			Assert.That(
				() => DecoderFactory.Decode(string.Empty),
				Throws.TypeOf<ArgumentNullException>());
		}

		[Test]
		public void Register_AddsCustomDecoderToDispatch()
		{
			var custom = new CustomTestDecoder();
			DecoderFactory.Register(custom);

			string path = Path_("custom.custtest");
			File.WriteAllBytes(path, new byte[] { 9 });

			try
			{
				Assert.That(DecoderFactory.CanDecode(path), Is.True);
				IBufferContent content = DecoderFactory.Decode(path);
				Assert.That(content.Samples, Has.Length.EqualTo(1));
				Assert.That(content.Samples[0], Is.EqualTo(0.25f));
				Assert.That(custom.DecodeCount, Is.EqualTo(1));
			}
			finally
			{
				// The factory list is static process-wide; the custom decoder only ever
				// claims ".custtest", so it cannot affect other fixtures' dispatch.
			}
		}

		[Test]
		public void Register_NullDecoderThrows()
		{
			var ex = Assert.Throws<ArgumentNullException>(
				() => DecoderFactory.Register(null));
			Assert.That(ex.ParamName, Is.EqualTo("decoder"));
		}
	}
}