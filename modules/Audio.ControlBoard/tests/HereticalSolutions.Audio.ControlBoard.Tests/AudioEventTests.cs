using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class AudioEventTests
	{
		private TestBoard harness;
		private ControlBoard board;

		[SetUp]
		public void SetUp()
		{
			harness = TestBoard.Create();
			board = harness.Board;
		}

		[TearDown]
		public void TearDown()
		{
			harness.Dispose();
		}

		[Test]
		public void Play_StartsAllSourcesRoutesToMasterAndFiresStarted()
		{
			var sourceA = new FakeSource();
			var sourceB = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { sourceA, sourceB });

			IAudioEventInstance started = null;
			evt.EventStarted += (sender, instance) => started = instance;

			var instance = evt.Play();

			Assert.IsNotNull(instance);
			Assert.AreSame(evt, instance.Event);
			Assert.AreEqual(2, instance.Voices.Count);
			Assert.IsTrue(instance.IsPlaying);
			Assert.AreSame(started, instance);
			Assert.AreEqual(2, sourceA.CreatedVoices.Count + sourceB.CreatedVoices.Count);
			Assert.AreEqual(1f, instance.Voices[0].Volume, 1e-4f);
		}

		[Test]
		public void Play_RoutesToEventBusWhenSet()
		{
			var bus = board.CreateBus("SFX", null);
			bus.Volume = 0.5f;
			var source = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { source });
			evt.Bus = bus;

			var instance = evt.Play();
			var voice = instance.Voices[0];

			Assert.AreEqual(0.5f, voice.Volume, 1e-4f);
		}

		[Test]
		public void Play_WithRtpcParameters_AppliesVolumeAndPitchOverrides()
		{
			var volumeRtpc = board.CreateRtpc("Volume", 0f, 1f);
			var pitchRtpc = board.CreateRtpc("Pitch", 0f, 2f);
			var source = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { source });

			var args = new AudioEventArguments();
			args.Parameters["Volume"] = 0.8f;
			args.Parameters["Pitch"] = 1.0f;
			args.Parameters["Ignored"] = "text";

			var instance = evt.Play(args);

			Assert.AreEqual(1, source.PlayCalls.Count);
			var overrides = source.PlayCalls[0];
			Assert.IsNotNull(overrides);
			Assert.AreEqual(0.8f, overrides.Value.Volume, 1e-4f);
			Assert.AreEqual(1.0f, overrides.Value.Pitch, 1e-4f);
			Assert.IsNotNull(instance);
		}

		[Test]
		public void Play_WithPosition_UsesPlayAt()
		{
			var source = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { source });

			var args = new AudioEventArguments();
			args.Position = new Vector3(1f, 2f, 3f);

			var instance = evt.Play(args);

			Assert.AreEqual(1, source.PlayAtCalls.Count);
			Assert.AreEqual(new Vector3(1f, 2f, 3f), source.PlayAtCalls[0].Position);
			Assert.IsNotNull(instance);
		}

		[Test]
		public void Play_WithoutMatchingRtpcs_NoOverrides()
		{
			var source = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { source });

			var args = new AudioEventArguments();
			args.Parameters["Unknown"] = 0.5f;

			evt.Play(args);

			Assert.AreEqual(1, source.PlayCalls.Count);
			Assert.IsNull(source.PlayCalls[0]);
		}

		[Test]
		public void Instance_Stop_StopsAllVoices()
		{
			var source = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { source });
			var instance = evt.Play();

			instance.Stop();

			foreach (var voice in instance.Voices)
				Assert.IsTrue(voice.IsStopped);
			Assert.IsFalse(instance.IsPlaying);
		}

		[Test]
		public void BoardUpdate_ReclaimsStoppedInstanceAndFiresStopped()
		{
			var source = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { source });
			var instance = evt.Play();
			IAudioEventInstance stopped = null;
			evt.EventStopped += (sender, s) => stopped = s;

			instance.Voices[0].Stop();
			board.Update(0.016f);

			Assert.AreSame(instance, stopped);
			Assert.IsFalse(instance.IsPlaying);
		}

		[Test]
		public void Board_CreateEvent_DuplicateName_Throws()
		{
			board.CreateEvent("hit", new FakeSource[] { new FakeSource() });
			Assert.Throws<ArgumentException>(() => board.CreateEvent("hit", new FakeSource[] { new FakeSource() }));
			Assert.IsNotNull(board.GetEvent("hit"));
			Assert.IsNull(board.GetEvent("missing"));
			Assert.AreEqual(1, board.Events.Count);
		}

		[Test]
		public void Dispose_StopsLiveInstances()
		{
			var source = new FakeSource();
			var evt = board.CreateEvent("hit", new[] { source });
			var instance = evt.Play();

			evt.Dispose();

			foreach (var voice in instance.Voices)
				Assert.IsTrue(voice.IsStopped);
		}
	}
}