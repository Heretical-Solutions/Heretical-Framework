using System;
using System.Collections.Generic;
using System.Text.Json;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Flyweight-aware universe snapshot persistence: the versioned save
	/// format round-trip (binding components through the readonly-field
	/// converter, policy-payload records through the versioned encoded payloads,
	/// and ordinary local state), the honest rejections that write nothing
	/// (missing record, content-hash mismatch, unregistered component, registry
	/// epoch/catalog mismatch), double-load idempotency, and the structural
	/// pin that record payloads are embedded in the save (not referenced by
	/// content identity alone).
	/// </summary>
	public class FlyweightPersistenceSnapshotTests
	{
		private const int UniverseId = 9;

		private const int DomainId = 1;

		private const uint MovementId = 1;

		private const uint TagId = 2;

		private const uint EnumTagId = 3;

		private const uint LoadoutId = 4;

		private const string ComponentDomain = "FlyweightPersistenceDomain";

		private static readonly JsonSerializerOptions RecordOptions = new JsonSerializerOptions
		{
			IncludeFields = true
		};

		private EntityUniverse universe;

		private ArchECSEntityManager manager;

		private EntityChangeTracker tracker;

		private IntrinsicRegistry registry;

		private FlyweightEntityAccess access;

		private UniverseSnapshotStore store;

		private UniverseSnapshotPersistence persistence;

		private IntrinsicDefinitionId grunt;

		private IntrinsicDefinitionId loadout;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, ComponentDomain);
			registry.RegisterComponent<FlyweightNamedTag>(TagId, ComponentDomain);
			registry.RegisterComponent<FlyweightEnumTag>(EnumTagId, ComponentDomain);
			registry.RegisterComponent<FlyweightLoadout>(LoadoutId, ComponentDomain, new CopyingLoadoutPolicy());

			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");
			loadout = new IntrinsicDefinitionId("Item.Loadout.Basic");

			manager = new ArchECSEntityManager(worldId: 0);
			tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);
			access = new FlyweightEntityAccess(
				registry,
				manager,
				ComponentDomain,
				(entity, componentType, kind) => tracker.RecordEffectiveComponentChange(entity, componentType, kind));

			universe = new EntityUniverse(UniverseId);
			universe.TryRegisterDomain(DomainId, manager);
			universe.TryRegisterComponentOwnership(typeof(FlyweightMovementConfig), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightNamedTag), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightEnumTag), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightBinding), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightLocalMarker), DomainId);

			store = new UniverseSnapshotStore(universe);
			store.AttachFlyweightRegistry(registry);
			store.AttachFlyweightBindingSource(DomainId, access);
			persistence = new UniverseSnapshotPersistence(store, CreateResolver());
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
			universe.Dispose();
		}

		private static Func<string, Type> CreateResolver()
		{
			var known = new Dictionary<string, Type>(StringComparer.Ordinal)
			{
				[typeof(FlyweightMovementConfig).FullName] = typeof(FlyweightMovementConfig),
				[typeof(FlyweightNamedTag).FullName] = typeof(FlyweightNamedTag),
				[typeof(FlyweightEnumTag).FullName] = typeof(FlyweightEnumTag),
				[typeof(FlyweightLoadout).FullName] = typeof(FlyweightLoadout),
				[typeof(FlyweightBinding).FullName] = typeof(FlyweightBinding),
				[typeof(FlyweightLocalMarker).FullName] = typeof(FlyweightLocalMarker)
			};

			return name => known.TryGetValue(name, out var type) ? type : null;
		}

		private EntityRef SpawnCanonical()
		{
			Assert.IsTrue(universe.TrySpawnCanonical(new SpawnRequest(), DomainId, out var canonical, out var error),
				$"Canonical spawn failed: {error}");
			Assert.IsTrue(universe.TryResolveLive(canonical, DomainId, out var descriptor));
			return ((ArchECSEntityDescriptor)descriptor).Ref;
		}

		private ArchECSEntityDescriptor Descriptor(EntityRef entity)
		{
			Assert.IsTrue(manager.TryGetEntity(entity, out var descriptor));
			return (ArchECSEntityDescriptor)descriptor;
		}

		private IntrinsicRef PublishGrunt(float speed = 5.5f, int footwear = 2)
		{
			return registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = speed, Footwear = footwear }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});
		}

		private IntrinsicRef PublishLoadout(params string[] items)
		{
			var payload = new FlyweightLoadout();
			payload.Items.AddRange(items);

			return registry.Publish(loadout, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, payload)
			});
		}

		private uint InspectVersion(EntityRef entity)
		{
			Assert.IsTrue(access.TryInspect(entity, out var inspection));
			return inspection.BindingVersion;
		}

		private void SuppressNative(EntityRef entity, int ordinal)
		{
			var descriptor = Descriptor(entity);
			Assert.IsTrue(descriptor.TryGetComponent<FlyweightBinding>(out var binding));
			Assert.IsTrue(descriptor.TryReplaceComponent(new FlyweightBinding(
				binding.Record,
				binding.Version + 1u,
				binding.SuppressionMask | (1UL << ordinal),
				binding.SuppressionSpill)));
		}

		/// <summary>Builds the full flyweight state shared by the round-trip tests.</summary>
		private (EntityRef Bound, EntityRef Suppressed, EntityRef Unbound, IntrinsicRef GruntRef, FlyweightFlattenedOracle Oracle1, FlyweightFlattenedOracle Oracle2, uint Version1, uint Version2) BuildState()
		{
			var gruntRef = PublishGrunt();
			PublishLoadout("bandage", "rations");

			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));
			Assert.IsTrue(access.SetEffective(entity1, new FlyweightMovementConfig { Speed = 7f, Footwear = 2 }));

			var entity2 = SpawnCanonical();
			var recipe = new FlyweightSpawnRecipe(
				gruntRef,
				new List<KeyValuePair<Type, object>>(),
				new List<Type> { typeof(FlyweightEnumTag) });
			Assert.IsTrue(access.TryBind(entity2, gruntRef, recipe));

			// TryBind registers the recipe; ResetToPrototype applies it
			// (including InitiallySuppressed).
			Assert.IsTrue(access.ResetToPrototype(entity2));

			var entity3 = SpawnCanonical();
			Assert.IsTrue(Descriptor(entity3).TryAddComponent(new FlyweightLocalMarker { Value = 42 }));

			var oracle1 = new FlyweightFlattenedOracle(registry);
			oracle1.Bind(gruntRef);
			oracle1.SetEffective(typeof(FlyweightMovementConfig), new FlyweightMovementConfig { Speed = 7f, Footwear = 2 });

			var oracle2 = new FlyweightFlattenedOracle(registry);
			oracle2.Bind(gruntRef);
			oracle2.RawSetSuppressed(typeof(FlyweightEnumTag), true);

			return (entity1, entity2, entity3, gruntRef, oracle1, oracle2,
				InspectVersion(entity1), InspectVersion(entity2));
		}

		private static void AssertEffectiveMatches(
			FlyweightFlattenedOracle oracle,
			FlyweightEntityAccess access,
			EntityRef entity)
		{
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var movement));
			Assert.AreEqual(oracle.ResolveSource(typeof(FlyweightMovementConfig)), movement.Source);
			Assert.AreEqual(oracle.IsInconsistent(typeof(FlyweightMovementConfig)), movement.IsInconsistentNativeState);

			if (movement.Source == EFlyweightEffectiveSource.None || movement.Source == EFlyweightEffectiveSource.Suppressed)
				Assert.IsNull(oracle.ResolveValue(typeof(FlyweightMovementConfig)));
			else
				Assert.AreEqual((FlyweightMovementConfig)oracle.ResolveValue(typeof(FlyweightMovementConfig)), movement.Value);

			Assert.IsTrue(access.TryResolveEffective<FlyweightEnumTag>(entity, out var enumTag));
			Assert.AreEqual(oracle.ResolveSource(typeof(FlyweightEnumTag)), enumTag.Source);

			if (enumTag.Source == EFlyweightEffectiveSource.None || enumTag.Source == EFlyweightEffectiveSource.Suppressed)
				Assert.IsNull(oracle.ResolveValue(typeof(FlyweightEnumTag)));
			else
				Assert.AreEqual((FlyweightEnumTag)oracle.ResolveValue(typeof(FlyweightEnumTag)), enumTag.Value);
		}

		#region Round-trip

		[Test]
		public void PS1_PersistenceRoundTrip_RestoresEffectiveEquality()
		{
			var (bound, suppressed, unbound, gruntRef, oracle1, oracle2, version1, version2) = BuildState();

			var saved = persistence.Save(10);

			// Post-save mutations: a different deviation, an extra suppression,
			// a new revision bound to a new entity, and a changed local value.
			Assert.IsTrue(access.SetEffective(bound, new FlyweightMovementConfig { Speed = 11f, Footwear = 2 }));
			SuppressNative(suppressed, ordinal: 0);

			var rev2 = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 13f, Footwear = 5 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});

			var entity4 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity4, rev2));
			Assert.IsTrue(Descriptor(unbound).TryReplaceComponent(new FlyweightLocalMarker { Value = 99 }));

			Assert.IsTrue(persistence.Load(saved));

			// Complete replay equality against the oracle (pre-save state).
			AssertEffectiveMatches(oracle1, access, bound);
			AssertEffectiveMatches(oracle2, access, suppressed);

			// The binding component survived the JSON boundary exactly (the
			// readonly-field converter restores record reference, version, and
			// suppression state).
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(bound));
			Assert.AreEqual(version1, InspectVersion(bound));
			Assert.AreEqual(version2, InspectVersion(suppressed));
			Assert.IsTrue(access.TryInspect(suppressed, out var inspection));
			Assert.AreEqual(gruntRef, inspection.Record);

			// Record content: the captured revision survives; the post-save
			// publication is erased; the policy-payload record round-trips.
			Assert.IsTrue(registry.TryResolve(in gruntRef, out var resolved));
			Assert.AreEqual(1u, resolved.Revision);
			Assert.IsTrue(registry.TryGetComponent(in gruntRef, MovementId, out FlyweightMovementConfig movement));
			Assert.AreEqual(5.5f, movement.Speed);
			Assert.IsFalse(registry.TryResolve(in rev2, out _));

			Assert.IsTrue(registry.TryResolve(loadout, 1u, out var loadedLoadoutRef));
			Assert.IsTrue(registry.TryGetComponent(in loadedLoadoutRef, LoadoutId, out FlyweightLoadout restoredLoadout));
			CollectionAssert.AreEqual(new[] { "bandage", "rations" }, restoredLoadout.Items);

			// The post-save entity is despawned; ordinary local state survives
			// at its captured value.
			Assert.IsFalse(manager.TryGetEntity(entity4, out _));
			Assert.IsTrue(Descriptor(unbound).TryGetComponent<FlyweightLocalMarker>(out var marker));
			Assert.AreEqual(42, marker.Value);
		}

		[Test]
		public void PS6_PersistenceDoubleLoad_Idempotency()
		{
			var (bound, _, _, gruntRef, oracle1, _, version1, _) = BuildState();

			var saved = persistence.Save(10);

			Assert.IsTrue(persistence.Load(saved));
			Assert.IsTrue(persistence.Load(saved), "A second load is an idempotent rebuild");

			AssertEffectiveMatches(oracle1, access, bound);
			Assert.AreEqual(version1, InspectVersion(bound));
			Assert.IsTrue(registry.TryResolve(in gruntRef, out _));
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(bound));
		}

		[Test]
		public void PS7_PersistencePayloadsEmbedded_NotContentIdentityReferences()
		{
			BuildState();

			var saved = persistence.Save(10);
			var record = JsonSerializer.Deserialize<UniverseSnapshotRecord>(saved, RecordOptions);

			Assert.IsNotNull(record);
			Assert.AreEqual(1, record.FlyweightRegistries.Length);

			var persisted = record.FlyweightRegistries[0];
			Assert.AreEqual(registry.GetRegistryEpoch(), persisted.RegistryEpoch);
			Assert.AreEqual(2, persisted.Records.Length);
			Assert.AreEqual(32, persisted.Records[0].ContentHash.Length);
			Assert.AreEqual(typeof(FlyweightMovementConfig).FullName, persisted.Registrations[0].ComponentType);
			Assert.IsFalse(persisted.Registrations[0].HasPayloadPolicy);
			Assert.IsTrue(persisted.Registrations[3].HasPayloadPolicy);

			// The payload is embedded in the save (the versioned encoded
			// payloads), not referenced by content identity alone.
			Assert.IsNotNull(persisted.EncodedComponentValues);
			StringAssert.Contains("5.5", persisted.EncodedComponentValues);
			StringAssert.Contains("bandage", persisted.EncodedComponentValues);
		}

		#endregion

		#region Honest rejections

		[Test]
		public void PS2_PersistenceMissingRecord_FailsBeforeWrite_UniverseUnchanged()
		{
			var (bound, _, _, gruntRef, _, _, _, _) = BuildState();

			var saved = persistence.Save(10);
			var record = JsonSerializer.Deserialize<UniverseSnapshotRecord>(saved, RecordOptions);
			Assert.IsNotNull(record);

			// Tamper: drop the declared record and its encoded payload while
			// the binding declaration still references it.
			var persisted = record.FlyweightRegistries[0];
			var records = new List<PersistedIntrinsicRecord>(persisted.Records);
			records.RemoveAt(0);
			persisted.Records = records.ToArray();

			var encoded = JsonSerializer.Deserialize<string[][]>(persisted.EncodedComponentValues, RecordOptions);
			var encodedList = new List<string[]>(encoded);
			encodedList.RemoveAt(0);
			persisted.EncodedComponentValues = JsonSerializer.Serialize(encodedList.ToArray(), RecordOptions);

			var tampered = JsonSerializer.SerializeToUtf8Bytes(record, RecordOptions);

			Assert.IsFalse(persistence.Load(tampered));

			// The universe is unchanged: the binding and its captured deviation
			// survive the rejected load.
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(bound));
			Assert.IsTrue(registry.TryResolve(in gruntRef, out _));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(bound, out var movement));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, movement.Source);
			Assert.AreEqual(7f, movement.Value.Speed);
		}

		[Test]
		public void PS3_PersistenceHashMismatch_FailsBeforeWrite_UniverseUnchanged()
		{
			var (bound, _, _, gruntRef, _, _, _, _) = BuildState();

			var saved = persistence.Save(10);
			var record = JsonSerializer.Deserialize<UniverseSnapshotRecord>(saved, RecordOptions);
			Assert.IsNotNull(record);

			// Tamper: change an encoded payload value while keeping the pinned
			// content hash.
			var persisted = record.FlyweightRegistries[0];
			var encoded = JsonSerializer.Deserialize<string[][]>(persisted.EncodedComponentValues, RecordOptions);
			encoded[0][0] = encoded[0][0].Replace("5.5", "9.9");
			persisted.EncodedComponentValues = JsonSerializer.Serialize(encoded, RecordOptions);

			var tampered = JsonSerializer.SerializeToUtf8Bytes(record, RecordOptions);

			Assert.IsFalse(persistence.Load(tampered));

			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(bound));
			Assert.IsTrue(registry.TryGetComponent(in gruntRef, MovementId, out FlyweightMovementConfig movement));
			Assert.AreEqual(5.5f, movement.Speed);
		}

		[Test]
		public void PS4_PersistenceRegistryEpochMismatch_FailsHonesty()
		{
			BuildState();
			var saved = persistence.Save(10);

			// A second universe with the same identity and domains but a
			// different registry instance (a different epoch): the loaded
			// record's registry sections cannot pair, so the load fails before
			// any write — never substituted or defaulted.
			using var otherManager = new ArchECSEntityManager(worldId: 0);
			using var otherUniverse = new EntityUniverse(UniverseId);
			otherUniverse.TryRegisterDomain(DomainId, otherManager);
			otherUniverse.TryRegisterComponentOwnership(typeof(FlyweightMovementConfig), DomainId);
			otherUniverse.TryRegisterComponentOwnership(typeof(FlyweightNamedTag), DomainId);
			otherUniverse.TryRegisterComponentOwnership(typeof(FlyweightEnumTag), DomainId);
			otherUniverse.TryRegisterComponentOwnership(typeof(FlyweightBinding), DomainId);
			otherUniverse.TryRegisterComponentOwnership(typeof(FlyweightLocalMarker), DomainId);

			var otherRegistry = new IntrinsicRegistry();
			otherRegistry.RegisterComponent<FlyweightMovementConfig>(MovementId, ComponentDomain);
			otherRegistry.RegisterComponent<FlyweightNamedTag>(TagId, ComponentDomain);
			otherRegistry.RegisterComponent<FlyweightEnumTag>(EnumTagId, ComponentDomain);
			otherRegistry.RegisterComponent<FlyweightLoadout>(LoadoutId, ComponentDomain, new CopyingLoadoutPolicy());

			Assert.AreNotEqual(registry.GetRegistryEpoch(), otherRegistry.GetRegistryEpoch());

			var otherStore = new UniverseSnapshotStore(otherUniverse);
			otherStore.AttachFlyweightRegistry(otherRegistry);
			var otherPersistence = new UniverseSnapshotPersistence(otherStore, CreateResolver());

			Assert.IsFalse(otherPersistence.Load(saved));

			// The target universe is untouched: nothing was materialized.
			Assert.IsFalse(otherRegistry.TryResolve(
				new IntrinsicRef(registry.GetRegistryEpoch(), 0, 0, 1),
				out _));
		}

		[Test]
		public void PS5_PersistenceUnregisteredComponent_Fails()
		{
			BuildState();

			var saved = persistence.Save(10);
			var record = JsonSerializer.Deserialize<UniverseSnapshotRecord>(saved, RecordOptions);
			Assert.IsNotNull(record);

			// Tamper: point a record component at an unregistered component
			// schema id — the payload cannot decode through the target
			// registry's registrations.
			record.FlyweightRegistries[0].Records[0].ComponentIds[0] = 999u;

			var tampered = JsonSerializer.SerializeToUtf8Bytes(record, RecordOptions);

			Assert.IsFalse(persistence.Load(tampered));

			Assert.IsTrue(registry.TryGetComponent(
				new IntrinsicRef(registry.GetRegistryEpoch(), 0, 0, 1),
				MovementId,
				out FlyweightMovementConfig movement));
			Assert.AreEqual(5.5f, movement.Speed);
		}

		#endregion
	}
}