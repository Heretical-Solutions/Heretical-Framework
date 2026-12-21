using System;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class SnapshotTests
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
		public void Capture_RecordsBusVolumesAndRtpcValues()
		{
			var music = board.CreateBus("Music", null);
			music.Volume = 0.25f;
			var rtpc = board.CreateRtpc("Intensity", 0f, 1f);
			rtpc.Value = 0.75f;

			var snapshot = board.CreateSnapshot("combat");
			snapshot.Capture(board);

			Assert.AreEqual(0.25f, snapshot.BusValues["Music"], 1e-6f);
			Assert.AreEqual(0.75f, snapshot.RtpcValues["Intensity"], 1e-6f);
			CollectionAssert.Contains(board.SnapshotNames, "combat");
		}

		[Test]
		public void Restore_Immediate_AppliesCapturedValues()
		{
			var music = board.CreateBus("Music", null);
			var rtpc = board.CreateRtpc("Intensity", 0f, 1f);

			var snapshot = board.CreateSnapshot("calm");
			music.Volume = 0.2f;
			rtpc.Value = 0.3f;
			snapshot.Capture(board);

			music.Volume = 1f;
			rtpc.Value = 1f;

			int restored = 0;
			snapshot.Restored += (sender, s) => restored++;

			snapshot.Restore(board);

			Assert.AreEqual(0.2f, music.Volume, 1e-6f);
			Assert.AreEqual(0.3f, rtpc.Value, 1e-6f);
			Assert.AreEqual(1, restored);
		}

		[Test]
		public void Restore_UnknownNames_AreSkipped()
		{
			board.CreateBus("Music", null);
			var snapshot = board.CreateSnapshot("partial");
			snapshot.BusValues["Music"] = 0.5f;
			snapshot.BusValues["Ghost"] = 0.5f;
			snapshot.RtpcValues["GhostRtpc"] = 0.5f;

			Assert.DoesNotThrow(() => snapshot.Restore(board));
			Assert.AreEqual(0.5f, board.GetBus("Music").Volume, 1e-6f);
		}

		[Test]
		public void Restore_LinearBlend_InterpolatesOverBoardUpdates()
		{
			var music = board.CreateBus("Music", null);
			var rtpc = board.CreateRtpc("Intensity", 0f, 1f);

			var snapshot = board.CreateSnapshot("calm");
			music.Volume = 0.2f;
			rtpc.Value = 0.4f;
			snapshot.Capture(board);

			music.Volume = 1f;
			rtpc.Value = 1f;

			snapshot.Restore(board, blendDuration: 1f, blend: SnapshotBlend.Linear);

			Assert.AreEqual(1f, music.Volume, 1e-6f);

			board.Update(0.5f);
			Assert.AreEqual(0.6f, music.Volume, 1e-4f);
			Assert.AreEqual(0.7f, rtpc.Value, 1e-4f);

			board.Update(0.5f);
			Assert.AreEqual(0.2f, music.Volume, 1e-4f);
			Assert.AreEqual(0.4f, rtpc.Value, 1e-4f);
		}

		[Test]
		public void Restore_BlendWithoutLinearMode_AppliesImmediately()
		{
			var music = board.CreateBus("Music", null);
			var snapshot = board.CreateSnapshot("calm");
			music.Volume = 0.2f;
			snapshot.Capture(board);

			music.Volume = 1f;
			snapshot.Restore(board, blendDuration: 1f, blend: SnapshotBlend.None);

			Assert.AreEqual(0.2f, music.Volume, 1e-6f);
		}

		[Test]
		public void Board_CreateSnapshot_DuplicateName_Throws()
		{
			board.CreateSnapshot("calm");
			Assert.Throws<ArgumentException>(() => board.CreateSnapshot("calm"));
			Assert.IsNotNull(board.GetSnapshot("calm"));
			Assert.IsNull(board.GetSnapshot("Missing"));
		}

		[Test]
		public void Dispose_StopsBlending()
		{
			var music = board.CreateBus("Music", null);
			var snapshot = board.CreateSnapshot("calm");
			music.Volume = 0.2f;
			snapshot.Capture(board);
			music.Volume = 1f;
			snapshot.Restore(board, blendDuration: 1f, blend: SnapshotBlend.Linear);

			snapshot.Dispose();
			board.Update(0.5f);
			Assert.AreEqual(1f, music.Volume, 1e-6f);
		}
	}
}