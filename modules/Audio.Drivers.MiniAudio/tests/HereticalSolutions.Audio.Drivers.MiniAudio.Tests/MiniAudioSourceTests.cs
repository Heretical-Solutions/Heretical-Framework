using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.MiniAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.MiniAudio.Tests
{
	/// <summary>
	/// Source template contracts: constructor guards, defaults, naming, and
	/// pre-initialization play guards.
	/// </summary>
	[TestFixture]
	public class MiniAudioSourceTests
	{
		private MiniAudioDriver driver;
		private MiniAudioBuffer buffer;

		[SetUp]
		public void Setup()
		{
			driver = new MiniAudioDriver();
			buffer = (MiniAudioBuffer)driver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
		}

		[TearDown]
		public void TearDown()
		{
			driver.Dispose();
		}

		[Test]
		public void Constructor_RejectsNullDriver()
		{
			Assert.Throws<ArgumentNullException>(() => new MiniAudioSource(null, buffer));
		}

		[Test]
		public void Constructor_RejectsNullBuffer()
		{
			Assert.Throws<ArgumentNullException>(() => new MiniAudioSource(driver, null));
		}

		[Test]
		public void Defaults_ExposedCorrectly()
		{
			var source = new MiniAudioSource(driver, buffer);

			Assert.AreEqual(1f, source.DefaultVolume);
			Assert.AreEqual(1f, source.DefaultPitch);
			Assert.AreEqual(PlaybackMode.OneShot, source.DefaultPlaybackMode);
			Assert.AreEqual(1f, source.Spatial.MinDistance);
			Assert.AreEqual(1000f, source.Spatial.MaxDistance);
			Assert.AreEqual(DistanceModel.Inverse, source.Spatial.DistanceModel);
			Assert.AreEqual(1f, source.Spatial.RolloffFactor);
			Assert.AreEqual(1f, source.Spatial.DopplerFactor);
			Assert.AreEqual(0, source.Tags.Length);
			Assert.AreSame(buffer, source.Buffer);
		}

		[Test]
		public void Name_FallsBackToBufferName()
		{
			buffer = (MiniAudioBuffer)driver.CreateBuffer(new byte[16], new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 16 }, "voice");
			var source = new MiniAudioSource(driver, buffer);

			Assert.AreEqual("voice", source.Name);
		}

		[Test]
		public void CreateSource_RejectsForeignBuffer()
		{
			Assert.Throws<ArgumentException>(() => driver.CreateSource(new StubBuffer()));
		}

		[Test]
		public void CreateSource_ReturnsMiniAudioSource()
		{
			var source = driver.CreateSource(buffer);

			Assert.IsInstanceOf<MiniAudioSource>(source);
		}

		[Test]
		public void Play_BeforeInitialize_ThrowsInvalidOperationException()
		{
			var source = new MiniAudioSource(driver, buffer);

			Assert.Throws<InvalidOperationException>(() => source.Play());
		}

		[Test]
		public void PlayAt_BeforeInitialize_ThrowsInvalidOperationException()
		{
			var source = new MiniAudioSource(driver, buffer);

			Assert.Throws<InvalidOperationException>(() => source.PlayAt(Vector3.One));
		}

		[Test]
		public void Dispose_DoesNotThrow()
		{
			var source = new MiniAudioSource(driver, buffer);
			Assert.DoesNotThrow(() => source.Dispose());
		}
	}
}