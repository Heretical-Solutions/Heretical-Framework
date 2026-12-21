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
	public class SpatialAudioEngineTests
	{
		private AudioEngine engine;
		private SpatialAudioEngine spatial;
		private StubSpatialAudioDriver driver;

		[SetUp]
		public void SetUp()
		{
			engine = StubDriverCatalog.CreateEngine();
			spatial = new SpatialAudioEngine(engine);
			driver = (StubSpatialAudioDriver)spatial.ActiveDriver;
		}

		[TearDown]
		public void TearDown()
		{
			spatial?.Dispose();
		}

		private IBuffer CreateTestBuffer(string name = "test")
		{
			return spatial.CreateBuffer(new byte[64], new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 64 }, name);
		}

		[Test]
		public void Constructor_NullEngine_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => new SpatialAudioEngine(null));
		}

		[Test]
		public void Constructor_ExposesEngineAndActiveDriver()
		{
			Assert.AreSame(engine, spatial.Engine);
			Assert.AreSame(driver, spatial.ActiveDriver);
			Assert.IsNotNull(spatial.Events);
			Assert.AreEqual(0, spatial.Sources.Count);
			Assert.AreEqual(0, spatial.Listeners.Count);
			Assert.IsNull(spatial.PrimaryListener);
		}

		[Test]
		public void CreateListener_FirstBecomesPrimary()
		{
			var first = spatial.CreateListener("first");
			var second = spatial.CreateListener("second");

			Assert.AreSame(first, spatial.PrimaryListener);
			Assert.AreEqual(2, spatial.Listeners.Count);
			Assert.Contains(first, spatial.Listeners.ToList());
			Assert.Contains(second, spatial.Listeners.ToList());
			Assert.AreEqual(2, driver.CreateListenerCalls);
			Assert.AreEqual("first", first.Name);
			Assert.AreEqual("second", second.Name);
		}

		[Test]
		public void CreateListener_WithPose_AppliesPoseToDriver()
		{
			var position = new Vector3(1f, 2f, 3f);
			var forward = Vector3.UnitZ;
			var up = Vector3.UnitY;

			var listener = spatial.CreateListener(position, forward, up, "posed");

			Assert.AreEqual(position, listener.Position);
			Assert.AreEqual(forward, listener.Forward);
			Assert.AreEqual(up, listener.Up);
			Assert.AreSame(listener.DriverListener, driver.ListenerPoseCalls.Single());
		}

		[Test]
		public void SetPrimaryListener_SwitchesPrimary()
		{
			var first = spatial.CreateListener("first");
			var second = spatial.CreateListener("second");

			spatial.SetPrimaryListener(second);

			Assert.AreSame(second, spatial.PrimaryListener);
		}

		[Test]
		public void SetPrimaryListener_Null_Throws()
		{
			spatial.CreateListener("first");
			Assert.Throws<ArgumentNullException>(() => spatial.SetPrimaryListener(null));
		}

		[Test]
		public void SetPrimaryListener_ForeignListener_Throws()
		{
			spatial.CreateListener("mine");
			var otherEngine = StubDriverCatalog.CreateEngine();
			try
			{
				var otherSpatial = new SpatialAudioEngine(otherEngine);
				var foreign = otherSpatial.CreateListener("foreign");
				Assert.Throws<ArgumentException>(() => spatial.SetPrimaryListener(foreign));
			}
			finally
			{
				otherEngine.Dispose();
			}
		}

		[Test]
		public void DestroyListener_RemovesListenerAndReassignsPrimary()
		{
			var first = spatial.CreateListener("first");
			var second = spatial.CreateListener("second");
			var firstDriverListener = (StubListener)first.DriverListener;

			spatial.DestroyListener(first);

			Assert.AreEqual(1, spatial.Listeners.Count);
			Assert.AreSame(second, spatial.PrimaryListener);
			Assert.IsTrue(firstDriverListener.Disposed);

			spatial.DestroyListener(second);

			Assert.AreEqual(0, spatial.Listeners.Count);
			Assert.IsNull(spatial.PrimaryListener);
		}

		[Test]
		public void DestroyListener_Null_IsNoOp()
		{
			spatial.CreateListener("first");
			spatial.DestroyListener(null);
			Assert.AreEqual(1, spatial.Listeners.Count);
		}

		[Test]
		public void LoadBuffer_CachesByPathKey()
		{
			var first = spatial.LoadBuffer("sounds/a.wav");
			var second = spatial.LoadBuffer("sounds/a.wav");

			Assert.AreSame(first, second);
			Assert.AreEqual(1, driver.CreateBufferFromFileCalls);
			Assert.AreEqual("sounds/a.wav", ((StubBuffer)first).Name);
		}

		[Test]
		public void LoadBuffer_WithName_CachesByNameKey()
		{
			var buffer = spatial.LoadBuffer("sounds/a.wav", "named");

			Assert.AreEqual("named", ((StubBuffer)buffer).Name);
			Assert.AreEqual(1, driver.CreateBufferFromFileCalls);

			var again = spatial.LoadBuffer("other/b.wav", "named");
			Assert.AreSame(buffer, again);
			Assert.AreEqual(1, driver.CreateBufferFromFileCalls);
		}

		[Test]
		public void ReleaseBuffer_DisposesAtZeroAndEvictsCache()
		{
			var buffer = spatial.LoadBuffer("sounds/a.wav");
			var stub = (StubBuffer)buffer;

			spatial.ReleaseBuffer("sounds/a.wav");

			Assert.IsTrue(stub.Disposed);

			var recreated = spatial.LoadBuffer("sounds/a.wav");
			Assert.AreNotSame(buffer, recreated);
			Assert.AreEqual(2, driver.CreateBufferFromFileCalls);
		}

		[Test]
		public void CreateBuffer_RawPcm_GoesThroughDriver()
		{
			var format = new BufferFormat { SampleRate = 48000, Channels = 2, BitDepth = 16, DataSize = 128 };
			var buffer = spatial.CreateBuffer(new byte[128], format, "raw");

			Assert.AreEqual(1, driver.CreateBufferCalls);
			Assert.AreEqual("raw", ((StubBuffer)buffer).Name);
			Assert.AreEqual(128, ((StubBuffer)buffer).DataSize);
			Assert.AreEqual(format.SampleRate, ((StubBuffer)buffer).Format.SampleRate);
		}

		[Test]
		public void CreateSource_RegistersWithDriver()
		{
			var buffer = CreateTestBuffer();
			var source = spatial.CreateSource(buffer, "src");

			Assert.AreEqual(1, driver.CreateSourceCalls);
			Assert.AreEqual(1, spatial.Sources.Count);
			Assert.AreSame(source, spatial.Sources[0]);
			Assert.AreSame(buffer, source.Buffer);
			Assert.AreEqual("src", source.Name);
		}

		[Test]
		public void DestroySource_RemovesAndDisposes()
		{
			var buffer = CreateTestBuffer();
			var source = spatial.CreateSource(buffer, "src");
			var stubSource = (StubSource)source.DriverSource;

			spatial.DestroySource(source);

			Assert.AreEqual(0, spatial.Sources.Count);
			Assert.IsTrue(stubSource.Disposed);
		}

		[Test]
		public void DestroySource_Null_IsNoOp()
		{
			spatial.DestroySource(null);
			Assert.AreEqual(0, spatial.Sources.Count);
		}

		[Test]
		public void Play2D_RoutesToDriverPlayWithoutPosition()
		{
			var buffer = CreateTestBuffer();
			VoiceStartedEvent started = default;
			var seen = 0;
			spatial.Events.Subscribe<VoiceStartedEvent>(e => { started = e; seen++; });

			var voice = spatial.Play2D(buffer, volume: 0.5f, pitch: 1.25f);

			var source = spatial.Sources.Single();
			Assert.IsTrue(source.Is2D);
			var stubSource = (StubSource)source.DriverSource;
			Assert.AreEqual(1, stubSource.PlayCalls.Count);
			Assert.AreEqual(0, stubSource.PlayAtCalls.Count);
			Assert.AreEqual(0.5f, stubSource.PlayCalls[0].Value.Volume);
			Assert.AreEqual(1.25f, stubSource.PlayCalls[0].Value.Pitch);
			Assert.AreEqual(1, seen);
			Assert.AreSame(voice, started.Voice);
			Assert.AreSame(source, started.Source);
		}

		[Test]
		public void Play3D_RoutesToDriverPlayAtWithPosition()
		{
			var buffer = CreateTestBuffer();
			var position = new Vector3(2f, 0f, 5f);

			var voice = spatial.Play3D(buffer, position, volume: 0.75f);

			var source = spatial.Sources.Single();
			Assert.IsFalse(source.Is2D);
			Assert.AreEqual(position, source.Position);
			var stubSource = (StubSource)source.DriverSource;
			Assert.AreEqual(0, stubSource.PlayCalls.Count);
			Assert.AreEqual(1, stubSource.PlayAtCalls.Count);
			Assert.AreEqual(position, stubSource.PlayAtCalls[0].Position);
			Assert.AreEqual(0.75f, stubSource.PlayAtCalls[0].Overrides.Value.Volume);
			Assert.IsNotNull(voice);
		}

		[Test]
		public void Update_SyncsListenerPoseSourceTransformAndDriver()
		{
			var listener = spatial.CreateListener(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, "main");
			var buffer = CreateTestBuffer();
			var source = spatial.CreateSource(buffer, "src");
			source.Position = new Vector3(5f, 0f, 0f);
			source.Velocity = new Vector3(1f, 0f, 0f);
			var voice = source.Play();

			driver.ListenerPoseCalls.Clear();
			spatial.Update(1f / 60f);

			// The source implementation pushes the primary pose twice per Update:
			// once via SpatialAudioListener.Apply() and once via the engine's own
			// direct Set3DListenerPose call. Carried verbatim; pinned here.
			Assert.AreEqual(2, driver.ListenerPoseCalls.Count);
			foreach (var recorded in driver.ListenerPoseCalls)
				Assert.AreSame(listener.DriverListener, recorded);
			Assert.AreEqual(1, driver.SourcePositionCalls.Count);
			Assert.AreSame(voice, driver.SourcePositionCalls[0].Voice);
			Assert.AreEqual(source.Position, driver.SourcePositionCalls[0].Position);
			Assert.AreEqual(1, driver.SourceVelocityCalls.Count);
			Assert.AreEqual(source.Velocity, driver.SourceVelocityCalls[0].Velocity);
			Assert.AreEqual(1, driver.UpdateCalls);
		}

		[Test]
		public void Update_ReclaimsStoppedVoicesAndPublishesEvent()
		{
			var buffer = CreateTestBuffer();
			var source = spatial.CreateSource(buffer, "src");
			var voice = source.Play();
			var stubVoice = (StubVoice)voice;
			VoiceStoppedEvent stopped = default;
			var seen = 0;
			spatial.Events.Subscribe<VoiceStoppedEvent>(e => { stopped = e; seen++; });

			stubVoice.State = VoiceState.Stopped;
			spatial.Update(1f / 60f);

			Assert.AreEqual(1, seen);
			Assert.AreSame(voice, stopped.Voice);
			Assert.AreSame(source, stopped.Source);
			Assert.AreEqual(0, source.LiveVoices.Count);
			Assert.IsTrue(stubVoice.Disposed);
		}

		[Test]
		public void Dispose_DisposesSourcesListenersAndEngine()
		{
			var listener = spatial.CreateListener("main");
			var buffer = CreateTestBuffer();
			var source = spatial.CreateSource(buffer, "src");
			var voice = source.Play();
			var stubSource = (StubSource)source.DriverSource;
			var stubListener = (StubListener)listener.DriverListener;
			var stubVoice = (StubVoice)voice;
			var sources = spatial.Sources;
			var listeners = spatial.Listeners;

			spatial.Dispose();
			Assert.IsNull(spatial.PrimaryListener);
			spatial = null; // TearDown must not double-dispose

			Assert.IsTrue(stubSource.Disposed);
			Assert.IsTrue(stubVoice.StopCalled);
			Assert.IsTrue(stubVoice.Disposed);
			Assert.IsTrue(stubListener.Disposed);
			Assert.IsTrue(driver.Disposed);
			Assert.AreEqual(0, sources.Count);
			Assert.AreEqual(0, listeners.Count);
		}

		[Test]
		public void Dispose_DisposesCachedBuffers()
		{
			var buffer = spatial.LoadBuffer("sounds/a.wav");
			var stub = (StubBuffer)buffer;

			spatial.Dispose();
			spatial = null;

			Assert.IsTrue(stub.Disposed);
		}
	}
}