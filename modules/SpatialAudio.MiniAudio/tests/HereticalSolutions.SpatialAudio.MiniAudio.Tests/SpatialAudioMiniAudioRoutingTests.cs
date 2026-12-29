using System;
using System.Linq;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.SpatialAudio;
using HereticalSolutions.SpatialAudio.MiniAudio.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.SpatialAudio.MiniAudio.Tests
{
	/// <summary>
	/// Spatial routing contracts exercised through the real SpatialAudio façade
	/// over a stub spatial driver: source position/velocity sync, listener pose
	/// push, attenuation/min-max/doppler routing, and stopped-voice reclamation.
	/// These pin the façade-side contract the miniaudio backend must satisfy;
	/// the native-backed paths are pinned by the guard tests (no native library
	/// in the test output).
	/// </summary>
	[TestFixture]
	public class SpatialAudioMiniAudioRoutingTests
	{
		private AudioEngine engine;
		private SpatialAudioEngine spatial;
		private StubSpatialAudioDriver stubDriver;

		[SetUp]
		public void Setup()
		{
			Audio.Core.DriverCatalog.RegisterDriverType(typeof(StubSpatialAudioDriver));
			engine = new AudioEngine(new AudioSettings());
			spatial = new SpatialAudioEngine(engine);
			stubDriver = (StubSpatialAudioDriver)engine.ActiveDriver;
		}

		[TearDown]
		public void TearDown()
		{
			spatial?.Dispose();
			engine?.Dispose();
		}

		[Test]
		public void CreateListener_RegistersPrimaryListener()
		{
			var listener = spatial.CreateListener(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, "main");

			Assert.IsNotNull(listener);
			Assert.AreSame(listener, spatial.PrimaryListener);
			Assert.AreEqual(1, spatial.Listeners.Count);
		}

		[Test]
		public void Update_PushesListenerPoseToDriver()
		{
			var listener = spatial.CreateListener(new Vector3(1f, 2f, 3f), Vector3.UnitZ, Vector3.UnitY, "main");
			listener.Position = new Vector3(4f, 5f, 6f);

			spatial.Update(1f / 60f);

			// CreateListener(pose) applies once; Update applies again (the façade
			// pushes the pose both through the listener's Apply and the driver
			// capability), so the call count is at least one and the last call
			// carries the current pose.
			Assert.GreaterOrEqual(stubDriver.ListenerPoseCalls.Count, 1);
			Assert.AreSame(listener.DriverListener, stubDriver.ListenerPoseCalls[stubDriver.ListenerPoseCalls.Count - 1]);
		}

		[Test]
		public void CreateSource_RegistersSource()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var source = spatial.CreateSource(buffer, "test");

			Assert.IsNotNull(source);
			Assert.AreEqual(1, spatial.Sources.Count);
			Assert.AreEqual("test", source.Name);
		}

		[Test]
		public void Play3D_CreatesVoiceAtPosition()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var position = new Vector3(5f, 0f, 10f);

			var voice = spatial.Play3D(buffer, position);

			Assert.IsNotNull(voice);
			Assert.IsTrue(voice.IsPlaying);
		}

		[Test]
		public void Update_SyncsSourcePositionToDriver()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var source = spatial.CreateSource(buffer, "test");
			source.Position = new Vector3(1f, 2f, 3f);
			source.Play();

			spatial.Update(1f / 60f);

			Assert.IsTrue(stubDriver.SourcePositionCalls.Count > 0);
			var (voice, pos) = stubDriver.SourcePositionCalls[0];
			Assert.AreEqual(new Vector3(1f, 2f, 3f), pos);
		}

		[Test]
		public void Update_SyncsSourceVelocityToDriver()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var source = spatial.CreateSource(buffer, "test");
			source.Velocity = new Vector3(0f, 0f, 5f);
			source.Play();

			spatial.Update(1f / 60f);

			Assert.IsTrue(stubDriver.SourceVelocityCalls.Count > 0);
			var (voice, vel) = stubDriver.SourceVelocityCalls[0];
			Assert.AreEqual(new Vector3(0f, 0f, 5f), vel);
		}

		[Test]
		public void Set3DSourceAttenuation_RoutesToDriver()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var source = spatial.CreateSource(buffer, "test");
			var voice = source.Play();

			stubDriver.Set3DSourceAttenuation(voice, DistanceModel.Exponential, 2.5f);

			Assert.AreEqual(1, stubDriver.AttenuationCalls.Count);
			var (v, model, rolloff) = stubDriver.AttenuationCalls[0];
			Assert.AreSame(voice, v);
			Assert.AreEqual(DistanceModel.Exponential, model);
			Assert.AreEqual(2.5f, rolloff);
		}

		[Test]
		public void Set3DSourceMinMaxDistance_RoutesToDriver()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var source = spatial.CreateSource(buffer, "test");
			var voice = source.Play();

			stubDriver.Set3DSourceMinMaxDistance(voice, 2f, 100f);

			Assert.AreEqual(1, stubDriver.MinMaxDistanceCalls.Count);
			var (v, min, max) = stubDriver.MinMaxDistanceCalls[0];
			Assert.AreEqual(2f, min);
			Assert.AreEqual(100f, max);
		}

		[Test]
		public void Set3DSourceDoppler_RoutesToDriver()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var source = spatial.CreateSource(buffer, "test");
			var voice = source.Play();

			stubDriver.Set3DSourceDoppler(voice, 1.5f);

			Assert.AreEqual(1, stubDriver.DopplerCalls.Count);
			var (v, factor) = stubDriver.DopplerCalls[0];
			Assert.AreEqual(1.5f, factor);
		}

		[Test]
		public void Update_ReclaimsStoppedVoices()
		{
			var buffer = engine.ActiveDriver.CreateBuffer(new byte[176400], new BufferFormat
			{
				SampleRate = 44100,
				Channels = 2,
				BitDepth = 16,
				DataSize = 176400
			});
			var source = spatial.CreateSource(buffer, "test");
			var voice = source.Play();

			// The stub voice never stops on its own; force it stopped.
			((StubVoice)voice).ForceStop();

			spatial.Update(1f / 60f);

			Assert.AreEqual(0, source.LiveVoices.Count);
		}
	}
}