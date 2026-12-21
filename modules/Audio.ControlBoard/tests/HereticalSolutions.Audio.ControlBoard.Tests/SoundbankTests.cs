using System;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class SoundbankTests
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
		public void Acquire_LoadsAllEntriesOnce()
		{
			var bank = board.CreateSoundbank("weapons", new[] { "gun.wav", "railgun.wav" });

			bank.Acquire();

			Assert.IsTrue(bank.IsLoaded);
			Assert.AreEqual(1, bank.RefCount);
			CollectionAssert.Contains(harness.Driver.CreatedFileBuffers, "gun.wav");
			CollectionAssert.Contains(harness.Driver.CreatedFileBuffers, "railgun.wav");
			Assert.AreEqual(2, harness.Driver.CreatedFileBuffers.Count);

			bank.Acquire();
			Assert.AreEqual(2, bank.RefCount);
			Assert.AreEqual(2, harness.Driver.CreatedFileBuffers.Count);
		}

		[Test]
		public void Release_ToZero_UnloadsBuffers()
		{
			var bank = board.CreateSoundbank("weapons", new[] { "gun.wav" });

			bank.Acquire();
			bank.Release();
			Assert.IsFalse(bank.IsLoaded);
			Assert.AreEqual(0, bank.RefCount);

			bank.Acquire();
			Assert.AreEqual(2, harness.Driver.CreatedFileBuffers.Count);
		}

		[Test]
		public void GetBuffer_RequiresLoadedBank()
		{
			var bank = board.CreateSoundbank("weapons", new[] { "gun.wav" });

			Assert.Throws<InvalidOperationException>(() => bank.GetBuffer("gun.wav"));

			bank.Acquire();
			var buffer = bank.GetBuffer("gun.wav");
			Assert.IsNotNull(buffer);
			Assert.AreEqual(1, bank.RefCount);
		}

		[Test]
		public void Dispose_ReleasesAndBlocksFurtherAcquire()
		{
			var bank = board.CreateSoundbank("weapons", new[] { "gun.wav" });
			bank.Acquire();
			bank.Dispose();

			Assert.IsFalse(bank.IsLoaded);
			Assert.AreEqual(0, bank.RefCount);
			Assert.Throws<ObjectDisposedException>(() => bank.Acquire());
		}

		[Test]
		public void Board_CreateSoundbank_DuplicateName_Throws()
		{
			board.CreateSoundbank("weapons", new[] { "gun.wav" });
			Assert.Throws<ArgumentException>(() => board.CreateSoundbank("weapons", new[] { "gun.wav" }));
			Assert.IsNotNull(board.GetSoundbank("weapons"));
			Assert.IsNull(board.GetSoundbank("missing"));
		}

		[Test]
		public void Entries_AreExposedReadOnly()
		{
			var bank = board.CreateSoundbank("weapons", new[] { "gun.wav", "railgun.wav" });
			CollectionAssert.AreEqual(new[] { "gun.wav", "railgun.wav" }, bank.Entries);
		}
	}
}