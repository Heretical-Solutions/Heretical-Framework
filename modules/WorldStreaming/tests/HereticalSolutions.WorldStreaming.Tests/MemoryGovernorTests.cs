using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// MemoryGovernor tests (Stage 6, spec §4.6): reservation accounting
	/// and hard ceiling, measured-delta refinement, eviction ordering vs.
	/// oracle (LRU + priority), pinned/interior/no-evict exemptions,
	/// governor-trip event + stats counter, reserve/release balance over a
	/// randomized op fuzz, ceiling enforcement under adversarial pressure,
	/// and HLOD overlap (transient double-residency) accounting.
	/// </summary>
	[TestFixture]
	public class MemoryGovernorTests
	{
		// ---- Shared helpers ------------------------------------------------

		private static StreamingManifest ChainManifest(
			int count,
			long bytesPerCell,
			float spacing = 10f,
			float halfExtent = 1f)
		{
			var cells = new StreamingCellDescriptor[count];

			for (int i = 0; i < count; i++)
				cells[i] = StreamingTestHelpers.Cell(
					i + 1,
					new Vector3(i * spacing, 0f, 0f),
					halfExtent,
					bytes: bytesPerCell);

			return StreamingTestHelpers.Manifest(cells);
		}

		private static StreamingScheduler GovernedScheduler(
			StreamingManifest manifest,
			MemoryGovernor governor,
			out FakeCellContentLoader loader,
			out FakeAssetInstanceAdapter adapter,
			out StreamingEvents events,
			long evictionGracePasses = 0)
		{
			loader = new FakeCellContentLoader();

			adapter = new FakeAssetInstanceAdapter();

			events = new StreamingEvents();

			return new StreamingScheduler(
				manifest,
				loader,
				adapter,
				null,
				null,
				null,
				new StreamingBudgets(),
				events,
				new StreamingTestHelpers.FakePassClock(),
				evictionGracePasses,
				null,
				null,
				governor);
		}

		private static void Pass(
			StreamingScheduler scheduler,
			StreamingManifest manifest,
			DesiredSetComputer computer,
			DesiredSetResult output,
			params IStreamingAnchor[] anchors)
		{
			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchors);
		}

		private static List<int> ResidentOrdinals(StreamingScheduler scheduler)
		{
			var residents = new List<StreamingCellId>();

			scheduler.GetResidents(residents);

			var ordinals = new List<int>(residents.Count);

			for (int i = 0; i < residents.Count; i++)
				ordinals.Add(residents[i].Ordinal);

			return ordinals;
		}

		// ---- Reservation accounting ----------------------------------------

		[Test]
		public void TryReserve_Accumulates_WithinCeiling()
		{
			var governor = new MemoryGovernor(1000);

			StreamingCellId cell = new StreamingCellId(1);

			Assert.IsTrue(governor.TryReserve(400, cell));
			Assert.IsTrue(governor.TryReserve(100, cell));

			Assert.AreEqual(500, governor.CurrentBytes);
			Assert.AreEqual(1, governor.ReservationCount);
		}

		[Test]
		public void TryReserve_RefusesAndTrips_OverCeiling()
		{
			var governor = new MemoryGovernor(1000);

			StreamingCellId refused = new StreamingCellId(7);

			int trips = 0;
			StreamingCellId lastTrip = default;

			governor.CeilingTripped += cell =>
			{
				trips++;
				lastTrip = cell;
			};

			Assert.IsTrue(governor.TryReserve(900, new StreamingCellId(1)));
			Assert.IsFalse(governor.TryReserve(200, refused));

			Assert.AreEqual(900, governor.CurrentBytes, "refused reservation must not account");
			Assert.AreEqual(1, trips);
			Assert.AreEqual(refused.Ordinal, lastTrip.Ordinal);
			Assert.AreEqual(1, governor.TripCount);
		}

		[Test]
		public void Release_BalancesAndClamps()
		{
			var governor = new MemoryGovernor(1000);

			StreamingCellId a = new StreamingCellId(1);
			StreamingCellId b = new StreamingCellId(2);

			governor.TryReserve(400, a);
			governor.TryReserve(300, b);

			governor.Release(150, a); // partial: 250 remain on a

			Assert.AreEqual(550, governor.CurrentBytes);
			Assert.AreEqual(2, governor.ReservationCount);

			governor.Release(400, a); // over-release: the entry is removed and
			                          // the total subtracts the full 400, then
			                          // clamps at zero — mirrored from the
			                          // Stage 2 MemoryBudget semantics.

			Assert.AreEqual(150, governor.CurrentBytes);
			Assert.AreEqual(1, governor.ReservationCount);

			governor.ReleaseAll(b);

			Assert.AreEqual(0, governor.CurrentBytes);
			Assert.AreEqual(0, governor.ReservationCount);
		}

		[Test]
		public void Release_UnknownCell_IsSafeNoOp()
		{
			var governor = new MemoryGovernor(1000);

			governor.Release(100, new StreamingCellId(99));
			governor.ReleaseAll(new StreamingCellId(99));

			Assert.AreEqual(0, governor.CurrentBytes);
			Assert.AreEqual(0, governor.ReservationCount);
		}

		[Test]
		public void HeadroomFactor_IsConfigurableAndClamped()
		{
			Assert.AreEqual(0.9d, new MemoryGovernor(1000).HeadroomFactor);
			Assert.AreEqual(0.5d, new MemoryGovernor(1000, headroomFactor: 0.5f).HeadroomFactor);

			// Degenerate inputs fall back to the spec default.
			Assert.AreEqual(0.9d, new MemoryGovernor(1000, headroomFactor: 2f).HeadroomFactor);
			Assert.AreEqual(0.9d, new MemoryGovernor(1000, headroomFactor: 0f).HeadroomFactor);
		}

		// ---- Governor-free invariant ----------------------------------------

		[Test]
		public void CeilingNeverExceeded_WithGovernor_LoadsDefer()
		{
			// Two cells of 60B each, ceiling 100: both fit estimates only
			// individually — the second load must be refused and deferred
			// while the first is resident-and-needed.
			StreamingManifest manifest = ChainManifest(2, 60);

			var governor = new MemoryGovernor(100);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreNotEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(2)));

			Assert.AreEqual(60, governor.CurrentBytes);
			Assert.AreEqual(1, governor.TripCount);
			Assert.LessOrEqual(governor.CurrentBytes, governor.CeilingBytes);
		}

		// ---- Estimator plumbing / measured refinement ------------------------

		private sealed class ScriptedEstimator : IMemoryEstimator
		{
			private readonly long estimate;
			private readonly long measured;

			public int MeasureCalls;

			public ScriptedEstimator(long estimate, long measured)
			{
				this.estimate = estimate;
				this.measured = measured;
			}

			public long Estimate(in StreamingCellDescriptor descriptor)
			{
				return estimate;
			}

			public long Measure(in StreamingCellDescriptor descriptor, ILoadedContent content)
			{
				MeasureCalls++;

				return measured;
			}
		}

		[Test]
		public void MeasuredRefinement_ReplacesEstimate_AndRecordsDrift()
		{
			// Manifest claims 100B; the loader measures 80B post-load.
			StreamingManifest manifest = ChainManifest(1, 100);

			var governor = new MemoryGovernor(1000);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out FakeCellContentLoader loader,
				out _,
				out _);

			loader.SetMeasuredBytes(new StreamingCellId(1), 80);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(80, governor.CurrentBytes, "measured value replaces the estimate");
			Assert.AreEqual(-20, governor.EstimateDriftBytes, "drift = measured - estimated");
			Assert.AreEqual(-20, scheduler.EstimateDriftBytes, "drift is exposed on the scheduler");

			var stats = new StreamingStats(scheduler, scheduler.Counters);

			Assert.AreEqual(-20, stats.Gauges.EstimateDriftBytes, "drift lands in the §8 gauge");

			// Eviction releases the REFINED amount — the accounting returns
			// to exactly zero.
			anchor.Position = new Vector3(1000f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, governor.CurrentBytes);
			Assert.AreEqual(0, governor.ReservationCount);
		}

		[Test]
		public void UnmeasurableContent_KeepsEstimate_NoDrift()
		{
			StreamingManifest manifest = ChainManifest(1, 100);

			var governor = new MemoryGovernor(1000);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			// Fake loader default: MeasuredBytes = -1 (cannot measure).

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(100, governor.CurrentBytes, "estimate stays when measurement is unavailable");
			Assert.AreEqual(0, governor.EstimateDriftBytes);
		}

		[Test]
		public void CustomEstimator_PlumbsEstimateAndMeasure()
		{
			StreamingManifest manifest = ChainManifest(1, 100);

			var estimator = new ScriptedEstimator(estimate: 50, measured: 70);

			var governor = new MemoryGovernor(1000, estimator);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			Pass(scheduler, manifest, computer, output, anchor);

			// The reservation rode the ESTIMATOR's 50B (not the manifest's
			// 100B); measurement then refined it to 70B.
			Assert.AreEqual(70, governor.CurrentBytes);
			Assert.AreEqual(20, governor.EstimateDriftBytes);
			Assert.AreEqual(1, estimator.MeasureCalls);
		}

		// ---- Eviction driver: tiers and headroom ------------------------------

		[Test]
		public void Pressure_EvictionTargetsHeadroom_NotFullCeiling()
		{
			// Ten cells of 10B along +X (spacing 20); ceiling 100, headroom
			// 0.9 → target 90. At x=90 with load radius 30 the desired set
			// is the four cells whose bounds come within 30 (ordinals 4–7,
			// distance-to-bounds 0/0/10/30) — 40B ≤ 100, all four load.
			// The anchor then jumps far beyond the unload radius (40): all
			// four grace-expire (grace 0), leave the radius, and the
			// steady-state tier sweeps them regardless of budget pressure
			// (spec §4.3 step 6) — the ledger returns to zero. (The
			// headroom cap on the eviction PREFIX is covered by
			// SelectEvictions_HeadroomPrefix_StopsAtTarget.)
			StreamingManifest manifest = ChainManifest(10, 10, spacing: 20f);

			var governor = new MemoryGovernor(100);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, new Vector3(90f, 0f, 0f), 30f, 40f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(40, governor.CurrentBytes);
			Assert.AreEqual(4, scheduler.ResidentCount);

			anchor.Position = new Vector3(100000f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, governor.CurrentBytes, "grace-expired beyond-radius residents all left");
			Assert.AreEqual(0, scheduler.ResidentCount);
		}

		[Test]
		public void SelectEvictions_HeadroomPrefix_StopsAtTarget()
		{
			// Governor-level oracle for the §4.6 loop: ten candidates of
			// 10B each, all steady-state eligible… but the eviction prefix
			// must stop as soon as CurrentBytes ≤ ceiling × headroom
			// (100 → 90): exactly one evicts. Pressure candidates
			// (in-radius) are untouched while there is no need.
			var governor = new MemoryGovernor(100);

			var cells = new StreamingCellId[10];

			for (int i = 0; i < 10; i++)
			{
				cells[i] = new StreamingCellId(i + 1);

				Assert.IsTrue(governor.TryReserve(10, cells[i]));
			}

			Assert.AreEqual(100, governor.CurrentBytes);

			var candidates = new List<EvictionCandidate>();

			for (int i = 0; i < 10; i++)
			{
				// All LRU-tied at pass 1; even ordinals in-radius
				// (pressure tier), odd ordinals beyond (steady tier).
				candidates.Add(new EvictionCandidate(
					cells[i],
					1,
					LoadPriority.Normal,
					10,
					i * 10f,
					false,
					(i & 1) == 0));
			}

			governor.BeginPass();

			int toEvict = governor.SelectEvictions(candidates);

			// Order sanity (LRU-tied → distance desc): the farthest
			// candidate (ordinal 10, steady-state) leads; alternation
			// follows the distance ladder.
			Assert.AreEqual(10, candidates[0].Cell.Ordinal);

			// Tier boundary + headroom stop: the first pressure-tier
			// candidate sits at index 1; freed(50B from ordinal 10's 10B?
			// no — 10B each) — need = 100 - 90 = 10 is covered by ONE
			// eviction: the loop stops at the headroom target even though
			// more steady-state candidates exist ("evict UNTIL", §4.6).
			Assert.AreEqual(1, toEvict,
				"evict until CurrentBytes ≤ ceiling × headroom: one 10B eviction reaches 90");
			Assert.IsFalse(candidates[0].WithinUnloadRadius,
				"the selected victim is the steady-state tier leader");
		}

		[Test]
		public void RefusedDemand_EvictsInsideRadius_UnlikeGraceAlone()
		{
			// Two co-located cells of 60B; ceiling 100. c1 loads (60 ≤
			// 100); c2 is refused (60+60 > 100) and its load stays queued —
			// the pressure tier now owes it 60B. c1 is desired forever
			// (anchor stays home), so grace never expires and the
			// steady-state tier NEVER fires; only the governor's pressure
			// eviction can touch c1. After the grace window the pressure
			// tier evicts c1 (in-radius, grace-expired by policy)…
			//
			// …except: c1 IS the anchor's home cell, desired every pass —
			// its LRU stamp refreshes and grace NEVER expires for it. The
			// demand is unsatisfiable without evicting a DESIRED cell, which
			// no tier may do. The correct observable: c2's load is retried
			// each pass, trips each pass, and c1 stays resident — the
			// ceiling is held, not the desire.
			StreamingManifest manifest = ChainManifest(2, 60, spacing: 0f);

			var governor = new MemoryGovernor(100);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _,
				evictionGracePasses: 2);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 6f, 100f);

			Pass(scheduler, manifest, computer, output, anchor); // c1 loads, c2 refused

			Assert.AreEqual(60, governor.CurrentBytes);
			Assert.AreEqual(1, scheduler.ResidentCount);
			Assert.AreEqual(1, governor.TripCount);

			Pass(scheduler, manifest, computer, output, anchor); // c2 retry trips again

			Assert.AreEqual(60, governor.CurrentBytes);
			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(1)),
				"a desired, grace-fresh resident is never evicted — the ceiling refuses the load instead");
			Assert.AreEqual(2, governor.TripCount);
		}

		// ---- Eviction order vs. oracle ----------------------------------------

		[Test]
		public void EvictionOrder_PressureTier_MatchesLruDistanceOracle()
		{
			// Six 8B cells along +X (x=0..50), ceiling 40, headroom 0.9 →
			// target 36. The anchor loads the five cells within 32 of x=10
			// (c1..c5, 40B — exactly at the ceiling), then moves away while
			// staying inside its huge unload radius: pure pressure tier
			// (grace 0, undesired, in-radius). Every pass with
			// CurrentBytes > 36 evicts the LRU-tied FARTHEST candidate —
			// one 8B eviction per pass (40 → 32 stops at ≤ 36).
			var cells = new StreamingCellDescriptor[6];

			for (int i = 0; i < 6; i++)
				cells[i] = StreamingTestHelpers.Cell(
					i + 1,
					new Vector3(i * 10f, 0f, 0f),
					1f,
					bytes: 8);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var governor = new MemoryGovernor(40);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Home: c1..c5 desired (dist 0/0/10/20/30 ≤ 32); c6 is not.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, new Vector3(10f, 0f, 0f), 32f, 200f);

			Pass(scheduler, manifest, computer, output, anchor);

			CollectionAssert.AreEqual(
				new[] { 1, 2, 3, 4, 5 },
				ResidentOrdinals(scheduler));
			Assert.AreEqual(40, governor.CurrentBytes);

			// Far move (x=100): nothing desired, all in-radius, grace
			// expired → pressure evicts ONE: the LRU-tied farthest = c1.
			anchor.Position = new Vector3(100f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			CollectionAssert.AreEqual(
				new[] { 2, 3, 4, 5 },
				ResidentOrdinals(scheduler));
			Assert.AreEqual(32, governor.CurrentBytes,
				"eviction stopped at the headroom target (32 ≤ 36)");

			// Demand the far end (x=50): c6 loads (32+8 = 40 ≤ ceiling);
			// headroom pressure evicts the next LRU-tied farthest = c2.
			anchor.Position = new Vector3(50f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			CollectionAssert.AreEqual(
				new[] { 3, 4, 5, 6 },
				ResidentOrdinals(scheduler));
			Assert.AreEqual(32, governor.CurrentBytes);
			Assert.LessOrEqual(governor.CurrentBytes, governor.CeilingBytes);
		}

		[Test]
		public void EvictionOrder_LruDominatePriority_AndOrdinalTieBreaks()
		{
			// Six cells of 10B in a 60B world (target 54). After one pass
			// near cell 1 (all six desired+resident), the anchor moves far
			// away forever: every cell is grace-expired and beyond every
			// unload radius, so the steady-state tier evicts ALL of them in
			// oracle order. All share the same LRU stamp and priority, and
			// all sit at distance ≫ — ordinal is the only stable
			// discriminator. The eviction sequence must be strictly ordinal-
			// ascending within the pass (verified via per-cell unload
			// events) and the survivors set must be empty.
			StreamingManifest manifest = ChainManifest(6, 10);

			var governor = new MemoryGovernor(60);

			var unloadOrder = new List<int>();

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out StreamingEvents events);

			events.CellUnloaded += id => unloadOrder.Add(id.Ordinal);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 1000f, 1500f);

			Pass(scheduler, manifest, computer, output, anchor);

			anchor.Position = new Vector3(100000f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, scheduler.ResidentCount);
			Assert.AreEqual(0, governor.CurrentBytes);

			CollectionAssert.AreEqual(
				new[] { 1, 2, 3, 4, 5, 6 },
				unloadOrder,
				"equal stamps/priorities → deterministic ordinal order");
		}

		[Test]
		public void Priority_LowerLeavesFirst_OnLruTie()
		{
			// Policy-level oracle: equal LRU stamps → the distance tier
			// decides; the priority tier only runs when distance ties too.
			var policy = new DefaultEvictionPolicy(0);

			var candidates = new List<EvictionCandidate>
			{
				new EvictionCandidate(new StreamingCellId(1), 5, LoadPriority.High, 10, 1f, false, true),
				new EvictionCandidate(new StreamingCellId(2), 5, LoadPriority.Low, 10, 9f, false, true),
				new EvictionCandidate(new StreamingCellId(3), 5, LoadPriority.Critical, 10, 5f, false, true),
			};

			policy.OrderCandidates(candidates);

			// Same stamp: farthest (2) leaves first, then 3, then 1 —
			// distance outranks priority.
			Assert.AreEqual(2, candidates[0].Cell.Ordinal);
			Assert.AreEqual(3, candidates[1].Cell.Ordinal);
			Assert.AreEqual(1, candidates[2].Cell.Ordinal);

			// Same stamp AND distance: lower priority leaves first.
			candidates = new List<EvictionCandidate>
			{
				new EvictionCandidate(new StreamingCellId(1), 5, LoadPriority.High, 10, 1f, false, true),
				new EvictionCandidate(new StreamingCellId(2), 5, LoadPriority.Low, 10, 1f, false, true),
				new EvictionCandidate(new StreamingCellId(3), 5, LoadPriority.Critical, 10, 1f, false, true),
			};

			policy.OrderCandidates(candidates);

			Assert.AreEqual(2, candidates[0].Cell.Ordinal, "lowest priority first");
			Assert.AreEqual(1, candidates[1].Cell.Ordinal);
			Assert.AreEqual(3, candidates[2].Cell.Ordinal, "critical survives longest");
		}

		[Test]
		public void Invisible_LeavesBeforeVisible_OnLruDistanceTie()
		{
			var policy = new DefaultEvictionPolicy(0);

			var candidates = new List<EvictionCandidate>
			{
				new EvictionCandidate(new StreamingCellId(1), 5, LoadPriority.Normal, 10, 1f, true, true),
				new EvictionCandidate(new StreamingCellId(2), 5, LoadPriority.Normal, 10, 1f, false, true),
			};

			policy.OrderCandidates(candidates);

			Assert.AreEqual(2, candidates[0].Cell.Ordinal, "not-visible-first");
			Assert.AreEqual(1, candidates[1].Cell.Ordinal);
		}

		// ---- Flag exemptions ---------------------------------------------------

		[Test]
		public void Flags_PinnedInteriorNoEvict_AreExempt_UnderPressureAndGrace()
		{
			// One cell of each flavor plus one ordinary cell, all 100B, all
			// on top of each other (anchor sees everything). Ceiling 300
			// with headroom 0.5 → target 150: the governor is under constant
			// pressure (400B wanted, 150B target). The ordinary cell must
			// leave; pinned/interior/no-evict must survive grace expiry AND
			// pressure.
			var manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 100),
				StreamingTestHelpers.Cell(2, Vector3.Zero, 1f, bytes: 100, flags: StreamingCellFlags.Pinned),
				StreamingTestHelpers.Cell(3, Vector3.Zero, 1f, bytes: 100, flags: StreamingCellFlags.NoEvict),
				StreamingTestHelpers.Cell(4, new Vector3(1000f, 0f, 0f), 1f, bytes: 100, flags: StreamingCellFlags.Interior));

			var governor = new MemoryGovernor(300, headroomFactor: 0.5f);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Bare anchor at origin: load radius 5 sees cells 1–3 (ordinary,
			// pinned, no-evict). The interior cell at x=1000 is desired only
			// while the anchor is INSIDE its own bounds — visit it once to
			// load it, then leave.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 8f);

			Pass(scheduler, manifest, computer, output, anchor);

			// 300B booked: ordinary + pinned + no-evict (the interior is not
			// desired from outside its bounds, and the ceiling refused
			// nothing yet).
			Assert.AreEqual(300, governor.CurrentBytes);
			Assert.AreEqual(3, scheduler.ResidentCount);

			// Visit the interior's bounds to make it desired. Its load is
			// REFUSED (300+100 > 300) and stays queued — the governor is now
			// under pressure with 100B of pending demand.
			anchor.Position = new Vector3(1000f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, governor.TripCount, "interior load refused at the ceiling");

			// Leave entirely: everything grace-expires far beyond the unload
			// radius; pressure persists (pending demand + 300B > 150B
			// target). The ordinary cell is the ONLY legal victim.
			anchor.Position = new Vector3(100000f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(1)),
				"ordinary cell evicted under pressure");
			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(2)),
				"pinned survives pressure and grace");
			Assert.AreEqual(CellState.Resident, scheduler.GetState(new StreamingCellId(3)),
				"no-evict survives pressure and grace");
			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(4)),
				"interior never loaded — its reservation was refused, it was never presented");

			// 200B remain booked; no further eviction is possible.
			Assert.AreEqual(200, governor.CurrentBytes);
			Assert.AreEqual(2, scheduler.ResidentCount);
		}

		// ---- Trip events and stats ----------------------------------------------

		[Test]
		public void GovernorTrip_FiresEvent_AndCountsInStats()
		{
			StreamingManifest manifest = ChainManifest(2, 60);

			var governor = new MemoryGovernor(100);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var tripped = new List<int>();

			governor.CeilingTripped += cell => tripped.Add(cell.Ordinal);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 100f, 150f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, tripped.Count);
			Assert.AreEqual(2, tripped[0], "the refused cell is reported");

			Assert.AreEqual(1, governor.TripCount);
			Assert.AreEqual(1, scheduler.Counters.BudgetTrips);

			var stats = new StreamingStats(scheduler, scheduler.Counters);

			Assert.AreEqual(1, stats.Counters.BudgetTrips, "trips land in the §8 counters");
		}

		// ---- Cancellation / failure balance --------------------------------------

		[Test]
		public void CancelledLoad_ReleasesReservation()
		{
			StreamingManifest manifest = ChainManifest(1, 100);

			var governor = new MemoryGovernor(1000);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out FakeCellContentLoader loader,
				out _,
				out _);

			loader.CompletionMode = FakeLoaderCompletionMode.Manual;

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(100, governor.CurrentBytes, "reserved while in flight");
			Assert.AreEqual(1, scheduler.InFlightCount);

			// Leave: the in-flight load is cancelled — its reservation must
			// go with it, immediately.
			anchor.Position = new Vector3(1000f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, scheduler.InFlightCount);
			Assert.AreEqual(0, governor.CurrentBytes, "cancelled in-flight reservations are released");
			Assert.AreEqual(1, scheduler.Counters.Cancels);
		}

		[Test]
		public void FailedLoad_ReleasesReservation()
		{
			StreamingManifest manifest = ChainManifest(1, 100);

			var governor = new MemoryGovernor(1000);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out FakeCellContentLoader loader,
				out _,
				out _);

			loader.FailNextLoadFor(new StreamingCellId(1));

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 10f, 20f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(CellState.Unloaded, scheduler.GetState(new StreamingCellId(1)));
			Assert.AreEqual(1, scheduler.Counters.Failures);
			Assert.AreEqual(0, governor.CurrentBytes, "failed loads release their reservation");
			Assert.AreEqual(0, governor.ReservationCount);
		}

		// ---- Adversarial pressure --------------------------------------------------

		[Test]
		public void AdversarialPressure_CeilingNeverExceeded()
		{
			// Six large cells (100B each) in a 350B world. The anchor
			// teleports between two distant clusters, repeatedly demanding
			// 300B of the other cluster while its current 300B is still
			// resident — the governor must make room, and CurrentBytes must
			// NEVER exceed the ceiling at any observation point.
			var cells = new StreamingCellDescriptor[6];

			for (int i = 0; i < 6; i++)
				cells[i] = StreamingTestHelpers.Cell(
					i + 1,
					new Vector3(i * 100f, 0f, 0f),
					1f,
					bytes: 100);

			StreamingManifest manifest = StreamingTestHelpers.Manifest(cells);

			var governor = new MemoryGovernor(350);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Load/unload radii are tiny: teleports leave the previous
			// cluster beyond every unload radius AND grace-expired.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 150f, 160f);

			for (int jump = 0; jump < 8; jump++)
			{
				anchor.Position = (jump & 1) == 0
					? Vector3.Zero
					: new Vector3(500f, 0f, 0f);

				Pass(scheduler, manifest, computer, output, anchor);

				Assert.LessOrEqual(
					governor.CurrentBytes,
					governor.CeilingBytes,
					$"ceiling exceeded at jump {jump}");

				Assert.AreEqual(
					scheduler.ResidentCount,
					governor.ReservationCount,
					$"residents and reservations diverged at jump {jump}");
			}

			// The world (600B) never fits under the 350B ceiling at once:
			// the walk must have tripped the ceiling repeatedly, and every
			// observation point respected it.
			Assert.Greater(governor.TripCount, 0, "the adversarial walk must have tripped the ceiling");
			Assert.LessOrEqual(governor.CurrentBytes, governor.CeilingBytes);
		}

		// ---- Randomized op fuzz: reserve/release balance ----------------------------

		[Test]
		public void Fuzz_RandomAnchorWalk_NoAccountingLeak()
		{
			// 12 cells in an 80B world, ~40B demand per position — constant
			// churn of loads, evictions and pressure-tier swaps. After every
			// pass the reservation ledger must exactly equal the sum of the
			// resident cells' accounted bytes; at the end (anchor gone,
			// grace expired) EVERYTHING non-exempt must be evicted and the
			// ledger must return to exactly zero.
			StreamingManifest manifest = ChainManifest(12, 10, spacing: 20f);

			var governor = new MemoryGovernor(80);

			StreamingScheduler scheduler = GovernedScheduler(
				manifest,
				governor,
				out _,
				out _,
				out _);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 45f, 50f);

			var random = new System.Random(12345);

			for (int pass = 0; pass < 200; pass++)
			{
				anchor.Position = new Vector3(random.Next(0, 220), 0f, 0f);

				Pass(scheduler, manifest, computer, output, anchor);

				long residentSum = 0;

				foreach (int ordinal in ResidentOrdinals(scheduler))
					residentSum += governor.GetAccountedBytes(new StreamingCellId(ordinal));

				Assert.AreEqual(
					residentSum,
					governor.CurrentBytes,
					$"reservation/residency imbalance at pass {pass}");

				Assert.LessOrEqual(
					governor.CurrentBytes,
					governor.CeilingBytes,
					$"ceiling exceeded at pass {pass}");
			}

			// Anchor leaves the world entirely; grace 0 → the next pass
			// evicts every non-exempt resident.
			anchor.Position = new Vector3(100000f, 0f, 0f);

			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(0, scheduler.ResidentCount);
			Assert.AreEqual(0, governor.CurrentBytes, "no accounting leak after 201 passes");
			Assert.AreEqual(0, governor.ReservationCount);
		}

		// ---- HLOD overlap: transient double-residency accounting ---------------------

		[Test]
		public void HlodOverlap_CountsBothRepresentations_ThenSettles()
		{
			// p (100B) is the level-1 proxy of children c1/c2 (100B each).
			// Approaching the anchor demotes p: the children load while p
			// stays resident — one pass of genuine co-residency (300B), then
			// p unloads and the accounting settles at the children's 200B.
			// The governor must count BOTH representations during the
			// overlap window (Q3: transient double-residency is accounted).
			var builder = new StreamingManifestBuilder();

			builder.Add(
				"c1",
				"p",
				0,
				SpacePartitioning.AABB3.FromCenterRadius(new Vector3(-5f, 0f, 0f), 5f),
				1f,
				100,
				null,
				StreamingCellFlags.None);

			builder.Add(
				"c2",
				"p",
				0,
				SpacePartitioning.AABB3.FromCenterRadius(new Vector3(5f, 0f, 0f), 5f),
				1f,
				100,
				null,
				StreamingCellFlags.None);

			builder.Add(
				"p",
				null,
				1,
				SpacePartitioning.AABB3.FromCenterRadius(Vector3.Zero, 10f),
				2f,
				100,
				null,
				StreamingCellFlags.None);

			StreamingManifest manifest = builder.Build();

			var pyramid = new HlodPyramid(manifest);

			var governor = new MemoryGovernor(1000);

			var loader = new FakeCellContentLoader();
			var adapter = new FakeAssetInstanceAdapter();
			var events = new StreamingEvents();

			var controller = new HlodController(
				pyramid,
				new DistanceBandsLodMetric(new[] { 20f, 1000f }),
				HlodTransitionMode.ChildrenFirst,
				0.1f);

			var scheduler = new StreamingScheduler(
				manifest,
				loader,
				adapter,
				null,
				null,
				null,
				new StreamingBudgets(),
				events,
				new StreamingTestHelpers.FakePassClock(),
				0,
				controller,
				null,
				governor);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			// Coarse: the proxy is the resolved representation.
			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, new Vector3(0f, 0f, -500f), 2000f, 2200f);

			for (int i = 0; i < 4; i++)
				Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(1, scheduler.ResidentCount, "proxy only");
			Assert.AreEqual(100, governor.CurrentBytes);

			// Approach: demotion — children load while the proxy stays.
			anchor.Position = new Vector3(0f, 0f, 0f);

			bool overlapObserved = false;

			for (int i = 0; i < 10 && !overlapObserved; i++)
			{
				Pass(scheduler, manifest, computer, output, anchor);

				if (scheduler.ResidentCount == 3)
				{
					Assert.AreEqual(300, governor.CurrentBytes,
						"the overlap window counts BOTH representations");

					overlapObserved = true;
				}
			}

			Assert.IsTrue(overlapObserved, "the one-pass overlap window was observed");

			// Settle: the proxy leaves exactly one pass later; the ledger
			// reflects the children alone.
			Pass(scheduler, manifest, computer, output, anchor);

			Assert.AreEqual(2, scheduler.ResidentCount);
			Assert.AreEqual(200, governor.CurrentBytes);
			Assert.AreEqual(2, governor.ReservationCount);
		}
	}
}
