using System;
using System.Linq;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.SpatialAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.SpatialAudio.Tests
{
	[TestFixture]
	public class SpatialAudioSourceTests
	{
		private AudioEngine engine;
		private SpatialAudioEngine spatial;
		private StubSpatialAudioDriver driver;
		private IBuffer buffer;

		[SetUp]
		public void SetUp()
		{
			engine = StubDriverCatalog.CreateEngine();
			spatial = new SpatialAudioEngine(engine);
			driver = (StubSpatialAudioDriver)spatial.ActiveDriver;
			buffer = spatial.CreateBuffer(new byte[64], new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 64 }, "test");
		}

		[TearDown]
		public void TearDown()
		{
			spatial?.Dispose();
		}

		private SpatialAudioSource CreateSpatialSource(string name = "src")
		{
			return spatial.CreateSource(buffer, name);
		}

		private static StubSource StubOf(SpatialAudioSource source)
		{
			return (StubSource)source.DriverSource;
		}

		[Test]
		public void Play_SpatialCapable3D_RoutesToPlayAt()
		{
			var source = CreateSpatialSource();
			source.Position = new Vector3(3f, 0f, 4f);

			var voice = source.Play();

			Assert.IsNotNull(voice);
			Assert.AreEqual(0, StubOf(source).PlayCalls.Count);
			Assert.AreEqual(1, StubOf(source).PlayAtCalls.Count);
			Assert.AreEqual(source.Position, StubOf(source).PlayAtCalls[0].Position);
			Assert.AreEqual(1, source.LiveVoices.Count);
			Assert.IsTrue(source.IsPlaying);
		}

		[Test]
		public void Play_2DSource_RoutesToPlay()
		{
			var source = CreateSpatialSource();
			source.Is2D = true;

			source.Play();

			Assert.AreEqual(1, StubOf(source).PlayCalls.Count);
			Assert.AreEqual(0, StubOf(source).PlayAtCalls.Count);
		}

		[Test]
		public void Play_WithoutSpatialCapability_FallsBackToPlay()
		{
			engine.SwitchDriver(new StubAudioDriver());
			var plain = (StubAudioDriver)engine.ActiveDriver;
			Assert.IsNull(engine.ActiveDriver.GetCapability<ISpatialAudioDriver>());

			var plainBuffer = spatial.CreateBuffer(new byte[64], new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 64 }, "plain");
			var source = spatial.CreateSource(plainBuffer, "src");
			Assert.AreEqual(1, plain.CreateSourceCalls);

			source.Play();

			Assert.AreEqual(1, ((StubSource)source.DriverSource).PlayCalls.Count);
			Assert.AreEqual(0, ((StubSource)source.DriverSource).PlayAtCalls.Count);
		}

		[Test]
		public void PlayAt_AlwaysRoutesToPlayAt()
		{
			var source = CreateSpatialSource();
			source.Is2D = true; // explicit PlayAt wins over the 2D flag

			var position = new Vector3(1f, 2f, 3f);
			source.PlayAt(position);

			Assert.AreEqual(1, StubOf(source).PlayAtCalls.Count);
			Assert.AreEqual(position, StubOf(source).PlayAtCalls[0].Position);
			Assert.AreEqual(0, StubOf(source).PlayCalls.Count);
		}

		[Test]
		public void Play_PublishesVoiceStartedEvent()
		{
			var source = CreateSpatialSource();
			VoiceStartedEvent started = default;
			var seen = 0;
			spatial.Events.Subscribe<VoiceStartedEvent>(e => { started = e; seen++; });

			var voice = source.Play();

			Assert.AreEqual(1, seen);
			Assert.AreSame(voice, started.Voice);
			Assert.AreSame(source, started.Source);
		}

		[Test]
		public void Play_AfterDispose_Throws()
		{
			var source = CreateSpatialSource();
			source.Dispose();

			Assert.Throws<ObjectDisposedException>(() => source.Play());
			Assert.Throws<ObjectDisposedException>(() => source.PlayAt(Vector3.Zero));
		}

		[Test]
		public void StopAll_StopsEveryLiveVoice()
		{
			var source = CreateSpatialSource();
			source.Play();
			source.Play();

			source.StopAll();

			Assert.AreEqual(2, source.LiveVoices.Count);
			foreach (var voice in source.LiveVoices)
				Assert.IsTrue(((StubVoice)voice).StopCalled);
		}

		[Test]
		public void IsPlaying_ReflectsLiveVoiceStates()
		{
			var source = CreateSpatialSource();
			Assert.IsFalse(source.IsPlaying);

			var voice = source.Play();
			Assert.IsTrue(source.IsPlaying);

			((StubVoice)voice).State = VoiceState.Stopped;
			Assert.IsFalse(source.IsPlaying);
		}

		[Test]
		public void Update_PushesPositionAndVelocityToSpatialVoices()
		{
			var source = CreateSpatialSource();
			source.Position = new Vector3(7f, 0f, 0f);
			source.Velocity = new Vector3(0f, 0f, 2f);
			var voice = source.Play();

			spatial.Update(1f / 60f);

			Assert.AreEqual(1, driver.SourcePositionCalls.Count);
			Assert.AreSame(voice, driver.SourcePositionCalls[0].Voice);
			Assert.AreEqual(source.Position, driver.SourcePositionCalls[0].Position);
			Assert.AreEqual(1, driver.SourceVelocityCalls.Count);
			Assert.AreEqual(source.Velocity, driver.SourceVelocityCalls[0].Velocity);
		}

		[Test]
		public void Update_2DSource_DoesNotPushSpatialTransform()
		{
			var source = CreateSpatialSource();
			source.Is2D = true;
			source.Play();

			spatial.Update(1f / 60f);

			Assert.IsEmpty(driver.SourcePositionCalls);
			Assert.IsEmpty(driver.SourceVelocityCalls);
			Assert.AreEqual(1, source.LiveVoices.Count);
		}

		[Test]
		public void Dispose_StopsAndDisposesVoicesAndDriverSource()
		{
			var source = CreateSpatialSource();
			var voice = source.Play();
			var stubSource = StubOf(source);
			var stubVoice = (StubVoice)voice;

			source.Dispose();

			Assert.IsTrue(stubVoice.StopCalled);
			Assert.IsTrue(stubVoice.Disposed);
			Assert.IsTrue(stubSource.Disposed);
			Assert.AreEqual(0, source.LiveVoices.Count);
		}

		[Test]
		public void Dispose_IsIdempotent()
		{
			var source = CreateSpatialSource();
			source.Play();

			source.Dispose();
			Assert.DoesNotThrow(() => source.Dispose());
		}

		[Test]
		public void TransformProperties_MirrorOntoDriverSource()
		{
			var source = CreateSpatialSource();
			var stubSource = StubOf(source);

			source.Volume = 0.25f;
			source.Pitch = 1.5f;
			source.DefaultPlaybackMode = PlaybackMode.Loop;
			source.Spatial = new SpatialSettings { MinDistance = 2f, MaxDistance = 20f };

			Assert.AreEqual(0.25f, stubSource.DefaultVolume);
			Assert.AreEqual(1.5f, stubSource.DefaultPitch);
			Assert.AreEqual(PlaybackMode.Loop, stubSource.DefaultPlaybackMode);
			Assert.AreEqual(2f, stubSource.Spatial.MinDistance);
			Assert.AreEqual(20f, stubSource.Spatial.MaxDistance);

			source.Is2D = true;
			Assert.IsTrue(stubSource.Spatial.Is2D);
			Assert.AreEqual(Vector3.UnitZ, source.Forward);
		}
	}
}