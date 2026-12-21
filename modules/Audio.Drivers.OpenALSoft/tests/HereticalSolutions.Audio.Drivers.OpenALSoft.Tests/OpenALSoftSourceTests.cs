using System;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.OpenALSoft.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft.Tests
{
	/// <summary>
	/// Headless tests for the source template: constructor guards, default
	/// playback/spatial settings, and the uninitialized-driver playback guards.
	/// </summary>
	[TestFixture]
	public class OpenALSoftSourceTests
	{
		private OpenALSoftDriver driver;

		[SetUp]
		public void SetUp()
		{
			driver = new OpenALSoftDriver();
		}

		[TearDown]
		public void TearDown()
		{
			driver?.Dispose();
		}

		[Test]
		public void Ctor_NullDriver_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => new OpenALSoftSource(null, new StubBuffer()));
		}

		[Test]
		public void Ctor_NullBuffer_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => new OpenALSoftSource(driver, null));
		}

		[Test]
		public void Name_ExplicitName_IsUsed()
		{
			var source = new OpenALSoftSource(driver, new StubBuffer(), "explicit");
			Assert.That(source.Name, Is.EqualTo("explicit"));
		}

		[Test]
		public void Name_FallsBackToBufferName()
		{
			var buffer = new StubBuffer { Name = "buffer-name" };
			var source = new OpenALSoftSource(driver, buffer);
			Assert.That(source.Name, Is.EqualTo("buffer-name"));
		}

		[Test]
		public void Defaults_MatchDriverContract()
		{
			var source = new OpenALSoftSource(driver, new StubBuffer());

			Assert.That(source.DefaultVolume, Is.EqualTo(1f));
			Assert.That(source.DefaultPitch, Is.EqualTo(1f));
			Assert.That(source.DefaultPlaybackMode, Is.EqualTo(PlaybackMode.OneShot));
			Assert.That(source.Tags, Is.Empty);

			Assert.That(source.Spatial.MinDistance, Is.EqualTo(1f));
			Assert.That(source.Spatial.MaxDistance, Is.EqualTo(1000f));
			Assert.That(source.Spatial.DistanceModel, Is.EqualTo(DistanceModel.Inverse));
			Assert.That(source.Spatial.RolloffFactor, Is.EqualTo(1f));
			Assert.That(source.Spatial.DopplerFactor, Is.EqualTo(1f));
			Assert.That(source.Spatial.Is2D, Is.False);
		}

		[Test]
		public void Play_UninitializedDriver_ThrowsApiUnavailable()
		{
			var source = new OpenALSoftSource(driver, new StubBuffer());
			Assert.Throws<InvalidOperationException>(() => source.Play());
		}

		[Test]
		public void PlayAt_UninitializedDriver_ThrowsApiUnavailable()
		{
			var source = new OpenALSoftSource(driver, new StubBuffer());
			Assert.Throws<InvalidOperationException>(
				() => source.PlayAt(System.Numerics.Vector3.Zero));
		}

		[Test]
		public void Dispose_IsNoOp()
		{
			var source = new OpenALSoftSource(driver, new StubBuffer());
			Assert.DoesNotThrow(() => source.Dispose());
		}
	}
}