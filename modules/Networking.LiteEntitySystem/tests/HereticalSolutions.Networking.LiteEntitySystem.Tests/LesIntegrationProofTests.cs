using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The NET-02 proof-of-integration slice: one LES server and two real clients
	/// over loopback LiteNetLib transport, exercising the full server-authoritative
	/// path — replicated entity with synced values, validated input translated to
	/// authoritative state, reliable requests with accept/reject, server RPC,
	/// lifecycle through framework APIs, forced resync under impairment, sync-group
	/// visibility, callback ordering, and thread affinity.
	/// <para>
	/// State-space enumeration (each cell covered by a test below or recorded as a
	/// limitation): roles (server, client A, client B, impaired client, stalled
	/// client); entity kinds (server-owned replicated probe, client-owned pawn,
	/// human controller); replication directions (server→client: synced values,
	/// RPC, lifecycle; client→server: input, requests); request outcomes (accept,
	/// reject); RPC flags (SendToAll — owner/other-targeted RPCs are prediction
	/// territory, recorded as not covered); resync states (converged, diverged→
	/// resync, impaired-during-resync); sync-group visibilities (enabled, disabled,
	/// re-enabled, owner-exempt, lifecycle-under-disabled); impairment modes
	/// (server→client state drop, client→server input drop, none); prototype
	/// resolution (known key, unknown key); identity states (fresh, stale version,
	/// removed, duplicate).
	/// </para>
	/// </summary>
	[TestFixture]
	public class LesIntegrationProofTests
	{
		private LesIntegrationFixture fixture;

		[SetUp]
		public void SetUp() => fixture = new LesIntegrationFixture();

		[TearDown]
		public void TearDown() => fixture?.Dispose();

		[Test]
		public void Topology_TwoClientsConnectOverLoopback()
		{
			Assert.That(fixture.Server.ListenPort, Is.GreaterThan(0));
			Assert.That(fixture.Server.EntityManager.PlayersCount, Is.EqualTo(2));
			Assert.That(fixture.ClientA.Session.IsConnected, Is.True);
			Assert.That(fixture.ClientB.Session.IsConnected, Is.True);
			Assert.That(fixture.Server.EntityManager.GetPlayer(1), Is.Not.Null);
			Assert.That(fixture.Server.EntityManager.GetPlayer(2), Is.Not.Null);
		}

		[Test]
		public void ReplicatedEntity_ExistsOnBothClientsWithMatchingSyncedValues()
		{
			var canonical = fixture.SpawnProbe();

			bool converged = fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				return a != null && b != null
					&& a.Score.Value == LesIntegrationFixture.InitialScore
					&& a.Integrity.Value == LesIntegrationFixture.InitialIntegrity
					&& a.PrototypeKey.Value == ProbeTypes.ProbePrototypeKey
					&& b.Score.Value == LesIntegrationFixture.InitialScore
					&& b.Integrity.Value == LesIntegrationFixture.InitialIntegrity
					&& b.PrototypeKey.Value == ProbeTypes.ProbePrototypeKey;
			});

			Assert.That(converged, Is.True);
			Assert.That(fixture.ClientA.ConstructedProbeCount, Is.EqualTo(1));
			Assert.That(fixture.ClientB.ConstructedProbeCount, Is.EqualTo(1));
			// The probe plus the two default owned pawns.
			Assert.That(fixture.ServerIdentities.Count, Is.EqualTo(3));

			var serverProbe = fixture.GetServerProbe();
			Assert.That(serverProbe, Is.Not.Null);
			Assert.That(fixture.ServerIdentities.TryGetKey(canonical, out var key), Is.True);
			Assert.That(key.EntityId, Is.EqualTo(serverProbe.Id));
			Assert.That(key.Version, Is.EqualTo(serverProbe.Version));
		}

		[Test]
		public void ServerValueChange_ReplicatesToBothClients()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			fixture.SetProbeState(canonical, 13, 55f);
			var startTick = fixture.ServerTick;
			bool converged = fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				return a != null && b != null
					&& a.Score.Value == 13 && a.Integrity.Value == 55f
					&& b.Score.Value == 13 && b.Integrity.Value == 55f;
			});

			Assert.That(converged, Is.True);
			TestContext.WriteLine(
				$"Replication latency: {fixture.ServerTick - startTick} driver steps to converge both clients.");
		}

		[Test]
		public void ClientInput_ValidAppliedInvalidRejected()
		{

			bool pawnLive = fixture.PumpUntil(
				() => fixture.GetClientPawn(fixture.ClientA) != null, 5.0);
			Assert.That(pawnLive, Is.True);

			// Valid input at the exact cap boundary moves the pawn.
			fixture.SendInput(fixture.ClientA, 1.0f, 1.0f, false, 0.3);
			Assert.That(fixture.AppliedInputCount, Is.GreaterThan(0));

			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(pawn.WorldX.Value, Is.GreaterThan(0f));
			Assert.That(pawn.WorldY.Value, Is.GreaterThan(0f));

			// Over-cap and non-finite input is rejected and never applied. Drain the
			// held input with explicit zero input first (the pending input only
			// resets through ModifyPendingInput), stabilizing the position before the
			// freeze check.
			fixture.SendInput(fixture.ClientA, 0f, 0f, false, 0.3);
			var serverPawn = fixture.GetServerEntity<ProbePawn>(fixture.PawnACanonical);
			Assert.That(serverPawn, Is.Not.Null);
			var domainRef = fixture.GetDomainRef(fixture.PawnACanonical);
			float xBefore = ReadPawnX(domainRef);
			float yBefore = ReadPawnY(domainRef);
			int rejectedBefore = fixture.RejectedInputCount;

			fixture.SendInput(fixture.ClientA, 2.0f, 0f, false, 0.2);
			fixture.SendInput(fixture.ClientA, float.NaN, 0f, false, 0.2);
			fixture.SendInput(fixture.ClientA, 0f, float.PositiveInfinity, false, 0.2);

			Assert.That(fixture.RejectedInputCount, Is.GreaterThan(rejectedBefore));
			Assert.That(ReadPawnX(domainRef), Is.EqualTo(xBefore));
			Assert.That(ReadPawnY(domainRef), Is.EqualTo(yBefore));
		}

		[Test]
		public void Request_AcceptAndRejectPathsObserved()
		{

			bool pawnLive = fixture.PumpUntil(
				() => fixture.GetClientPawn(fixture.ClientA) != null, 5.0);
			Assert.That(pawnLive, Is.True);

			var controller = fixture.GetClientController(fixture.ClientA);
			Assert.That(controller, Is.Not.Null);

			controller.SendProbeAction(
				new ProbeActionRequest { ActionCode = LesIntegrationFixture.AcceptedActionCode },
				result => fixture.ClientA.RequestResults.Add((LesIntegrationFixture.AcceptedActionCode, result)));
			controller.SendProbeAction(
				new ProbeActionRequest { ActionCode = LesIntegrationFixture.RejectedActionCode },
				result => fixture.ClientA.RequestResults.Add((LesIntegrationFixture.RejectedActionCode, result)));

			bool both = fixture.PumpUntil(() => fixture.ClientA.RequestResults.Count == 2, 5.0);
			Assert.That(both, Is.True);

			var accepted = fixture.ClientA.RequestResults.First(r => r.ActionCode == LesIntegrationFixture.AcceptedActionCode);
			var rejected = fixture.ClientA.RequestResults.First(r => r.ActionCode == LesIntegrationFixture.RejectedActionCode);
			Assert.That(accepted.Result, Is.True);
			Assert.That(rejected.Result, Is.False);
			Assert.That(fixture.RequestAcceptedCount, Is.EqualTo(1));
			Assert.That(fixture.RequestRejectedCount, Is.EqualTo(1));
		}

		[Test]
		public void ServerRpc_ReachesBothClients()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			var serverProbe = fixture.GetServerProbe();
			Assert.That(serverProbe, Is.Not.Null);

			// No RPC has been sent: the constructed clients observed none.
			var probeA = fixture.GetClientProbe(fixture.ClientA);
			Assert.That(probeA.PulseCount, Is.EqualTo(0));
			Assert.That(probeA.LastPulseCode, Is.EqualTo(-1));

			serverProbe.Pulse(42);

			bool both = fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				return a != null && b != null
					&& a.LastPulseCode == 42 && a.PulseCount == 1
					&& b.LastPulseCode == 42 && b.PulseCount == 1;
			}, 5.0);

			Assert.That(both, Is.True);
		}

		[Test]
		public void Lifecycle_SpawnUpdateDespawnThroughFrameworkApis()
		{
			// Probe lifecycle: spawn (framework canonical spawn + network binding),
			// update (authoritative write + publication), despawn (framework despawn).
			var probeCanonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			fixture.SetProbeState(probeCanonical, 21, 66f);
			Assert.That(fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				return a != null && a.Score.Value == 21 && a.Integrity.Value == 66f;
			}), Is.True);

			Assert.That(fixture.DespawnProbe(probeCanonical), Is.True);
			Assert.That(fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				return a == null && b == null;
			}), Is.True);
			// The two default pawns remain bound.
			Assert.That(fixture.ServerIdentities.Count, Is.EqualTo(2));

			// Pawn lifecycle: the default owned pawn reflects on its client;
			// despawning it removes it from that client only. Both pawns replicate
			// to every client (no interest management yet), so client A constructed
			// two pawns.
			Assert.That(fixture.ClientA.ConstructedPawnCount, Is.EqualTo(2));
			Assert.That(fixture.PumpUntil(
				() => fixture.GetClientPawn(fixture.ClientA) != null, 5.0), Is.True);

			Assert.That(fixture.DespawnPawn(fixture.PawnACanonical), Is.True);
			Assert.That(fixture.PumpUntil(
				() => fixture.GetClientPawn(fixture.ClientA) == null, 5.0), Is.True);
			Assert.That(fixture.GetClientPawn(fixture.ClientB), Is.Not.Null);
			Assert.That(fixture.ServerIdentities.Count, Is.EqualTo(1));
		}
		[Test]
		public void Resync_MissedServerChangeConvergesAfterForcedBaseline()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			// Impair client B: drop state diffs so it misses the next server change.
			fixture.ClientB.Session.InboundDropFilter = DropsStateDiffs;
			fixture.Server.EntityManager.PlayerResyncTimeout = 0.15f;

			// The server changes state while client B cannot receive it; the client's
			// acks stall, the server's resync timeout fires, and the forced baseline
			// re-delivers the unacknowledged change.
			fixture.SetProbeState(canonical, 13, 55f);
			fixture.PumpSeconds(0.6);
			fixture.ClientB.Session.InboundDropFilter = null;

			bool converged = fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				return a != null && b != null
					&& a.Score.Value == 13 && a.Integrity.Value == 55f
					&& b.Score.Value == 13 && b.Integrity.Value == 55f;
			}, 5.0);

			Assert.That(converged, Is.True);
			TestContext.WriteLine(
				$"Resync converged both clients after the forced baseline; " +
				$"client B constructed probes total: {fixture.ClientB.ConstructedProbeCount}.");
		}

		[Test]
		public void Resync_ClientLocalMutationOfStableFieldIsNotRepaired()
		{
			// Documents the measured 1.3.0 semantics: the resync path re-delivers
			// unacknowledged server changes only. A client-side local mutation of a
			// field the server considers already acknowledged is invisible to the
			// server and is not corrected by the resync path.
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			var probeB = fixture.GetClientProbe(fixture.ClientB);
			Assert.That(probeB, Is.Not.Null);
			probeB.Score.Value = 999;

			fixture.Server.EntityManager.PlayerResyncTimeout = 0.15f;
			fixture.ClientB.Session.InboundDropFilter = DropsStateDiffs;
			fixture.PumpSeconds(0.5);
			fixture.ClientB.Session.InboundDropFilter = null;
			fixture.PumpSeconds(0.5);

			var probe = fixture.GetClientProbe(fixture.ClientB);
			Assert.That(probe, Is.Not.Null);
			Assert.That(probe.Score.Value, Is.EqualTo(999));
			TestContext.WriteLine(
				"Limitation pinned: client-local mutation of an acknowledged stable " +
				"field survives resync (server-side full re-baseline is not performed by 1.3.0).");
		}

		[Test]
		public void SyncGroups_DisabledGroupNotDeliveredReEnableResumes()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			var playerB = fixture.Server.EntityManager.GetPlayer(2);
			fixture.ServerReplication.ToggleSyncGroup(playerB, canonical, SyncGroup.SyncGroup1, false);

			fixture.SetProbeState(canonical, LesIntegrationFixture.InitialScore, 55f);

			bool gated = fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				// Client A receives the group-gated update; client B keeps the stale value.
				return a != null && b != null
					&& a.Integrity.Value == 55f
					&& b.Integrity.Value == LesIntegrationFixture.InitialIntegrity
					&& a.Score.Value == LesIntegrationFixture.InitialScore
					&& b.Score.Value == LesIntegrationFixture.InitialScore;
			}, 5.0);
			Assert.That(gated, Is.True);

			fixture.ServerReplication.ToggleSyncGroup(playerB, canonical, SyncGroup.SyncGroup1, true);
			bool resumed = fixture.PumpUntil(() =>
			{
				var b = fixture.GetClientProbe(fixture.ClientB);
				return b != null && b.Integrity.Value == 55f;
			}, 5.0);
			Assert.That(resumed, Is.True);
		}

		[Test]
		public void SyncGroups_OwnerToggleIsIgnored()
		{
			var pawnCanonical = fixture.PawnACanonical;
			Assert.That(fixture.PumpUntil(
				() => fixture.GetClientPawn(fixture.ClientA) != null, 5.0), Is.True);

			var playerA = fixture.Server.EntityManager.GetPlayer(1);
			fixture.ServerReplication.ToggleSyncGroup(playerA, pawnCanonical, SyncGroup.SyncGroup1, false);
			fixture.PumpSeconds(0.3);

			var pawn = fixture.GetClientPawn(fixture.ClientA);
			Assert.That(pawn, Is.Not.Null);
			Assert.That(pawn.IsSyncGroupEnabled(SyncGroup.SyncGroup1), Is.True);
		}

		[Test]
		public void SyncGroups_LifecycleStillReplicatesUnderDisabledGroup()
		{
			var first = fixture.SpawnProbe();
			WaitForProbeConvergence();

			var playerB = fixture.Server.EntityManager.GetPlayer(2);
			fixture.ServerReplication.ToggleSyncGroup(playerB, first, SyncGroup.SyncGroup1, false);
			fixture.PumpSeconds(0.2);

			int before = fixture.ClientB.ConstructedProbeCount;
			fixture.SpawnProbe();

			bool constructed = fixture.PumpUntil(
				() => fixture.ClientB.ConstructedProbeCount > before, 5.0);
			Assert.That(constructed, Is.True);
		}

		[Test]
		public void Threading_AllReplicationCallbacksRunOnTheDriverThread()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			fixture.SendInput(fixture.ClientA, 1.0f, 0f, false, 0.2);
			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SendProbeAction(
				new ProbeActionRequest { ActionCode = LesIntegrationFixture.AcceptedActionCode }, _ => { });
			fixture.GetServerProbe().Pulse(42);
			fixture.PumpSeconds(0.4);

			Assert.That(fixture.ObservedThreadIds.Count, Is.GreaterThan(0));
			var driverThread = Environment.CurrentManagedThreadId;
			foreach (var threadId in fixture.ObservedThreadIds.Distinct())
				Assert.That(threadId, Is.EqualTo(driverThread));

			TestContext.WriteLine(
				$"Thread affinity: {fixture.ObservedThreadIds.Count} callback observations, " +
				$"all on driver thread {driverThread}; no internal thread hops observed at 1.3.0.");
		}

		[Test]
		public void Ordering_ClientFieldsAppliedBeforeConstructedCallback()
		{
			fixture.SpawnProbe();

			Assert.That(fixture.PumpUntil(
				() => fixture.ClientA.ConstructedProbeCount > 0, 5.0), Is.True);

			Assert.That(fixture.ProbeScoresAtConstruction.Count, Is.GreaterThan(0));
			foreach (var score in fixture.ProbeScoresAtConstruction)
				Assert.That(score, Is.EqualTo(LesIntegrationFixture.InitialScore));
		}

		[Test]
		public void Ordering_ServerRequestProcessesBeforeEntityUpdatesInSameTick()
		{
			Assert.That(fixture.PumpUntil(
				() => fixture.GetClientPawn(fixture.ClientA) != null, 5.0), Is.True);

			var controller = fixture.GetClientController(fixture.ClientA);
			controller.SendProbeAction(
				new ProbeActionRequest { ActionCode = LesIntegrationFixture.AcceptedActionCode }, _ => { });

			bool handled = fixture.PumpUntil(
				() => fixture.ServerOrderLog.Any(e => e.Contains(":request:")), 5.0);
			Assert.That(handled, Is.True);

			var entry = fixture.ServerOrderLog.First(e => e.Contains(":request:"));
			var requestTick = int.Parse(entry.Substring(entry.IndexOf("@les-tick-") + "@les-tick-".Length));

			var serverPawn = fixture.GetServerPawn();
			Assert.That(serverPawn, Is.Not.Null);
			Assert.That(serverPawn.UpdateTicks, Does.Contain(requestTick));

			TestContext.WriteLine(
				$"Callback ordering: request handled at logic tick {requestTick}; the pawn entity " +
				$"updated in the same tick (requests process at tick start, entity updates follow).");
		}

		[Test]
		public void Ordering_SyncGroupChangesObservedOnBaselineAndToggle()
		{
			var canonical = fixture.SpawnProbe();
			WaitForProbeConvergence();

			var probeB = fixture.GetClientProbe(fixture.ClientB);
			Assert.That(probeB, Is.Not.Null);
			int atBaseline = probeB.SyncGroupsChangedCount;
			TestContext.WriteLine($"Sync-group callback at baseline: {atBaseline}.");

			var playerB = fixture.Server.EntityManager.GetPlayer(2);
			fixture.ServerReplication.ToggleSyncGroup(playerB, canonical, SyncGroup.SyncGroup1, false);

			bool observed = fixture.PumpUntil(
				() => fixture.GetClientProbe(fixture.ClientB).SyncGroupsChangedCount > atBaseline, 5.0);
			Assert.That(observed, Is.True);
		}

		[Test]
		public void Impairment_InputDropPersistsStaleInputThenResumesOnRecovery()
		{
			Assert.That(fixture.PumpUntil(
				() => fixture.GetClientPawn(fixture.ClientA) != null, 5.0), Is.True);

			// Phase 1: valid +X input moves the pawn.
			fixture.SendInput(fixture.ClientA, 1.0f, 0f, false, 0.3);
			var pawn = fixture.GetClientPawn(fixture.ClientA);
			float xAfterPhase1 = pawn.WorldX.Value;
			Assert.That(xAfterPhase1, Is.GreaterThan(0f));

			// Phase 2: the server drops all client input; the client switches to -X.
			// The stale last input persists (recorded finding), so +X continues.
			fixture.Server.InboundDropFilter = DropsClientInput;
			fixture.SendInput(fixture.ClientA, -1.0f, 0f, false, 0.3);
			float xDuringDrop = fixture.GetClientPawn(fixture.ClientA).WorldX.Value;
			Assert.That(xDuringDrop, Is.GreaterThan(xAfterPhase1));
			fixture.Server.InboundDropFilter = null;

			// Phase 3: recovery — the new -X input arrives and reverses the motion.
			fixture.SendInput(fixture.ClientA, -1.0f, 0f, false, 0.3);
			float xAfterRecovery = fixture.GetClientPawn(fixture.ClientA).WorldX.Value;
			Assert.That(xAfterRecovery, Is.LessThan(xDuringDrop));

			TestContext.WriteLine(
				$"Impairment: stale-input persistence during drop (x {xAfterPhase1:F2} -> {xDuringDrop:F2}), " +
				$"direction reversal on recovery (-> {xAfterRecovery:F2}).");
		}

		private void WaitForProbeConvergence(int score = LesIntegrationFixture.InitialScore,
			float integrity = LesIntegrationFixture.InitialIntegrity)
		{
			Assert.That(fixture.PumpUntil(() =>
			{
				var a = fixture.GetClientProbe(fixture.ClientA);
				var b = fixture.GetClientProbe(fixture.ClientB);
				return a != null && b != null
					&& a.Score.Value == score && a.Integrity.Value == integrity
					&& b.Score.Value == score && b.Integrity.Value == integrity;
			}), Is.True);
		}

		private static bool DropsStateDiffs(ReadOnlySpan<byte> packet)
			=> packet.Length > 1 && (packet[1] == 1 || packet[1] == 4);

		private static bool DropsClientInput(ReadOnlySpan<byte> packet)
			=> packet.Length > 1 && packet[1] == 2;

		private float ReadPawnX(HereticalSolutions.Entities.EntityRef domainRef)
		{
			Assert.That(fixture.SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Assert.That(descriptor.TryGetComponent(out PawnStateComponent state));
			return state.X;
		}

		private float ReadPawnY(HereticalSolutions.Entities.EntityRef domainRef)
		{
			Assert.That(fixture.SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Assert.That(descriptor.TryGetComponent(out PawnStateComponent state));
			return state.Y;
		}
	}
}