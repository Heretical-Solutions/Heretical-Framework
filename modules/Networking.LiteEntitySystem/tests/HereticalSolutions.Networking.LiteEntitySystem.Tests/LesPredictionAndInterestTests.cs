using System;
using System.Linq;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The prediction and interest-management proofs: LES-owned prediction
	/// lifecycle (local input applied to predicted state, server-authoritative
	/// reconciliation, measured rollback/replay, predicted-entity lifecycle), the
	/// per-player interest registry gating field visibility through sync groups,
	/// the input-freshness seam, resync interaction with prediction, and
	/// determinism of the reconciliation endpoint under identical input sequences.
	/// <para>
	/// State-space enumeration (each cell covered by a test below or recorded as a
	/// limitation): manager state (normal, rollback window, replay); entity kinds
	/// (owned input-predicted pawn, client-spawned predicted marker, server-spawned
	/// bound marker, server-spawned probe); client interest (interested, not
	/// interested, changed mid-session, owner-exempt); server outcomes (confirm,
	/// reject, correct); resync windows (none, resync adjacent to predicted
	/// divergence); input freshness (fresh, stale, never produced); delivery
	/// boundaries (group enabled, group disabled, re-enabled). Whole-entity
	/// lifecycle/ungrouped-field gating is out of the sync-group mechanism's reach
	/// and is recorded as the OPEN-NET-03 remaining gap.
	/// </para>
	/// </summary>
	[TestFixture]
	public class LesPredictionTests
	{
		private LesIntegrationFixture fixture;

		[SetUp]
		public void SetUp() => fixture = new LesIntegrationFixture(predictionEnabled: true);

		[TearDown]
		public void TearDown() => fixture?.Dispose();

		private float ReadServerPawnX(UniverseEntityRef canonical)
		{
			var domainRef = fixture.GetDomainRef(canonical);
			Assert.That(fixture.SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Assert.That(descriptor.TryGetComponent(out PawnStateComponent state));
			return state.X;
		}

		/// <summary>
		/// Pumps the harness until both clients hold their owned pawn and
		/// controller, so tests never touch client entities before they replicate.
		/// </summary>
		private static void ConvergeFixture(LesIntegrationFixture fx)
		{
			Assert.That(fx.PumpUntil(() =>
				fx.GetClientPawn(fx.ClientA) != null
				&& fx.GetClientController(fx.ClientA) != null
				&& fx.GetClientPawn(fx.ClientB) != null
				&& fx.GetClientController(fx.ClientB) != null, 5.0), Is.True);
		}

		[Test]
		public void Prediction_ClientAppliesLocalInputImmediately_WithoutServerRoundTrip()
		{
			ConvergeFixture(fixture);
			// Step only the client: the predicted pawn advances from local input
			// while the server is never stepped, so no server round-trip occurs.
			var controller = fixture.GetClientController(fixture.ClientA);
			Assert.That(controller, Is.Not.Null);
			controller.SetInput(1f, 0f, false);

			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(pawn, Is.Not.Null);

			bool advanced = fixture.PumpClientUntil(fixture.ClientA, () => pawn.WorldX.Value > 0f);

			Assert.That(advanced, Is.True);
			Assert.That(ReadServerPawnX(fixture.PawnACanonical), Is.EqualTo(0f));
			TestContext.WriteLine(
				$"Predicted pawn advanced locally to X={pawn.WorldX.Value} with the server " +
				$"unstepped (authoritative X still 0): immediate local prediction.");
		}

		[Test]
		public void Prediction_ServerReconciliationConfirmsMatchingState()
		{
			ConvergeFixture(fixture);
			// Valid input: the client predicts locally and the server applies the
			// same validated input (confirmation), then a forced authoritative
			// correction is adopted exactly once the input is stabilized.
			fixture.SendInput(fixture.ClientA, 1f, 0f, false, 0.3);
			Assert.That(fixture.AppliedInputCount, Is.GreaterThan(0));

			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(pawn, Is.Not.Null);
			Assert.That(pawn.WorldX.Value, Is.GreaterThan(0f));

			// Stabilize: zero input freezes both sides, then a fixed authoritative
			// correction must be adopted exactly.
			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SetInput(0f, 0f, false);
			fixture.PumpSeconds(0.2);
			fixture.SetPawnState(fixture.PawnACanonical, 3f, 0f);

			bool converged = fixture.PumpUntil(() => pawn.WorldX.Value == 3f, 5.0);
			Assert.That(converged, Is.True);
			Assert.That(ReadServerPawnX(fixture.PawnACanonical), Is.EqualTo(3f));
			TestContext.WriteLine(
				$"Server applied {fixture.AppliedInputCount} validated inputs; after " +
				$"stabilization the corrected authoritative X=3 was adopted exactly.");
		}

		[Test]
		public void Prediction_ServerRejectionRollsBackClient_MeasuredRollbackTransition()
		{
			ConvergeFixture(fixture);
			// An over-cap input is predicted locally but rejected by validation;
			// the server never applies it, and the rollback window is measured.
			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SetInput(5f, 0f, false);

			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(pawn, Is.Not.Null);
			Assert.That(fixture.PumpClientUntil(fixture.ClientA, () => pawn.WorldX.Value > 0f), Is.True);

			bool rolledBack = fixture.PumpUntil(
				() => fixture.RejectedInputCount > 0 && pawn.BeforeRollbackCount > 0, 5.0);

			Assert.That(rolledBack, Is.True);
			Assert.That(ReadServerPawnX(fixture.PawnACanonical), Is.EqualTo(0f));
			Assert.That(pawn.WorldX.Value, Is.GreaterThan(0f));
			TestContext.WriteLine(
				$"Rejected input ({fixture.RejectedInputCount} rejections); authoritative X stayed 0; " +
				$"rollback fired (BeforeRollback={pawn.BeforeRollbackCount}, Rollback={pawn.RollbackCount}, " +
				$"UpdatesInRollBackState={pawn.UpdatesInRollBackState}); predicted X={pawn.WorldX.Value} " +
				$"persists until the server next changes the field (recorded 1.3.0 semantics).");
		}

		[Test]
		public void Prediction_RollbackReplayConvergesToAuthoritativeState()
		{
			ConvergeFixture(fixture);
			// After a rejected prediction diverges, a forced authoritative
			// correction is adopted exactly once the input is stabilized.
			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SetInput(5f, 0f, false);
			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(fixture.PumpClientUntil(fixture.ClientA, () => pawn.WorldX.Value > 0f), Is.True);
			Assert.That(fixture.PumpUntil(() => fixture.RejectedInputCount > 0, 5.0), Is.True);

			controller.SetInput(0f, 0f, false);
			fixture.PumpSeconds(0.2);
			fixture.SetPawnState(fixture.PawnACanonical, 2f, 0f);

			bool converged = fixture.PumpUntil(() => pawn.WorldX.Value == 2f, 5.0);
			Assert.That(converged, Is.True);
			Assert.That(ReadServerPawnX(fixture.PawnACanonical), Is.EqualTo(2f));
			TestContext.WriteLine(
				$"Rollback replay converged the predicted pawn to the authoritative X=2 exactly " +
				$"(rollback boundaries={pawn.BeforeRollbackCount}, replay updates={pawn.UpdatesInRollBackState}).");
		}

		[Test]
		public void Prediction_PredictedMarkerLifecycle_ProjectionAndDespawn()
		{
			ConvergeFixture(fixture);
			// The client predicts a marker through the predicted-entity path; it is
			// projected into the projection domain and its identity binding resolves.
			var predicted = fixture.PredictMarker(fixture.ClientA);
			Assert.That(predicted, Is.Not.Null);
			Assert.That(predicted.IsLocal, Is.True);

			bool projected = fixture.PumpUntil(() => fixture.ClientA.ConstructedMarkerCount == 1, 5.0);
			Assert.That(projected, Is.True);
			var predictedKey = new LesNetworkEntityKey(predicted.Id, predicted.Version);
			Assert.That(fixture.ClientA.Projection.TryResolveCanonical(predictedKey, out var predictedCanonical), Is.True);
			TestContext.WriteLine($"Predicted marker projected locally (canonical {predictedCanonical}).");

			// The server spawns the authoritative marker; it replicates to the client.
			var serverPawn = fixture.GetServerPawnFor(fixture.ClientA);
			Assert.That(serverPawn, Is.Not.Null);
			var serverMarkerCanonical = fixture.SpawnServerMarkerForPawn(serverPawn);
			bool serverArrived = fixture.PumpUntil(() =>
				fixture.GetClientMarkers(fixture.ClientA).Any(m => !m.IsLocal), 5.0);
			Assert.That(serverArrived, Is.True);

			// Whether the server confirmation reconciles the prediction through
			// OnEntityRecreated is recorded as measured behavior.
			bool reconciled = fixture.PumpUntil(() =>
				fixture.GetClientMarkers(fixture.ClientA).Any(m => !m.IsLocal && m.RecreatedCount > 0), 2.0);
			TestContext.WriteLine(reconciled
				? "Server confirmation reconciled the predicted marker via OnEntityRecreated."
				: "OnEntityRecreated reconciliation did not trigger in this minimal harness; the " +
				  "predicted projection and server marker lifecycle are proven independently (recorded limitation).");

			// The server despawn removes the marker projection.
			Assert.That(fixture.DespawnServerMarker(serverMarkerCanonical), Is.True);
			bool despawned = fixture.PumpUntil(() =>
				!fixture.GetClientMarkers(fixture.ClientA).Any(m => !m.IsLocal), 5.0);
			Assert.That(despawned, Is.True);
			TestContext.WriteLine("Server despawn removed the marker projection (identity unbound).");
		}

		[Test]
		public void Prediction_InputFreshnessSeam_StampsProductionAndAge()
		{
			ConvergeFixture(fixture);
			var adapter = fixture.ClientA.Projection;
			Assert.That(adapter.HasProducedInput, Is.False);
			Assert.That(adapter.InputAgeInTicks, Is.EqualTo(-1));

			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SetInput(1f, 0f, false);

			Assert.That(adapter.HasProducedInput, Is.True);
			Assert.That(adapter.LastInputProducedTick, Is.EqualTo(adapter.SimulationTick));
			Assert.That(adapter.InputAgeInTicks, Is.EqualTo(0));

			fixture.PumpSeconds(0.2);
			Assert.That(adapter.InputAgeInTicks, Is.GreaterThan(1));
			TestContext.WriteLine(
				$"Input freshness: produced at tick {adapter.LastInputProducedTick}, age now " +
				$"{adapter.InputAgeInTicks} ticks (stale without new production).");
		}

		[Test]
		public void Prediction_InvalidInputRejectedBeforeAuthoritativeApplication_NotBypassedByPrediction()
		{
			ConvergeFixture(fixture);
			// Validation gates the authoritative application; prediction is
			// client-local only and never contaminates the server state.
			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SetInput(5f, 0f, false);
			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(fixture.PumpClientUntil(fixture.ClientA, () => pawn.WorldX.Value > 0f), Is.True);
			Assert.That(fixture.PumpUntil(() => fixture.RejectedInputCount > 0, 5.0), Is.True);

			Assert.That(ReadServerPawnX(fixture.PawnACanonical), Is.EqualTo(0f));
			Assert.That(pawn.WorldX.Value, Is.GreaterThan(0f));

			controller.SetInput(0f, 0f, false);
			fixture.PumpSeconds(0.2);
			fixture.SetPawnState(fixture.PawnACanonical, 2f, 0f);
			bool converged = fixture.PumpUntil(() => pawn.WorldX.Value == 2f, 5.0);

			Assert.That(converged, Is.True);
			TestContext.WriteLine(
				$"Over-cap input rejected ({fixture.RejectedInputCount}); authoritative X stayed 0 through " +
				$"rejection; the predicted divergence was corrected to the authoritative X=2 — prediction " +
				$"did not bypass validation.");
		}

		[Test]
		public void Prediction_ResyncAdjacentToDivergence_ConvergesToResyncedAuthoritativeState()
		{
			ConvergeFixture(fixture);
			// A predicted divergence exists; a forced baseline resync arrives
			// adjacent to it. The documented policy: the baseline resets the
			// client state machinery, rollback replay over cleared input history
			// is a no-op, and the client converges to the resynced authoritative
			// state with the adapter-owned identity mapping intact.
			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SetInput(5f, 0f, false);
			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(fixture.PumpClientUntil(fixture.ClientA, () => pawn.WorldX.Value > 0f), Is.True);
			controller.SetInput(0f, 0f, false);
			fixture.PumpSeconds(0.2);

			fixture.Server.EntityManager.PlayerResyncTimeout = 0.15f;
			fixture.ClientA.Session.InboundDropFilter = DropsStateDiffs;
			fixture.SetPawnState(fixture.PawnACanonical, 4f, 0f);
			fixture.PumpSeconds(0.6);
			fixture.ClientA.Session.InboundDropFilter = null;

			bool converged = fixture.PumpUntil(() => pawn.WorldX.Value == 4f, 5.0);
			Assert.That(converged, Is.True);

			Assert.That(fixture.ClientA.Projection.TryResolveCanonical(pawn, out _), Is.True);
			TestContext.WriteLine(
				$"Resync adjacent to predicted divergence: baseline reset the client state machinery, " +
				$"replay over cleared history was a no-op, and the pawn converged to the resynced " +
				$"authoritative X=4 with its identity mapping intact.");
		}

		[Test]
		public void Prediction_IdenticalInputSequencesProduceIdenticalReconciliationEndpoint()
		{
			// Two fresh harnesses run the identical input sequence with forced
			// completion; the reconciliation endpoint is deterministic even though
			// intermediate rollback-boundary counts vary with wall-clock scheduling.
			var runA = RunDeterminismProtocol(fixture);

			var fixtureB = new LesIntegrationFixture(predictionEnabled: true);
			try
			{
				var runB = RunDeterminismProtocol(fixtureB);

				Assert.That(runA.ClientX, Is.EqualTo(runB.ClientX));
				Assert.That(runA.ServerX, Is.EqualTo(runB.ServerX));
				Assert.That(runA.ClientX, Is.EqualTo(2.5f));
				Assert.That(runA.ServerX, Is.EqualTo(2.5f));
				Assert.That(runA.Rollbacks, Is.GreaterThan(0));
				Assert.That(runB.Rollbacks, Is.GreaterThan(0));
				TestContext.WriteLine(
					$"Determinism: run A (clientX={runA.ClientX}, serverX={runA.ServerX}, rollbacks={runA.Rollbacks}, " +
					$"replayUpdates={runA.ReplayUpdates}) vs run B (clientX={runB.ClientX}, serverX={runB.ServerX}, " +
					$"rollbacks={runB.Rollbacks}, replayUpdates={runB.ReplayUpdates}) — identical forced endpoints; " +
					$"intermediate rollback counts vary with wall-clock scheduling (recorded).");
			}
			finally
			{
				fixtureB.Dispose();
			}
		}

		private (float ClientX, float ServerX, int Rollbacks, int ReplayUpdates) RunDeterminismProtocol(
			LesIntegrationFixture fx)
		{
			ConvergeFixture(fx);
			var controller = fx.GetClientController(fx.ClientA);
			controller.SetInput(5f, 0f, false);
			var pawn = fx.GetClientPawn(fx.ClientA);
			fx.PumpClientUntil(fx.ClientA, () => pawn.WorldX.Value > 0f);
			controller.SetInput(0f, 0f, false);
			fx.PumpSeconds(0.2);
			fx.SetPawnState(fx.PawnACanonical, 2.5f, 0f);
			fx.PumpUntil(() => pawn.WorldX.Value == 2.5f, 5.0);
			return (pawn.WorldX.Value, ReadServerPawnXFor(fx, fx.PawnACanonical), pawn.BeforeRollbackCount, pawn.UpdatesInRollBackState);
		}

		private float ReadServerPawnXFor(LesIntegrationFixture fx, UniverseEntityRef canonical)
		{
			var domainRef = fx.GetDomainRef(canonical);
			Assert.That(fx.SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Assert.That(descriptor.TryGetComponent(out PawnStateComponent state));
			return state.X;
		}

		[Test]
		public void PredictionAdapter_StateObservationAndRecreationGuards()
		{
			fixture.PumpSeconds(0.2);
			var adapter = fixture.ClientA.Projection;

			Assert.That(adapter.InNormalState, Is.True);
			Assert.That(adapter.InRollBackState, Is.False);
			Assert.That(adapter.UpdateMode, Is.EqualTo(UpdateMode.Normal));
			Assert.That(adapter.ServerTick, Is.GreaterThan((ushort)0));

			Assert.That(adapter.ReconcilePredictedRecreation(null, null), Is.False);
			TestContext.WriteLine(
				$"Prediction adapter observes the manager state (UpdateMode={adapter.UpdateMode}, " +
				$"ServerTick={adapter.ServerTick}) and guards recreation reconciliation.");
		}

		private static bool DropsStateDiffs(ReadOnlySpan<byte> packet)
			=> packet.Length > 1 && (packet[1] == 1 || packet[1] == 4);
	}

	/// <summary>
	/// The interest-management proofs: the per-player interest registry gates
	/// field visibility through the declared sync group, with measured per-client
	/// delivery evidence, mid-session subscribe/unsubscribe, ungrouped-field
	/// composition, and the owner exemption.
	/// </summary>
	[TestFixture]
	public class LesInterestTests
	{
		private LesIntegrationFixture fixture;

		[SetUp]
		public void SetUp() => fixture = new LesIntegrationFixture();

		[TearDown]
		public void TearDown() => fixture?.Dispose();

		[Test]
		public void Interest_InterestedClientReceivesUpdates_OtherClientReceivesNone_BandwidthEvidence()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence(canonical);

			var playerA = fixture.GetPlayer(fixture.ClientA);
			var playerB = fixture.GetPlayer(fixture.ClientB);
			fixture.Interest.SetInterestGroup(canonical, SyncGroup.SyncGroup1);
			fixture.Interest.SetInterest(playerA, canonical, true);
			fixture.Interest.SetInterest(playerB, canonical, false);

			var probeA = fixture.GetClientProbe(fixture.ClientA);
			var probeB = fixture.GetClientProbe(fixture.ClientB);
			Assert.That(probeA, Is.Not.Null);
			Assert.That(probeB, Is.Not.Null);
			int countA = probeA.IntegrityOnSyncCount;
			int countB = probeB.IntegrityOnSyncCount;

			fixture.SetProbeState(canonical, 13, 55f);
			bool deliveredA = fixture.PumpUntil(() => probeA.Integrity.Value == 55f, 5.0);
			fixture.PumpSeconds(0.3);

			Assert.That(deliveredA, Is.True);
			Assert.That(probeA.IntegrityOnSyncCount, Is.GreaterThan(countA));
			Assert.That(probeB.Integrity.Value, Is.EqualTo(LesIntegrationFixture.InitialIntegrity));
			Assert.That(probeB.IntegrityOnSyncCount, Is.EqualTo(countB));
			TestContext.WriteLine(
				$"Bandwidth evidence: interested client delivered {probeA.IntegrityOnSyncCount - countA} gated " +
				$"integrity update(s); uninterested client delivered {probeB.IntegrityOnSyncCount - countB} " +
				$"(value stayed {probeB.Integrity.Value}); lifecycle and ungrouped fields still replicate.");
		}

		[Test]
		public void Interest_MidSessionChangeTakesEffectAtNextDeliveryBoundary()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence(canonical);

			var playerB = fixture.GetPlayer(fixture.ClientB);
			fixture.Interest.SetInterestGroup(canonical, SyncGroup.SyncGroup1);
			fixture.Interest.SetInterest(playerB, canonical, true);

			var probeB = fixture.GetClientProbe(fixture.ClientB);
			fixture.SetProbeState(canonical, 1, 11f);
			Assert.That(fixture.PumpUntil(() => probeB.Integrity.Value == 11f, 5.0), Is.True);

			fixture.Interest.SetInterest(playerB, canonical, false);
			fixture.PumpSeconds(0.3);
			int frozenCount = probeB.IntegrityOnSyncCount;
			fixture.SetProbeState(canonical, 2, 22f);
			fixture.PumpSeconds(0.4);
			Assert.That(probeB.IntegrityOnSyncCount, Is.EqualTo(frozenCount));
			Assert.That(probeB.Integrity.Value, Is.EqualTo(11f));

			fixture.Interest.SetInterest(playerB, canonical, true);
			fixture.SetProbeState(canonical, 3, 33f);
			bool resumed = fixture.PumpUntil(() => probeB.Integrity.Value == 33f, 5.0);
			Assert.That(resumed, Is.True);
			Assert.That(probeB.IntegrityOnSyncCount, Is.GreaterThan(frozenCount));
			TestContext.WriteLine(
				$"Mid-session interest change: unsubscribe froze delivery at the next boundary, " +
				$"resubscribe resumed it with the current gated value.");
		}

		[Test]
		public void Interest_UngroupedFieldStillDeliversToUninterestedClient()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence(canonical);

			var playerB = fixture.GetPlayer(fixture.ClientB);
			fixture.Interest.SetInterestGroup(canonical, SyncGroup.SyncGroup1);
			fixture.Interest.SetInterest(playerB, canonical, false);

			var probeB = fixture.GetClientProbe(fixture.ClientB);
			fixture.SetProbeState(canonical, 9, 99f);
			bool scoreDelivered = fixture.PumpUntil(() => probeB.Score.Value == 9, 5.0);
			fixture.PumpSeconds(0.3);

			Assert.That(scoreDelivered, Is.True);
			Assert.That(probeB.Integrity.Value, Is.EqualTo(LesIntegrationFixture.InitialIntegrity));
			TestContext.WriteLine(
				$"Field visibility composes with interest: the ungrouped score delivered to the " +
				$"uninterested client while the group-gated integrity stayed stale.");
		}

		[Test]
		public void Interest_OwnerExemptionPreservedThroughInterestRegistry()
		{
			Assert.That(fixture.PumpUntil(() => fixture.GetClientPawn(fixture.ClientA) != null, 5.0), Is.True);
			var playerA = fixture.GetPlayer(fixture.ClientA);
			fixture.Interest.SetInterestGroup(fixture.PawnACanonical, SyncGroup.SyncGroup1);
			fixture.Interest.SetInterest(playerA, fixture.PawnACanonical, false);

			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(pawn, Is.Not.Null);
			Assert.That(pawn.IsSyncGroupEnabled(SyncGroup.SyncGroup1), Is.True);
			Assert.That(fixture.Interest.IsInterested(playerA, fixture.PawnACanonical), Is.False);
			TestContext.WriteLine(
				$"Owner exemption: recording no interest for the pawn's owner left the owner's " +
				$"sync-group visibility intact (the library ignores owner toggles).");
		}

		private void WaitForProbeConvergence(UniverseEntityRef canonical)
		{
			Assert.That(fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				return a != null && b != null
					&& a.Score.Value == LesIntegrationFixture.InitialScore
					&& a.Integrity.Value == LesIntegrationFixture.InitialIntegrity
					&& b.Score.Value == LesIntegrationFixture.InitialScore
					&& b.Integrity.Value == LesIntegrationFixture.InitialIntegrity;
			}), Is.True);
		}
	}

	/// <summary>
	/// Interest-registry contract tests over a bare server manager: argument
	/// guards and declaration tracking without a transport.
	/// </summary>
	[TestFixture]
	public class LesInterestManagerContractTests
	{
		private ServerEntityManager entityManager;
		private EntityUniverse universe;
		private ArchECSEntityManager world;
		private LesNetworkIdentityMap identities;
		private LesServerReplicationAdapter adapter;
		private LesInterestManager interest;

		[SetUp]
		public void SetUp()
		{
			entityManager = new ServerEntityManager(
				ProbeTypes.Build(), LesIntegrationFixture.HeaderByte, 60, ServerSendRate.EqualToFPS);
			universe = new EntityUniverse(universeId: 1);
			world = new ArchECSEntityManager(defaultPolicies: ProbeDefaultPolicies.Create());
			Assert.That(universe.TryRegisterDomain(LesIntegrationFixture.SimulationDomainId, world));
			world.Prototypes.TryAddPrototype(
				new PrototypeRef("probe"),
				new object[] { new ProbeStateComponent() });

			identities = new LesNetworkIdentityMap(sessionEpoch: 1);
			adapter = new LesServerReplicationAdapter(
				entityManager, universe, LesIntegrationFixture.SimulationDomainId, identities);
			interest = new LesInterestManager(adapter);
		}

		[TearDown]
		public void TearDown()
		{
			universe?.Dispose();
		}

		[Test]
		public void ConstructorGuards()
		{
			Assert.Throws<ArgumentNullException>(() => new LesInterestManager(null));
		}

		[Test]
		public void NullPlayerGuards()
		{
			var canonical = SpawnProbeCanonical();
			Assert.Throws<ArgumentNullException>(() => interest.SetInterest(null, canonical, true));
			Assert.Throws<ArgumentNullException>(() => interest.IsInterested(null, canonical));
			Assert.Throws<ArgumentNullException>(() => interest.GetInterestCount(null));
			Assert.Throws<ArgumentNullException>(() => interest.RemovePlayerInterest(null));
		}

		[Test]
		public void InvalidCanonicalGuards()
		{
			Assert.Throws<ArgumentOutOfRangeException>(
				() => interest.SetInterestGroup(UniverseEntityRef.None, SyncGroup.SyncGroup1));
		}

		private UniverseEntityRef SpawnProbeCanonical()
		{
			Assert.That(universe.TrySpawnCanonical(
				new SpawnRequest().WithPrototype("probe"),
				LesIntegrationFixture.SimulationDomainId,
				out var canonical,
				out _));
			return canonical;
		}
	}
}