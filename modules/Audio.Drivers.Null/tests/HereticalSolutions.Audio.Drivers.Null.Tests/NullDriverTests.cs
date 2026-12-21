using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.Null;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Tests
{
	[TestFixture]
	public class NullDriverTests
	{
		[SetUp]
		public void Setup()
		{
			NullDriverRegistration.Register();
		}

		[Test]
		public void NullDriver_CanInitialize()
		{
			var driver = new NullDriver();
			Assert.IsFalse(driver.IsInitialized);
			Assert.IsTrue(driver.Initialize(new AudioSettings()));
			Assert.IsTrue(driver.IsInitialized);
			Assert.IsNotNull(driver.Info.Description);
			driver.Dispose();
		}

		[Test]
		public void NullDriver_Capabilities_IncludesPlaybackAndSpatial()
		{
			var driver = new NullDriver();
			Assert.IsTrue((driver.Capabilities & AudioDriverCapabilities.Playback) != 0);
			Assert.IsTrue((driver.Capabilities & AudioDriverCapabilities.Spatial) != 0);
		}

		[Test]
		public void NullVoice_OneShot_Advances_StopsAtEnd()
		{
			var driver = new NullDriver();
			driver.Initialize(new AudioSettings());

			// 1 second: 44100 frames * mono * 16-bit
			var format = new BufferFormat
			{
				SampleRate = 44100,
				Channels = 1,
				BitDepth = 16,
				DataSize = 44100 * 2
			};
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "one-shot-buffer");
			Assert.AreEqual(1.0, buffer.Duration.TotalSeconds, 0.001);

			var source = new TestSource(buffer, PlaybackMode.OneShot);
			var voice = driver.Play(source, null);
			Assert.IsTrue(voice.IsPlaying);

			driver.Update(0.5f);
			Assert.AreEqual(0.5f, voice.ElapsedTime, 0.0001f);
			Assert.IsFalse(voice.IsStopped);

			driver.Update(0.6f); // crosses 1s boundary
			Assert.IsTrue(voice.IsStopped);
			driver.Dispose();
		}

		[Test]
		public void NullVoice_Loop_WrapsElapsed()
		{
			var driver = new NullDriver();
			driver.Initialize(new AudioSettings());

			var format = new BufferFormat
			{
				SampleRate = 44100,
				Channels = 1,
				BitDepth = 16,
				DataSize = 44100 * 2 // 1 second
			};
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "loop-buffer");

			var source = new TestSource(buffer, PlaybackMode.Loop);
			var voice = driver.Play(source, null);
			Assert.IsTrue(voice.IsPlaying);

			driver.Update(2.5f); // 2.5 seconds on a 1-second loop -> 0.5 elapsed
			Assert.IsFalse(voice.IsStopped);
			Assert.AreEqual(0.5f, voice.ElapsedTime, 0.0001f);
			driver.Dispose();
		}

		[Test]
		public void NullVoice_PauseResume_RespectsState()
		{
			var driver = new NullDriver();
			driver.Initialize(new AudioSettings());

			var format = new BufferFormat
			{
				SampleRate = 44100,
				Channels = 1,
				BitDepth = 16,
				DataSize = 44100 * 2
			};
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "buffer");
			var source = new TestSource(buffer, PlaybackMode.OneShot);
			var voice = driver.Play(source, null);

			voice.Pause();
			Assert.IsTrue(voice.IsPaused);
			driver.Update(0.5f);
			Assert.AreEqual(0f, voice.ElapsedTime, 0.0001f);

			voice.Resume();
			Assert.IsTrue(voice.IsPlaying);
			driver.Update(0.5f);
			Assert.AreEqual(0.5f, voice.ElapsedTime, 0.0001f);
			driver.Dispose();
		}

		private class TestSource : ISource
		{
			public Guid Id { get; } = Guid.NewGuid();
			public string Name { get; } = "TestSource";
			public IBuffer Buffer { get; }
			public float DefaultVolume { get; set; } = 1f;
			public float DefaultPitch { get; set; } = 1f;
			public PlaybackMode DefaultPlaybackMode { get; set; }
			public SpatialSettings Spatial { get; set; } = new SpatialSettings { Is2D = true };
			public string[] Tags { get; set; } = new string[0];

			public TestSource(IBuffer buffer, PlaybackMode mode)
			{
				Buffer = buffer;
				DefaultPlaybackMode = mode;
			}

			public IVoice Play(VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();
			public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();
			public void Dispose() { }
		}
	}
}
