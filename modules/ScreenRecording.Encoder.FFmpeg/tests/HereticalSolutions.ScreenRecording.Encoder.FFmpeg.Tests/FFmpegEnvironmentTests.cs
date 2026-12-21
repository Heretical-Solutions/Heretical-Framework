using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Encoder.FFmpeg.Tests
{
	/// <summary>
	/// Headless environment behaviour: with no native wrapper present (the CI and
	/// consumer context), every probe must report absence rather than throwing,
	/// and the loud validation path must fail with the actionable load message.
	/// The positive native paths (ABI match, encoder probes, GPL-absence
	/// enforcement on a real bundle) require the attachable FFmpeg libraries plus
	/// the built wrapper and are owner-gated; see the module dossier.
	/// </summary>
	[TestFixture]
	public sealed class FFmpegEnvironmentTests
	{
		[Test]
		public void IsAvailable_IsFalse_WhenTheWrapperIsAbsent()
		{
			Assert.That(FFmpegEnvironment.IsAvailable, Is.False);
		}

		[Test]
		public void TryGetLoadedVersions_ReturnsFalse_WhenTheWrapperIsAbsent()
		{
			bool result = FFmpegEnvironment.TryGetLoadedVersions(out FFmpegLibraryVersions versions);

			Assert.That(result, Is.False);
			Assert.That(versions.AvCodec, Is.EqualTo(0));
		}

		[Test]
		public void GetLoadedVersions_ThrowsTheLoadFailure_WhenTheWrapperIsAbsent()
		{
			FFmpegEnvironmentException ex = Assert.Throws<FFmpegEnvironmentException>(
				() => FFmpegEnvironment.GetLoadedVersions());

			Assert.That(ex.Message, Does.Contain("ffmpeg_wrapper"));
			Assert.That(ex.Message, Does.Contain("could not be loaded"));
			Assert.That(ex.Message, Does.Contain("Assets/Plugins/FFmpeg/<rid>/"));
		}

		[Test]
		public void Validate_ThrowsTheLoadFailure_WhenTheWrapperIsAbsent()
		{
			FFmpegEnvironmentException ex = Assert.Throws<FFmpegEnvironmentException>(
				() => FFmpegEnvironment.Validate());

			Assert.That(ex.Message, Does.Contain("could not be loaded"));
			Assert.That(ex.Message, Does.Contain("Tools > Heretical Solutions > Screen Recording > FFmpeg"));
		}

		[Test]
		public void HasEncoder_IsFalse_WhenTheWrapperIsAbsent()
		{
			Assert.That(FFmpegEnvironment.HasEncoder("libvpx-vp9"), Is.False);
			Assert.That(FFmpegEnvironment.HasEncoder("libx264"), Is.False);
		}

		[Test]
		public void HasEncoder_IsFalse_ForNullOrEmptyNames()
		{
			Assert.That(FFmpegEnvironment.HasEncoder(null), Is.False);
			Assert.That(FFmpegEnvironment.HasEncoder(string.Empty), Is.False);
		}

		[Test]
		public void GetAvailableEncoders_IsEmpty_WhenTheWrapperIsAbsent()
		{
			Assert.That(FFmpegEnvironment.GetAvailableEncoders(), Is.Empty);
		}
	}
}