using System;

using System.Collections.Generic;
using System.Text;

using NUnit.Framework;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// A tier discriminator for the decoder-coverage component.
	/// </summary>
	public enum DynamicTier : byte
	{
		Basic = 0,
		Rare = 1,
		Epic = 2,
	}

	/// <summary>
	/// A component exercising the built-in canonical encoding's string, enum,
	/// and nested-field paths: a dynamically cataloged record carrying it must
	/// decode, re-encode byte-identically, and materialize.
	/// </summary>
	public struct DynamicRichComponent
	{
		public string Name;
		public DynamicTier Tier;
		public int Power;
	}

	/// <summary>
	/// The dynamic intrinsic catalog at the contract and core level: the server
	/// publishes record revisions and new definitions at runtime and produces
	/// catalog updates with fresh server-assigned aliases; the update's canonical
	/// wire encoding round-trips; a receiver extends its shipped baseline catalog
	/// only through exact base-version chaining, verifies every update's manifest
	/// hash over the full catalog, and materializes each new entry's record from
	/// the canonical wire representation with content-hash validation. Stale,
	/// tampered, schema-mismatched, unknown-schema, divergent-content, and
	/// revision-gap updates all fail honestly with counted reasons — nothing is
	/// substituted, nothing is silently dropped, and a full-catalog resync
	/// recovers a stale receiver idempotently. Non-public records are never
	/// dynamically cataloged (default-deny), and payload-policy content is
	/// refused because a receiver cannot materialize it without a decode
	/// contract.
	/// </summary>
	public class FlyweightDynamicCatalogTests
	{
		private const uint StatsId = 1;
		private const uint RichId = 2;
		private const uint LoadoutId = 3;

		private const string Domain = "FlyweightDynamicCatalogDomain";

		private const uint CatalogVersion = 7;

		private IntrinsicDefinitionId unit;
		private IntrinsicDefinitionId veteran;
		private IntrinsicDefinitionId secret;

		private IntrinsicRegistry serverRegistry;
		private IntrinsicRegistry clientRegistry;
		private IntrinsicCatalog baselineCatalog;
		private IntrinsicDynamicCatalogPublisher publisher;
		private IntrinsicDynamicCatalogReceiver receiver;

		[SetUp]
		public void SetUp()
		{
			unit = new IntrinsicDefinitionId("Unit.Orc.Grunt");
			veteran = new IntrinsicDefinitionId("Unit.Orc.Veteran");
			secret = new IntrinsicDefinitionId("Unit.Secret.Hidden");

			serverRegistry = new IntrinsicRegistry();
			serverRegistry.RegisterComponent<CatalogStatsConfig>(StatsId, Domain);
			serverRegistry.RegisterComponent<DynamicRichComponent>(RichId, Domain);
			serverRegistry.RegisterComponent<CatalogLoadout>(LoadoutId, Domain, new CatalogLoadoutPolicy());

			clientRegistry = new IntrinsicRegistry();
			clientRegistry.RegisterComponent<CatalogStatsConfig>(StatsId, Domain);
			clientRegistry.RegisterComponent<DynamicRichComponent>(RichId, Domain);
			clientRegistry.RegisterComponent<CatalogLoadout>(LoadoutId, Domain, new CatalogLoadoutPolicy());

			serverRegistry.Publish(unit, StatsComponents(5.5f));
			clientRegistry.Publish(unit, StatsComponents(5.5f));

			baselineCatalog = IntrinsicCatalogBuilder.Build(
				serverRegistry, new[] { unit }, CatalogVersion);

			publisher = new IntrinsicDynamicCatalogPublisher(
				serverRegistry,
				baselineCatalog,
				new[] { unit, veteran });

			receiver = new IntrinsicDynamicCatalogReceiver(baselineCatalog, clientRegistry);
		}

		private static List<IntrinsicComponentEntry> StatsComponents(float speed) =>
			new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsId, new CatalogStatsConfig { Speed = speed, Footwear = 1, Armor = 2 })
			};

		private static List<IntrinsicComponentEntry> RichComponents(string name, DynamicTier tier, int power) =>
			new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(RichId, new DynamicRichComponent { Name = name, Tier = tier, Power = power })
			};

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

		#region Update contract: canonical wire encoding and validation

		[Test]
		public void DCU1_DeltaUpdate_WireEncodingRoundTrips()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out _));

			var wire = update.GetWireBytes();
			Assert.IsTrue(IntrinsicCatalogUpdate.TryFromWireBytes(wire, out var decoded, out var failure));
			Assert.IsNull(failure);

			Assert.AreEqual(update.SchemaVersion, decoded.SchemaVersion);
			Assert.AreEqual(update.BaseVersion, decoded.BaseVersion);
			Assert.AreEqual(update.Version, decoded.Version);
			Assert.AreEqual(update.IsFullCatalog, decoded.IsFullCatalog);
			Assert.AreEqual(update.Count, decoded.Count);
			Assert.IsTrue(SameHash(update.ManifestHash, decoded.ManifestHash));

			Assert.AreEqual(update.Entries[0].Alias, decoded.Entries[0].Alias);
			Assert.AreEqual(update.Entries[0].DefinitionId, decoded.Entries[0].DefinitionId);
			Assert.AreEqual(update.Entries[0].Revision, decoded.Entries[0].Revision);
			Assert.IsTrue(SameHash(update.Entries[0].ContentHash, decoded.Entries[0].ContentHash));

			for (int i = 0; i < update.Entries[0].WireRepresentation.Length; i++)
			{
				Assert.IsTrue(SameHash(
					update.Entries[0].WireRepresentation[i],
					decoded.Entries[0].WireRepresentation[i]));
			}
		}

		[Test]
		public void DCU2_DeltaUpdate_TruncatedWire_FailsHonestly()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out _));

			var wire = update.GetWireBytes();
			var truncated = new byte[wire.Length / 2];
			Array.Copy(wire, truncated, truncated.Length);

			Assert.IsFalse(IntrinsicCatalogUpdate.TryFromWireBytes(truncated, out var decoded, out var failure));
			Assert.IsNull(decoded);
			Assert.IsNotNull(failure);
		}

		[Test]
		public void DCU3_DeltaUpdate_TrailingBytes_FailsHonestly()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out _));

			var wire = update.GetWireBytes();
			var withTrailer = new byte[wire.Length + 4];
			Array.Copy(wire, withTrailer, wire.Length);

			Assert.IsFalse(IntrinsicCatalogUpdate.TryFromWireBytes(withTrailer, out var decoded, out var failure));
			Assert.IsNull(decoded);
			Assert.IsNotNull(failure);
		}

		[Test]
		public void DCU4_UpdateValidation_RejectsInvalidChainingAndDuplicates()
		{
			var entry = baselineCatalog.Entries[0];

			Assert.Throws<ArgumentException>(() => new IntrinsicCatalogUpdate(
				1, 8, 8, new[] { entry }, new byte[32], false));

			Assert.Throws<ArgumentException>(() => new IntrinsicCatalogUpdate(
				1, 9, 8, new[] { entry }, new byte[32], false));

			Assert.Throws<ArgumentException>(() => new IntrinsicCatalogUpdate(
				1, 1, 8, new[] { entry }, new byte[32], true));

			Assert.Throws<ArgumentException>(() => new IntrinsicCatalogUpdate(
				1, 1, 8, new[] { entry, entry }, new byte[32], false));
		}

		#endregion

		#region Server-authoritative dynamic publication

		[Test]
		public void DCP1_NewRevision_IsCatalogedWithFreshAliasPreservingExisting()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out _));

			Assert.IsFalse(update.IsFullCatalog);
			Assert.AreEqual(CatalogVersion, update.BaseVersion);
			Assert.AreEqual(CatalogVersion + 1, update.Version);
			Assert.AreEqual(1, update.Count);
			Assert.AreEqual(unit, update.Entries[0].DefinitionId);
			Assert.AreEqual(2u, update.Entries[0].Revision);

			// The baseline entry keeps alias 1; the new entry receives the next
			// fresh alias — existing aliases are never renegotiated.
			Assert.AreEqual(2, update.Entries[0].Alias);
			Assert.AreEqual(CatalogVersion + 1, publisher.CurrentCatalogVersion);
			Assert.AreEqual(2, publisher.EntryCount);
		}

		[Test]
		public void DCP2_NewDefinition_IsCatalogedWithFreshAlias()
		{
			Assert.IsTrue(publisher.TryPublishRecord(veteran, RichComponents("Veteran", DynamicTier.Epic, 90), out var update, out _));

			Assert.AreEqual(veteran, update.Entries[0].DefinitionId);
			Assert.AreEqual(1u, update.Entries[0].Revision);
			Assert.AreEqual(2, update.Entries[0].Alias);
		}

		[Test]
		public void DCP3_NonPublicDefinition_IsRefusedDefaultDeny()
		{
			Assert.IsFalse(publisher.TryPublishRecord(secret, StatsComponents(99f), out var update, out var failure));
			Assert.IsNull(update);
			Assert.IsNotNull(failure);
			Assert.AreEqual(CatalogVersion, publisher.CurrentCatalogVersion);
			Assert.AreEqual(1, publisher.EntryCount);
		}

		[Test]
		public void DCP4_PayloadPolicyComponent_IsRefused()
		{
			Assert.IsFalse(publisher.TryPublishRecord(veteran, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, new CatalogLoadout { Items = new List<string> { "sword" } })
			}, out var update, out var failure));
			Assert.IsNull(update);
			Assert.IsNotNull(failure);
			Assert.AreEqual(CatalogVersion, publisher.CurrentCatalogVersion);
		}

		[Test]
		public void DCP5_UnknownComponentSchema_IsRefused()
		{
			Assert.IsFalse(publisher.TryPublishRecord(veteran, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(99u, 42)
			}, out var update, out var failure));
			Assert.IsNull(update);
			Assert.IsNotNull(failure);
			Assert.AreEqual(CatalogVersion, publisher.CurrentCatalogVersion);
		}

		[Test]
		public void DCP6_RecordWireBound_IsEnforced()
		{
			var bounded = new IntrinsicDynamicCatalogPublisher(
				serverRegistry,
				baselineCatalog,
				new[] { unit, veteran },
				maxRecordWireBytes: 8);

			Assert.IsFalse(bounded.TryPublishRecord(veteran, RichComponents("Veteran", DynamicTier.Epic, 90), out var update, out var failure));
			Assert.IsNull(update);
			Assert.IsNotNull(failure);
			Assert.AreEqual(CatalogVersion, bounded.CurrentCatalogVersion);
		}

		[Test]
		public void DCP7_CatalogEntryBound_IsEnforced()
		{
			var bounded = new IntrinsicDynamicCatalogPublisher(
				serverRegistry,
				baselineCatalog,
				new[] { unit, veteran },
				maxCatalogEntries: 1);

			Assert.IsFalse(bounded.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out var failure));
			Assert.IsNull(update);
			Assert.IsNotNull(failure);
			Assert.AreEqual(CatalogVersion, bounded.CurrentCatalogVersion);
		}

		[Test]
		public void DCP8_FullResync_CarriesCompleteCatalogAtCurrentVersion()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out _, out _));
			Assert.IsTrue(publisher.TryPublishRecord(veteran, RichComponents("Veteran", DynamicTier.Epic, 90), out _, out _));

			Assert.IsTrue(publisher.TryCreateFullResync(out var resync, out _));
			Assert.IsTrue(resync.IsFullCatalog);
			Assert.AreEqual(IntrinsicCatalogUpdate.UnchainedBaseVersion, resync.BaseVersion);
			Assert.AreEqual(publisher.CurrentCatalogVersion, resync.Version);
			Assert.AreEqual(3, resync.Count);

			var aliases = new List<int>();
			for (int i = 0; i < resync.Count; i++)
				aliases.Add(resync.Entries[i].Alias);
			aliases.Sort();
			Assert.That(aliases, Is.EquivalentTo(new[] { 1, 2, 3 }));
		}

		#endregion

		#region Receiver application and honest negotiation

		[Test]
		public void DCR1_DeltaUpdate_AdvancesCatalogAndMaterializesRecord()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out _));

			Assert.IsTrue(receiver.TryApplyUpdate(update, out var failure));
			Assert.IsNull(failure);

			Assert.AreEqual(CatalogVersion + 1, receiver.CurrentVersion);
			Assert.AreEqual(2, receiver.EntryCount);
			Assert.AreEqual(1, receiver.UpdateAppliedCount);

			// The new entry's record is materialized in the client registry at
			// the exact revision with the pinned content hash.
			Assert.IsTrue(clientRegistry.TryResolve(unit, 2u, out var materialized));
			Assert.IsTrue(clientRegistry.TryResolve(materialized, out var info));
			Assert.IsTrue(SameHash(info.ContentHash, update.Entries[0].ContentHash));

			// The binding reference resolves through the dynamic catalog.
			Assert.IsTrue(receiver.TryResolveBindingReference(2, out var record, out _));
			Assert.AreEqual(2u, record.Revision);
			Assert.AreEqual(0, receiver.ContentHashMismatchCount);
			Assert.AreEqual(0, receiver.RecordNotPublishedCount);
		}

		[Test]
		public void DCR2_NewDefinitionRecord_IsPublishedAtFirstRevision()
		{
			Assert.IsTrue(publisher.TryPublishRecord(veteran, RichComponents("Veteran", DynamicTier.Epic, 90), out var update, out _));

			Assert.IsTrue(receiver.TryApplyUpdate(update, out var failure));
			Assert.IsNull(failure);

			Assert.IsTrue(clientRegistry.TryResolve(veteran, 1u, out var materialized));
			Assert.IsTrue(receiver.TryResolveBindingReference(2, out var record, out _));
			Assert.AreEqual(1u, record.Revision);
		}

		[Test]
		public void DCR3_StaleDelta_IsRefusedWithoutSubstitution()
		{
			// The server advances twice; a receiver that never saw the first
			// update is stale and must be refused — never silently adopted.
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var first, out _));
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(7.5f), out var second, out _));

			Assert.IsFalse(receiver.TryApplyUpdate(second, out var failure));
			Assert.IsNotNull(failure);
			Assert.AreEqual(1, receiver.StaleUpdateCount);
			Assert.AreEqual(CatalogVersion, receiver.CurrentVersion);
			Assert.AreEqual(1, receiver.EntryCount);
			Assert.AreEqual(0, receiver.UpdateAppliedCount);

			// The chained delta still applies to the receiver at the base version.
			Assert.IsTrue(receiver.TryApplyUpdate(first, out _));
			Assert.AreEqual(CatalogVersion + 1, receiver.CurrentVersion);
		}

		[Test]
		public void DCR4_Resync_RecoversStaleReceiverIdempotently()
		{
			// The server advances twice; the receiver misses both, then applies
			// the full resync: both records materialize through the chained
			// publish path, and re-delivering an already-published record is an
			// idempotent no-op while the content hash matches.
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out _, out _));
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(7.5f), out _, out _));

			Assert.IsTrue(publisher.TryCreateFullResync(out var resync, out _));
			Assert.IsTrue(receiver.TryApplyUpdate(resync, out var failure));
			Assert.IsNull(failure);

			Assert.AreEqual(publisher.CurrentCatalogVersion, receiver.CurrentVersion);
			Assert.AreEqual(3, receiver.EntryCount);
			Assert.AreEqual(1, receiver.ResyncAppliedCount);
			Assert.AreEqual(0, receiver.MaterializationFailureCount);

			Assert.IsTrue(clientRegistry.TryResolve(unit, 2u, out _));
			Assert.IsTrue(clientRegistry.TryResolve(unit, 3u, out _));

			// Applying the same resync again does not double-publish: the
			// already-published records verify against their pinned hashes.
			Assert.IsTrue(receiver.TryApplyUpdate(resync, out _));
			Assert.IsFalse(clientRegistry.TryResolve(unit, 4u, out _));
			Assert.AreEqual(0, receiver.ContentDivergenceCount);
		}

		[Test]
		public void DCR5_ResyncVersionRegression_IsRefused()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var first, out _));
			Assert.IsTrue(receiver.TryApplyUpdate(first, out _));

			var staleResync = new IntrinsicCatalogUpdate(
				1,
				IntrinsicCatalogUpdate.UnchainedBaseVersion,
				CatalogVersion,
				baselineCatalog.Entries,
				baselineCatalog.ManifestHash,
				true);

			Assert.IsFalse(receiver.TryApplyUpdate(staleResync, out var failure));
			Assert.IsNotNull(failure);
			Assert.AreEqual(CatalogVersion + 1, receiver.CurrentVersion);
			Assert.AreEqual(0, receiver.ResyncAppliedCount);
		}

		[Test]
		public void DCR6_TamperedUpdate_IsRefusedByManifest()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out _));

			// Tamper the entry's wire representation while keeping the update's
			// original manifest hash: the receiver recomputes the manifest over
			// the full catalog and must reject the mismatch.
			var tamperedWire = (byte[])update.Entries[0].WireRepresentation[0].Clone();
			tamperedWire[0] ^= 0xFF;

			var tamperedEntry = new IntrinsicCatalogEntry(
				update.Entries[0].Alias,
				update.Entries[0].DefinitionId,
				update.Entries[0].Revision,
				update.Entries[0].ContentHash,
				update.Entries[0].ComponentIds,
				update.Entries[0].ComponentOrdinals,
				update.Entries[0].OwningDomain,
				new[] { tamperedWire });

			var tampered = new IntrinsicCatalogUpdate(
				update.SchemaVersion,
				update.BaseVersion,
				update.Version,
				new[] { tamperedEntry },
				update.ManifestHash,
				false);

			Assert.IsFalse(receiver.TryApplyUpdate(tampered, out var failure));
			Assert.IsNotNull(failure);
			Assert.AreEqual(1, receiver.ManifestMismatchCount);
			Assert.AreEqual(CatalogVersion, receiver.CurrentVersion);
			Assert.AreEqual(0, receiver.UpdateAppliedCount);
		}

		[Test]
		public void DCR7_SchemaVersionMismatch_IsRefused()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var update, out _));

			var wrongSchema = new IntrinsicCatalogUpdate(
				update.SchemaVersion + 1,
				update.BaseVersion,
				update.Version,
				update.Entries,
				update.ManifestHash,
				false);

			Assert.IsFalse(receiver.TryApplyUpdate(wrongSchema, out var failure));
			Assert.IsNotNull(failure);
			Assert.AreEqual(1, receiver.SchemaVersionMismatchCount);
			Assert.AreEqual(CatalogVersion, receiver.CurrentVersion);
		}

		[Test]
		public void DCR8_UnknownComponentSchema_IsRefused()
		{
			// The client registry does not carry the rich component: an entry
			// referencing it fails honestly instead of substituting content.
			var thinRegistry = new IntrinsicRegistry();
			thinRegistry.RegisterComponent<CatalogStatsConfig>(StatsId, Domain);
			thinRegistry.Publish(unit, StatsComponents(5.5f));

			var thinBaseline = IntrinsicCatalogBuilder.Build(serverRegistry, new[] { unit }, CatalogVersion);
			var thinReceiver = new IntrinsicDynamicCatalogReceiver(thinBaseline, thinRegistry);

			Assert.IsTrue(publisher.TryPublishRecord(veteran, RichComponents("Veteran", DynamicTier.Epic, 90), out var update, out _));

			Assert.IsFalse(thinReceiver.TryApplyUpdate(update, out var failure));
			Assert.IsNotNull(failure);
			Assert.AreEqual(1, thinReceiver.UnknownSchemaCount);
			Assert.AreEqual(CatalogVersion, thinReceiver.CurrentVersion);
			Assert.AreEqual(0, thinReceiver.UpdateAppliedCount);
		}

		[Test]
		public void DCR9_ShippedContentDivergence_IsRefused()
		{
			// The client ships a different revision-1 content than the server:
			// the resync re-delivers it, the already-published record's pinned
			// hash diverges, and application fails honestly.
			var divergentRegistry = new IntrinsicRegistry();
			divergentRegistry.RegisterComponent<CatalogStatsConfig>(StatsId, Domain);
			divergentRegistry.Publish(unit, StatsComponents(99f));

			var divergentBaseline = IntrinsicCatalogBuilder.Build(divergentRegistry, new[] { unit }, CatalogVersion);
			var divergentReceiver = new IntrinsicDynamicCatalogReceiver(divergentBaseline, divergentRegistry);

			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var delta, out _));
			Assert.IsTrue(publisher.TryCreateFullResync(out var resync, out _));

			Assert.IsFalse(divergentReceiver.TryApplyUpdate(resync, out var failure));
			Assert.IsNotNull(failure);
			Assert.AreEqual(1, divergentReceiver.ContentDivergenceCount);
			Assert.AreEqual(CatalogVersion, divergentReceiver.CurrentVersion);
			Assert.AreEqual(0, divergentReceiver.ResyncAppliedCount);
		}

		[Test]
		public void DCR10_RevisionGap_IsRefusedByRevisionChainValidation()
		{
			// The server publishes revisions 2 and 3; a hand-built update pins
			// revision 3 while the receiver's registry still holds only revision
			// 1 — the chained publish path yields revision 2, diverging from the
			// pinned revision, and application fails honestly.
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out _, out _));
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(7.5f), out var third, out _));

			var rev3Entry = third.Entries[0];

			var combined = new List<IntrinsicCatalogEntry> { baselineCatalog.Entries[0], rev3Entry };
			var manifest = IntrinsicCatalog.ComputeManifestHash(1, CatalogVersion + 1, combined);

			var gapUpdate = new IntrinsicCatalogUpdate(
				1,
				CatalogVersion,
				CatalogVersion + 1,
				new[] { rev3Entry },
				manifest,
				false);

			Assert.IsFalse(receiver.TryApplyUpdate(gapUpdate, out var failure));
			Assert.IsNotNull(failure);
			Assert.AreEqual(1, receiver.RevisionChainDivergenceCount);
			Assert.AreEqual(CatalogVersion, receiver.CurrentVersion);
			Assert.AreEqual(0, receiver.UpdateAppliedCount);
		}

		#endregion

		#region Decoder coverage through materialization

		[Test]
		public void DCD1_StringEnumAndStructFields_RoundTripThroughMaterialization()
		{
			// The rich component exercises the built-in encoding's string, enum,
			// and nested-field paths: the receiver decodes it, re-encodes
			// byte-identically, and materializes the record at the pinned hash.
			Assert.IsTrue(publisher.TryPublishRecord(veteran, RichComponents("Grunt Commander", DynamicTier.Epic, 90), out var update, out _));

			Assert.IsTrue(receiver.TryApplyUpdate(update, out var failure));
			Assert.IsNull(failure);
			Assert.AreEqual(0, receiver.MaterializationFailureCount);

			Assert.IsTrue(receiver.TryResolveBindingReference(2, out var record, out _));
			Assert.IsTrue(clientRegistry.TryGetComponent<DynamicRichComponent>(record, RichId, out var value));
			Assert.AreEqual("Grunt Commander", value.Name);
			Assert.AreEqual(DynamicTier.Epic, value.Tier);
			Assert.AreEqual(90, value.Power);
		}

		[Test]
		public void DCD2_MultipleRevisionsOfOneDefinition_KeepAliasesAndChainedRevisions()
		{
			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(6.5f), out var second, out _));
			Assert.IsTrue(receiver.TryApplyUpdate(second, out _));

			Assert.IsTrue(publisher.TryPublishRecord(unit, StatsComponents(7.5f), out var third, out _));
			Assert.IsTrue(receiver.TryApplyUpdate(third, out _));

			Assert.AreEqual(CatalogVersion + 2, receiver.CurrentVersion);
			Assert.AreEqual(3, receiver.EntryCount);

			// Both new revisions resolve through their own aliases, and the
			// baseline entry's alias is untouched.
			Assert.IsTrue(receiver.TryResolveBindingReference(2, out var secondRecord, out _));
			Assert.IsTrue(receiver.TryResolveBindingReference(3, out var thirdRecord, out _));
			Assert.AreEqual(2u, secondRecord.Revision);
			Assert.AreEqual(3u, thirdRecord.Revision);

			Assert.IsTrue(receiver.TryResolveBindingReference(1, out var baselineRecord, out _));
			Assert.AreEqual(1u, baselineRecord.Revision);
		}

		#endregion
	}
}