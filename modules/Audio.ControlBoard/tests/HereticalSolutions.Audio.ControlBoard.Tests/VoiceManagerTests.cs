using System;
using System.Threading;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class VoiceManagerTests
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
		public void Rent_PlaysSourceAndTracksVoice()
		{
			var source = new FakeSource();
			var voice = board.VoiceManager.Rent(source);

			Assert.IsNotNull(voice);
			Assert.AreSame(voice, source.CreatedVoices[0]);
			Assert.AreEqual(1, board.VoiceManager.ActiveVoices.Count);
			Assert.AreEqual(32, board.VoiceManager.MaxVoices);
			Assert.AreEqual(VoiceStealingPolicy.Oldest, board.VoiceManager.StealingPolicy);
		}

		[Test]
		public void Rent_NullSource_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => board.VoiceManager.Rent(null));
		}

		[Test]
		public void Rent_OverLimit_StolesOldest()
		{
			board.VoiceManager.MaxVoices = 2;

			var first = board.VoiceManager.Rent(new FakeSource());
			Thread.Sleep(5);
			var second = board.VoiceManager.Rent(new FakeSource());
			Thread.Sleep(5);

			IVoice stolen = null;
			board.VoiceManager.VoiceStolen += (sender, voice) => stolen = voice;

			var third = board.VoiceManager.Rent(new FakeSource());

			Assert.AreSame(first, stolen);
			Assert.IsTrue(first.IsStopped);
			Assert.IsNotNull(third);
			Assert.AreEqual(2, board.VoiceManager.ActiveVoices.Count);
			CollectionAssert.DoesNotContain(board.VoiceManager.ActiveVoices, first);
			CollectionAssert.Contains(board.VoiceManager.ActiveVoices, second);
			CollectionAssert.Contains(board.VoiceManager.ActiveVoices, third);
		}

		[Test]
		public void Rent_LowestPriorityPolicy_StealsLowerPriorityOnly()
		{
			board.VoiceManager.MaxVoices = 2;
			board.VoiceManager.StealingPolicy = VoiceStealingPolicy.LowestPriority;

			var low = board.VoiceManager.Rent(new FakeSource(), priority: 0);
			Thread.Sleep(5);
			board.VoiceManager.Rent(new FakeSource(), priority: 0);

			IVoice stolen = null;
			board.VoiceManager.VoiceStolen += (sender, voice) => stolen = voice;

			board.VoiceManager.Rent(new FakeSource(), priority: 5);

			Assert.AreSame(low, stolen);
			Assert.IsTrue(low.IsStopped);
		}

		[Test]
		public void Rent_LowestPriorityPolicy_NoStealableVoice_ReturnsNull()
		{
			board.VoiceManager.MaxVoices = 1;
			board.VoiceManager.StealingPolicy = VoiceStealingPolicy.LowestPriority;
			board.VoiceManager.Rent(new FakeSource(), priority: 5);

			var source = new FakeSource();
			var voice = board.VoiceManager.Rent(source, priority: 5);

			Assert.IsNull(voice);
			Assert.AreEqual(0, source.CreatedVoices.Count);
			Assert.AreEqual(1, board.VoiceManager.ActiveVoices.Count);
		}

		[Test]
		public void Rent_QuietestPolicy_StealsQuietestRoutedVoice()
		{
			board.VoiceManager.MaxVoices = 2;
			board.VoiceManager.StealingPolicy = VoiceStealingPolicy.Quietest;

			var quietBus = board.CreateBus("Quiet", null);
			quietBus.Volume = 0.25f;

			var loudVoice = board.VoiceManager.Rent(new FakeSource());
			Thread.Sleep(5);
			var quietVoice = board.VoiceManager.Rent(new FakeSource());
			board.Route(quietVoice, quietBus);

			IVoice stolen = null;
			board.VoiceManager.VoiceStolen += (sender, voice) => stolen = voice;

			board.VoiceManager.Rent(new FakeSource());

			Assert.AreSame(quietVoice, stolen);
			Assert.IsTrue(quietVoice.IsStopped);
			Assert.IsFalse(loudVoice.IsStopped);
		}

		[Test]
		public void Rent_FarthestPolicy_StealsVoiceFarthestFromOrigin()
		{
			board.VoiceManager.MaxVoices = 2;
			board.VoiceManager.StealingPolicy = VoiceStealingPolicy.Farthest;

			var near = board.VoiceManager.Rent(new FakeSource());
			Thread.Sleep(5);
			var far = board.VoiceManager.Rent(new FakeSource());
			near.Position = new System.Numerics.Vector3(1f, 0f, 0f);
			far.Position = new System.Numerics.Vector3(10f, 0f, 0f);

			IVoice stolen = null;
			board.VoiceManager.VoiceStolen += (sender, voice) => stolen = voice;

			board.VoiceManager.Rent(new FakeSource());

			Assert.AreSame(far, stolen);
			Assert.IsTrue(far.IsStopped);
			Assert.IsFalse(near.IsStopped);
		}

		[Test]
		public void Return_StopsRoutingAndRemovesVoice()
		{
			var voice = board.VoiceManager.Rent(new FakeSource());
			var bus = board.CreateBus("Music", null);
			board.Route(voice, bus);

			board.VoiceManager.Return(voice);

			Assert.AreEqual(0, board.VoiceManager.ActiveVoices.Count);
			Assert.DoesNotThrow(() => board.VoiceManager.Return(null));
			Assert.DoesNotThrow(() => board.VoiceManager.Return(voice));
		}

		[Test]
		public void BoardUpdate_ReclaimsStoppedVoices()
		{
			var voice = board.VoiceManager.Rent(new FakeSource());
			Assert.AreEqual(1, board.VoiceManager.ActiveVoices.Count);

			voice.Stop();
			board.Update(0.016f);

			Assert.AreEqual(0, board.VoiceManager.ActiveVoices.Count);
		}

		[Test]
		public void Dispose_StopsAllActiveVoices()
		{
			var first = board.VoiceManager.Rent(new FakeSource());
			var second = board.VoiceManager.Rent(new FakeSource());

			board.VoiceManager.Dispose();

			Assert.IsTrue(first.IsStopped);
			Assert.IsTrue(second.IsStopped);
			Assert.AreEqual(0, board.VoiceManager.ActiveVoices.Count);
		}
	}
}