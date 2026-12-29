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
	/// The dynamic-catalog network proof over real LES server and client
	/// sessions on loopback transport: runtime catalog updates deliver and apply
	/// on every client, new definitions become cataloged and replicable at
	/// runtime with server-assigned aliases, a client that missed updates fails
	/// honestly on the stale base version instead of substituting content and
	/// recovers through the full-catalog resync, non-public records are never
	/// dynamically cataloged, and a replication reference for a record the
	/// client's catalog does not carry fails honestly with nothing projected.
	/// </summary>
	public class FlyweightDynamicCatalogWireTests
	{
		private static bool SameHash(byte[] left, byte[] right)
		{
			if (left == null || right == null || left.Length != right.Length)
				return false;

			for (int i = 0; i < left.Length; i++)
			{
				if (left[i] != right[i])
					return false;
			}

			return true;
		}

		private static void SpawnVerifiedAnchors(FlyweightDynamicNetworkFixture fixture)
		{
			fixture.SpawnStaticAnchor();
			fixture.SpawnDynamicAnchor();

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.AnchorVerified && fixture.ClientB.AnchorVerified,
				5.0));

			Assert.IsNull(fixture.ClientA.AnchorVerificationFailure);
			Assert.IsNull(fixture.ClientB.AnchorVerificationFailure);
		}

		[Test]
		public void DCW1_RuntimeCatalogUpdate_DeliversAndAppliesOnEveryClient()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchors(fixture);

			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.UnitDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(6.5f),
				out var failure));
			Assert.IsNull(failure);

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.DynamicReceiver.CurrentVersion == fixture.DynamicPublisher.CurrentCatalogVersion &&
					fixture.ClientB.DynamicReceiver.CurrentVersion == fixture.DynamicPublisher.CurrentCatalogVersion,
				5.0));

			Assert.AreEqual(0, fixture.ClientA.DynamicReceiver.ManifestMismatchCount);
			Assert.AreEqual(0, fixture.ClientB.DynamicReceiver.ManifestMismatchCount);
			Assert.AreEqual(0, fixture.ClientA.DynamicReceiver.StaleUpdateCount);
			Assert.AreEqual(0, fixture.ClientB.DynamicReceiver.StaleUpdateCount);

			// The new revision's record is materialized on both clients at the
			// exact revision with the server's pinned content hash.
			Assert.IsTrue(fixture.ServerRegistry.TryResolve(FlyweightDynamicNetworkFixture.UnitDefinition, 2u, out var serverRef));
			Assert.IsTrue(fixture.ServerRegistry.TryResolve(serverRef, out var serverInfo));

			foreach (var client in new[] { fixture.ClientA, fixture.ClientB })
			{
				Assert.IsTrue(client.Registry.TryResolve(FlyweightDynamicNetworkFixture.UnitDefinition, 2u, out var materialized));
				Assert.IsTrue(client.Registry.TryResolve(materialized, out var info));
				Assert.IsTrue(SameHash(serverInfo.ContentHash, info.ContentHash));
			}
		}

		[Test]
		public void DCW2_NewDefinition_BecomesCatalogedAndReplicableAtRuntime()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchors(fixture);

			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.VeteranDefinition,
				new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(FlyweightDynamicNetworkFixture.StatsComponentId,
						new FlyweightStatsComponent { Speed = 9f, Footwear = 2, Armor = 4 }),
				},
				out var failure));
			Assert.IsNull(failure);

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.DynamicReceiver.CurrentVersion == fixture.DynamicPublisher.CurrentCatalogVersion &&
					fixture.ClientB.DynamicReceiver.CurrentVersion == fixture.DynamicPublisher.CurrentCatalogVersion,
				5.0));

			// The dynamically cataloged definition resolves through the dynamic
			// catalog on both clients — the exact record, hash-verified.
			foreach (var client in new[] { fixture.ClientA, fixture.ClientB })
			{
				Assert.IsTrue(client.DynamicReceiver.TryResolveBindingReference(2, out var record, out var resolveFailure));
				Assert.IsNull(resolveFailure);
				Assert.AreEqual(1u, record.Revision);
				Assert.IsTrue(client.Registry.TryResolve(record, out var info));
				Assert.AreEqual(FlyweightDynamicNetworkFixture.VeteranDefinition, info.DefinitionId);
				Assert.IsTrue(client.Registry.TryGetComponent<FlyweightStatsComponent>(record, FlyweightDynamicNetworkFixture.StatsComponentId, out var stats));
				Assert.AreEqual(9f, stats.Speed);
			}
		}

		[Test]
		public void DCW3_MissedUpdates_FailHonestlyOnStaleBaseVersion_AndResyncRecovers()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchors(fixture);

			// ClientB drops the state stream while the server publishes two
			// updates: ClientB misses both and its catalog stays at the baseline.
			fixture.ClientB.Session.InboundDropFilter = DropsStateDiffs;

			// The single-field anchor carrier delivers at most one update per
			// replication tick: publishes are paced so no update is overwritten
			// before the consuming clients apply it.
			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.UnitDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(6.5f),
				out _));
			fixture.PumpSeconds(0.2);
			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.UnitDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(7.5f),
				out _));
			fixture.PumpSeconds(0.2);

			fixture.ClientB.Session.InboundDropFilter = null;

			// A new update delivers a fresh delta: ClientA applies it on its
			// chained state; ClientB's receiver never reached the base version
			// the update extends, so it refuses honestly — no substitution, no
			// silent adoption.
			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.UnitDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(8.5f),
				out _));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.DynamicReceiver.CurrentVersion == fixture.DynamicPublisher.CurrentCatalogVersion,
				5.0));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientB.DynamicReceiver.StaleUpdateCount > 0,
				5.0));

			Assert.AreEqual(FlyweightDynamicNetworkFixture.CatalogVersion,
				fixture.ClientB.DynamicReceiver.CurrentVersion);
			Assert.AreEqual(1, fixture.ClientB.DynamicReceiver.EntryCount);
			Assert.AreEqual(0, fixture.ClientB.DynamicReceiver.UpdateAppliedCount);

			// The full-catalog resync recovers the stale receiver: the complete
			// catalog verifies and materializes through the chained path.
			Assert.IsTrue(fixture.WriteDynamicResync(out var resyncFailure));
			Assert.IsNull(resyncFailure);

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientB.DynamicReceiver.CurrentVersion == fixture.DynamicPublisher.CurrentCatalogVersion,
				5.0));

			Assert.AreEqual(1, fixture.ClientB.DynamicReceiver.ResyncAppliedCount);
			Assert.AreEqual(4, fixture.ClientB.DynamicReceiver.EntryCount);
			Assert.AreEqual(0, fixture.ClientB.DynamicReceiver.MaterializationFailureCount);

			Assert.IsTrue(fixture.ClientB.DynamicReceiver.TryResolveBindingReference(2, out var second, out _));
			Assert.IsTrue(fixture.ClientB.DynamicReceiver.TryResolveBindingReference(3, out var third, out _));
			Assert.IsTrue(fixture.ClientB.DynamicReceiver.TryResolveBindingReference(4, out var fourth, out _));
			Assert.AreEqual(2u, second.Revision);
			Assert.AreEqual(3u, third.Revision);
			Assert.AreEqual(4u, fourth.Revision);
		}

		[Test]
		public void DCW4_NonPublicRecord_IsNeverDynamicallyCatalogedNorDelivered()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchors(fixture);

			// The secret definition is published in the registries but not on
			// the public allow-list: dynamic publication is default-deny and
			// nothing is delivered.
			Assert.IsFalse(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.SecretDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(99f),
				out var failure));
			Assert.IsNotNull(failure);

			Assert.AreEqual(0, fixture.DynamicCatalogServer.LastWrittenSequence);
			Assert.AreEqual(FlyweightDynamicNetworkFixture.CatalogVersion,
				fixture.DynamicPublisher.CurrentCatalogVersion);

			fixture.PumpSeconds(0.2);

			Assert.AreEqual(FlyweightDynamicNetworkFixture.CatalogVersion,
				fixture.ClientA.DynamicReceiver.CurrentVersion);
			Assert.AreEqual(FlyweightDynamicNetworkFixture.CatalogVersion,
				fixture.ClientB.DynamicReceiver.CurrentVersion);
			Assert.AreEqual(1, fixture.ClientA.DynamicReceiver.EntryCount);
			Assert.AreEqual(1, fixture.ClientB.DynamicReceiver.EntryCount);
		}

		[Test]
		public void DCW5_ReplicationReferenceForUncatalogedRecord_FailsHonestlyWithNothingProjected()
		{
			using var fixture = new FlyweightDynamicNetworkFixture();
			SpawnVerifiedAnchors(fixture);

			// The server catalogs two new revisions while ClientB drops the
			// state stream: ClientA applies both; ClientB misses both and stays
			// at the baseline.
			fixture.ClientB.Session.InboundDropFilter = DropsStateDiffs;

			// The single-field anchor carrier delivers at most one update per
			// replication tick: publishes are paced so no update is overwritten
			// before the consuming clients apply it.
			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.UnitDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(6.5f),
				out _));
			fixture.PumpSeconds(0.2);
			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.UnitDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(7.5f),
				out _));
			fixture.PumpSeconds(0.2);

			fixture.ClientB.Session.InboundDropFilter = null;

			// A new update delivers a fresh delta: ClientB's receiver never
			// reached the base version it extends, so it stays stale.
			Assert.IsTrue(fixture.PublishDynamicRecord(
				FlyweightDynamicNetworkFixture.UnitDefinition,
				FlyweightDynamicNetworkFixture.BaselineComponents(8.5f),
				out _));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientB.DynamicReceiver.StaleUpdateCount > 0,
				5.0));

			// A replica bound to the second new revision references the dynamic
			// alias ClientB's stale catalog does not carry.
			Assert.IsTrue(fixture.ServerRegistry.TryResolve(FlyweightDynamicNetworkFixture.UnitDefinition, 3u, out var rev3));
			var canonical = fixture.SpawnDeviationReplica(rev3);

			fixture.PumpSeconds(0.5);

			// ClientA resolved and projected the dynamic alias; ClientB's
			// catalog is stale and its receiver lacks the alias: the reference
			// fails honestly and nothing is projected — no substitution.
			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.ProjectedReplicas.Count > 0,
				5.0));

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientB.ReplicaResolutionFailure != null,
				5.0));

			Assert.AreEqual(0, fixture.ClientB.ProjectedReplicas.Count);
			Assert.IsNotNull(fixture.ClientB.ReplicaResolutionFailure);

			foreach (var kvp in fixture.ClientA.ProjectedReplicas)
			{
				Assert.AreEqual(3, kvp.Value.Alias);
				Assert.AreEqual(3u, kvp.Value.Record.Revision);
			}
		}

		// LiteNetLib state-diff channels: the harness drops the state stream so
		// a client deterministically misses delivered updates.
		private static bool DropsStateDiffs(ReadOnlySpan<byte> packet)
			=> packet.Length > 1 && (packet[1] == 1 || packet[1] == 4);
	}
}