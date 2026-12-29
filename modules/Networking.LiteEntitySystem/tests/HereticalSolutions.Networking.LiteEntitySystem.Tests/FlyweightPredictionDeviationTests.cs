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
	/// The predicted-deviation proof over real LES server and client sessions on
	/// loopback transport with the prediction lifecycle exercised: a predicted
	/// deviation is client-local state the projection applies before server
	/// confirmation; when the server's authoritative state diverges, the
	/// rollback window fires and the predicted deviation is discarded — the
	/// projection converges to the server-authoritative state and the predicted
	/// value is never adopted; a server-corrected deviation replaces the
	/// prediction exactly; the client's prediction never authoritatively changes
	/// the server state; input prediction and deviation rollback compose within
	/// one lifecycle; and repeated predictions during reconciliation converge
	/// without adoption regardless of interleaving.
	/// </summary>
	public class FlyweightPredictionDeviationTests
	{
		private static UniverseEntityRef SpawnPredictedPawn(
			FlyweightDynamicNetworkFixture fixture,
			bool predictsLocally = false)
		{
			fixture.SpawnStaticAnchor();
			fixture.SpawnDynamicAnchor();

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.AnchorVerified,
				5.0));

			var canonical = fixture.SpawnPawn(fixture.ClientA, playerId: 1, predictsLocally: predictsLocally);

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.ProjectedPawns.Count > 0,
				5.0));

			return canonical;
		}

		private static EntityRef PawnDomainRef(FlyweightDynamicNetworkFixture fixture)
		{
			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.ProjectedPawns.Count > 0,
				5.0));

			return fixture.ClientA.ProjectedPawns.Values.First().DomainRef;
		}

		[Test]
		public void PDW1_PredictedDeviation_IsClientLocal_AndRollbackDiscardsItToServerAuthoritativeState()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			var client = fixture.ClientA;
			var canonical = SpawnPredictedPawn(fixture);
			var domainRef = PawnDomainRef(fixture);
			var pawn = fixture.GetClientPawn(client);
			Assert.IsNotNull(pawn);

			// Before any prediction: the projection resolves the shared
			// intrinsic state.
			Assert.IsTrue(client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> before));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, before.Source);

			// The client predicts a deviation: a client-local write to the
			// prediction-lifecycle-tracked wire fields. The projection applies
			// it — predicted state is client-local until server confirmation.
			var predicted = new FlyweightStatsComponent { Speed = 11f, Footwear = 7, Armor = 8 };
			pawn.StatsOverridden.Value = true;
			pawn.StatsValue.Value = predicted;

			Assert.IsTrue(fixture.PumpUntil(
				() => client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> predictedResult) &&
					predictedResult.Source == EFlyweightEffectiveSource.Deviation,
				5.0));

			Assert.IsTrue(client.Bindings.TryResolveEffective<FlyweightStatsComponent>(domainRef, out var applied));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, applied.Source);
			Assert.AreEqual(predicted.Speed, applied.Value.Speed);

			// The server's authoritative state diverges: a vitality deviation
			// arrives, the rollback window fires, and the predicted stats
			// deviation is discarded — the projection converges to the
			// server-authoritative state.
			var authoritative = new FlyweightVitalityComponent { Health = 42, MaxHealth = 100, Shield = 5 };
			fixture.SetVitalityDeviation(canonical, authoritative);
			Assert.IsTrue(fixture.PublishPawnDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => pawn.RollbackCount > 0,
				5.0));

			Assert.IsTrue(fixture.PumpUntil(
				() => client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> convergedStats) &&
					convergedStats.Source == EFlyweightEffectiveSource.Intrinsic &&
					client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightVitalityComponent> convergedVitality) &&
					convergedVitality.Source == EFlyweightEffectiveSource.Deviation &&
					convergedVitality.Value.Health == 42,
				5.0));

			// The predicted value was never adopted: the projection's stats
			// state is the shared intrinsic value, not the prediction.
			Assert.IsTrue(client.Bindings.TryResolveEffective<FlyweightStatsComponent>(domainRef, out var finalStats));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, finalStats.Source);
			Assert.AreEqual(5.5f, finalStats.Value.Speed);
		}

		[Test]
		public void PDW2_ServerCorrectedDeviation_ReplacesThePredictionExactly()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			var client = fixture.ClientA;
			var canonical = SpawnPredictedPawn(fixture);
			var domainRef = PawnDomainRef(fixture);
			var pawn = fixture.GetClientPawn(client);
			Assert.IsNotNull(pawn);

			// The client predicts a deviation value the server does not have.
			var predicted = new FlyweightStatsComponent { Speed = 11f, Footwear = 7, Armor = 8 };
			pawn.StatsOverridden.Value = true;
			pawn.StatsValue.Value = predicted;

			Assert.IsTrue(fixture.PumpUntil(
				() => client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> predictedResult) &&
					predictedResult.Source == EFlyweightEffectiveSource.Deviation,
				5.0));

			// The server authoritatively deviates the same component with a
			// different value: the correction replaces the prediction exactly —
			// the predicted value is never adopted.
			var corrected = new FlyweightStatsComponent { Speed = 4.5f, Footwear = 2, Armor = 1 };
			fixture.SetStatsDeviation(canonical, corrected);
			Assert.IsTrue(fixture.PublishPawnDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation &&
					result.Value.Speed == corrected.Speed,
				5.0));

			Assert.IsTrue(client.Bindings.TryResolveEffective<FlyweightStatsComponent>(domainRef, out var finalResult));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, finalResult.Source);
			Assert.AreEqual(corrected.Speed, finalResult.Value.Speed);
			Assert.AreEqual(corrected.Footwear, finalResult.Value.Footwear);
			Assert.AreEqual(corrected.Armor, finalResult.Value.Armor);
			Assert.That(pawn.RollbackCount, Is.GreaterThan(0));
		}

		[Test]
		public void PDW3_PredictedDeviation_NeverAuthoritativelyChangesServerState()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			var client = fixture.ClientA;
			var canonical = SpawnPredictedPawn(fixture);
			var pawn = fixture.GetClientPawn(client);
			Assert.IsNotNull(pawn);

			var serverDomainRef = fixture.GetDomainRef(canonical);

			// The server's bound entity carries no deviation before the
			// client's prediction.
			Assert.IsTrue(fixture.ServerBindings.TryResolveEffective(serverDomainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> serverBefore));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, serverBefore.Source);

			// The client predicts a deviation: client-local state only.
			pawn.StatsOverridden.Value = true;
			pawn.StatsValue.Value = new FlyweightStatsComponent { Speed = 11f, Footwear = 7, Armor = 8 };
			fixture.PumpSeconds(0.3);

			// The server state is untouched by the client's prediction.
			Assert.IsTrue(fixture.ServerBindings.TryResolveEffective<FlyweightStatsComponent>(serverDomainRef, out var serverUnaffected));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, serverUnaffected.Source);
			Assert.AreEqual(5.5f, serverUnaffected.Value.Speed);

			// The server's own authoritative deviation is the server's — the
			// client's predicted value never appears on the server.
			var serverDeviation = new FlyweightStatsComponent { Speed = 3.25f, Footwear = 1, Armor = 1 };
			fixture.SetStatsDeviation(canonical, serverDeviation);
			Assert.IsTrue(fixture.ServerBindings.TryResolveEffective<FlyweightStatsComponent>(serverDomainRef, out var serverDeviated));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, serverDeviated.Source);
			Assert.AreEqual(serverDeviation.Speed, serverDeviated.Value.Speed);

			Assert.IsTrue(fixture.PublishPawnDeviations(canonical));
			fixture.PumpSeconds(0.3);

			Assert.IsTrue(fixture.ServerBindings.TryResolveEffective<FlyweightStatsComponent>(serverDomainRef, out var serverFinal));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, serverFinal.Source);
			Assert.AreEqual(serverDeviation.Speed, serverFinal.Value.Speed);
		}

		[Test]
		public void PDW4_InputPredictionAndDeviationRollback_ComposeWithinOneLifecycle()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			var client = fixture.ClientA;
			var canonical = SpawnPredictedPawn(fixture, predictsLocally: true);
			var domainRef = PawnDomainRef(fixture);
			var pawn = fixture.GetClientPawn(client);
			Assert.IsNotNull(pawn);

			// The client predicts its position from input (the NET-03
			// prediction lifecycle) and a deviation (client-local state).
			var controller = fixture.GetClientController(client);
			controller.SetInput(1f, 0f);
			Assert.IsTrue(fixture.PumpUntil(() => pawn.WorldX.Value > 0f, 5.0));

			pawn.StatsOverridden.Value = true;
			pawn.StatsValue.Value = new FlyweightStatsComponent { Speed = 11f, Footwear = 7, Armor = 8 };
			fixture.PumpSeconds(0.2);

			controller.SetInput(0f, 0f);

			// The server's authoritative state diverges: it writes the
			// authoritative position and an authoritative deviation. The
			// rollback window fires; replay converges the pawn to the
			// authoritative state; the predicted deviation is discarded.
			var serverPawn = fixture.GetServerEntity<DeviationPawnEntity>(canonical);
			Assert.IsNotNull(serverPawn);
			serverPawn.WorldX.Value = 4f;

			fixture.SetStatsDeviation(canonical, new FlyweightStatsComponent { Speed = 2.5f, Footwear = 1, Armor = 1 });
			Assert.IsTrue(fixture.PublishPawnDeviations(canonical));

			Assert.IsTrue(fixture.PumpUntil(
				() => pawn.RollbackCount > 0 && pawn.WorldX.Value == 4f,
				5.0));

			Assert.IsTrue(fixture.PumpUntil(
				() => client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation &&
					result.Value.Speed == 2.5f,
				5.0));
		}

		[Test]
		public void PDW5_RepeatedPredictionsDuringReconciliation_ConvergeWithoutAdoption()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			var client = fixture.ClientA;
			var canonical = SpawnPredictedPawn(fixture);
			var domainRef = PawnDomainRef(fixture);
			var pawn = fixture.GetClientPawn(client);
			Assert.IsNotNull(pawn);

			// The client predicts a deviation; the server corrects with its own
			// authoritative value; the client repeats predictions while the
			// reconciliation is in flight. Regardless of the interleaving, the
			// projection converges to the server-authoritative state and the
			// predicted value is never adopted.
			var predicted = new FlyweightStatsComponent { Speed = 11f, Footwear = 7, Armor = 8 };
			pawn.StatsOverridden.Value = true;
			pawn.StatsValue.Value = predicted;

			var corrected = new FlyweightStatsComponent { Speed = 4.5f, Footwear = 2, Armor = 1 };
			fixture.SetStatsDeviation(canonical, corrected);
			Assert.IsTrue(fixture.PublishPawnDeviations(canonical));

			// Repeat the prediction across several ticks while the correction
			// replicates.
			for (int i = 0; i < 6; i++)
			{
				pawn.StatsOverridden.Value = true;
				pawn.StatsValue.Value = predicted;
				fixture.PumpSeconds(0.05);
			}

			Assert.IsTrue(fixture.PumpUntil(
				() => pawn.RollbackCount > 0,
				5.0));

			// Final state: the server-authoritative deviation, never the
			// prediction — with the predictions stopped, the projection
			// converges to the server's authoritative state and stays.
			Assert.IsTrue(fixture.PumpUntil(
				() => client.Bindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation &&
					result.Value.Speed == corrected.Speed,
				5.0));

			Assert.That(pawn.RollbackCount, Is.GreaterThan(0));
		}
	}
}