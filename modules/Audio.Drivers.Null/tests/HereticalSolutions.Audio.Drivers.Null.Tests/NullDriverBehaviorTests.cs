using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.Null.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.Null.Tests
{
	/// <summary>
	/// Guard- and behavior-path tests for the Null driver beyond the imported source
	/// timing fixture: initialization lifecycle, play/source guards, buffer and format
	/// derivation, the file/streaming buffer stubs, device enumeration, volume and
	/// speed-of-sound setters, spatial setters on null and foreign voices, listener
	/// defaults and explicit poses, external pushed-PCM voice sources (unbounded
	/// playback and flush), voice tracking/removal, the optional-logger path, and
	/// dispose idempotence. The driver needs no audio device, so every path runs
	/// deterministically headless.
	/// </summary>
	public class NullDriverBehaviorTests
	{
		private static AudioSettings Settings() => new AudioSettings
		{
			SampleRate = 44100
		};

		private static NullDriver Initialized()
		{
			var driver = new NullDriver();
			Assert.IsTrue(driver.Initialize(Settings()));
			return driver;
		}

		// The driver's own 1-second mono 16-bit test format (44100 frames).
		private static BufferFormat OneSecondMono16Bit() => new BufferFormat
		{
			SampleRate = 44100,
			Channels = 1,
			BitDepth = 16,
			DataSize = 44100 * 2
		};

		[Test]
		public void Initialize_And_Shutdown_ToggleInitializedState()
		{
			var driver = new NullDriver();
			Assert.IsFalse(driver.IsInitialized);

			Assert.IsTrue(driver.Initialize(Settings()));
			Assert.IsTrue(driver.IsInitialized);

			driver.Shutdown();
			Assert.IsFalse(driver.IsInitialized);
			Assert.AreEqual(0, driver.ActiveVoiceCount);
		}

		[Test]
		public void Play_RejectsNullSource()
		{
			var driver = Initialized();

			Assert.Throws<ArgumentNullException>(() => driver.Play(null));
			Assert.Throws<ArgumentNullException>(() => driver.PlayAt(null, Vector3.Zero));
		}

		[Test]
		public void CreateSource_RejectsForeignBuffer()
		{
			var driver = Initialized();

			var ex = Assert.Throws<ArgumentException>(() => driver.CreateSource(new ForeignBuffer()));
			StringAssert.Contains("another driver", ex.Message);
		}

		[Test]
		public void CreateBuffer_DerivesFormatAndDuration()
		{
			var driver = Initialized();
			var format = OneSecondMono16Bit();

			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "tone");

			Assert.AreEqual("tone", buffer.Name);
			Assert.AreEqual(format, buffer.Format);
			Assert.AreEqual(BufferState.Ready, buffer.State);
			Assert.AreEqual(1.0, buffer.Duration.TotalSeconds, 0.001);
			Assert.AreEqual(44100 * 2, buffer.DataSize);
			Assert.IsFalse(buffer.IsStreaming);
			Assert.AreSame(driver, buffer.Owner);
			Assert.IsEmpty(buffer.Samples, "The null buffer does not retain the input PCM");
			Assert.DoesNotThrow(() => driver.DestroyBuffer(buffer));
		}

		[Test]
		public void CreateBuffer_DefaultsNameAndHandlesEmptyData()
		{
			var driver = Initialized();
			var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 0 };

			var buffer = driver.CreateBuffer(new byte[0], format);

			Assert.AreEqual("NullBuffer", buffer.Name);
			Assert.AreEqual(TimeSpan.Zero, buffer.Duration);
		}

		[Test]
		public void CreateBufferFromFile_ReturnsOneSecondSilenceStub()
		{
			var driver = Initialized();

			var buffer = driver.CreateBufferFromFile("missing.wav");

			Assert.AreEqual("missing.wav", buffer.Name);
			Assert.AreEqual(44100, buffer.Format.SampleRate);
			Assert.AreEqual(1, buffer.Format.Channels);
			Assert.AreEqual(16, buffer.Format.BitDepth);
			Assert.AreEqual(44100 * 2, buffer.DataSize);
			Assert.AreEqual(1.0, buffer.Duration.TotalSeconds, 0.001);
		}

		[Test]
		public void CreateStreamingBuffer_IsStreamingWithFixedChunks()
		{
			var driver = Initialized();

			var buffer = driver.CreateStreamingBuffer("stream.ogg", "stream");

			Assert.IsTrue(buffer.IsStreaming);
			Assert.IsInstanceOf<IStreamingBuffer>(buffer);
			Assert.AreEqual("stream", buffer.Name);
			Assert.AreEqual(4096, ((IStreamingBuffer)buffer).ChunkSize);
			Assert.AreEqual(1f, ((IStreamingBuffer)buffer).BufferedPercentage);
			Assert.AreEqual(0, ((IStreamingBuffer)buffer).Underruns);
			Assert.AreEqual(TimeSpan.Zero, buffer.Duration);
		}

		[Test]
		public void EnumerateDevices_ReturnsSingleNullDevice()
		{
			var driver = Initialized();

			var devices = driver.EnumerateDevices();

			Assert.AreEqual(1, devices.Count);
			Assert.AreEqual("null-device", devices[0].Id);
			Assert.AreEqual("Null Driver Device", devices[0].Name);
			Assert.IsTrue(devices[0].IsDefault);
		}

		[Test]
		public void GlobalVolume_ClampsToUnitRange()
		{
			var driver = Initialized();

			driver.GlobalVolume = 2f;
			Assert.AreEqual(1f, driver.GlobalVolume);
			driver.GlobalVolume = -1f;
			Assert.AreEqual(0f, driver.GlobalVolume);
			driver.GlobalVolume = 0.5f;
			Assert.AreEqual(0.5f, driver.GlobalVolume);
		}

		[Test]
		public void SpeedOfSound_DefaultsAndIsSettable()
		{
			var driver = Initialized();

			Assert.AreEqual(343f, driver.SpeedOfSound);
			driver.SpeedOfSound = 400f;
			Assert.AreEqual(400f, driver.SpeedOfSound);
		}

		[Test]
		public void SpatialSetters_UpdateNullVoiceAndIgnoreForeignVoices()
		{
			var driver = Initialized();
			var format = OneSecondMono16Bit();
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "tone");
			var voice = driver.Play(driver.CreateSource(buffer, "tone"));

			var position = new Vector3(1f, 2f, 3f);
			var velocity = new Vector3(4f, 5f, 6f);

			driver.Set3DSourcePosition(voice, position);
			driver.Set3DSourceVelocity(voice, velocity);
			Assert.AreEqual(position, ((NullVoice)voice).Position.Value);
			Assert.AreEqual(velocity, ((NullVoice)voice).Velocity.Value);

			Assert.DoesNotThrow(() => driver.Set3DSourcePosition(new ForeignVoice(), position));
			Assert.DoesNotThrow(() => driver.Set3DSourceVelocity(new ForeignVoice(), velocity));
			Assert.DoesNotThrow(() => driver.Set3DListenerPose(driver.CreateListener()));
			Assert.DoesNotThrow(() => driver.Set3DSourceAttenuation(voice, DistanceModel.Exponential, 2f));
			Assert.DoesNotThrow(() => driver.Set3DSourceMinMaxDistance(voice, 1f, 100f));
			Assert.DoesNotThrow(() => driver.Set3DSourceDoppler(voice, 1.5f));
		}

		[Test]
		public void CreateListener_DefaultsAndExplicitPose()
		{
			var driver = Initialized();

			var listener = driver.CreateListener();
			Assert.AreEqual("Null Listener", listener.Name);
			Assert.AreEqual(Vector3.Zero, listener.Position);
			Assert.AreEqual(Vector3.Zero, listener.Forward);
			Assert.AreEqual(Vector3.Zero, listener.Up);
			Assert.DoesNotThrow(listener.Dispose);

			var pose = new Vector3(1f, 2f, 3f);
			var forward = new Vector3(0f, 0f, 1f);
			var up = new Vector3(0f, 1f, 0f);
			var positioned = driver.CreateListener(pose, forward, up);
			Assert.AreEqual(pose, positioned.Position);
			Assert.AreEqual(forward, positioned.Forward);
			Assert.AreEqual(up, positioned.Up);
			Assert.AreEqual(Vector3.Cross(forward, up), positioned.Right);
			Assert.DoesNotThrow(positioned.Dispose);
		}

		[Test]
		public void ExternalVoiceSource_PushesPlaysUnboundedAndFlushes()
		{
			var driver = Initialized();

			var external = driver.CreateExternalVoiceSource("chat");
			Assert.IsInstanceOf<IExternalVoiceSource>(external);
			Assert.IsInstanceOf<NullExternalVoiceSource>(external);
			Assert.IsTrue(external.IsStreaming);
			Assert.IsNull(external.Buffer, "Streaming sources carry no static buffer");
			Assert.AreEqual(0, ((NullExternalVoiceSource)external).QueuedFrames);

			var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 32, DataSize = 0 };
			var samples = new float[4410];

			external.PushPcm(samples, 4410, format);
			Assert.AreEqual(4410, ((NullExternalVoiceSource)external).QueuedFrames);
			Assert.Throws<ArgumentNullException>(() => external.PushPcm(null, 0, format));

			var voice = external.Play();
			Assert.IsTrue(voice.IsPlaying);
			Assert.AreEqual(0f, voice.TotalDuration, "Unbounded sources have no total duration");

			driver.Update(10f);
			Assert.IsTrue(voice.IsPlaying, "Unbounded external streams run until stopped");

			external.Flush();
			Assert.AreEqual(0, ((NullExternalVoiceSource)external).QueuedFrames);
			driver.Update(10f);
			Assert.IsTrue(voice.IsPlaying, "An emptied queue does not stop the simulated voice");

			var positioned = external.PlayAt(new Vector3(1f, 2f, 3f));
			Assert.IsTrue(positioned.IsPlaying);
			Assert.AreEqual(new Vector3(1f, 2f, 3f), ((NullVoice)positioned).Position.Value);

			external.PushPcm(samples, 4410, format);
			external.Dispose();
			Assert.AreEqual(0, ((NullExternalVoiceSource)external).QueuedFrames, "Dispose flushes the queue");

			driver.Dispose();
		}

		[Test]
		public void VoiceTracking_CountsPlayingVoicesAndRemovesFinishedOnes()
		{
			var driver = Initialized();
			Assert.AreEqual(0, driver.ActiveVoiceCount);
			Assert.AreEqual(128, driver.MaxVoiceCount);

			var format = OneSecondMono16Bit();
			var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "tone");
			var source = driver.CreateSource(buffer, "tone");

			driver.Play(source);
			driver.Play(source);
			Assert.AreEqual(2, driver.ActiveVoiceCount);

			driver.Update(1.5f);
			Assert.AreEqual(0, driver.ActiveVoiceCount, "One-shot voices stop at buffer end and leave the active list");
		}

		[Test]
		public void Initialize_WithLogger_RecordsInitializationMessage()
		{
			var logger = new RecordingLogger();
			var driver = new NullDriver(logger);

			Assert.IsTrue(driver.Initialize(Settings()));
			CollectionAssert.Contains(logger.Messages, "NullDriver initialized");
		}

		[Test]
		public void Dispose_IsIdempotentAndSafeAfterShutdown()
		{
			var driver = Initialized();

			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.IsFalse(driver.IsInitialized);
			Assert.DoesNotThrow(() => driver.Dispose());
			Assert.DoesNotThrow(() => driver.Update(0.016f));
			Assert.DoesNotThrow(() => driver.Shutdown());
			Assert.DoesNotThrow(() => driver.DestroyBuffer(null));
		}
	}
}