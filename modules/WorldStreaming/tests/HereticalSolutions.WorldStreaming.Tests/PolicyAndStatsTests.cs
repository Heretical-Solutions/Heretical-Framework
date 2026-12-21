using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Policy and stats plumbing tests.
	/// </summary>
	[TestFixture]
	public class PolicyAndStatsTests
	{
		[Test]
		public void SchedulingPolicy_NearerScoresHigher()
		{
			var policy = new DefaultSchedulingPolicy();

			var near = new StreamingOpInfo(
				StreamingOpKind.Load,
				new StreamingCellId(1),
				1f,
				false,
				1024,
				1);

			var far = new StreamingOpInfo(
				StreamingOpKind.Load,
				new StreamingCellId(2),
				100f,
				false,
				1024,
				1);

			Assert.Greater(policy.Score(in near), policy.Score(in far));
		}

		[Test]
		public void SchedulingPolicy_VisibilityDominates()
		{
			var policy = new DefaultSchedulingPolicy();

			var visible = new StreamingOpInfo(
				StreamingOpKind.Load,
				new StreamingCellId(1),
				50f,
				true,
				1024,
				1);

			var invisible = new StreamingOpInfo(
				StreamingOpKind.Load,
				new StreamingCellId(2),
				1f,
				false,
				1024,
				1);

			Assert.Greater(policy.Score(in visible), policy.Score(in invisible));
		}

		[Test]
		public void EvictionPolicy_LruFirst()
		{
			var policy = new DefaultEvictionPolicy(2);

			var candidates = new List<EvictionCandidate>
			{
				new EvictionCandidate(new StreamingCellId(1), 10, LoadPriority.Normal, 1024),
				new EvictionCandidate(new StreamingCellId(2), 3, LoadPriority.Normal, 1024),
				new EvictionCandidate(new StreamingCellId(3), 7, LoadPriority.Normal, 1024),
			};

			policy.OrderCandidates(candidates);

			Assert.AreEqual(2, candidates[0].Cell.Ordinal); // oldest
			Assert.AreEqual(3, candidates[1].Cell.Ordinal);
			Assert.AreEqual(1, candidates[2].Cell.Ordinal); // newest
		}

		[Test]
		public void Stats_ReflectResidencyAndCounters()
		{
			StreamingManifest manifest = StreamingTestHelpers.Manifest(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 1f, bytes: 10));

			StreamingScheduler scheduler = StreamingTestHelpers.Scheduler(
				manifest,
				out _,
				out _,
				out _);

			var stats = new StreamingStats(scheduler, scheduler.Counters);

			var computer = new DesiredSetComputer();
			var output = new DesiredSetResult();

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			IStreamingStats snapshot = stats;

			// Synchronous fake loader: nothing stays queued or in flight;
			// exactly one cell is resident.
			Assert.AreEqual(0, snapshot.Gauges.InFlightOps);
			Assert.AreEqual(0, snapshot.Gauges.QueueDepth);
			Assert.AreEqual(1, snapshot.Gauges.ResidentCellsPerLevel[0]);
		}

		[Test]
		public void IntegrityChecker_BalancedAfterPass()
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

			PositionStreamingAnchor anchor =
				StreamingTestHelpers.BareAnchor(1, Vector3.Zero, 5f, 10f);

			StreamingTestHelpers.Pass(scheduler, manifest, computer, output, anchor);

			IntegrityReport report = checker.Check();

			Assert.IsTrue(report.IsBalanced);
			Assert.AreEqual(1, report.ResidentCells);
			Assert.AreEqual(1, report.PresentedInstances);
		}
	}
}
