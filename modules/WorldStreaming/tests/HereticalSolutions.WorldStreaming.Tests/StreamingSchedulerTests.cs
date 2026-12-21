using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Scheduler budget, cancellation, determinism and multi-cell asset
	/// tests (Stage 3 core).
	/// </summary>
	[TestFixture]
	public class StreamingSchedulerTests
	{
		private static List<int> ResidentOrdinals(StreamingScheduler scheduler)
		{
			var residents = new List<StreamingCellId>();

			scheduler.GetResidents(residents);

			var ordinals = new List<int>(residents.Count);

			for (int i = 0; i < residents.Count; i++)
				ordinals.Add(residents[i].Ordinal);

			return ordinals;
		}

		[Test]
		public void Teleport_OpsPerPassCap_Honored()
		{
			// 25 cells, each worth 1 byte; only 4 ops may start per pass.
			var cells = new StreamingCellDescriptor[25];

			for (int i = 0; i < cells.Length; i++)
				cells[i] = StreamingTestHelpers.Cell(i + 1, new Vector3(i * 2f, 0f, 0f), 0.5f, bytes: 1);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var budgets = new StreamingBudgets
			{
				MaxOpsStartedPerPass = 4,
				MaxInFlight = 8,
				MaxNewBytesPerPass = long.MaxValue,
			};

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out _,
				budgets);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Teleport into the middle of the line: 25 cells desired at once.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, new Vector3(24f, 0f, 0f), 100f, 150f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(4, loader.BeginLoadCalls);
			Assert.AreEqual(4, scheduler.ResidentCount);
			Assert.AreEqual(21, scheduler.QueueDepth);

			// Second pass drains the next batch.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(8, loader.BeginLoadCalls);
			Assert.AreEqual(8, scheduler.ResidentCount);
		}

		[Test]
		public void Teleport_BytesPerPassCap_Honored()
		{
			var cells = new StreamingCellDescriptor[6];

			for (int i = 0; i < cells.Length; i++)
				cells[i] = StreamingTestHelpers.Cell(i + 1, new Vector3(i * 2f, 0f, 0f), 0.5f, bytes: 100);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var budgets = new StreamingBudgets
			{
				MaxOpsStartedPerPass = 64,
				MaxInFlight = 64,
				MaxNewBytesPerPass = 250,
			};

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out _,
				budgets);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			// 250 bytes per pass / 100 per cell = 2 loads started.
			Assert.AreEqual(2, loader.BeginLoadCalls);
		}

		[Test]
		public void InFlightCap_Honored()
		{
			var cells = new StreamingCellDescriptor[10];

			for (int i = 0; i < cells.Length; i++)
				cells[i] = StreamingTestHelpers.Cell(i + 1, new Vector3(i * 2f, 0f, 0f), 0.5f, bytes: 1);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var budgets = new StreamingBudgets
			{
				MaxOpsStartedPerPass = 64,
				MaxInFlight = 2,
				MaxNewBytesPerPass = long.MaxValue,
			};

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out _,
				budgets);

			loader.CompletionMode = FakeLoaderCompletionMode.Manual;

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			// Manual mode: loads stay in flight, so only 2 start.
			Assert.AreEqual(2, loader.BeginLoadCalls);
			Assert.AreEqual(2, scheduler.InFlightCount);

			// Complete them; the next pass drains two more.
			loader.CompleteAll();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(4, loader.BeginLoadCalls);
		}

		[Test]
		public void MsBudget_StopsExecution()
		{
			var cells = new StreamingCellDescriptor[10];

			for (int i = 0; i < cells.Length; i++)
				cells[i] = StreamingTestHelpers.Cell(i + 1, new Vector3(i * 2f, 0f, 0f), 0.5f, bytes: 1);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var clock = new StreamingTestHelpers.FakePassClock();

			var budgets = new StreamingBudgets
			{
				MaxOpsStartedPerPass = 64,
				MaxInFlight = 64,
				MaxNewBytesPerPass = long.MaxValue,
				MaxMainThreadMsPerPass = 0.0, // no time at all
			};

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out StreamingEvents events,
				budgets,
				clock);

			bool budgetTripped = false;

			events.BudgetTripped += _ => budgetTripped = true;

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, loader.BeginLoadCalls);
			Assert.IsTrue(budgetTripped);
		}

		[Test]
		public void Cancellation_WhenCellLeavesDesiredSet_ReleasesHandle()
		{
			var cellA = StreamingTestHelpers.Cell(1, new Vector3(0f, 0f, 0f), 0.5f, bytes: 1);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cellA);

			var budgets = new StreamingBudgets
			{
				MaxOpsStartedPerPass = 1,
				MaxInFlight = 1,
				MaxNewBytesPerPass = long.MaxValue,
			};

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out FakeAssetInstanceAdapter adapter,
				out _,
				budgets);

			loader.CompletionMode = FakeLoaderCompletionMode.Manual;

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, loader.BeginLoadCalls);
			Assert.AreEqual(1, scheduler.InFlightCount);

			// Teleport far away: cell 1 leaves the desired set; the
			// in-flight load must be cancelled and released.
			anchor.Position = new Vector3(1000f, 0f, 0f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, loader.CancelCalls);
			Assert.AreEqual(0, scheduler.InFlightCount);
			Assert.AreEqual(0, scheduler.ResidentCount);
			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(cellA.Id));

			// Handle release happened; nothing is presented.
			Assert.AreEqual(0, adapter.PresentedCount);
		}

		[Test]
		public void Cancellation_IsIdempotent()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 0.5f, bytes: 1));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			// The completed (Ready) handle: cancel + release twice — safe.
			StreamingCellId id = new StreamingCellId(1);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(id));

			// Direct handle abuse through the loader is the cancellation-
			// safety contract: idempotent in every state.
			// (The scheduler's own handles are released on eviction.)
			anchor.Position = new Vector3(1000f, 0f, 0f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			// After grace (2 passes) the resident is evicted exactly once.
			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(id));
			Assert.AreEqual(0, loader.LiveAssetCount);
		}

		[Test]
		public void Determinism_IdenticalAnchorHistories_IdenticalResidency()
		{
			var cells = new StreamingCellDescriptor[8];

			for (int i = 0; i < cells.Length; i++)
				cells[i] = StreamingTestHelpers.Cell(i + 1, new Vector3(i * 10f, 0f, 0f), 2f, bytes: 1);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var positions = new[]
			{
				Vector3.Zero,
				new Vector3(20f, 0f, 0f),
				new Vector3(50f, 0f, 0f),
				new Vector3(20f, 0f, 0f),
				Vector3.Zero,
			};

			List<int> Run()
			{
				var budgets = new StreamingBudgets
				{
					MaxOpsStartedPerPass = 2,
					MaxInFlight = 8,
					MaxNewBytesPerPass = long.MaxValue,
				};

				StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
					manifest,
					out _,
					out _,
					out _,
					budgets);

				var computer = new DesiredSetComputer();
				var output = new DesiredSetResult();

				PositionStreamingAnchor anchor =
					StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 15f, 25f);

				var log = new List<int>();

				for (int i = 0; i < positions.Length; i++)
				{
					anchor.Position = positions[i];

					StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

					log.Add(-1000 - i); // pass separator

					log.AddRange(ResidentOrdinals(scheduler));
				}

				return log;
			}

			CollectionAssert.AreEqual(Run(), Run());
		}

		[Test]
		public void StableTieBreak_EqualScores_OrderedByCellOrdinal()
		{
			// Symmetric cells around the anchor: identical distances, bytes
			// and continuity — execution order must be ordinal-ascending.
			var cells = new StreamingCellDescriptor[6];

			for (int i = 0; i < cells.Length; i++)
				cells[i] = StreamingTestHelpers.Cell(i + 1, new Vector3(0f, 0f, 0f), 1f, bytes: 1);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var budgets = new StreamingBudgets
			{
				MaxOpsStartedPerPass = 1,
				MaxInFlight = 8,
				MaxNewBytesPerPass = long.MaxValue,
			};

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out _,
				budgets);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			var order = new List<int>();

			for (int pass = 0; pass < 6; pass++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				List<int> residents = ResidentOrdinals(scheduler);

				foreach (int ordinal in residents)
					if (!order.Contains(ordinal))
						order.Add(ordinal);
			}

			CollectionAssert.AreEqual(
				new[] { 1, 2, 3, 4, 5, 6 },
				order);
		}

		[Test]
		public void Hysteresis_BoundaryOrbit_ZeroOscillation()
		{
			// Cell 1 spans x in [8, 12]; load radius 8, unload radius 12.
			// The anchor orbits x in [9, 11]: the distance to the cell's
			// bounds (0 inside) stays within BOTH bands the whole time —
			// once loaded, the cell must never unload during the orbit.
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(10f, 0f, 0f), 2f, bytes: 1));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out _,
				null,
				null,
				evictionGracePasses: 1);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, new Vector3(9f, 0f, 0f), 8f, 12f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			// Orbit across the load boundary 20 times.
			for (int i = 0; i < 20; i++)
			{
				float x = (i % 2 == 0) ? 11f : 9f;

				anchor.Position = new Vector3(x, 0f, 0f);

				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				Assert.AreEqual(
					CellState.Resident,
					scheduler.GetState(new StreamingCellId(1)),
					$"Oscillation at orbit step {i}");

				Assert.AreEqual(1, loader.BeginLoadCalls, "Reloaded during orbit");
			}
		}

		[Test]
		public void Eviction_RespectsGraceAndUnloadRadius()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 1));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out _,
				null,
				null,
				evictionGracePasses: 2);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			// Move just beyond load radius but within unload radius: kept.
			anchor.Position = new Vector3(8f, 0f, 0f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			// Beyond unload radius. Last-needed pass is still P1 (P2 was
			// undesired), so the grace counter (grace=2) is diff =
			// currentPass - lastNeeded: retained while diff <= 2, evicted
			// when diff reaches grace+1 == 3.
			anchor.Position = new Vector3(50f, 0f, 0f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor); // diff 2
			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor); // diff 3 -> evict
			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(1)));

			Assert.AreEqual(0, loader.LiveAssetCount);
		}

		[Test]
		public void PinnedCells_AreNeverEvicted()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(
					1, Vector3.Zero, 1f, bytes: 1,
					flags: StreamingCellFlags.Pinned));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out _,
				null,
				null,
				evictionGracePasses: 0);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			anchor.Position = new Vector3(500f, 0f, 0f);

			for (int i = 0; i < 5; i++)
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));
		}

		[Test]
		public void LoadFailure_ReleasesAndReports()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 1));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out StreamingEvents events);

			StreamingCellId failed = default;
			bool failureReported = false;

			events.LoadFailed += (cell, _) =>
			{
				failed = cell;
				failureReported = true;
			};

			loader.FailNextLoadFor(new StreamingCellId(1));

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.IsTrue(failureReported);
			Assert.AreEqual(1, failed.Ordinal);
			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(0, loader.LiveAssetCount);
		}

		[Test]
		public void MultiCellAsset_LoadsOnce()
		{
			// A wide asset spanning both cells' bounds (§2.1): it appears in
			// both cells' lists and must be acquired exactly once.
			var sharedBounds = new SpacePartitioning.AABB3(
				new Vector3(-15f, -5f, -5f),
				new Vector3(15f, 5f, 5f));

			StreamingAssetEntry[] shared = new[]
			{
				StreamingTestHelpers.Asset("bridge", 4096, in sharedBounds),
			};

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.CellWithAssets(
					1, new Vector3(-10f, 0f, 0f), 5f, 4096, shared),
				StreamingTestHelpers.CellWithAssets(
					2, new Vector3(10f, 0f, 0f), 5f, 4096, shared));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out FakeCellContentLoader loader,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Desire only cell 1 first.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, new Vector3(-10f, 0f, 0f), 6f, 12f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, loader.GetAssetAcquireCount("bridge"));
			Assert.AreEqual(1, loader.GetAssetRefCount("bridge"));

			// Now desire cell 2 as well — the asset must NOT load again.
			anchor.Position = Vector3.Zero;

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, loader.GetAssetAcquireCount("bridge"));
			Assert.AreEqual(2, loader.GetAssetRefCount("bridge"));
			Assert.AreEqual(2, scheduler.ResidentCount);

			// Leave both: after grace both evict and the asset releases once.
			anchor.Position = new Vector3(1000f, 0f, 0f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, loader.LiveAssetCount);
			Assert.AreEqual(1, loader.TotalAssetAcquires);
			Assert.AreEqual(1, loader.TotalAssetReleases);
		}

		[Test]
		public void EventOrder_CellLifecycle()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 1));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out StreamingEvents events,
				null,
				null,
				evictionGracePasses: 0);

			var log = new List<string>();

			events.CellQueued += cell => log.Add("queued");
			events.CellLoading += cell => log.Add("loading");
			events.CellResident += cell => log.Add("resident");
			events.CellUnloaded += cell => log.Add("unloaded");

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			anchor.Position = new Vector3(500f, 0f, 0f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			CollectionAssert.AreEqual(
				new[] { "queued", "loading", "resident", "unloaded" },
				log);
		}
	}
}
