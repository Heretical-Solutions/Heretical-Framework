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
	/// The static-catalog network proof over real LES server and client sessions
	/// on loopback transport: the catalog manifest is verified at connection, a
	/// replicated binding's catalog alias resolves to the client's exact local
	/// record with the content hash verified, non-public records are never
	/// cataloged or replicated, unknown/missing/mismatched references fail
	/// honestly with no default substitution, the server's catalog is
	/// authoritative (a mismatched client catalog is never trusted), and the
	/// catalog reference rides the existing replication path while sync-group
	/// visibility still gates its own field.
	/// </summary>
	public class FlyweightCatalogWireTests
	{
		private static IntrinsicRegistry BuildRegistry(float speed)
		{
			var registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightStatsComponent>(FlyweightNetworkFixture.StatsComponentId, FlyweightNetworkFixture.OwningDomain);
			registry.Publish(FlyweightNetworkFixture.UnitDefinition, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(FlyweightNetworkFixture.StatsComponentId, new FlyweightStatsComponent { Speed = speed, Footwear = 1, Armor = 2 })
			});
			return registry;
		}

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

		#region Catalog verification at connection

		[Test]
		public void CC1_AnchorManifest_VerifiesAgainstClientCatalogAtConnection()
		{
			using var fixture = new FlyweightNetworkFixture();

			fixture.SpawnAnchor();

			bool verified = fixture.PumpUntil(
				() => fixture.ClientA.AnchorVerified && fixture.ClientB.AnchorVerified,
				5.0);

			Assert.That(verified, Is.True);
			Assert.IsTrue(fixture.ClientA.CatalogSync.IsCatalogVerified);
			Assert.IsTrue(fixture.ClientB.CatalogSync.IsCatalogVerified);
			Assert.AreEqual(0, fixture.ClientA.CatalogSync.ManifestMismatchCount);
			Assert.AreEqual(0, fixture.ClientA.CatalogSync.CatalogVersionMismatchCount);
			Assert.IsNull(fixture.ClientA.AnchorVerificationFailure);
		}

		#endregion

		#region Wire reference resolution against the catalog

		[Test]
		public void CC2_ReplicatedBinding_ResolvesToServersExactRecord()
		{
			using var fixture = new FlyweightNetworkFixture();
			fixture.SpawnAnchor();

			Assert.IsTrue(fixture.PumpUntil(() => fixture.ClientA.AnchorVerified, 5.0));

			var canonical = fixture.SpawnFlyweightReplica(fixture.UnitRecord, x: 1f, y: 2f);

			bool projected = fixture.PumpUntil(
				() => fixture.ClientA.Session.EntityManager.GetEntities<FlyweightReplicaEntity>().Any(),
				5.0);
			Assert.That(projected, Is.True);

			var replica = fixture.GetClientReplica(fixture.ClientA);
			Assert.IsNotNull(replica);

			var key = new LesNetworkEntityKey(replica.Id, replica.Version);
			Assert.IsTrue(fixture.ClientA.Projected.TryGetValue(key, out var projection));

			// The resolved record matches the server's record by exact definition
			// identity, revision, and pinned content hash.
			Assert.IsTrue(fixture.ClientA.Registry.TryResolve(projection.Record, out var resolvedInfo));
			Assert.AreEqual(FlyweightNetworkFixture.UnitDefinition, resolvedInfo.DefinitionId);
			Assert.AreEqual(fixture.UnitRecord.Revision, resolvedInfo.Revision);

			Assert.IsTrue(fixture.ServerRegistry.TryResolve(fixture.UnitRecord, out var serverInfo));
			Assert.IsTrue(SameHash(serverInfo.ContentHash, resolvedInfo.ContentHash));

			// The projection entity is bound to the exact resolved record.
			Assert.IsTrue(fixture.ClientA.Universe.TryGetMembership(projection.Canonical, FlyweightNetworkFixture.ProjectionDomainId, out var membership));
			var bindingState = fixture.ClientA.Bindings.GetBindingState(membership.DomainRef);
			Assert.AreEqual(EFlyweightBindingState.Valid, bindingState);
		}

		[Test]
		public void CC3_SuppressionMask_ReplicatesExactly()
		{
			using var fixture = new FlyweightNetworkFixture();
			fixture.SpawnAnchor();
			Assert.IsTrue(fixture.PumpUntil(() => fixture.ClientA.AnchorVerified, 5.0));

			var canonical = fixture.SpawnFlyweightReplica(fixture.UnitRecord, suppressStats: true);

			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Session.EntityManager.GetEntities<FlyweightReplicaEntity>().Any(),
				5.0));

			var serverReplica = fixture.GetServerEntity<FlyweightReplicaEntity>(canonical);
			var clientReplica = fixture.GetClientReplica(fixture.ClientA);

			Assert.IsNotNull(serverReplica);
			Assert.IsNotNull(clientReplica);
			Assert.AreEqual(serverReplica.SuppressionMask.Value, clientReplica.SuppressionMask.Value);
			Assert.AreNotEqual(0UL, clientReplica.SuppressionMask.Value);
		}

		#endregion

		#region Secret invariant: non-public records are never cataloged or replicated

		[Test]
		public void CC4_NonPublicRecord_IsNeverCatalogedNorReplicated()
		{
			using var fixture = new FlyweightNetworkFixture();

			// The secret record is published but not in the public allow-list, so
			// the catalog carries no entry for it and no alias ever resolves.
			Assert.IsFalse(fixture.Catalog.TryGetEntry(FlyweightNetworkFixture.SecretDefinition, fixture.SecretRecord.Revision, out _));

			int alias;
			string failure;
			bool resolved = fixture.CatalogServer.TryResolveAliasForRecord(
				fixture.ServerRegistry, fixture.SecretRecord, out alias, out failure);

			Assert.IsFalse(resolved);
			Assert.AreEqual(0, alias);
			Assert.IsNotNull(failure);
			StringAssert.Contains("Unit.Secret.Hidden", failure);
		}

		#endregion

		#region Honest failure: unknown / missing / mismatched catalog content

		[Test]
		public void CC5_UnknownAlias_FailsHonestlyWithNoDefault()
		{
			var registry = BuildRegistry(5.5f);
			var catalog = IntrinsicCatalogBuilder.Build(registry, new[] { FlyweightNetworkFixture.UnitDefinition }, FlyweightNetworkFixture.CatalogVersion);
			var sync = new LesFlyweightCatalogSync(catalog, registry);

			// Verify with the catalog's own manifest, then resolve an unknown alias.
			Assert.IsTrue(sync.VerifyCatalogManifest(
				catalog.SchemaVersion, catalog.Version, CatalogManifestHash.FromBytes(catalog.ManifestHash), out _));

			bool resolved = sync.TryResolveBindingReference(9999, out var record, out var failure);

			Assert.IsFalse(resolved);
			Assert.AreEqual(default(IntrinsicRef), record);
			Assert.AreEqual(1, sync.UnknownAliasCount);
			Assert.IsNotNull(failure);
		}

		[Test]
		public void CC6_MissingLocalRecord_FailsHonestly()
		{
			// The expected catalog carries the unit entry, but the client registry
			// never published that record.
			var catalogRegistry = BuildRegistry(5.5f);
			var catalog = IntrinsicCatalogBuilder.Build(catalogRegistry, new[] { FlyweightNetworkFixture.UnitDefinition }, FlyweightNetworkFixture.CatalogVersion);

			var emptyRegistry = new IntrinsicRegistry();
			emptyRegistry.RegisterComponent<FlyweightStatsComponent>(FlyweightNetworkFixture.StatsComponentId, FlyweightNetworkFixture.OwningDomain);

			var sync = new LesFlyweightCatalogSync(catalog, emptyRegistry);
			Assert.IsTrue(sync.VerifyCatalogManifest(
				catalog.SchemaVersion, catalog.Version, CatalogManifestHash.FromBytes(catalog.ManifestHash), out _));

			bool resolved = sync.TryResolveBindingReference(1, out var record, out var failure);

			Assert.IsFalse(resolved);
			Assert.AreEqual(default(IntrinsicRef), record);
			Assert.AreEqual(1, sync.RecordNotPublishedCount);
			Assert.IsNotNull(failure);
		}

		[Test]
		public void CC7_ContentHashMismatch_FailsHonestly()
		{
			// The expected catalog pins one content hash, but the client registry
			// holds different content at the same definition identity and revision.
			var catalogRegistry = BuildRegistry(5.5f);
			var catalog = IntrinsicCatalogBuilder.Build(catalogRegistry, new[] { FlyweightNetworkFixture.UnitDefinition }, FlyweightNetworkFixture.CatalogVersion);

			var divergentRegistry = BuildRegistry(99f);

			var sync = new LesFlyweightCatalogSync(catalog, divergentRegistry);
			Assert.IsTrue(sync.VerifyCatalogManifest(
				catalog.SchemaVersion, catalog.Version, CatalogManifestHash.FromBytes(catalog.ManifestHash), out _));

			bool resolved = sync.TryResolveBindingReference(1, out var record, out var failure);

			Assert.IsFalse(resolved);
			Assert.AreEqual(default(IntrinsicRef), record);
			Assert.AreEqual(1, sync.ContentHashMismatchCount);
			Assert.IsNotNull(failure);
		}

		#endregion

		#region Server-authoritative content + version mismatch

		[Test]
		public void CC8_CatalogVersionMismatch_IsRejectedAtConnection_NeverSubstituted()
		{
			// The client expects a different catalog version than the server
			// publishes; the server's manifest is authoritative and the client's
			// expected catalog is never trusted across the mismatch.
			var serverRegistry = BuildRegistry(5.5f);
			var serverCatalog = IntrinsicCatalogBuilder.Build(serverRegistry, new[] { FlyweightNetworkFixture.UnitDefinition }, FlyweightNetworkFixture.CatalogVersion);

			var clientRegistry = BuildRegistry(5.5f);
			var clientExpected = IntrinsicCatalogBuilder.Build(clientRegistry, new[] { FlyweightNetworkFixture.UnitDefinition }, FlyweightNetworkFixture.CatalogVersion + 1);
			var sync = new LesFlyweightCatalogSync(clientExpected, clientRegistry);

			bool verified = sync.VerifyCatalogManifest(
				serverCatalog.SchemaVersion, serverCatalog.Version,
				CatalogManifestHash.FromBytes(serverCatalog.ManifestHash),
				out var failure);

			Assert.IsFalse(verified);
			Assert.IsFalse(sync.IsCatalogVerified);
			Assert.AreEqual(1, sync.CatalogVersionMismatchCount);
			Assert.IsNotNull(failure);

			// While unverified, no reference resolves — no default substitution.
			Assert.IsFalse(sync.TryResolveBindingReference(1, out _, out _));
			Assert.AreEqual(1, sync.UnverifiedResolutionCount);
		}

		[Test]
		public void CC9_CatalogSchemaVersionMismatch_IsRejected()
		{
			var serverRegistry = BuildRegistry(5.5f);
			var serverCatalog = IntrinsicCatalogBuilder.Build(serverRegistry, new[] { FlyweightNetworkFixture.UnitDefinition }, FlyweightNetworkFixture.CatalogVersion);

			var clientRegistry = BuildRegistry(5.5f);
			var clientExpected = IntrinsicCatalogBuilder.Build(clientRegistry, new[] { FlyweightNetworkFixture.UnitDefinition }, FlyweightNetworkFixture.CatalogVersion);
			var sync = new LesFlyweightCatalogSync(clientExpected, clientRegistry);

			bool verified = sync.VerifyCatalogManifest(
				serverCatalog.SchemaVersion + 100, serverCatalog.Version,
				CatalogManifestHash.FromBytes(serverCatalog.ManifestHash),
				out _);

			Assert.IsFalse(verified);
			Assert.AreEqual(1, sync.SchemaVersionMismatchCount);
		}

		#endregion

		#region Sync-group composition (no whole-entity interest)

		[Test]
		public void CC10_CatalogReferenceRidesReplicationPath_GatedFieldStillGated()
		{
			using var fixture = new FlyweightNetworkFixture();
			fixture.SpawnAnchor();
			Assert.IsTrue(fixture.PumpUntil(() => fixture.ClientA.AnchorVerified && fixture.ClientB.AnchorVerified, 5.0));

			var canonical = fixture.SpawnFlyweightReplica(fixture.UnitRecord);

			// Both clients receive the ungated catalog reference at spawn.
			Assert.IsTrue(fixture.PumpUntil(
				() => fixture.ClientA.Session.EntityManager.GetEntities<FlyweightReplicaEntity>().Any()
					&& fixture.ClientB.Session.EntityManager.GetEntities<FlyweightReplicaEntity>().Any(),
				5.0));

			var replicaA = fixture.GetClientReplica(fixture.ClientA);
			var replicaB = fixture.GetClientReplica(fixture.ClientB);
			Assert.IsNotNull(replicaA);
			Assert.IsNotNull(replicaB);
			var initialAlias = replicaA.CatalogAlias.Value;
			Assert.AreEqual(replicaA.CatalogAlias.Value, replicaB.CatalogAlias.Value);

			// Disable the sync group for client B on this entity.
			var playerB = fixture.Server.EntityManager.GetPlayer(2);
			fixture.ServerReplication.ToggleSyncGroup(playerB, canonical, SyncGroup.SyncGroup1, false);

			// The server updates the gated field; A receives it, B keeps the stale value.
			fixture.SetReplicaGatedHealth(canonical, 250f);

			bool gated = fixture.PumpUntil(
				() => replicaA.GatedHealth.Value == 250f && replicaB.GatedHealth.Value == 100f,
				5.0);

			Assert.That(gated, Is.True);
			Assert.AreEqual(250f, replicaA.GatedHealth.Value);
			Assert.AreEqual(100f, replicaB.GatedHealth.Value);

			// The catalog reference is ungated: it still replicates to B (the
			// synced alias value arrived), while the gated field stayed stale.
			Assert.AreEqual(initialAlias, replicaB.CatalogAlias.Value);
		}

		#endregion
	}
}