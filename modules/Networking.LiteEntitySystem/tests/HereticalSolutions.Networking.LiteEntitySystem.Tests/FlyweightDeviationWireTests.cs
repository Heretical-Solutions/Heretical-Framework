using System;

using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The sparse deviation network proof over real LES server and client
	/// sessions on loopback transport: only the deviation replicates — an
	/// inherited component sends its state and never the shared intrinsic
	/// payload — a full state at construction and incremental changes converge
	/// the projection to identical content, a revert is an explicit replicated
	/// state that converges back to the shared intrinsic value, an override
	/// equal to the intrinsic value is still an override (the replicated state
	/// is authoritative, never derived from value comparison), clearing every
	/// deviation converges to the intrinsic state, and the binding's suppression
	/// mask replicates exactly.
	/// </summary>
	public class FlyweightDeviationWireTests
	{
		private static void SpawnVerifiedAnchor(FlyweightDynamicNetworkFixture fixture)
		{
			fixture.SpawnStaticAnchor();

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.AnchorVerified,
				5.0));
			Assert.IsNull(fixture.ClientA.AnchorVerificationFailure);
		}

		private static EntityRef ProjectedDomainRef(FlyweightDynamicNetworkFixture fixture)
		{
			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.ProjectedReplicas.Count > 0,
				5.0));

			return fixture.ClientA.ProjectedReplicas.Values.First().DomainRef;
		}

		[Test]
		public void DVW1_SparseDeviation_ReplicatesOnlyTheDeviationDelta()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchor(fixture);

			var canonical = fixture.SpawnDeviationReplica(fixture.UnitRecord);
			var domainRef = ProjectedDomainRef(fixture);

			// Before any deviation: the projection resolves the shared intrinsic
			// state — no deviation rides the wire.
			Assert.IsTrue(fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> before));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, before.Source);
			Assert.AreEqual(5.5f, before.Value.Speed);

			var deviated = new FlyweightStatsComponent { Speed = 7.25f, Footwear = 3, Armor = 4 };
			fixture.SetStatsDeviation(canonical, deviated);
			Assert.IsTrue(fixture.PublishReplicaDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> after) &&
					after.Source == EFlyweightEffectiveSource.Deviation,
				5.0));

			Assert.IsTrue(fixture.ClientA.Bindings.TryResolveEffective<FlyweightStatsComponent>(domainRef, out var statsResult));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, statsResult.Source);
			Assert.AreEqual(deviated.Speed, statsResult.Value.Speed);
			Assert.AreEqual(deviated.Footwear, statsResult.Value.Footwear);
			Assert.AreEqual(deviated.Armor, statsResult.Value.Armor);

			// Sparse shape: only the deviated component's state and value ride
			// the wire — the other components' wire fields stay at their
			// inherited state and the full intrinsic record never rides the
			// entity.
			var replica = fixture.GetClientReplica(fixture.ClientA);
			Assert.IsNotNull(replica);
			Assert.IsTrue(replica.StatsOverridden.Value);
			Assert.IsFalse(replica.VitalityOverridden.Value);
			Assert.IsFalse(replica.MovementOverridden.Value);
			Assert.IsFalse(replica.AppearanceOverridden.Value);

			// The non-deviated components still resolve the shared intrinsic
			// state — inherited, never replicated as payload.
			Assert.IsTrue(fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightVitalityComponent> vitality));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, vitality.Source);
			Assert.AreEqual(100, vitality.Value.Health);

			Assert.IsTrue(fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightMovementComponent> movement));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, movement.Source);
			Assert.AreEqual(3.5f, movement.Value.MoveSpeed);
		}

		[Test]
		public void DVW2_FullStateAtConstructionAndIncrementalChange_ConvergeToIdenticalProjection()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchor(fixture);

			var deviated = new FlyweightStatsComponent { Speed = 6.75f, Footwear = 2, Armor = 3 };

			// Full state at construction: the deviation rides the construction.
			var fullCanonical = fixture.SpawnDeviationReplicaWithStatsDeviation(fixture.UnitRecord, deviated);

			// Incremental: the replica spawns clean, then the deviation arrives
			// as a change.
			var incrementalCanonical = fixture.SpawnDeviationReplica(fixture.UnitRecord);
			fixture.SetStatsDeviation(incrementalCanonical, deviated);
			Assert.IsTrue(fixture.PublishReplicaDeviations(incrementalCanonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.ProjectedReplicas.Count >= 2,
				5.0));

			Assert.IsTrue(fixture.PumpUntil(
				() =>
				{
					foreach (var projection in fixture.ClientA.ProjectedReplicas.Values)
					{
						if (!fixture.ClientA.Bindings.TryResolveEffective(projection.DomainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result) ||
							result.Source != EFlyweightEffectiveSource.Deviation ||
							result.Value.Speed != deviated.Speed)
							return false;
					}

					return true;
				},
				5.0));

			// Both paths converge the projection to identical content.
			foreach (var projection in fixture.ClientA.ProjectedReplicas.Values)
			{
				Assert.IsTrue(fixture.ClientA.Bindings.TryResolveEffective<FlyweightStatsComponent>(projection.DomainRef, out var result));
				Assert.AreEqual(EFlyweightEffectiveSource.Deviation, result.Source);
				Assert.AreEqual(deviated.Speed, result.Value.Speed);
				Assert.AreEqual(deviated.Footwear, result.Value.Footwear);
				Assert.AreEqual(deviated.Armor, result.Value.Armor);
			}

			// The server-side binding state is identical for both (the exact
			// deviation, not its transport shape).
			Assert.IsTrue(fixture.ServerBindings.TryResolveEffective<FlyweightStatsComponent>(fixture.GetDomainRef(fullCanonical), out var serverFull));
			Assert.IsTrue(fixture.ServerBindings.TryResolveEffective<FlyweightStatsComponent>(fixture.GetDomainRef(incrementalCanonical), out var serverIncremental));
			Assert.AreEqual(serverFull.Value.Speed, serverIncremental.Value.Speed);
		}

		[Test]
		public void DVW3_Revert_IsExplicitReplicatedStateAndConvergesToIntrinsic()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchor(fixture);

			var canonical = fixture.SpawnDeviationReplica(fixture.UnitRecord);
			var domainRef = ProjectedDomainRef(fixture);

			var deviated = new FlyweightStatsComponent { Speed = 8f, Footwear = 4, Armor = 5 };
			fixture.SetStatsDeviation(canonical, deviated);
			Assert.IsTrue(fixture.PublishReplicaDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				5.0));

			// The revert: the deviation returns to the inherited state — an
			// explicit replicated state, never an omitted value.
			fixture.RevertStatsDeviation(canonical);
			Assert.IsTrue(fixture.PublishReplicaDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> reverted) &&
					reverted.Source == EFlyweightEffectiveSource.Intrinsic,
				5.0));

			Assert.IsTrue(fixture.ClientA.Bindings.TryResolveEffective<FlyweightStatsComponent>(domainRef, out var finalResult));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, finalResult.Source);
			Assert.AreEqual(5.5f, finalResult.Value.Speed);

			var replica = fixture.GetClientReplica(fixture.ClientA);
			Assert.IsFalse(replica.StatsOverridden.Value);
		}

		[Test]
		public void DVW4_EqualToDefaultOverride_IsStillAnOverride()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchor(fixture);

			var canonical = fixture.SpawnDeviationReplica(fixture.UnitRecord);
			var domainRef = ProjectedDomainRef(fixture);

			// An override equal to the intrinsic value: the replicated state is
			// authoritative — the override is still an override, never derived
			// from comparing values.
			var equalValue = new FlyweightStatsComponent { Speed = 5.5f, Footwear = 1, Armor = 2 };
			fixture.SetStatsDeviation(canonical, equalValue);
			Assert.IsTrue(fixture.PublishReplicaDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				5.0));

			Assert.IsTrue(fixture.ClientA.Bindings.TryResolveEffective<FlyweightStatsComponent>(domainRef, out var finalResult));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, finalResult.Source);
			Assert.AreEqual(equalValue.Speed, finalResult.Value.Speed);

			var replica = fixture.GetClientReplica(fixture.ClientA);
			Assert.IsTrue(replica.StatsOverridden.Value);
		}

		[Test]
		public void DVW5_ClearingEveryDeviation_ConvergesToTheIntrinsicState()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchor(fixture);

			var canonical = fixture.SpawnDeviationReplica(fixture.UnitRecord);
			var domainRef = ProjectedDomainRef(fixture);

			fixture.SetStatsDeviation(canonical, new FlyweightStatsComponent { Speed = 8f, Footwear = 4, Armor = 5 });
			fixture.SetVitalityDeviation(canonical, new FlyweightVitalityComponent { Health = 50, MaxHealth = 100, Shield = 0 });
			Assert.IsTrue(fixture.PublishReplicaDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> stats) &&
					stats.Source == EFlyweightEffectiveSource.Deviation &&
					fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightVitalityComponent> vitality) &&
					vitality.Source == EFlyweightEffectiveSource.Deviation,
				5.0));

			// Clearing every deviation: both return to the inherited state.
			fixture.RevertStatsDeviation(canonical);
			Assert.IsTrue(fixture.ServerBindings.Revert<FlyweightVitalityComponent>(fixture.GetDomainRef(canonical)));
			Assert.IsTrue(fixture.PublishReplicaDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> finalStats) &&
					finalStats.Source == EFlyweightEffectiveSource.Intrinsic &&
					fixture.ClientA.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightVitalityComponent> finalVitality) &&
					finalVitality.Source == EFlyweightEffectiveSource.Intrinsic,
				5.0));
		}

		[Test]
		public void DVW6_SuppressionMask_ReplicatesExactly()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchor(fixture);

			var canonical = fixture.SpawnDeviationReplica(fixture.UnitRecord, suppressStats: true);

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.ProjectedReplicas.Count > 0,
				5.0));

			var serverReplica = fixture.GetServerEntity<DeviationReplicaEntity>(canonical);
			var clientReplica = fixture.GetClientReplica(fixture.ClientA);

			Assert.IsNotNull(serverReplica);
			Assert.IsNotNull(clientReplica);
			Assert.AreEqual(serverReplica.SuppressionMask.Value, clientReplica.SuppressionMask.Value);
			Assert.AreNotEqual(0UL, clientReplica.SuppressionMask.Value);
		}
	}
}