using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Integrity-checker tests (Stage 7, spec §8): the strict invariants
	/// (held handles == resident cells == adapter-presented instances ==
	/// reservations) plus the co-residency clause — genuinely strict, but
	/// overlap-aware: a legal one-pass HLOD overlap window (both endpoints
	/// transition-protected) does NOT trip the checker, while a true leak
	/// (unprotected co-residency, imbalanced ledgers) always does.
	/// </summary>
	[TestFixture]
	public class StreamingIntegrityTests
	{
		// ---- Genuine strictness -------------------------------------------------

		[Test]
		public void Checker_TrueCoResidencyLeak_Trips()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			// No controller: HLOD gating off, every desired cell loads — a
			// big anchor genuinely co-resides leaves with their ancestors.
			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = StreamingTestHelpers.BareAnchor(
				1, Vector3.Zero, 2000f, 2200f);

			for (int i = 0; i < 4; i++)
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(11)));

			// Strict checker (no tolerance hook): the leak trips everything.
			var strict = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				null,
				pyramid);

			Assert.IsTrue(strict.HasCoResidencyViolation());
			Assert.IsFalse(strict.Check().IsBalanced);
			Assert.Throws<System.InvalidOperationException>(strict.AssertBalanced);

			// Even WITH a hook, an unprotected pair is a violation: the
			// checker must never be defanged by the tolerance mechanism.
			bool hookQueried = false;

			var hooked = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				null,
				pyramid,
				(cell, parent) =>
				{
					hookQueried = true;
					return false;
				});

			Assert.IsTrue(hooked.HasCoResidencyViolation());
			Assert.IsTrue(hookQueried, "the hook was consulted for the pair");
			Assert.IsFalse(hooked.Check().IsBalanced);
		}

		[Test]
		public void Checker_PresentedImbalance_Trips()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _);

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			checker.AssertBalanced();

			// Corrupt the presented ledger directly (simulates an adapter
			// bug): the invariant resident == presented must trip.
			var foreign = new StreamingCell(
				StreamingTestHelpers.Cell(99, Vector3.Zero, 1f, bytes: 10));

			adapter.Present(foreign, null);

			Assert.IsFalse(checker.Check().IsBalanced);
			Assert.Throws<System.InvalidOperationException>(checker.AssertBalanced);
		}

		[Test]
		public void Checker_ReservationImbalance_Trips()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10));

			var loader = new FakeCellContentLoader();

			var adapter = new FakeAssetInstanceAdapter();

			var governor = new MemoryGovernor(1024);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				adapter,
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

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				governor);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			checker.AssertBalanced();

			// Corrupt the reservation ledger directly (simulates an
			// accounting leak): reservations must equal resident estimates.
			governor.TryReserve(128, new StreamingCellId(777));

			Assert.IsFalse(checker.Check().IsBalanced);
			Assert.Throws<System.InvalidOperationException>(checker.AssertBalanced);
		}

		[Test]
		public void Checker_HeldHandleImbalance_Trips()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _);

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			IntegrityReport report = checker.Check();

			// One resident cell holding exactly one retained handle.
			Assert.AreEqual(1, report.HeldHandles);
			Assert.AreEqual(1, report.ResidentCells);
			Assert.AreEqual(1, report.PresentedInstances);
			Assert.IsTrue(report.IsBalanced);

			// An in-flight load (long async latency) also holds a handle:
			// held > residents while loading — the report must surface that.
			// (Use a manifest cell far from the anchor: it never loads, so
			// instead verify via the simulated async loader below.)
			var asyncLoader = new SimulatedAsyncCellLoader(
				defaultPassesToComplete: 100);

			var adapter2 = new FakeAssetInstanceAdapter();

			var scheduler2 = new StreamingScheduler(
				manifest,
				asyncLoader,
				adapter2,
				null,
				null,
				null,
				new StreamingBudgets(),
				null,
				new StreamingTestHelpers.FakePassClock());

			var checker2 = new StreamingIntegrityChecker(
				scheduler2,
				manifest,
				adapter2);

			var computer2 = new DesiredSetComputer();

			var output2 = new DesiredSetResult();

			StreamingTestHelpers.Pass(scheduler2, manifest, computer2, output2, anchor);

			IntegrityReport loadingReport = checker2.Check();

			Assert.AreEqual(1, loadingReport.HeldHandles, "the in-flight handle is held");
			Assert.AreEqual(0, loadingReport.ResidentCells);
			Assert.IsFalse(
				loadingReport.IsBalanced,
				"mid-load imbalance is visible in the report (not a violation of the runtime invariant — the strict assertion runs at residency boundaries)");
		}

		// ---- Overlap-window tolerance ---------------------------------------------

		[Test]
		public void Checker_LegalOverlapWindow_DoesNotTrip_FromHlodController()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _,
				new DistanceBandsLodMetric(new[] { 30f, 70f, 100f }));

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			// Coarse start: parent p0 (ordinal 11) resident.
			var anchor = StreamingTestHelpers.BareAnchor(
				1, new Vector3(2f, 0f, -60f), 200f, 220f);

			for (int i = 0; i < 10; i++)
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(11)));

			// Overlap-aware checker, wired through the controller.
			var checker = StreamingIntegrityChecker.FromHlodController(
				scheduler,
				manifest,
				adapter,
				scheduler.Hlod);

			// Strict checker, no hook: it WILL see the overlap as a
			// violation — proof the tolerance comes from the hook, not
			// from a missing clause.
			var strict = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				null,
				pyramid);

			// Approach: demotion — children load while p0 stays resident.
			// The one-pass overlap window MUST open (mirrors the S5
			// sequencing test).
			anchor = StreamingTestHelpers.BareAnchor(
				1, new Vector3(2f, 0f, -25f), 200f, 220f);

			bool overlapObserved = false;

			for (int i = 0; i < 15; i++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				bool children =
					scheduler.GetState(new StreamingCellId(1)) == CellState.Resident
					&& scheduler.GetState(new StreamingCellId(2)) == CellState.Resident;

				bool proxy =
					scheduler.GetState(new StreamingCellId(11)) == CellState.Resident;

				if (children && proxy)
				{
					overlapObserved = true;

					// Both endpoints are transition-protected right now:
					// the legal window does NOT trip the wired checker.
					Assert.IsTrue(
						scheduler.Hlod.IsTransitionProtected(new StreamingCellId(1)));
					Assert.IsTrue(
						scheduler.Hlod.IsTransitionProtected(new StreamingCellId(11)));

					checker.AssertBalanced();

					// The strict (hook-less) checker sees the same pair as
					// a violation — the relaxation is the hook's alone.
					Assert.IsTrue(strict.HasCoResidencyViolation());
				}
				else
				{
					// Outside the window both checkers agree: balanced.
					checker.AssertBalanced();

					Assert.IsFalse(strict.HasCoResidencyViolation());
				}
			}

			Assert.IsTrue(overlapObserved, "the one-pass overlap window was exercised");

			// Settled: children resident, proxy gone, everything balanced.
			checker.AssertBalanced();
		}

		// ---- Held-handles balance across the async lifecycle -----------------------

		[Test]
		public void Checker_HeldHandles_BalanceAcrossAsyncLifecycle()
		{
			var loader = new SimulatedAsyncCellLoader(
				defaultPassesToComplete: 2);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, new Vector3(-2f, 0f, 0f), 1f, bytes: 10),
				StreamingTestHelpers.Cell(2, new Vector3(2f, 0f, 0f), 1f, bytes: 10),
				StreamingTestHelpers.Cell(3, new Vector3(1000f, 0f, 0f), 1f, bytes: 10));

			var governor = new MemoryGovernor(1024);

			var adapter = new FakeAssetInstanceAdapter();

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				adapter,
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

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				governor);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			PositionStreamingAnchor near =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			PositionStreamingAnchor farAway =
				StreamingTestHelpers.BareAnchor(1, new Vector3(500f, 0f, 0f), 5f, 10f);

			// Full async lifecycle: start → pump → resident → walk away →
			// unload. At every STABLE observation point (no load in flight)
			// the held-handles ledger balances: each resident retains exactly
			// one completed handle, released on unload.
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			// In flight: 2 held handles, 0 residents — the transient
			// imbalance is reported honestly.
			IntegrityReport inFlight = checker.Check();

			Assert.AreEqual(2, inFlight.HeldHandles);
			Assert.AreEqual(0, inFlight.ResidentCells);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			loader.Advance();

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, near);

			checker.AssertBalanced();

			IntegrityReport settled = checker.Check();

			Assert.AreEqual(2, settled.HeldHandles);
			Assert.AreEqual(2, settled.ResidentCells);
			Assert.AreEqual(2, settled.PresentedInstances);
			Assert.AreEqual(20, settled.TotalReservedBytes);
			Assert.AreEqual(20, settled.SumOfResidentEstimates);

			// Walk far away; grace (2) + hysteresis expire, residents evict.
			for (int i = 0; i < 8; i++)
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, farAway);

			Assert.AreEqual(0, scheduler.ResidentCount);

			checker.AssertBalanced();

			IntegrityReport drained = checker.Check();

			Assert.AreEqual(0, drained.HeldHandles);
			Assert.AreEqual(0, drained.ResidentCells);
			Assert.AreEqual(0, drained.TotalReservedBytes);
		}
	}
}
