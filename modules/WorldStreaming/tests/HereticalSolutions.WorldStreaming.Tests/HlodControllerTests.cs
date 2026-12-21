using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// HLOD transition sequencing tests (Stage 5): promotion/demotion vs.
	/// oracle, children-first one-pass overlap window, proxy-first single-
	/// representation discipline, co-residency fuzz over random anchor walks,
	/// hysteresis stability, integrity integration.
	/// </summary>
	/// <remarks>
	/// Fixture calibration (4×2 world, 16 wide, cells 2×2): from
	/// (2,0,-25) every leaf is within 30 (level 0); from (2,0,-60) leaves
	/// sit at ~58 (level 1 → parents); from (8,0,-150) everything is
	/// beyond 100 (level 3 → root). Anchor radius 200 keeps the whole
	/// world desired at every stop so the selection sees the full pyramid.
	/// </remarks>
	[TestFixture]
	public class HlodControllerTests
	{
		// ---- Helpers ------------------------------------------------------

		private static bool Resident(StreamingScheduler scheduler, int ordinal)
		{
			return scheduler.GetState(new StreamingCellId(ordinal)) == CellState.Resident;
		}

		/// <summary>
		/// Asserts the co-residency invariant OUTSIDE transition windows:
		/// an ancestor-related resident pair is legal only while both
		/// endpoints take part in an in-flight swap — the one-pass overlap
		/// window (spec §4.4: the incoming representation is resident one
		/// full pass before the outgoing one unloads, so the two sides of
		/// a swap legitimately coexist mid-swap).
		/// </summary>
		private static void AssertNoCoResidencyOutsideOverlapWindow(
			StreamingIntegrityChecker checker,
			StreamingScheduler scheduler,
			string context)
		{
			var pairs = new List<StreamingCellId>();

			checker.FillCoResidencyViolations(pairs);

			for (int i = 0; i < pairs.Count; i += 2)
			{
				bool inOverlapWindow =
					scheduler.Hlod.IsTransitionProtected(pairs[i])
					&& scheduler.Hlod.IsTransitionProtected(pairs[i + 1]);

				Assert.IsTrue(
					inOverlapWindow,
					$"co-residency outside the overlap window at {context}: {pairs[i]} <-> {pairs[i + 1]}");
			}
		}

		/// <summary>
		/// Asserts the ledger invariants (spec §8) without the strict
		/// co-residency clause — the fuzz walks legitimately sit inside
		/// one-pass overlap windows; co-residency is asserted separately by
		/// AssertNoCoResidencyOutsideOverlapWindow.
		/// </summary>
		private static void AssertLedgerBalanced(
			StreamingIntegrityChecker checker,
			string context)
		{
			IntegrityReport report = checker.Check();

			Assert.AreEqual(
				report.PresentedInstances,
				report.ResidentCells,
				$"residents != presented at {context}");

			Assert.AreEqual(
				report.SumOfResidentEstimates,
				report.TotalReservedBytes,
				$"reserved != estimated at {context}");
		}

		private static bool Absent(StreamingScheduler scheduler, int ordinal)
		{
			return scheduler.GetState(new StreamingCellId(ordinal)) == CellState.Unloaded;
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

		/// <summary>
		/// Distance bands for the fixture world: leaves at ≤30, parents at
		/// ≤70, grands at ≤100, root beyond.
		/// </summary>
		private static DistanceBandsLodMetric FixtureBands()
		{
			return new DistanceBandsLodMetric(new[] { 30f, 70f, 100f });
		}

		private static PositionStreamingAnchor Anchor(Vector3 position)
		{
			return StreamingTestHelpers.BareAnchor(1, position, 200f, 220f);
		}

		private static void RunPasses(
			StreamingScheduler scheduler,
			StreamingManifest manifest,
			DesiredSetComputer computer,
			DesiredSetResult output,
			IStreamingAnchor anchor,
			int passes)
		{
			for (int i = 0; i < passes; i++)
				StreamingTestHelpers.Pass(
					scheduler,
					manifest,
					computer,
					output,
					anchor);
		}

		// ---- Promotion ----------------------------------------------------

		[Test]
		public void Promotion_CascadeToRoot_AsAnchorRetreats()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out StreamingEvents events,
				FixtureBands());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			int promoted = 0;

			events.CellPromoted += _ => promoted++;

			// Distance ~24 from the leaves → full detail.
			var anchor = Anchor(new Vector3(2f, 0f, -25f));

			RunPasses(scheduler, manifest, computer, output, anchor, 8);

			Assert.IsTrue(Resident(scheduler, 1));
			Assert.IsTrue(Resident(scheduler, 2));
			Assert.IsTrue(Absent(scheduler, 11));

			// Retreat to ~58 → parents become sufficient.
			anchor = Anchor(new Vector3(2f, 0f, -60f));

			RunPasses(scheduler, manifest, computer, output, anchor, 10);

			Assert.IsTrue(Resident(scheduler, 11), "p0 resident");
			Assert.IsTrue(Absent(scheduler, 1), "c0 unloaded");
			Assert.IsTrue(Absent(scheduler, 2), "c1 unloaded");
			Assert.GreaterOrEqual(promoted, 1);

			// Retreat to ~145 → the root covers the whole subtree.
			anchor = Anchor(new Vector3(8f, 0f, -150f));

			RunPasses(scheduler, manifest, computer, output, anchor, 12);

			Assert.IsTrue(Resident(scheduler, 31), "root resident");
			Assert.IsTrue(Absent(scheduler, 11));
			Assert.IsTrue(Absent(scheduler, 21));
			Assert.IsTrue(Absent(scheduler, 22));
		}

		[Test]
		public void Promotion_ProxyLoadedBeforeChildrenUnload()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out FakeCellContentLoader loader,
				out _,
				out _,
				FixtureBands());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = Anchor(new Vector3(2f, 0f, -25f));

			RunPasses(scheduler, manifest, computer, output, anchor, 8);

			Assert.IsTrue(Resident(scheduler, 1));
			Assert.IsTrue(Resident(scheduler, 2));

			// Retreat: until the proxy exists, the children MUST stay
			// resident — children-first promotions never open a hole.
			anchor = Anchor(new Vector3(2f, 0f, -60f));

			for (int i = 0; i < 10; i++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				if (Absent(scheduler, 11))
				{
					Assert.IsTrue(Resident(scheduler, 1), $"c0 resident until p0 loads (pass {i})");
					Assert.IsTrue(Resident(scheduler, 2), $"c1 resident until p0 loads (pass {i})");
				}
			}

			Assert.IsTrue(Resident(scheduler, 11));
			Assert.IsTrue(Absent(scheduler, 1));
			Assert.IsTrue(Absent(scheduler, 2));
		}

		// ---- Demotion -----------------------------------------------------

		[Test]
		public void Demotion_ChildrenFirst_OverlapWindow_ExactlyOnePass()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out _,
				FixtureBands());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			// Coarse start: p0 resident.
			var anchor = Anchor(new Vector3(2f, 0f, -60f));

			RunPasses(scheduler, manifest, computer, output, anchor, 10);

			Assert.IsTrue(Resident(scheduler, 11));

			// Approach: demotion starts — children load while p0 stays
			// resident; the proxy unloads EXACTLY one pass after the
			// children became resident (the overlap window).
			anchor = Anchor(new Vector3(2f, 0f, -25f));

			int overlapPasses = 0;

			bool settled = false;

			for (int i = 0; i < 15; i++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				bool children = Resident(scheduler, 1) && Resident(scheduler, 2);

				bool proxy = Resident(scheduler, 11);

				if (children && proxy)
					overlapPasses++;

				if (overlapPasses > 0 && children && !proxy)
				{
					settled = true;

					break;
				}
			}

			Assert.AreEqual(1, overlapPasses, "proxy overlapped exactly one pass");
			Assert.IsTrue(settled, "children resident after the proxy left");
		}

		[Test]
		public void Demotion_NeverLeavesHole_ChildrenFirst()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out _,
				FixtureBands());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = Anchor(new Vector3(2f, 0f, -60f));

			RunPasses(scheduler, manifest, computer, output, anchor, 10);

			anchor = Anchor(new Vector3(2f, 0f, -25f));

			for (int i = 0; i < 20; i++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				// At every observation point at least one representation of
				// the p0 subtree exists: the proxy, or children already
				// tracked (queued/loading/resident).
				bool proxyPresent = Resident(scheduler, 11);

				bool childrenPresent =
					!Absent(scheduler, 1) || !Absent(scheduler, 2);

				Assert.IsTrue(
					proxyPresent || childrenPresent,
					$"hole at pass {i}: proxy and children both absent");
			}
		}

		// ---- Proxy-first mode ----------------------------------------------

		[Test]
		public void ProxyFirst_NeverDoubleRepresentation()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out _,
				FixtureBands(),
				HlodTransitionMode.ProxyFirst);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var route = new[]
			{
				new Vector3(2f, 0f, -25f),
				new Vector3(2f, 0f, -60f),
				new Vector3(8f, 0f, -150f),
				new Vector3(2f, 0f, -25f),
				new Vector3(8f, 0f, -150f),
				new Vector3(2f, 0f, -60f),
			};

			foreach (Vector3 position in route)
			{
				var anchor = Anchor(position);

				for (int i = 0; i < 6; i++)
				{
					StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

					List<int> residents = ResidentOrdinals(scheduler);

					for (int a = 0; a < residents.Count; a++)
					{
						for (int b = 0; b < residents.Count; b++)
						{
							if (a == b)
								continue;

							Assert.IsFalse(
								pyramid.IsAncestorOf(
									new StreamingCellId(residents[a]),
									new StreamingCellId(residents[b])),
								$"co-residency {residents[a]} ↔ {residents[b]} at {position} pass {i}");
						}
					}
				}
			}

			// Settled state at the final (mid-distance) position.
			Assert.IsTrue(Resident(scheduler, 11));
			Assert.IsTrue(Absent(scheduler, 1));
		}

		[Test]
		public void ProxyFirst_Demotion_ProxyLeavesBeforeChildrenLoad()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out _,
				FixtureBands(),
				HlodTransitionMode.ProxyFirst);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = Anchor(new Vector3(2f, 0f, -60f));

			RunPasses(scheduler, manifest, computer, output, anchor, 10);

			Assert.IsTrue(Resident(scheduler, 11));

			anchor = Anchor(new Vector3(2f, 0f, -25f));

			bool observedProxyGoneBeforeChildren = false;

			for (int i = 0; i < 12; i++)
			{
				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				bool p0Gone = Absent(scheduler, 11);

				bool childrenNotYet = !Resident(scheduler, 1) || !Resident(scheduler, 2);

				if (p0Gone && childrenNotYet)
					observedProxyGoneBeforeChildren = true;

				// Never both resident, not even for one pass.
				Assert.IsFalse(
					Resident(scheduler, 11) && (Resident(scheduler, 1) || Resident(scheduler, 2)),
					$"proxy-first co-residency at pass {i}");
			}

			Assert.IsTrue(observedProxyGoneBeforeChildren, "proxy-first drain observed");

			Assert.IsTrue(Resident(scheduler, 1));
			Assert.IsTrue(Resident(scheduler, 2));
		}

		// ---- Fuzz: no co-residency outside the overlap window -------------

		[Test]
		public void Fuzz_RandomAnchorWalk_NoCoResidencyOutsideOverlap()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _,
				FixtureBands());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				null,
				pyramid);

			var random = new System.Random(1337);

			Vector3 position = new Vector3(8f, 0f, -60f);

			for (int step = 0; step < 200; step++)
			{
				position += new Vector3(
					(float)(random.NextDouble() * 80.0 - 40.0),
					0f,
					(float)(random.NextDouble() * 80.0 - 40.0));

				var anchor = Anchor(position);

				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				AssertNoCoResidencyOutsideOverlapWindow(
					checker,
					scheduler,
					$"step {step} (position {position})");

				AssertLedgerBalanced(checker, $"step {step}");
			}
		}

		[Test]
		public void Fuzz_ScreenErrorMetric_NoCoResidency()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			// Screen-error metric: τ=20 px, h=0.2, SEM baked 1..8 per level.
			// Leaves (SEM 1) cross bands at ~39/78/156 world units, so the
			// random walk exercises promotions and demotions.
			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _,
				new ScreenSpaceErrorLodMetric(20f, 0.2f));

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				null,
				pyramid);

			var random = new System.Random(4242);

			Vector3 position = Vector3.Zero;

			for (int step = 0; step < 150; step++)
			{
				position += new Vector3(
					(float)(random.NextDouble() * 80.0 - 40.0),
					0f,
					(float)(random.NextDouble() * 80.0 - 40.0));

				var anchor = Anchor(position);

				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				AssertNoCoResidencyOutsideOverlapWindow(
					checker,
					scheduler,
					$"step {step}");

				AssertLedgerBalanced(checker, $"step {step}");
			}
		}

		// ---- Hysteresis stability ------------------------------------------

		[Test]
		public void Hysteresis_BoundaryOrbit_ZeroOscillation()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out StreamingEvents events,
				FixtureBands(),
				HlodTransitionMode.ChildrenFirst,
				hysteresis: 0.1f);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			int promoted = 0;
			int demoted = 0;

			events.CellPromoted += _ => promoted++;
			events.CellDemoted += _ => demoted++;

			// Settle fine: leaves resident (distance ~24 → level 0).
			var anchor = Anchor(new Vector3(2f, 0f, -25f));

			RunPasses(scheduler, manifest, computer, output, anchor, 8);

			Assert.IsTrue(Resident(scheduler, 1));

			// Orbit INSIDE the hysteresis dead zone around the 30-band
			// (dead zone 30·(1±0.1) = [27, 33]): distances 29 ↔ 31.
			for (int i = 0; i < 40; i++)
			{
				float z = (i & 1) == 0 ? -30f : -32f;

				anchor = Anchor(new Vector3(2f, 0f, z));

				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				Assert.IsTrue(Resident(scheduler, 1), $"oscillation at orbit step {i}");
			}

			Assert.AreEqual(0, promoted);
			Assert.AreEqual(0, demoted);
		}

		// ---- Counters / events ----------------------------------------------

		[Test]
		public void Transition_CountersAndEvents_Raised()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
				manifest,
				pyramid,
				out _,
				out _,
				out StreamingEvents events,
				FixtureBands());

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			int promoted = 0;
			int demoted = 0;

			events.CellPromoted += _ => promoted++;
			events.CellDemoted += _ => demoted++;

			var anchor = Anchor(new Vector3(2f, 0f, -25f));

			RunPasses(scheduler, manifest, computer, output, anchor, 8);

			anchor = Anchor(new Vector3(2f, 0f, -60f));

			RunPasses(scheduler, manifest, computer, output, anchor, 10);

			Assert.AreEqual(promoted, scheduler.Counters.PromotesCompleted);
			Assert.AreEqual(scheduler.Counters.PromotesStarted, scheduler.Counters.PromotesCompleted);

			anchor = Anchor(new Vector3(2f, 0f, -25f));

			RunPasses(scheduler, manifest, computer, output, anchor, 10);

			Assert.AreEqual(demoted, scheduler.Counters.DemotesCompleted);
			Assert.AreEqual(scheduler.Counters.DemotesStarted, scheduler.Counters.DemotesCompleted);

			Assert.Greater(promoted, 0);
			Assert.Greater(demoted, 0);
		}

		// ---- Integrity integration ------------------------------------------

		[Test]
		public void IntegrityChecker_ReportsCoResidencyPairs()
		{
			StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

			var pyramid = new HlodPyramid(manifest);

			// No controller attached: HLOD gating off. A large-radius anchor
			// desires every cell, so leaves AND their ancestors all load —
			// the checker must report the ancestor-related resident pairs.
			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var anchor = Anchor(Vector3.Zero);

			RunPasses(scheduler, manifest, computer, output, anchor, 4);

			Assert.IsTrue(Resident(scheduler, 1), "leaf resident without controller");
			Assert.IsTrue(Resident(scheduler, 11), "parent resident without controller");

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				null,
				pyramid);

			Assert.IsTrue(checker.HasCoResidencyViolation());

			var pairs = new List<StreamingCellId>();

			checker.FillCoResidencyViolations(pairs);

			Assert.GreaterOrEqual(pairs.Count, 2);

			Assert.Throws<System.InvalidOperationException>(() => checker.AssertBalanced());
		}

		// ---- Determinism ------------------------------------------------------

		[Test]
		public void Determinism_IdenticalHistories_IdenticalResidency()
		{
			List<int>[] sequences = new List<int>[2];

			for (int run = 0; run < 2; run++)
			{
				StreamingManifest manifest = StreamingTestHelpers.HierarchicalWorld();

				var pyramid = new HlodPyramid(manifest);

				StreamingScheduler scheduler = StreamingTestHelpers.HlodScheduler(
					manifest,
					pyramid,
					out _,
					out _,
					out _,
					FixtureBands());

				var computer = new DesiredSetComputer();

				var output = new DesiredSetResult();

				var route = new[]
				{
					new Vector3(2f, 0f, -25f),
					new Vector3(2f, 0f, -60f),
					new Vector3(8f, 0f, -150f),
					new Vector3(5f, 0f, -30f),
					new Vector3(2f, 0f, -25f),
				};

				foreach (Vector3 position in route)
				{
					var anchor = Anchor(position);

					RunPasses(scheduler, manifest, computer, output, anchor, 6);

					sequences[run] ??= new List<int>();

					sequences[run].AddRange(ResidentOrdinals(scheduler));
				}
			}

			Assert.AreEqual(sequences[0].Count, sequences[1].Count);

			for (int i = 0; i < sequences[0].Count; i++)
				Assert.AreEqual(sequences[0][i], sequences[1][i]);
		}
	}
}
