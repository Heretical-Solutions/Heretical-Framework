using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// ResidentRegistry tests (Stage 6): the handle table — one entry per
	/// tracked cell, LRU stamps backing eviction ordering, deterministic
	/// resident enumeration.
	/// </summary>
	[TestFixture]
	public class ResidentRegistryTests
	{
		private static StreamingCell MakeCell(int ordinal)
		{
			StreamingCellDescriptor descriptor = StreamingTestHelpers.Cell(
				ordinal,
				Vector3.Zero,
				1f,
				bytes: 1);

			return new StreamingCell(in descriptor);
		}

		[Test]
		public void Register_TryGet_StampRemove()
		{
			var registry = new ResidentRegistry();

			ResidentRegistry.Entry entry = registry.Register(MakeCell(1), currentPass: 5);

			Assert.AreEqual(1, registry.Count);
			Assert.AreEqual(5, entry.LastNeededPass);
			Assert.AreEqual(1, entry.ConsecutiveDesiredPasses);

			Assert.IsTrue(registry.TryGet(new StreamingCellId(1), out ResidentRegistry.Entry found));
			Assert.AreSame(entry.Cell, found.Cell);

			registry.StampNeeded(new StreamingCellId(1), 9);

			Assert.AreEqual(9, entry.LastNeededPass);

			Assert.IsTrue(registry.Remove(new StreamingCellId(1)));
			Assert.IsFalse(registry.TryGet(new StreamingCellId(1), out _));
			Assert.AreEqual(0, registry.Count);
		}

		[Test]
		public void GetResidents_OnlyPresentedCells_OrdinalOrder()
		{
			var registry = new ResidentRegistry();

			StreamingCell a = MakeCell(3);
			StreamingCell b = MakeCell(1);
			StreamingCell c = MakeCell(2);

			registry.Register(a, 0);
			registry.Register(b, 0);
			registry.Register(c, 0);

			// Push b and a through the legal chain to Resident; c stays
			// Unloaded (registered but never presented).
			b.TransitionTo(CellState.Queued);
			b.TransitionTo(CellState.Loading);
			b.TransitionTo(CellState.Loaded);
			b.TransitionTo(CellState.Activating);
			b.TransitionTo(CellState.Resident);

			a.TransitionTo(CellState.Queued);
			a.TransitionTo(CellState.Loading);
			a.TransitionTo(CellState.Loaded);
			a.TransitionTo(CellState.Activating);
			a.TransitionTo(CellState.Resident);

			var residents = new List<StreamingCellId>();

			registry.GetResidents(residents);

			Assert.AreEqual(2, residents.Count);
			Assert.AreEqual(1, residents[0].Ordinal);
			Assert.AreEqual(3, residents[1].Ordinal);
		}

		[Test]
		public void Scheduler_LruStamps_TrackDesiredness()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 1));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			// Move away: the cell is no longer desired — three further
			// passes must leave the LRU stamp behind (grace 2 → evicted on
			// the third undesired pass).
			anchor.Position = new Vector3(1000f, 0f, 0f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(1)));
		}
	}
}
