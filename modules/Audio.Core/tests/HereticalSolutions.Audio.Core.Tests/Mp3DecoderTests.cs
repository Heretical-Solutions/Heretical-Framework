using System;
using System.IO;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>
	/// MP3 decoder guard-path tests. Real MP3 payloads require an encoder outside the
	/// test scope; CanDecode gating, null/missing guards, and the wrapped decode-failure
	/// path are pinned here (assignment scope: CanDecode + factory selection).
	/// </summary>
	[TestFixture]
	public class Mp3DecoderTests
	{
		private string tempDir;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "audio-core-mp3-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDir);
		}

		[TearDown]
		public void TearDown()
		{
			if (Directory.Exists(tempDir))
				Directory.Delete(tempDir, true);
		}

		private string Path_(string name) => Path.Combine(tempDir, name);

		[Test]
		public void CanDecode_AcceptsExistingMp3CaseInsensitively()
		{
			var decoder = new Mp3Decoder();
			string lower = Path_("sound.mp3");
			string upper = Path_("sound.MP3");
			File.WriteAllBytes(lower, new byte[] { 0xFF, 0xFB, 0x90, 0x00 });
			File.WriteAllBytes(upper, new byte[] { 0xFF, 0xFB, 0x90, 0x00 });

			Assert.That(decoder.CanDecode(lower), Is.True);
			Assert.That(decoder.CanDecode(upper), Is.True);
		}

		[Test]
		public void CanDecode_RejectsOtherExtensionMissingFileAndEmptyPath()
		{
			var decoder = new Mp3Decoder();
			string wav = Path_("sound.wav");
			File.WriteAllBytes(wav, new byte[] { 1 });

			Assert.That(decoder.CanDecode(wav), Is.False);
			Assert.That(decoder.CanDecode(Path_("missing.mp3")), Is.False);
			Assert.That(decoder.CanDecode(null), Is.False);
			Assert.That(decoder.CanDecode(string.Empty), Is.False);
		}

		[Test]
		public void Decode_NullPathThrows()
		{
			var ex = Assert.Throws<ArgumentNullException>(
				() => new Mp3Decoder().Decode(null));
			Assert.That(ex.ParamName, Is.EqualTo("filePath"));
		}

		[Test]
		public void Decode_MissingFileThrowsBufferLoadFailed()
		{
			var ex = Assert.Throws<AudioException>(() => new Mp3Decoder().Decode(Path_("missing.mp3")));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
			Assert.That(ex.Message, Does.Contain("MP3 file not found"));
		}

		[Test]
		public void Decode_GarbageContentThrowsWrappedBufferLoadFailed()
		{
			string path = Path_("garbage.mp3");
			File.WriteAllBytes(path, new byte[] { (byte)'n', (byte)'o', (byte)'t', (byte)' ', (byte)'a', (byte)'n', (byte)' ', (byte)'m', (byte)'p', (byte)'3' });

			var ex = Assert.Throws<AudioException>(() => new Mp3Decoder().Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
			Assert.That(ex.Message, Does.Contain("MP3 decode failed"));
			Assert.That(ex.InnerException, Is.Not.Null, "the underlying NLayer failure must be preserved");
		}
	}
}