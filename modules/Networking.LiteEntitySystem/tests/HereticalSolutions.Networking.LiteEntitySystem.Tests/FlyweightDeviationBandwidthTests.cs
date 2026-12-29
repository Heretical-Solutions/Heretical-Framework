using System;

using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The sparse deviation measurement over real LES server and client sessions
	/// on loopback transport with the prediction lifecycle exercised: the
	/// sparse predicted-deviation replication is measured against the
	/// full-replication baseline over an identical workload — anchor baseline,
	/// steady deviation rounds, a predicted-deviation round with rollback and
	/// convergence, and a full-catalog resync — counting the predicted client's
	/// received bytes per phase. Results are reported with honest losses: the
	/// prediction write itself is client-local and costs no wire, the rollback
	/// and convergence traffic is shared by both arms, the framing overhead
	/// dilutes the payload ratio, and the catalog-reference cost is constant.
	/// No performance claim is made without the measured control.
	/// </summary>
	public class FlyweightDeviationBandwidthTests
	{
		private const int SteadyRounds = 8;
		private const int Runs = 3;

		// The steady rounds leave the server deviating stats at the last
		// round's value; the prediction round's correction converges the
		// predicted client to that authoritative value.
		private const float LastRoundSpeed = 6f + (SteadyRounds - 1) * 0.5f;

		private struct ArmResult
		{
			public long BaselineBytes;
			public long SteadyBytes;
			public double SteadyPerRound;
			public long PredictionBytes;
			public long ResyncBytes;
			public long TotalBytes;
		}

		[Test]
		public void BW1_SparsePredictedDeviation_ReplicationCostsLessThanFullRecordBaseline()
		{
			var sparse = RunArm(repeated: false, sparse: true);
			var full = RunArm(repeated: false, sparse: false);

			var sparseMedians = Medianize(sparse);
			var fullMedians = Medianize(full);

			TestContext.WriteLine(
				$"Sparse deviation replication (median of {Runs}): " +
				$"baseline={sparseMedians.BaselineBytes}B steady={sparseMedians.SteadyBytes}B " +
				$"({sparseMedians.SteadyPerRound:F1}B/round) prediction={sparseMedians.PredictionBytes}B " +
				$"resync={sparseMedians.ResyncBytes}B total={sparseMedians.TotalBytes}B");
			TestContext.WriteLine(
				$"Full-record replication baseline (median of {Runs}): " +
				$"baseline={fullMedians.BaselineBytes}B steady={fullMedians.SteadyBytes}B " +
				$"({fullMedians.SteadyPerRound:F1}B/round) prediction={fullMedians.PredictionBytes}B " +
				$"resync={fullMedians.ResyncBytes}B total={fullMedians.TotalBytes}B");
			TestContext.WriteLine(
				$"Steady-round ratio full/sparse: {fullMedians.SteadyPerRound / Math.Max(1, sparseMedians.SteadyPerRound):F2}x — " +
				$"honest losses: framing overhead dilutes the payload ratio, the rollback/convergence traffic is shared by both arms, " +
				$"and the catalog-reference cost is constant in both.");

			Assert.Less(sparseMedians.SteadyBytes, fullMedians.SteadyBytes);
		}

		[Test]
		public void BW2_PredictionLifecycle_RollbackAndConvergence_MeasuredWithHonestOverhead()
		{
			var results = RunArm(repeated: true, sparse: true);
			var medians = Medianize(results);

			TestContext.WriteLine(
				$"Sparse predicted-deviation prediction lifecycle (median of {Runs}): " +
				$"prediction-phase={medians.PredictionBytes}B covering the client-local prediction write, " +
				$"the server correction, the rollback window, and convergence — the prediction write itself costs no wire " +
				 $"(predicted state is client-local); rollback count observed on every run.");

			foreach (var result in results)
			{
				Assert.Greater(result.PredictionBytes, 0L);
				Assert.Greater(result.TotalBytes, 0L);
			}
		}

		private static ArmResult Medianize(List<ArmResult> results)
		{
			var sorted = results.OrderBy(r => r.SteadyBytes).ToList();
			var median = sorted[sorted.Count / 2];

			median.BaselineBytes = Median(results.Select(r => r.BaselineBytes).OrderBy(v => v).ToList());
			median.SteadyBytes = Median(results.Select(r => r.SteadyBytes).OrderBy(v => v).ToList());
			median.SteadyPerRound = (double)median.SteadyBytes / SteadyRounds;
			median.PredictionBytes = Median(results.Select(r => r.PredictionBytes).OrderBy(v => v).ToList());
			median.ResyncBytes = Median(results.Select(r => r.ResyncBytes).OrderBy(v => v).ToList());
			median.TotalBytes = Median(results.Select(r => r.TotalBytes).OrderBy(v => v).ToList());
			return median;
		}

		private static long Median(List<long> sorted)
		{
			if (sorted.Count == 0)
				return 0;

			return sorted[sorted.Count / 2];
		}

		/// <summary>
		/// Runs one arm over the identical workload: anchor baseline, steady
		/// deviation rounds with per-round convergence, a predicted-deviation
		/// round with rollback and convergence, and a full-catalog resync —
		/// counting the predicted client's received bytes per phase.
		/// </summary>
		private static List<ArmResult> RunArm(bool repeated, bool sparse)
		{
			var results = new List<ArmResult>(Runs);

			for (int run = 0; run < Runs; run++)
			{
				results.Add(RunOnce(repeated, sparse));
			}

			return results;
		}

		private static ArmResult RunOnce(bool repeated, bool sparse)
		{
			using var fixture = new FlyweightDynamicNetworkFixture();

			fixture.Server.TransportStatisticsEnabled = true;
			fixture.ClientA.Session.TransportStatisticsEnabled = true;

			var result = new ArmResult();

			// Phase 1 — baseline: anchors verify, the pawn (predicted) spawns.
			long before = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived;

			fixture.SpawnStaticAnchor();
			fixture.SpawnDynamicAnchor();
			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.AnchorVerified,
				5.0));

			UniverseEntityRef canonical;
			if (sparse)
			{
				canonical = fixture.SpawnPawn(fixture.ClientA, playerId: 1, predictsLocally: true);
			}
			else
			{
				canonical = fixture.SpawnFullRecordPawn(fixture.ClientA, playerId: 1, predictsLocally: true);
			}

			Assert.IsTrue(fixture.PumpUntil(
				() => (sparse
					? fixture.ClientA.ProjectedPawns.Count
					: fixture.ClientA.ProjectedFullRecordPawns.Count) > 0,
				5.0));

			result.BaselineBytes = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived - before;

			// Phase 2 — steady deviation rounds with per-round convergence.
			before = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived;

			for (int round = 0; round < SteadyRounds; round++)
			{
				var value = new FlyweightStatsComponent { Speed = 6f + round * 0.5f, Footwear = 1, Armor = 2 };
				fixture.SetStatsDeviation(canonical, value);

				if (sparse)
					Assert.IsTrue(fixture.PublishPawnDeviations(canonical));
				else
					Assert.IsTrue(fixture.PublishFullRecordPawnState(canonical));

				double expectedSpeed = value.Speed;
				Assert.IsTrue(fixture.PumpUntil(
					() => ProjectionStatsSpeed(fixture, sparse) == expectedSpeed,
					5.0));
			}

			result.SteadyBytes = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived - before;

			// Phase 3 — prediction lifecycle: the client predicts a deviation
			// (client-local, zero wire), the server corrects with an
			// authoritative vitality deviation, the rollback window fires, and
			// the projection converges to the server-authoritative state.
			before = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived;

			var pawn = fixture.GetClientPawn(fixture.ClientA);
			var fullPawn = fixture.GetClientFullRecordPawn(fixture.ClientA);
			Assert.IsNotNull(sparse ? pawn : fullPawn);

			if (sparse)
			{
				pawn.StatsOverridden.Value = true;
				pawn.StatsValue.Value = new FlyweightStatsComponent { Speed = 11f, Footwear = 7, Armor = 8 };
			}
			else
			{
				var predicted = fullPawn.FullRecord.Value;
				predicted.StatsSpeed = 11f;
				fullPawn.FullRecord.Value = predicted;
			}

			fixture.PumpSeconds(0.2);

			fixture.SetVitalityDeviation(canonical, new FlyweightVitalityComponent { Health = 42, MaxHealth = 100, Shield = 5 });

			if (sparse)
				Assert.IsTrue(fixture.PublishPawnDeviations(canonical));
			else
				Assert.IsTrue(fixture.PublishFullRecordPawnState(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => sparse
					? RollbackConvergedSparse(fixture)
					: RollbackConvergedFull(fixture),
				5.0));

			result.PredictionBytes = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived - before;

			// Phase 4 — full-catalog resync through the dynamic anchor.
			before = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived;

			Assert.IsTrue(fixture.WriteDynamicResync(out _));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.DynamicReceiver.ResyncAppliedCount > 0,
				5.0));

			result.ResyncBytes = fixture.ClientA.Session.ReadTransportStatistics().BytesReceived - before;
			result.TotalBytes = result.BaselineBytes + result.SteadyBytes + result.PredictionBytes + result.ResyncBytes;

			return result;
		}

		private static double? ProjectionStatsSpeed(FlyweightDynamicNetworkFixture fixture, bool sparse)
		{
			if (sparse)
			{
				foreach (var projection in fixture.ClientA.ProjectedPawns.Values)
				{
					if (fixture.ClientA.Bindings.TryResolveEffective(projection.DomainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result))
						return result.Value.Speed;
				}

				return null;
			}

			foreach (var projection in fixture.ClientA.ProjectedFullRecordPawns.Values)
			{
				if (fixture.ClientA.Bindings.TryResolveEffective(projection.DomainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result))
					return result.Value.Speed;
			}

			return null;
		}

		private static bool RollbackConvergedSparse(FlyweightDynamicNetworkFixture fixture)
		{
			var pawn = fixture.GetClientPawn(fixture.ClientA);
			if (pawn == null || pawn.RollbackCount == 0)
				return false;

			foreach (var projection in fixture.ClientA.ProjectedPawns.Values)
			{
				// The predicted value (11) was discarded: the projection
				// converged to the server-authoritative stats deviation and the
				// authoritative vitality deviation.
				if (fixture.ClientA.Bindings.TryResolveEffective(projection.DomainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> stats) &&
					stats.Source == EFlyweightEffectiveSource.Deviation &&
					stats.Value.Speed == LastRoundSpeed &&
					fixture.ClientA.Bindings.TryResolveEffective(projection.DomainRef, out FlyweightEffectiveResult<FlyweightVitalityComponent> vitality) &&
					vitality.Source == EFlyweightEffectiveSource.Deviation &&
					vitality.Value.Health == 42)
					return true;
			}

			return false;
		}

		private static bool RollbackConvergedFull(FlyweightDynamicNetworkFixture fixture)
		{
			var pawn = fixture.GetClientFullRecordPawn(fixture.ClientA);
			if (pawn == null || pawn.RollbackCount == 0)
				return false;

			foreach (var projection in fixture.ClientA.ProjectedFullRecordPawns.Values)
			{
				if (fixture.ClientA.Bindings.TryResolveEffective(projection.DomainRef, out FlyweightEffectiveResult<FlyweightVitalityComponent> vitality) &&
					vitality.Source == EFlyweightEffectiveSource.Deviation &&
					vitality.Value.Health == 42 &&
					fixture.ClientA.Bindings.TryResolveEffective(projection.DomainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> stats) &&
					stats.Source == EFlyweightEffectiveSource.Deviation &&
					stats.Value.Speed == LastRoundSpeed)
					return true;
			}

			return false;
		}
	}
}