using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Async loading tests (Stage 7, spec §4.5): the
	/// <see cref="SimulatedAsyncCellLoader"/> walks handles through
	/// Queued → Loading → Ready/Failed/Cancelled across multiple passes
	/// (explicit deterministic pump), proving the scheduler's multi-pass
	/// completion machinery: in-flight budgets, cancellation safety,
	/// idempotent release, and handle/reservation accounting on
	/// cancel/fail paths.
	/// </summary>
	[TestFixture]
	public class AsyncCellLoaderTests
	{
		// ---- Handle state machine ------------------------------------------

		[Test]
		public void Handle_CompletesAfterConfiguredPumps_StateMachineWalk()
		{
			var loader = new SimulatedAsyncCellLoader(
				defaultPassesToComplete: 3);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out _);

			// Swap the fake loader for the simulated async one.
			scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			// Pass 1: the load starts and stays in flight.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(1, scheduler.InFlightCount);
			Assert.AreEqual(0, scheduler.ResidentCount);

			// Pumps 1–2: still in flight.
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(0, scheduler.ResidentCount);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(0, scheduler.ResidentCount);

			// Pump 3: the handle completes; the next pass finalizes it.
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(1, scheduler.ResidentCount);
			Assert.AreEqual(0, scheduler.InFlightCount);
			Assert.AreEqual(1, loader.Completed);
		}

		[Test]
		public void Handle_PerCellLatencyOverride_StaggersCompletion()
		{
			var loader = new SimulatedAsyncCellLoader(
				defaultPassesToComplete: 1);

			loader.SetPassesToComplete(new StreamingCellId(2), 3);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(-2f, 0f, 0f), 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(2f, 0f, 0f), 1f, bytes: 10));

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			// Pass 1 starts both loads.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			// Pump: cell 1 (latency 1) completes, cell 2 (latency 3) does not.
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(2)));

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(2)));

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(2)));
		}

		[Test]
		public void InFlightBudget_GatesStarts_UntilPumpedThrough()
		{
			var loader = new SimulatedAsyncCellLoader(
				defaultPassesToComplete: 2);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(-4f, 0f, 0f), 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, Vector3.Zero, 1f, bytes: 10),
				StreamingTestHelpers.Cell(3, new Vector3(4f, 0f, 0f), 1f, bytes: 10));

			var budgets = new StreamingBudgets { MaxInFlight = 2 };

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				budgets,
				null,
				new StreamingTestHelpers.FakePassClock());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			// Pass 1: only two loads fit the in-flight budget; the third
			// waits in the queue.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(2, scheduler.InFlightCount);
			Assert.AreEqual(2, scheduler.Counters.LoadsStarted);
			Assert.AreEqual(1, scheduler.QueueDepth);

			// Pump 1 of 2: nothing completes; the third still cannot start
			// (in-flight cap reached).
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(2, scheduler.InFlightCount);
			Assert.AreEqual(0, scheduler.ResidentCount);

			// Pump 2 of 2: both complete; the third starts next pass.
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(2, scheduler.ResidentCount);
			Assert.AreEqual(3, scheduler.Counters.LoadsStarted);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(3, scheduler.ResidentCount);
			Assert.AreEqual(0, scheduler.InFlightCount);
		}

		// ---- Cancellation safety ---------------------------------------------

		[Test]
		public void Cancel_MidFlight_IsIdempotent_AndNeverCompletes()
		{
			var loader = new SimulatedAsyncCellLoader(
				defaultPassesToComplete: 5);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			// Start the load.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(1, loader.InFlightCount);

			// Walk away: the cell leaves the desired set — the load is
			// cancelled while in flight.
			PositionStreamingAnchor farAway =
				StreamingTestHelpers.BareAnchor(1, new Vector3(500f, 0f, 0f), 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(0, scheduler.InFlightCount);
			Assert.AreEqual(0, loader.InFlightCount);
			Assert.AreEqual(1, scheduler.Counters.Cancels);
			Assert.AreEqual(0, loader.Completed);

			// Pumps after cancellation are no-ops: the cancelled handle can
			// never complete, and further passes stay clean.
			loader.Advance();
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(1, scheduler.Counters.Cancels);
			Assert.AreEqual(0, loader.Completed);
		}

		[Test]
		public void Cancel_InFlight_ReleasesGovernorReservation_NoLeak()
		{
			var inner = new FakeCellContentLoader();

			var loader = new SimulatedAsyncCellLoader(
				inner,
				defaultPassesToComplete: 5);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			var governor = new MemoryGovernor(1024);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock(),
				2,
				null,
				null,
				governor);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			// The in-flight load holds its reservation.
			Assert.AreEqual(10, governor.CurrentBytes);
			Assert.AreEqual(1, governor.ReservationCount);

			// Cancel mid-flight: the reservation is released with the load.
			PositionStreamingAnchor farAway =
				StreamingTestHelpers.BareAnchor(1, new Vector3(500f, 0f, 0f), 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

			Assert.AreEqual(0, governor.CurrentBytes);
			Assert.AreEqual(0, governor.ReservationCount);

			// And assets were never acquired for the cancelled load.
			Assert.AreEqual(0, inner.TotalAssetAcquires);
			Assert.AreEqual(0, inner.LiveAssetCount);
		}

		[Test]
		public void CancelledThenRedesired_ReloadsCleanly_NoDoubleAccounting()
		{
			var inner = new FakeCellContentLoader();

			var loader = new SimulatedAsyncCellLoader(
				inner,
				defaultPassesToComplete: 2);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			var governor = new MemoryGovernor(1024);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock(),
				2,
				null,
				null,
				governor);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor near =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			PositionStreamingAnchor farAway =
				StreamingTestHelpers.BareAnchor(1, new Vector3(500f, 0f, 0f), 5f, 10f);

			// Start the load, cancel it mid-flight, then walk back.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

			Assert.AreEqual(0, governor.CurrentBytes);
			Assert.AreEqual(1, scheduler.Counters.Cancels);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(10, governor.CurrentBytes);

			// Pump the reload through.
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			// Exactly one residency's worth of bytes; the cancelled attempt
			// left nothing behind.
			Assert.AreEqual(10, governor.CurrentBytes);
			Assert.AreEqual(1, governor.ReservationCount);
			Assert.AreEqual(1, inner.LiveAssetCount);
		}

		// ---- Failure path -----------------------------------------------------

		[Test]
		public void Failure_AfterPumps_ReleasesReservation_AndCountsFailure()
		{
			var inner = new FakeCellContentLoader();

			var loader = new SimulatedAsyncCellLoader(
				inner,
				defaultPassesToComplete: 2);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			var governor = new MemoryGovernor(1024);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock(),
				2,
				null,
				null,
				governor);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			inner.FailNextLoadFor(new StreamingCellId(1));

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(10, governor.CurrentBytes);

			// The failure surfaces when the latency elapses; the scheduler's
			// next poll cleans up the failed load and its reservation —
			// then, since the cell is still desired, it re-queues and
			// retries the load within the same pass (spec §4.5: failure
			// does not blacklist the cell; a transient backend error is
			// indistinguishable from a permanent one at this layer).
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, scheduler.Counters.Failures);

			// The retry holds exactly one load's worth of reservation —
			// the failed attempt's reservation was released, no leak.
			Assert.AreEqual(CellState.Loading, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(10, governor.CurrentBytes);
			Assert.AreEqual(1, governor.ReservationCount);
			Assert.AreEqual(0, inner.LiveAssetCount, "failed attempt released its assets");

			// The retry is not failure-marked (FailNextLoadFor is one-shot):
			// it completes cleanly and the ledger stays exact.
			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(10, governor.CurrentBytes);
			Assert.AreEqual(1, governor.ReservationCount);
			Assert.AreEqual(1, inner.LiveAssetCount);
			Assert.AreEqual(1, inner.GetAssetRefCount("geom_1"));
		}

		// ---- Multi-cell asset residency under async ----------------------------

		[Test]
		public void MultiCellAsset_AcquiresOnce_UntilAllPumpedResident()
		{
			var inner = new FakeCellContentLoader();

			var loader = new SimulatedAsyncCellLoader(
				inner,
				defaultPassesToComplete: 1);

			var shared = new[]
			{
				new StreamingAssetEntry(
					"geom_shared",
					"geometry",
					StreamingAssetRole.Geometry,
					20,
					AABB3.FromCenterRadius(Vector3.Zero, 4f)),
			};

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.CellWithAssets(
					1, new Vector3(-2f, 0f, 0f), 1f, 10, shared),
				StreamingTestHelpers.CellWithAssets(
					2, new Vector3(2f, 0f, 0f), 1f, 10, shared));

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			// Both loads start; the shared asset is not acquired yet.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, inner.GetAssetRefCount("geom_shared"));

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			// Both completed in one pump; ONE acquire serves both cells.
			Assert.AreEqual(2, scheduler.ResidentCount);
			Assert.AreEqual(1, inner.GetAssetAcquireCount("geom_shared"));
			Assert.AreEqual(2, inner.GetAssetRefCount("geom_shared"));
		}

		// ---- Stats coverage -----------------------------------------------------

		[Test]
		public void Stats_UnloadCounters_CountStartedAndCompleted()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out _,
				evictionGracePasses: 0);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor near =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			PositionStreamingAnchor farAway =
				StreamingTestHelpers.BareAnchor(1, new Vector3(500f, 0f, 0f), 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			Assert.AreEqual(1, scheduler.ResidentCount);
			Assert.AreEqual(0, scheduler.Counters.UnloadsStarted);
			Assert.AreEqual(0, scheduler.Counters.UnloadsCompleted);

			// Grace 0 + beyond unload radius: the resident evicts next pass.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

			Assert.AreEqual(0, scheduler.ResidentCount);
			Assert.AreEqual(1, scheduler.Counters.UnloadsStarted);
			Assert.AreEqual(1, scheduler.Counters.UnloadsCompleted);
		}

		[Test]
		public void Stats_Gauges_ReportInFlightQueueAndBytes()
		{
			var loader = new SimulatedAsyncCellLoader(
				defaultPassesToComplete: 10);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(-2f, 0f, 0f), 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(2f, 0f, 0f), 1f, bytes: 10));

			var budgets = new StreamingBudgets { MaxOpsStartedPerPass = 1 };

			var governor = new MemoryGovernor(1024);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				budgets,
				null,
				new StreamingTestHelpers.FakePassClock(),
				2,
				null,
				null,
				governor);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			IStreamingStats stats = new StreamingStats(scheduler, scheduler.Counters);

			StreamingGauges gauges = stats.Gauges;

			// One op started (in flight), one deferred (queue depth), its
			// reservation booked. Nothing resident: the per-level gauge is
			// empty (a flat manifest without residents has no level rows).
			Assert.AreEqual(1, gauges.InFlightOps);
			Assert.AreEqual(1, gauges.QueueDepth);
			Assert.AreEqual(10, gauges.CurrentBytes);
			Assert.AreEqual(0, gauges.ResidentCellsPerLevel.Count);

			StreamingCounters counters = stats.Counters;

			Assert.AreEqual(1, counters.LoadsStarted);
			Assert.AreEqual(0, counters.LoadsCompleted);
			Assert.AreEqual(0, counters.Failures);
			Assert.AreEqual(0, counters.Cancels);
		}

		[Test]
		public void Stats_EstimateDriftGauge_ReflectsMeasuredDelta()
		{
			var inner = new FakeCellContentLoader();

			var loader = new SimulatedAsyncCellLoader(
				inner,
				defaultPassesToComplete: 1);

			inner.SetMeasuredBytes(new StreamingCellId(1), 16);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			var governor = new MemoryGovernor(1024);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				new FakeAssetInstanceAdapter(),
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock(),
				2,
				null,
				null,
				governor);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(10, governor.CurrentBytes);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));

			IStreamingStats stats = new StreamingStats(scheduler, scheduler.Counters);

			// Measured 16 replaced the estimate 10: the drift gauge carries
			// the +6 delta and the reservation was refined upward.
			Assert.AreEqual(6, stats.Gauges.EstimateDriftBytes);
			Assert.AreEqual(16, governor.CurrentBytes);
		}

		[Test]
		public void Stats_ResidentCellsPerLevel_MatchesPyramidLevels()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out _,
				new DistanceBandsLodMetric(new[] { 30f, 70f, 100f }));

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			// Far anchor: the root (level 3) covers the world.
			PositionStreamingAnchor farAway = StreamingTestHelpers.BareAnchor(
				1, new Vector3(8f, 0f, -500f), 2000f, 2200f);

			for (int i = 0; i < 6; i++)
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

			IStreamingStats stats = new StreamingStats(scheduler, scheduler.Counters);

			var levels = new List<int>();

			// Verify the gauge by an independent recount per level.
			var residents = new List<StreamingCellId>();

			scheduler.GetResidents(residents);

			for (int i = 0; i < residents.Count; i++)
			{
				Assert.IsTrue(
					manifest.TryGet(residents[i], out StreamingCellDescriptor descriptor));

				int level = descriptor.LodLevel;

				while (levels.Count <= level)
					levels.Add(0);

				levels[level]++;
			}

			StreamingGauges gauges = stats.Gauges;

			Assert.AreEqual(levels.Count, gauges.ResidentCellsPerLevel.Count);

			for (int i = 0; i < levels.Count; i++)
				Assert.AreEqual(
					levels[i],
					gauges.ResidentCellsPerLevel[i],
					$"resident count differs at level {i}");

			Assert.Greater(levels.Count, 0, "at least one resident level");
		}

		// ---- Factory wiring ------------------------------------------------------

		[Test]
		public void Factory_DevWiring_CheckerStaysBalancedAcrossLifecycle()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(-2f, 0f, 0f), 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(2f, 0f, 0f), 1f, bytes: 10),
				StreamingTestHelpers.Cell(3, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			StreamingScheduler scheduler = WorldStreamingFactory.CreateDefault(
				manifest,
				out _,
				out _,
				out MemoryGovernor governor,
				out StreamingIntegrityChecker checker);

			Assert.IsNotNull(governor);
			Assert.IsNotNull(checker);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor near =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			PositionStreamingAnchor farAway =
				StreamingTestHelpers.BareAnchor(1, new Vector3(500f, 0f, 0f), 5f, 10f);

			// Load, hold, unload: the dev-wired checker stays balanced at
			// every pass boundary.
			for (int i = 0; i < 3; i++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

				checker.AssertBalanced();
			}

			Assert.AreEqual(2, scheduler.ResidentCount);

			for (int i = 0; i < 6; i++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

				checker.AssertBalanced();
			}

			Assert.AreEqual(0, scheduler.ResidentCount);
			Assert.AreEqual(0, governor.CurrentBytes);
		}
	}
}
