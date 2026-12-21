using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg.Tests
{
	[TestFixture]
	public sealed class FFmpegLibraryVersionsTests
	{
		[Test]
		public void MajorOf_ExtractsTheMajorComponent()
		{
			Assert.That(FFmpegLibraryVersions.MajorOf(62 << 16 | 5 << 8 | 3), Is.EqualTo(62));
			Assert.That(FFmpegLibraryVersions.MajorOf(60 << 16), Is.EqualTo(60));
			Assert.That(FFmpegLibraryVersions.MajorOf(0), Is.EqualTo(0));
		}

		[Test]
		public void Constructor_ExposesTheComponents()
		{
			var versions = new FFmpegLibraryVersions(62 << 16, 62 << 16, 60 << 16, 9 << 16, 6 << 16);

			Assert.That(versions.AvCodec, Is.EqualTo(62 << 16));
			Assert.That(versions.AvFormat, Is.EqualTo(62 << 16));
			Assert.That(versions.AvUtil, Is.EqualTo(60 << 16));
			Assert.That(versions.SwScale, Is.EqualTo(9 << 16));
			Assert.That(versions.SwResample, Is.EqualTo(6 << 16));
		}

		[Test]
		public void ExpectedAbi_MatchesThePinnedFFmpeg8Majors()
		{
			FFmpegLibraryVersions expected = FFmpegEnvironment.ExpectedAbi;

			Assert.That(FFmpegLibraryVersions.MajorOf(expected.AvCodec), Is.EqualTo(62));
			Assert.That(FFmpegLibraryVersions.MajorOf(expected.AvFormat), Is.EqualTo(62));
			Assert.That(FFmpegLibraryVersions.MajorOf(expected.AvUtil), Is.EqualTo(60));
			Assert.That(FFmpegLibraryVersions.MajorOf(expected.SwScale), Is.EqualTo(9));
			Assert.That(FFmpegLibraryVersions.MajorOf(expected.SwResample), Is.EqualTo(6));
		}

		[Test]
		public void ToString_FormatsTheAbiMajors()
		{
			Assert.That(
				FFmpegEnvironment.ExpectedAbi.ToString(),
				Is.EqualTo("avcodec 62, avformat 62, avutil 60, swscale 9, swresample 6"));
		}
	}
}