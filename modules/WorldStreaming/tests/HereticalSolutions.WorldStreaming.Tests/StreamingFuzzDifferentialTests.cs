using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Differential fuzz (Stage 7, spec §8 gate): seeded random anchor walks
	/// over a randomized flat world, cross-checked against a brute-force
	/// residency oracle — an independent linear scan of manifest bounds vs.
	/// anchor radii — while the strict integrity checker must stay silent
	/// every pass, and the same seed must reproduce the identical residency
	/// sequence (rolling hash).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The oracle's tolerance rules (hysteresis + grace, spec §4.3):
	/// a cell's residency state at a pass boundary is judged by
	/// point-to-AABB distance d from the anchor to the cell bounds, against
	/// load radius R and unload radius U (R &lt; U):
	/// <list type="bullet">
	/// <item><b>Must-resident:</b> d ≤ R. The cell entered the desired set
	/// and (synchronous fake loader, unlimited budgets) became resident in
	/// the same pass.</item>
	/// <item><b>Must-absent:</b> d &gt; U AND the cell has been outside the
	/// unload radius for at least grace+1 passes. Beyond every anchor's
	/// unload radius the governor-less eviction tier unloads grace-expired
	/// residents.</item>
	/// <item><b>Don't care:</b> R &lt; d ≤ U (the hysteresis band — a cell
	/// keeps its previous residency), or the grace window has not yet
	/// expired (the cell may legally still be resident).</item>
	/// </list>
	/// The grace history is tracked by the oracle itself (independent of
	/// the scheduler's registry): the pass index at which each cell last
	/// had d ≤ U, mirrored from the same distance computation the anchor
	/// walk applies.
	/// </para>
	/// <para>
	/// Determinism: the residency bitset is folded into a 64-bit rolling
	/// hash (multiply-xorshift) after every pass; the same seed must
	/// reproduce the identical hash sequence bit-for-bit.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class StreamingFuzzDifferentialTests
	{
		private const float LoadRadius = 6f;

		private const float UnloadRadius = 10f;

		private const long EvictionGracePasses = 2;

		private const float WorldExtent = 60f;

		private static StreamingManifest RandomFlatWorld(Random rng, int cellCount)
		{
			var cells = new StreamingCellDescriptor[cellCount];

			for (int i = 0; i < cellCount; i++)
			{
				var center = new Vector3(
					(float)(rng.NextDouble() * 2.0 - 1.0) * WorldExtent,
					0f,
					(float)(rng.NextDouble() * 2.0 - 1.0) * WorldExtent);

				float half = 1f + (float)rng.NextDouble() * 2f;

				cells[i] = StreamingTestHelpers.Cell(
					i + 1,
					center,
					half,
					bytes: 64 + rng.Next(64));
			}

			return StreamingTestHelpers.Manifest(cells);
		}

		private static float DistancePointToAabb(Vector3 point, in AABB3 bounds)
		{
			Vector3 closest = Vector3.Clamp(point, bounds.Min, bounds.Max);

			return Vector3.Distance(point, closest);
		}

		private static float Clamp(float value, float min, float max)
		{
			if (value < min)
				return min;

			if (value > max)
				return max;

			return value;
		}

		/// <summary>
		/// Runs one fuzz walk: <paramref name="passes"/> random anchor steps,
		/// integrity-asserting and oracle-comparing after every pass.
		/// Returns the rolling residency hash.
		/// </summary>
		private static ulong RunFuzzWalk(
			int seed,
			int passes,
			bool compareAgainstOracle)
		{
			// Fixture construction consumes rng FIRST, so the walk's rng
			// stream is the same for identical seeds regardless of how the
			// harness interleaves runs.
			var fixtureRng = new Random(seed * 7919 + 17);

			StreamingManifest manifest = RandomFlatWorld(fixtureRng, 96);

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out FakeAssetInstanceAdapter adapter,
				out _,
				evictionGracePasses: EvictionGracePasses);

			var checker = new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var walkRng = new Random(seed);

			// Oracle state: last pass index each cell was within unload
			// radius (independent mirror of the grace history).
			var lastWithinUnloadPass = new long[128];

			for (int i = 0; i < lastWithinUnloadPass.Length; i++)
				lastWithinUnloadPass[i] = long.MinValue;

			// Collect manifest cells into ordinal order once (ordinals are
			// 1..cellCount).
			var cellsByOrdinal = new StreamingCellDescriptor[128];

			foreach (StreamingCellDescriptor descriptor in manifest.All)
				cellsByOrdinal[descriptor.Id.Ordinal] = descriptor;

			var anchor = StreamingTestHelpers.BareAnchor(
				1, Vector3.Zero, LoadRadius, UnloadRadius);

			var residents = new List<StreamingCellId>();

			ulong hash = 0x9E3779B97F4A7C15UL;

			for (int step = 0; step < passes; step++)
			{
				// Random walk: one axis per step, clamped to the world.
				Vector3 position = anchor.Position;

				float delta = (float)(walkRng.NextDouble() * 8.0 - 4.0);

				if (walkRng.Next(2) == 0)
					position.X = Clamp(position.X + delta, -WorldExtent, WorldExtent);
				else
					position.Z = Clamp(position.Z + delta, -WorldExtent, WorldExtent);

				anchor.Position = position;

				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				long currentPass = scheduler.CurrentPass;

				// Gate: the strict integrity checker stays silent.
				checker.AssertBalanced();

				// Residency snapshot (ordinal-ordered, deterministic).
				residents.Clear();

				scheduler.GetResidents(residents);

				var residentFlags = new bool[128];

				for (int i = 0; i < residents.Count; i++)
					residentFlags[residents[i].Ordinal] = true;

				// Rolling hash over the residency bitset.
				for (int ordinal = 1; ordinal <= 96; ordinal++)
				{
					if (!residentFlags[ordinal])
						continue;

					ulong mixed = (ulong)ordinal * 0x9E3779B1UL;

					mixed ^= mixed >> 29;

					hash = (hash ^ mixed) * 0x100000001B3UL;
				}

				if (!compareAgainstOracle)
					continue;

				// Oracle comparison: must-resident / must-absent per the
				// documented tolerance rules.
				for (int ordinal = 1; ordinal <= 96; ordinal++)
				{
					StreamingCellDescriptor descriptor = cellsByOrdinal[ordinal];

					AABB3 bounds = descriptor.Bounds;

					float distance = DistancePointToAabb(position, in bounds);

					if (distance <= UnloadRadius)
						lastWithinUnloadPass[ordinal] = currentPass;

					if (distance <= LoadRadius)
					{
						Assert.IsTrue(
							residentFlags[ordinal],
							$"seed {seed} step {step}: oracle expects resident {ordinal} (d={distance:0.##} <= R)");
					}
					else if (distance > UnloadRadius
						&& currentPass - lastWithinUnloadPass[ordinal] > EvictionGracePasses)
					{
						Assert.IsFalse(
							residentFlags[ordinal],
							$"seed {seed} step {step}: oracle expects absent {ordinal} (d={distance:0.##} > U, grace expired)");
					}

					// Hysteresis band / grace window: don't care.
				}
			}

			return hash;
		}

		// ---- Oracle + integrity silence -----------------------------------------

		/// <summary>
		/// Several seeds × several hundred passes. (Looped in one test:
		/// the harness runner executes only the first TestCase argument
		/// set — separate attributes would silently drop seeds.)
		/// </summary>
		[Test]
		public void Fuzz_Residency_MatchesBruteForceOracle_IntegritySilent()
		{
			int[] seeds = { 11, 23, 42, 1337, 2026 };

			for (int i = 0; i < seeds.Length; i++)
				RunFuzzWalk(seeds[i], 300, true);
		}

		// ---- Determinism ---------------------------------------------------------

		[Test]
		public void Fuzz_SameSeed_ProducesIdenticalResidencySequence()
		{
			const int seed = 42;

			const int passes = 300;

			// Independent full runs (fixture + scheduler + walk).
			ulong first = RunFuzzWalk(seed, passes, false);

			ulong second = RunFuzzWalk(seed, passes, false);

			Assert.AreEqual(first, second, "same seed → identical residency rolling hash");

			// Sanity: a different seed produces a different residency story
			// (astronomically unlikely to collide; guards against a hash
			// that folds to a constant).
			ulong different = RunFuzzWalk(seed + 1, passes, false);

			Assert.AreNotEqual(first, different, "different seeds → different residency stories");
		}

		// ---- HLOD world: co-residency clause under fuzz --------------------------

		[Test]
		public void Fuzz_HlodWalk_OverlapAwareChecker_StaysSilent()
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

			// Overlap-aware wiring: the legal one-pass window is tolerated,
			// any other co-residency trips.
			var checker = StreamingIntegrityChecker.FromHlodController(
				scheduler,
				manifest,
				adapter,
				scheduler.Hlod);

			var computer = new DesiredSetComputer();

			var output = new DesiredSetResult();

			var rng = new Random(777);

			Vector3 position = new Vector3(8f, 0f, -120f);

			bool sawOverlap = false;

			for (int step = 0; step < 250; step++)
			{
				position += new Vector3(
					(float)(rng.NextDouble() * 40.0 - 20.0),
					0f,
					(float)(rng.NextDouble() * 40.0 - 20.0));

				var anchor = StreamingTestHelpers.BareAnchor(
					1, position, 200f, 220f);

				StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

				// The full strict suite — ledgers AND co-residency — stays
				// silent across random transitions (including overlap
				// windows, which the tolerance hook covers).
				checker.AssertBalanced();

				// Track that the walk genuinely exercised overlap windows.
				if (!sawOverlap)
				{
					var residents = new List<StreamingCellId>();

					scheduler.GetResidents(residents);

					for (int i = 0; i < residents.Count && !sawOverlap; i++)
					{
						StreamingCellId parent = pyramid.GetParent(residents[i]);

						while (!parent.IsNull)
						{
							for (int j = 0; j < residents.Count; j++)
							{
								if (residents[j].Ordinal == parent.Ordinal)
								{
									sawOverlap = true;
									break;
								}
							}

							parent = pyramid.GetParent(parent);
						}
					}
				}
			}

			Assert.IsTrue(sawOverlap, "the fuzz walk exercised at least one overlap window");
		}
	}
}
