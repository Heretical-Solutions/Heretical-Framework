using System;

using System.Collections.Generic;
using System.Text;

using NUnit.Framework;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// A small built-in (value-type) intrinsic component for catalog tests.
	/// </summary>
	public struct CatalogStatsConfig
	{
		public float Speed;
		public int Footwear;
		public int Armor;
	}

	/// <summary>
	/// A reference-typed intrinsic payload for catalog tests, accepted only
	/// through a policy.
	/// </summary>
	public sealed class CatalogLoadout
	{
		public List<string> Items = new List<string>();
	}

	/// <summary>
	/// The deep-freeze/canonicalization policy for <see cref="CatalogLoadout"/>:
	/// the canonical encoding is the deterministic length-prefixed UTF-8 of every
	/// item, so equal content always produces equal bytes.
	/// </summary>
	public sealed class CatalogLoadoutPolicy : IFlyweightPayloadPolicy
	{
		public object Freeze(object payload)
		{
			var source = (CatalogLoadout)payload;
			return new CatalogLoadout { Items = new List<string>(source.Items) };
		}

		public byte[] GetCanonicalBytes(object payload)
		{
			var loadout = (CatalogLoadout)payload;
			var bytes = new List<byte>();
			foreach (var item in loadout.Items)
			{
				var itemBytes = Encoding.UTF8.GetBytes(item);
				bytes.AddRange(BitConverter.GetBytes(itemBytes.Length));
				bytes.AddRange(itemBytes);
			}

			return bytes.ToArray();
		}
	}

	/// <summary>
	/// The static public intrinsic catalog and its builder: published public
	/// records are cataloged by exact definition identity, revision, and pinned
	/// content hash with their component schema and canonical wire
	/// representation; non-public records are never cataloged (default-deny);
	/// aliases are deterministic and unique; the manifest hash is sensitive to
	/// version and content; duplicate aliases and duplicate identities are
	/// rejected; and lookups resolve by alias and by exact identity with no
	/// "latest by name" substitution.
	/// </summary>
	public class FlyweightCatalogTests
	{
		private const uint StatsId = 1;
		private const uint LoadoutId = 2;

		private const string Domain = "FlyweightCatalogDomain";

		private const uint CatalogVersion = 7;

		private IntrinsicRegistry registry;

		private IntrinsicDefinitionId unit;
		private IntrinsicDefinitionId vehicle;
		private IntrinsicDefinitionId secret;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<CatalogStatsConfig>(StatsId, Domain);
			registry.RegisterComponent<CatalogLoadout>(LoadoutId, Domain, new CatalogLoadoutPolicy());

			unit = new IntrinsicDefinitionId("Unit.Orc.Grunt");
			vehicle = new IntrinsicDefinitionId("Unit.Vehicle.Warrior");
			secret = new IntrinsicDefinitionId("Unit.Secret.Hidden");
		}

		private IntrinsicRef PublishUnit(float speed, int footwear = 1, int armor = 2)
		{
			return registry.Publish(unit, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsId, new CatalogStatsConfig { Speed = speed, Footwear = footwear, Armor = armor })
			});
		}

		private IntrinsicRef PublishUnitRevision(float speed, int footwear = 1, int armor = 2)
		{
			return registry.PublishRevision(unit, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsId, new CatalogStatsConfig { Speed = speed, Footwear = footwear, Armor = armor })
			});
		}

		private IntrinsicRef PublishVehicle(params string[] loadout)
		{
			return registry.Publish(vehicle, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, new CatalogLoadout { Items = new List<string>(loadout) })
			});
		}

		private IntrinsicRef PublishSecret()
		{
			return registry.Publish(secret, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsId, new CatalogStatsConfig { Speed = 99f, Footwear = 99, Armor = 99 })
			});
		}

		private static IntrinsicCatalog BuildCatalog(IntrinsicRegistry registry, params IntrinsicDefinitionId[] publicDefinitions)
		{
			return IntrinsicCatalogBuilder.Build(registry, publicDefinitions, CatalogVersion);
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

		#region Public cataloging by identity and content hash

		[Test]
		public void CC1_BuildCatalog_CatalogsPublicRecordsByIdentityAndContentHash()
		{
			var unitRef = PublishUnit(5.5f);
			var vehicleRef = PublishVehicle("Sword", "Shield");

			var catalog = BuildCatalog(registry, unit, vehicle);

			Assert.AreEqual(2, catalog.Count);
			Assert.AreEqual(IntrinsicCatalog.CurrentSchemaVersion, catalog.SchemaVersion);
			Assert.AreEqual(CatalogVersion, catalog.Version);
			Assert.IsNotNull(catalog.ManifestHash);
			Assert.AreEqual(32, catalog.ManifestHash.Length);

			// The unit entry carries the exact definition, revision, and pinned hash.
			Assert.IsTrue(catalog.TryGetEntry(unit, unitRef.Revision, out var unitEntry));
			Assert.AreEqual(unit, unitEntry.DefinitionId);
			Assert.AreEqual(unitRef.Revision, unitEntry.Revision);
			Assert.IsTrue(registry.TryResolve(unitRef, out var unitInfo));
			Assert.AreEqual(unitInfo.ContentHash, unitEntry.ContentHash);
			Assert.AreEqual(new uint[] { StatsId }, unitEntry.ComponentIds);
			Assert.AreEqual(Domain, unitEntry.OwningDomain);

			// The vehicle entry likewise.
			Assert.IsTrue(catalog.TryGetEntry(vehicle, vehicleRef.Revision, out var vehicleEntry));
			Assert.AreEqual(vehicle, vehicleEntry.DefinitionId);
			Assert.AreEqual(vehicleRef.Revision, vehicleEntry.Revision);
			Assert.IsTrue(registry.TryResolve(vehicleRef, out var vehicleInfo));
			Assert.AreEqual(vehicleInfo.ContentHash, vehicleEntry.ContentHash);
		}

		[Test]
		public void CC2_BuildCatalog_CatalogsEveryLiveRevisionOfAPublicDefinition()
		{
			var r1 = PublishUnit(5.5f);
			var r2 = PublishUnitRevision(6.5f);

			var catalog = BuildCatalog(registry, unit);

			// Both live revisions are cataloged (bindings pin exact revisions).
			Assert.AreEqual(2, catalog.Count);
			Assert.IsTrue(catalog.TryGetEntry(unit, r1.Revision, out var e1));
			Assert.IsTrue(catalog.TryGetEntry(unit, r2.Revision, out var e2));
			Assert.AreNotEqual(e1.Alias, e2.Alias);
		}

		#endregion

		#region Secret invariant: non-public records are never cataloged

		[Test]
		public void CC3_BuildCatalog_NeverCatalogsNonPublicRecords()
		{
			PublishUnit(5.5f);
			PublishVehicle("Sword");
			var secretRef = PublishSecret();

			// Only unit and vehicle are declared public; the secret record is not.
			var catalog = BuildCatalog(registry, unit, vehicle);

			Assert.AreEqual(2, catalog.Count);
			Assert.IsFalse(catalog.TryGetEntry(secret, secretRef.Revision, out _));

			// The secret definition resolves to no alias — it can never be
			// referenced on the wire.
			Assert.IsFalse(catalog.TryGetAlias(secret, secretRef.Revision, out _));
		}

		[Test]
		public void CC4_BuildCatalog_EmptyAllowListYieldsEmptyCatalog()
		{
			PublishUnit(5.5f);

			var catalog = BuildCatalog(registry);

			Assert.AreEqual(0, catalog.Count);
			Assert.IsNotNull(catalog.ManifestHash);
			Assert.AreEqual(32, catalog.ManifestHash.Length);
		}

		#endregion

		#region Honest failure for misdeclared public definitions

		[Test]
		public void CC5_BuildCatalog_FailsHonestlyForPublicDefinitionWithoutLiveRecord()
		{
			PublishUnit(5.5f);

			// The vehicle definition is declared public but carries no record.
			var ex = Assert.Throws<InvalidOperationException>(
				() => BuildCatalog(registry, unit, vehicle));

			StringAssert.Contains("Unit.Vehicle.Warrior", ex.Message);
		}

		#endregion

		#region Deterministic, unique aliases

		[Test]
		public void CC6_AliasesAreDeterministicAndOrderedByIdentityThenRevision()
		{
			PublishUnit(5.5f);
			PublishUnitRevision(6.5f);
			PublishVehicle("Sword");

			var first = BuildCatalog(registry, unit, vehicle);
			var second = BuildCatalog(registry, unit, vehicle);

			// Two processes building the same content assign identical aliases
			// and compute identical manifest hashes (no negotiation needed).
			Assert.AreEqual(first.Count, second.Count);
			for (int i = 0; i < first.Count; i++)
			{
				Assert.AreEqual(first.Entries[i].Alias, second.Entries[i].Alias);
				Assert.AreEqual(first.Entries[i].DefinitionId, second.Entries[i].DefinitionId);
				Assert.AreEqual(first.Entries[i].Revision, second.Entries[i].Revision);
			}

			Assert.AreEqual(first.ManifestHash, second.ManifestHash);

			// Aliases are 1-based, unique, and ordered by definition ordinal then
			// revision: unit rev1 < unit rev2 < vehicle rev1.
			Assert.AreEqual(1, first.Entries[0].Alias);
			Assert.AreEqual(2, first.Entries[1].Alias);
			Assert.AreEqual(3, first.Entries[2].Alias);
			Assert.AreEqual(unit, first.Entries[0].DefinitionId);
			Assert.AreEqual(unit, first.Entries[1].DefinitionId);
			Assert.AreEqual(vehicle, first.Entries[2].DefinitionId);
			Assert.Less(first.Entries[0].Revision, first.Entries[1].Revision);
		}

		#endregion

		#region Manifest hash sensitivity

		[Test]
		public void CC7_ManifestHashIsSensitiveToCatalogVersion()
		{
			PublishUnit(5.5f);

			var v7 = IntrinsicCatalogBuilder.Build(registry, new[] { unit }, 7);
			var v8 = IntrinsicCatalogBuilder.Build(registry, new[] { unit }, 8);

			Assert.IsFalse(SameHash(v7.ManifestHash, v8.ManifestHash));
		}

		[Test]
		public void CC8_ManifestHashIsSensitiveToContent()
		{
			PublishUnit(5.5f);
			var contentA = BuildCatalog(registry, unit);

			// A different published revision changes the catalog content.
			PublishUnitRevision(6.5f);
			var contentB = BuildCatalog(registry, unit);

			Assert.IsFalse(SameHash(contentA.ManifestHash, contentB.ManifestHash));
		}

		#endregion

		#region Wire representation reproduces the pinned encoding

		[Test]
		public void CC9_WireRepresentationMatchesPolicyCanonicalBytes()
		{
			var policy = new CatalogLoadoutPolicy();
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<CatalogStatsConfig>(StatsId, Domain);
			registry.RegisterComponent<CatalogLoadout>(LoadoutId, Domain, policy);

			var loadout = new CatalogLoadout { Items = new List<string> { "Sword", "Shield" } };
			var vehicleRef = registry.Publish(vehicle, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, loadout)
			});

			var catalog = BuildCatalog(registry, vehicle);
			Assert.IsTrue(catalog.TryGetEntry(vehicle, vehicleRef.Revision, out var entry));

			// The wire representation is the policy's canonical encoding of the
			// stored (frozen) value — the same encoding the content hash pins.
			Assert.AreEqual(1, entry.WireRepresentation.Length);
			Assert.AreEqual(policy.GetCanonicalBytes(loadout), entry.WireRepresentation[0]);
		}

		[Test]
		public void CC10_WireRepresentationIsParallelAndDeterministic()
		{
			PublishUnit(5.5f);

			var first = BuildCatalog(registry, unit);
			var second = BuildCatalog(registry, unit);

			Assert.IsTrue(first.TryGetEntry(unit, 1, out var entryA));
			Assert.IsTrue(second.TryGetEntry(unit, 1, out var entryB));

			// Wire representation is parallel to the component schema and stable
			// across builds of identical content.
			Assert.AreEqual(entryA.ComponentIds.Length, entryA.WireRepresentation.Length);
			Assert.AreEqual(entryA.ComponentOrdinals.Length, entryA.ComponentIds.Length);
			Assert.AreEqual(entryA.WireRepresentation[0], entryB.WireRepresentation[0]);
			Assert.IsNotNull(entryA.WireRepresentation[0]);
		}

		#endregion

		#region Lookup by alias and exact identity

		[Test]
		public void CC11_LookupResolvesByAliasAndExactIdentity()
		{
			var unitRef = PublishUnit(5.5f);
			PublishVehicle("Sword");

			var catalog = BuildCatalog(registry, unit, vehicle);

			Assert.IsTrue(catalog.TryGetAlias(unit, unitRef.Revision, out var unitAlias));
			Assert.IsTrue(catalog.TryGetEntryByAlias(unitAlias, out var byAlias));
			Assert.AreEqual(unit, byAlias.DefinitionId);
			Assert.AreEqual(unitRef.Revision, byAlias.Revision);

			// An unknown alias resolves to nothing — no substitution.
			Assert.IsFalse(catalog.TryGetEntryByAlias(9999, out _));

			// A definition name alone never resolves ("latest by name" is not a
			// lookup): an uncataloged revision of a known definition misses.
			Assert.IsFalse(catalog.TryGetEntry(unit, unitRef.Revision + 100, out _));
		}

		#endregion

		#region Duplicate rejection (adversarial)

		[Test]
		public void CC12_CatalogRejectsDuplicateAliases()
		{
			PublishUnit(5.5f);
			var catalog = BuildCatalog(registry, unit);
			var entry = catalog.Entries[0];

			// Constructing a catalog with two entries sharing an alias is
			// rejected — an alias must be unique within the catalog.
			var duplicate = new IntrinsicCatalogEntry(
				entry.Alias, entry.DefinitionId, entry.Revision, entry.ContentHash,
				entry.ComponentIds, entry.ComponentOrdinals, entry.OwningDomain, entry.WireRepresentation);

			var ex = Assert.Throws<ArgumentException>(
				() => new IntrinsicCatalog(IntrinsicCatalog.CurrentSchemaVersion, CatalogVersion, new[] { entry, duplicate }));

			StringAssert.Contains("alias", ex.Message);
		}

		[Test]
		public void CC13_CatalogRejectsDuplicateIdentities()
		{
			PublishUnit(5.5f);
			var catalog = BuildCatalog(registry, unit);
			var entry = catalog.Entries[0];

			// Two entries with distinct aliases but the same definition identity +
			// revision are rejected — identity must be unique within the catalog.
			var duplicate = new IntrinsicCatalogEntry(
				entry.Alias + 1, entry.DefinitionId, entry.Revision, entry.ContentHash,
				entry.ComponentIds, entry.ComponentOrdinals, entry.OwningDomain, entry.WireRepresentation);

			var ex = Assert.Throws<ArgumentException>(
				() => new IntrinsicCatalog(IntrinsicCatalog.CurrentSchemaVersion, CatalogVersion, new[] { entry, duplicate }));

			StringAssert.Contains("revision", ex.Message);
		}

		#endregion

		#region Entry validation boundaries

		[Test]
		public void CC14_CatalogEntryRejectsInvalidConstruction()
		{
			PublishUnit(5.5f);
			var catalog = BuildCatalog(registry, unit);
			var valid = catalog.Entries[0];

			Assert.Throws<ArgumentOutOfRangeException>(
				() => new IntrinsicCatalogEntry(0, valid.DefinitionId, valid.Revision, valid.ContentHash,
					valid.ComponentIds, valid.ComponentOrdinals, valid.OwningDomain, valid.WireRepresentation));

			Assert.Throws<ArgumentOutOfRangeException>(
				() => new IntrinsicCatalogEntry(1, valid.DefinitionId, 0, valid.ContentHash,
					valid.ComponentIds, valid.ComponentOrdinals, valid.OwningDomain, valid.WireRepresentation));

			Assert.Throws<ArgumentException>(
				() => new IntrinsicCatalogEntry(1, valid.DefinitionId, valid.Revision, null,
					valid.ComponentIds, valid.ComponentOrdinals, valid.OwningDomain, valid.WireRepresentation));

			Assert.Throws<ArgumentException>(
				() => new IntrinsicCatalogEntry(1, valid.DefinitionId, valid.Revision, valid.ContentHash,
					valid.ComponentIds, new int[valid.ComponentIds.Length + 1], valid.OwningDomain, valid.WireRepresentation));

			Assert.Throws<ArgumentException>(
				() => new IntrinsicCatalogEntry(1, valid.DefinitionId, valid.Revision, valid.ContentHash,
					valid.ComponentIds, valid.ComponentOrdinals, valid.OwningDomain, null));
		}

		[Test]
		public void CC15_CatalogRejectsNonPositiveSchemaVersion()
		{
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new IntrinsicCatalog(0, CatalogVersion, Array.Empty<IntrinsicCatalogEntry>()));

			Assert.Throws<ArgumentNullException>(
				() => new IntrinsicCatalog(IntrinsicCatalog.CurrentSchemaVersion, CatalogVersion, null));
		}

		#endregion
	}
}