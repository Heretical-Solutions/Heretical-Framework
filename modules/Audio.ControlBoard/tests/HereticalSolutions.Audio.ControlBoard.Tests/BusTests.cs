using System;
using System.Linq;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class BusTests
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
		public void MasterBus_ExistsByName()
		{
			Assert.IsNotNull(board.MasterBus);
			Assert.AreEqual("Master", board.MasterBus.Name);
			Assert.AreSame(board.MasterBus, board.GetBus("Master"));
			CollectionAssert.Contains(board.Buses, board.MasterBus);
		}

		[Test]
		public void CustomMasterBusName_IsUsed()
		{
			using var custom = TestBoard.Create("Root");
			Assert.AreEqual("Root", custom.Board.MasterBus.Name);
			Assert.AreSame(custom.Board.MasterBus, custom.Board.GetBus("Root"));
		}

		[Test]
		public void CreateBus_NullParent_ChildOfMaster()
		{
			var bus = board.CreateBus("Music", null);
			Assert.AreSame(board.MasterBus, bus.Parent);
			CollectionAssert.Contains(board.MasterBus.Children, bus);
		}

		[Test]
		public void CreateBus_DuplicateName_Throws()
		{
			board.CreateBus("Music", null);
			Assert.Throws<ArgumentException>(() => board.CreateBus("Music", null));
		}

		[Test]
		public void CreateBus_EmptyName_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => board.CreateBus("", null));
			Assert.Throws<ArgumentNullException>(() => board.CreateBus(null, null));
		}

		[Test]
		public void EffectiveVolume_IsProductOfChain()
		{
			var music = board.CreateBus("Music", null);
			music.Volume = 0.5f;
			var bgm = board.CreateBus("BGM", music);
			bgm.Volume = 0.5f;

			Assert.AreEqual(0.5f, music.EffectiveVolume, 1e-6f);
			Assert.AreEqual(0.25f, bgm.EffectiveVolume, 1e-6f);
		}

		[Test]
		public void Volume_Setter_ClampsToUnitRange()
		{
			var bus = board.CreateBus("Music", null);
			bus.Volume = 2f;
			Assert.AreEqual(1f, bus.Volume, 1e-6f);
			bus.Volume = -1f;
			Assert.AreEqual(0f, bus.Volume, 1e-6f);
		}

		[Test]
		public void VolumeChanged_FiresOnlyOnRealChange()
		{
			var bus = board.CreateBus("Music", null);
			int fired = 0;
			BusValueChangedEventArgs last = null;
			bus.VolumeChanged += (sender, args) =>
			{
				fired++;
				last = args;
			};

			bus.Volume = 0.5f;
			Assert.AreEqual(1, fired);
			Assert.IsNotNull(last);
			Assert.AreSame(bus, last.Bus);

			bus.Volume = 0.5f;
			Assert.AreEqual(1, fired);
			bus.IsMuted = true;
			Assert.AreEqual(2, fired);
		}

		[Test]
		public void Mute_ZeroesEffectiveVolume_AndUnmuteRestores()
		{
			var bus = board.CreateBus("Music", null);
			bus.Volume = 0.5f;
			bus.IsMuted = true;
			Assert.AreEqual(0f, bus.EffectiveVolume, 1e-6f);
			bus.IsMuted = false;
			Assert.AreEqual(0.5f, bus.EffectiveVolume, 1e-6f);
		}

		[Test]
		public void ParentMute_ZeroesChildEffectiveVolume()
		{
			var music = board.CreateBus("Music", null);
			var bgm = board.CreateBus("BGM", music);
			music.IsMuted = true;
			Assert.AreEqual(0f, bgm.EffectiveVolume, 1e-6f);
		}

		[Test]
		public void Solo_SilencesOtherBuses_AndKeepsSoloedBranchAudible()
		{
			var music = board.CreateBus("Music", null);
			var bgm = board.CreateBus("BGM", music);
			var sfx = board.CreateBus("SFX", null);

			music.IsSoloed = true;

			Assert.AreEqual(1f, music.EffectiveVolume, 1e-6f);
			Assert.AreEqual(1f, bgm.EffectiveVolume, 1e-6f);
			Assert.AreEqual(0f, sfx.EffectiveVolume, 1e-6f);

			music.IsSoloed = false;
			Assert.AreEqual(1f, sfx.EffectiveVolume, 1e-6f);
		}

		[Test]
		public void SoloOnAncestor_KeepsDescendantAudible()
		{
			var music = board.CreateBus("Music", null);
			var bgm = board.CreateBus("BGM", music);
			music.IsSoloed = true;
			Assert.AreEqual(1f, bgm.EffectiveVolume, 1e-6f);
		}

		[Test]
		public void Dispose_DetachesFromParent()
		{
			var music = board.CreateBus("Music", null);
			music.Dispose();
			Assert.IsFalse(board.MasterBus.Children.Contains(music));
		}
	}
}