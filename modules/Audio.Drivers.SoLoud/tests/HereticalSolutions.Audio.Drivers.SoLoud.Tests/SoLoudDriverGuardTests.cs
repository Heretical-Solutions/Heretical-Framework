using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.SoLoud.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SoLoud.Tests
{
	/// <summary>
	/// Guard-path tests for the SoLoud driver: the full uninitialized surface and the
	/// clean native-library-absent failure path. The test project references the driver
	/// as a project reference, so no native library is present in the test output and the
	/// P/Invoke failure path is exercised deterministically.
	/// </summary>
	public class SoLoudDriverGuardTests
	{
		private static AudioSettings Settings() => new AudioSettings
		{
			SampleRate = 44100,
			BufferSize = 512
		};

		[Test]
		public void Uninitialized_BufferCreation_IsRejected()
		{
			var driver = new SoLoudDriver();
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 4 };
			var ex = Assert.Throws<InvalidOperationException>(
				() => driver.CreateBuffer(new byte[4], format));
			StringAssert.Contains("not initialized", ex.Message);
			Assert.Throws<InvalidOperationException>(() => driver.CreateBufferFromFile("missing.wav"));
			Assert.Throws<InvalidOperationException>(() => driver.CreateStreamingBuffer("missing.ogg"));
		}

		[Test]
		public void Uninitialized_Play_RejectsNullAndForeignSources()
		{
			var driver = new SoLoudDriver();
			Assert.Throws<ArgumentNullException>(() => driver.Play(null));
			Assert.Throws<ArgumentNullException>(() => driver.PlayAt(null, Vector3.Zero));
			var foreign = Assert.Throws<ArgumentException>(() => driver.Play(new ForeignSource()));
			StringAssert.Contains("Not a SoLoud source", foreign.Message);
			Assert.Throws<ArgumentException>(() => driver.PlayAt(new ForeignSource(), Vector3.One));
		}

		[Test]
		public void Uninitialized_CountsAndNoOps_AreSafe()
		{
			var driver = new SoLoudDriver();
			Assert.AreEqual(0, driver.ActiveVoiceCount);
			Assert.AreEqual(128, driver.MaxVoiceCount);
			Assert.DoesNotThrow(() => driver.Update(0.016f));
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.DoesNotThrow(() => driver.DestroyBuffer(null));
		}

		[Test]
		public void Uninitialized_VolumeAndSpeedOfSound_AreLocalOnly()
		{
			var driver = new SoLoudDriver();
			driver.GlobalVolume = 2f;
			Assert.AreEqual(1f, driver.GlobalVolume);
			driver.GlobalVolume = -1f;
			Assert.AreEqual(0f, driver.GlobalVolume);
			driver.GlobalVolume = 0.5f;
			Assert.AreEqual(0.5f, driver.GlobalVolume);
			driver.SpeedOfSound = 400f;
			Assert.AreEqual(400f, driver.SpeedOfSound);
			Assert.IsFalse(driver.IsInitialized);
		}

		[Test]
		public void Uninitialized_CreateListener_SucceedsWithoutNative()
		{
			var driver = new SoLoudDriver();
			var listener = driver.CreateListener();
			Assert.IsNotNull(listener);
			Assert.AreEqual("SoLoud Listener", listener.Name);
			Assert.AreEqual(Vector3.Zero, listener.Position);
			Assert.AreEqual(Vector3.UnitZ, listener.Forward);
			Assert.AreEqual(Vector3.UnitY, listener.Up);
			Assert.DoesNotThrow(listener.Dispose);

			var pose = new Vector3(1f, 2f, 3f);
			var forward = new Vector3(0f, 0f, 1f);
			var up = new Vector3(0f, 1f, 0f);
			var positioned = driver.CreateListener(pose, forward, up);
			Assert.AreEqual(pose, positioned.Position);
			Assert.AreEqual(forward, positioned.Forward);
			Assert.AreEqual(up, positioned.Up);
			Assert.DoesNotThrow(positioned.Dispose);
		}

		[Test]
		public void Uninitialized_CreateSource_RejectsForeignBuffer()
		{
			var driver = new SoLoudDriver();
			var ex = Assert.Throws<ArgumentException>(() => driver.CreateSource(new ForeignBuffer()));
			StringAssert.Contains("another driver", ex.Message);
		}

		[Test]
		public void Initialize_WithoutNativeLibrary_FailsCleanly()
		{
			var driver = new SoLoudDriver();
			bool initialized = false;
			Assert.DoesNotThrow(() => { initialized = driver.Initialize(Settings()); });
			Assert.IsFalse(initialized, "Expected a clean failure: no SoLoud native library is deployed to the test output");
			Assert.IsFalse(driver.IsInitialized);
			Assert.DoesNotThrow(() => driver.Update(0.016f));
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.DoesNotThrow(() => driver.Dispose());
		}

		[Test]
		public void Initialize_AfterFailure_IsRetryableAndDisposeIsIdempotent()
		{
			var driver = new SoLoudDriver();
			Assert.IsFalse(driver.Initialize(Settings()));
			Assert.IsFalse(driver.Initialize(Settings()));
			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.IsFalse(driver.IsInitialized);
		}
	}
}