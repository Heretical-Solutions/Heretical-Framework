using System;
using System.IO;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	/// <summary>
	/// OGG Vorbis decoder guard-path tests. Real OGG payloads require an encoder outside
	/// the test scope; CanDecode gating, null/missing guards, and the wrapped decode-failure
	/// path are pinned here (assignment scope: CanDecode + factory selection).
	/// </summary>
	[TestFixture]
	public class OggDecoderTests
	{
		private string tempDir;

		[SetUp]
		public void SetUp()
		{
			tempDir = Path.Combine(Path.GetTempPath(), "audio-core-ogg-" + Guid.NewGuid().ToString("N"));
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
		public void CanDecode_AcceptsExistingOggCaseInsensitively()
		{
			var decoder = new OggDecoder();
			string lower = Path_("sound.ogg");
			string upper = Path_("sound.OGG");
			File.WriteAllBytes(lower, new byte[] { 0x4F, 0x67, 0x67, 0x53 });
			File.WriteAllBytes(upper, new byte[] { 0x4F, 0x67, 0x67, 0x53 });

			Assert.That(decoder.CanDecode(lower), Is.True);
			Assert.That(decoder.CanDecode(upper), Is.True);
		}

		[Test]
		public void CanDecode_RejectsOtherExtensionMissingFileAndEmptyPath()
		{
			var decoder = new OggDecoder();
			string wav = Path_("sound.wav");
			File.WriteAllBytes(wav, new byte[] { 1 });

			Assert.That(decoder.CanDecode(wav), Is.False);
			Assert.That(decoder.CanDecode(Path_("missing.ogg")), Is.False);
			Assert.That(decoder.CanDecode(null), Is.False);
			Assert.That(decoder.CanDecode(string.Empty), Is.False);
		}

		[Test]
		public void Decode_NullPathThrows()
		{
			var ex = Assert.Throws<ArgumentNullException>(
				() => new OggDecoder().Decode(null));
			Assert.That(ex.ParamName, Is.EqualTo("filePath"));
		}

		[Test]
		public void Decode_MissingFileThrowsBufferLoadFailed()
		{
			var ex = Assert.Throws<AudioException>(() => new OggDecoder().Decode(Path_("missing.ogg")));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
			Assert.That(ex.Message, Does.Contain("OGG file not found"));
		}

		[Test]
		public void Decode_GarbageContentThrowsWrappedBufferLoadFailed()
		{
			string path = Path_("garbage.ogg");
			File.WriteAllBytes(path, new byte[] { (byte)'n', (byte)'o', (byte)'t', (byte)' ', (byte)'a', (byte)'n', (byte)' ', (byte)'o', (byte)'g', (byte)'g' });

			var ex = Assert.Throws<AudioException>(() => new OggDecoder().Decode(path));
			Assert.That(ex.ErrorCode, Is.EqualTo(AudioErrorCode.BufferLoadFailed));
			Assert.That(ex.Message, Does.Contain("OGG decode failed"));
			Assert.That(ex.InnerException, Is.Not.Null, "the underlying NVorbis failure must be preserved");
		}
	}
}