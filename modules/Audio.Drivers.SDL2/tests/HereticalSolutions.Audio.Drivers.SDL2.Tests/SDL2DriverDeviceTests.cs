using System;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SDL2.Tests
{
	/// <summary>
	/// Device-dependent SDL2 driver behavior. Clean-skips exactly like the source
	/// Audio.Tests SDL2DriverTests fixture when SDL cannot open an audio device,
	/// so the suite stays deterministic in headless environments (the CI image
	/// has no audio device; the SDL2 natives still resolve from the package
	/// runtimes asset).
	/// </summary>
	[TestFixture]
	public class SDL2DriverDeviceTests
	{
		private SDL2Driver driver;

		[SetUp]
		public void Setup()
		{
			SDL2DriverRegistration.Register();
			driver = new SDL2Driver();
			if (!driver.Initialize(new AudioSettings()))
			{
				driver = null;
				Assert.Pass("No SDL audio device available — skipping");
			}
		}

		[TearDown]
		public void TearDown()
		{
			driver?.Dispose();
		}

		[Test]
		public void EnumerateDevices_ReturnsAtLeastOne()
		{
			var list = driver.EnumerateDevices();
			Assert.IsTrue(list.Count >= 1);
		}

		[Test]
		public void Play_ReturnsPlayingVoice_StopStopsIt()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			var bytes = new byte[format.DataSize];
			IBuffer buffer = driver.CreateBuffer(bytes, format, "test");
			ISource source = driver.CreateSource(buffer, "test");

			IVoice voice = driver.Play(source, null);
			Assert.IsTrue(voice.IsPlaying);

			voice.Stop();
			Assert.IsTrue(voice.IsStopped);

			driver.DestroyBuffer(buffer);
		}

		[Test]
		public void PlayAt_SetsVoicePosition()
		{
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 44100 * 2 * 2 };
			var bytes = new byte[format.DataSize];
			IBuffer buffer = driver.CreateBuffer(bytes, format, "test");
			ISource source = driver.CreateSource(buffer, "test");

			var position = new System.Numerics.Vector3(1f, 2f, 3f);
			IVoice voice = driver.PlayAt(source, position, null);
			Assert.AreEqual(position, voice.Position);

			voice.Stop();
			driver.DestroyBuffer(buffer);
		}
	}
}