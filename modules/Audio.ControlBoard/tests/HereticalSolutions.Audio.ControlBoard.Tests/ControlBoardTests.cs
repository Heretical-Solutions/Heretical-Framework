using System;
using System.Linq;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class ControlBoardTests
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
		public void Constructor_NullEngine_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => new ControlBoard(null));
		}

		[Test]
		public void Engine_AndSubsystems_AreExposed()
		{
			Assert.AreSame(harness.Engine, board.Engine);
			Assert.IsNotNull(board.VoiceManager);
			Assert.IsNotNull(board.Profiler);
			Assert.IsNotNull(board.MasterBus);
		}

		[Test]
		public void Route_ScalesVoiceVolumeByBusEffectiveVolume()
		{
			var bus = board.CreateBus("Music", null);
			bus.Volume = 0.5f;
			var voice = new FakeSource().Play();

			board.Route(voice, bus);

			Assert.AreEqual(0.5f, voice.Volume, 1e-4f);
		}

		[Test]
		public void Route_NullVoice_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => board.Route(null, board.MasterBus));
		}

		[Test]
		public void Route_NullBus_RoutesToMaster()
		{
			var voice = new FakeSource().Play();
			voice.Volume = 0.25f;
			board.Route(voice, null);
			Assert.AreEqual(0.25f, voice.Volume, 1e-4f);
		}

		[Test]
		public void Unroute_StopsVolumeUpdates()
		{
			var bus = board.CreateBus("Music", null);
			var voice = new FakeSource().Play();
			board.Route(voice, bus);
			board.Unroute(voice);

			voice.Volume = 0.75f;
			board.Update(0.016f);
			Assert.AreEqual(0.75f, voice.Volume, 1e-4f);
		}

		[Test]
		public void Update_TicksEngine()
		{
			int before = harness.Driver.UpdateCalls;
			board.Update(0.016f);
			Assert.AreEqual(before + 1, harness.Driver.UpdateCalls);
		}

		[Test]
		public void Dispose_ClearsRegistries_AndDoesNotDisposeEngine()
		{
			board.CreateBus("Music", null);
			board.CreateEvent("hit", new FakeSource[] { new FakeSource() });

			board.Dispose();

			Assert.IsNull(board.GetBus("Music"));
			Assert.IsNull(board.GetEvent("hit"));
			Assert.AreEqual(0, board.VoiceManager.ActiveVoices.Count);
			Assert.IsFalse(harness.Driver.DisposeCalled);
		}

		[Test]
		public void CreateExternalVoiceSource_SupportedDriver_ReturnsSource()
		{
			harness.Driver.SupportsExternalVoices = true;
			var source = board.CreateExternalVoiceSource("mic");
			Assert.IsNotNull(source);
			Assert.AreEqual("mic", source.Name);
			Assert.IsTrue(source.IsStreaming);
		}

		[Test]
		public void CreateExternalVoiceSource_UnsupportedDriver_ThrowsCapability()
		{
			harness.Driver.SupportsExternalVoices = false;
			var exception = Assert.Throws<AudioException>(
				() => board.CreateExternalVoiceSource("mic"));
			Assert.AreEqual(AudioErrorCode.CapabilityNotAvailable, exception.ErrorCode);
		}

		[Test]
		public void CreateProceduralSource_ExposedByName()
		{
			var procedural = board.CreateProceduralSource("tone", 1f);
			Assert.IsNotNull(procedural);
			Assert.AreEqual("tone", procedural.Name);
		}

		[Test]
		public void LookupHelpers_ReturnNullForUnknownNames()
		{
			Assert.IsNull(board.GetBus("Missing"));
			Assert.IsNull(board.GetEvent("Missing"));
			Assert.IsNull(board.GetRtpc("Missing"));
			Assert.IsNull(board.GetStateGroup("Missing"));
			Assert.IsNull(board.GetSnapshot("Missing"));
			Assert.IsNull(board.GetMusicTrack("Missing"));
			Assert.IsNull(board.GetSoundbank("Missing"));
			Assert.IsEmpty(board.SnapshotNames);
			Assert.IsEmpty(board.Buses.Where(b => b != board.MasterBus).ToArray());
		}

		[Test]
		public void Buses_IncludeMasterAndCreatedBuses()
		{
			board.CreateBus("Music", null);
			board.CreateBus("SFX", null);
			Assert.AreEqual(3, board.Buses.Count);
			CollectionAssert.Contains(board.Buses, board.MasterBus);
		}
	}
}