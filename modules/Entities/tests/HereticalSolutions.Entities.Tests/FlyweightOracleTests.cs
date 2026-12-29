using System;

using System.Collections.Generic;

using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Effective-resolution correctness against the fully materialized oracle
	/// (TT1, OP1) plus the deviation, suppression, sibling-isolation,
	/// whole-component, hygiene, inspection, and materialize-preservation
	/// cases. Every cell drives the flyweight surface and an independent
	/// flattened oracle through identical state and operations, then compares
	/// the resolved effective source/value of every intrinsic-capable component,
	/// the binding state, and the emitted effective change records.
	/// </summary>
	public class FlyweightOracleTests
	{
		private const uint MovementId = 1;

		private const uint TagId = 2;

		private const uint EnumTagId = 3;

		private const string Domain = "FlyweightOracleDomain";

		private IntrinsicRegistry registry;

		private ArchECSEntityManager manager;

		private EntityChangeTracker tracker;

		private FlyweightEntityAccess access;

		private FlyweightFlattenedOracle oracle;

		private IntrinsicDefinitionId grunt;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			registry.RegisterComponent<FlyweightNamedTag>(TagId, Domain);
			registry.RegisterComponent<FlyweightEnumTag>(EnumTagId, Domain);

			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");

			manager = new ArchECSEntityManager(worldId: 0);
			tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);
			access = new FlyweightEntityAccess(
				registry,
				manager,
				Domain,
				(entity, componentType, kind) => tracker.RecordEffectiveComponentChange(entity, componentType, kind));
			oracle = new FlyweightFlattenedOracle(registry);
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
		}

		private EntityRef Spawn()
		{
			Assert.IsTrue(manager.TrySpawn(new SpawnRequest(), out var descriptor, out var error), $"Spawn failed: {error}");
			return descriptor.Ref;
		}

		private ArchECSEntityDescriptor Descriptor(EntityRef entity)
		{
			Assert.IsTrue(manager.TryGetEntity(entity, out var descriptor));
			return (ArchECSEntityDescriptor)descriptor;
		}

		private List<IntrinsicComponentEntry> FullEntries(float speed, float footwear)
		{
			return new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = speed, Footwear = (int)footwear }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			};
		}

		private List<IntrinsicComponentEntry> WithoutMovementEntries()
		{
			return new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			};
		}

		private void RawSuppressMovement(EntityRef entity)
		{
			var descriptor = Descriptor(entity);
			var binding = manager.World.Get<FlyweightBinding>(descriptor.Entity);
			registry.TryGetComponentOrdinal(typeof(FlyweightMovementConfig), out var ordinal);

			var modified = new FlyweightBinding(
				binding.Record,
				binding.Version + 1,
				binding.SuppressionMask | (1UL << ordinal),
				binding.SuppressionSpill);

			manager.World.Set<FlyweightBinding>(descriptor.Entity, modified);
		}

		#region Truth table (the §8.4 effective-presence table, all rows)

		public static IEnumerable<TestCaseData> TruthTableCells()
		{
			foreach (var recordSupplies in new[] { false, true })
			foreach (var hasLocal in new[] { false, true })
			foreach (var isSuppressed in new[] { false, true })
			{
				yield return new TestCaseData(recordSupplies, hasLocal, isSuppressed).SetName(
					$"TT_{(recordSupplies ? "Intrinsic" : "NoIntrinsic")}_{(hasLocal ? "Local" : "NoLocal")}_{(isSuppressed ? "Suppressed" : "Open")}");
			}
		}

		[Test]
		[TestCaseSource(nameof(TruthTableCells))]
		public void TT1_EffectivePresenceTruthTable_MatchesOracle(bool recordSupplies, bool hasLocal, bool isSuppressed)
		{
			var movement = typeof(FlyweightMovementConfig);

			var record = recordSupplies
				? registry.Publish(grunt, FullEntries(5f, 2f))
				: registry.Publish(grunt, WithoutMovementEntries());

			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));
			oracle.Bind(record);

			if (hasLocal)
			{
				access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 });
				oracle.SetEffective(movement, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 });
			}

			if (isSuppressed)
			{
				if (recordSupplies)
				{
					// The operation path: RemoveEffective creates the tombstone.
					access.RemoveEffective<FlyweightMovementConfig>(entity);
					oracle.RemoveEffective(movement);

					if (hasLocal)
					{
						// The inconsistent native state: a raw local add on top of
						// the tombstone (suppression wins, inconsistency diagnosed).
						Descriptor(entity).TryAddComponent(new FlyweightMovementConfig { Speed = 7f, Footwear = 7 });
						oracle.RawSetLocal(movement, new FlyweightMovementConfig { Speed = 7f, Footwear = 7 });
					}
				}
				else
				{
					// A raw redundant suppression: surface operations never create
					// a suppression for a type the record does not supply.
					RawSuppressMovement(entity);
					oracle.RawSetSuppressed(movement, true);
				}
			}

			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var result));
			Assert.AreEqual(oracle.ResolveSource(movement), result.Source);
			Assert.AreEqual(oracle.IsInconsistent(movement), result.IsInconsistentNativeState);
			AssertValueMatches(oracle.ResolveValue(movement), result.Source, result.Value);

			// The inspection surface agrees with the read surface and the oracle.
			// A redundantly suppressed type that is neither in the record nor
			// locally present is a raw anomaly: effective reads report it as
			// suppressed, while inspection enumerates components with effective
			// presence (record membership or a local value), so it is not
			// separately listed.
			bool redundantSuppressionAnomaly = !recordSupplies && !hasLocal && isSuppressed;
			if (!redundantSuppressionAnomaly)
				AssertInspectionMatches(entity);
		}

		#endregion

		#region Operation matrix (the §8.6 write-operation matrix, all cells)

		public static IEnumerable<TestCaseData> OperationMatrixCells()
		{
			var startStates = new[] { "Intrinsic", "Deviation", "OverrideEqual", "Suppressed", "LocalOnly", "Inconsistent" };
			var ops = new[]
			{
				"SetEffective", "GetWritable", "RemoveEffective", "Revert", "RevertAllDeviations",
				"RebindAndReset", "MaterializeAndUnbind", "UnbindAndDropDefaults", "ResetToPrototype"
			};

			foreach (var startState in startStates)
			foreach (var op in ops)
			{
				yield return new TestCaseData(startState, op).SetName($"{startState}_{op}");
			}
		}

		private (EntityRef Entity, IntrinsicRef Second, FlyweightSpawnRecipe Recipe) BuildMatrixState(string startState)
		{
			var movement = typeof(FlyweightMovementConfig);

			var first = startState == "LocalOnly"
				? registry.Publish(grunt, WithoutMovementEntries())
				: registry.Publish(grunt, FullEntries(5f, 2f));

			var second = registry.PublishRevision(grunt, FullEntries(7f, 3f));

			var recipe = new FlyweightSpawnRecipe(
				first,
				new[]
				{
					new KeyValuePair<Type, object>(
						typeof(FlyweightMovementConfig),
						new FlyweightMovementConfig { Speed = 9f, Footwear = 1 })
				},
				new[] { typeof(FlyweightNamedTag) });

			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, first, recipe));
			oracle.Bind(first);

			switch (startState)
			{
				case "Deviation":
					access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 });
					oracle.SetEffective(movement, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 });
					break;

				case "OverrideEqual":
					access.SetEffective(entity, new FlyweightMovementConfig { Speed = 5f, Footwear = 2 });
					oracle.SetEffective(movement, new FlyweightMovementConfig { Speed = 5f, Footwear = 2 });
					break;

				case "Suppressed":
					access.RemoveEffective<FlyweightMovementConfig>(entity);
					oracle.RemoveEffective(movement);
					break;

				case "LocalOnly":
					access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 });
					oracle.SetEffective(movement, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 });
					break;

				case "Inconsistent":
					access.RemoveEffective<FlyweightMovementConfig>(entity);
					oracle.RemoveEffective(movement);
					Descriptor(entity).TryAddComponent(new FlyweightMovementConfig { Speed = 7f, Footwear = 7 });
					oracle.RawSetLocal(movement, new FlyweightMovementConfig { Speed = 7f, Footwear = 7 });
					break;
			}

			// Clear the state-building changes so the matrix compares only the
			// operation's own effective change records.
			tracker.DrainChanges();
			oracle.DrainChanges();

			return (entity, second, recipe);
		}

		private void ApplyOperation(string op, EntityRef entity, IntrinsicRef second, FlyweightSpawnRecipe recipe)
		{
			var movement = typeof(FlyweightMovementConfig);

			switch (op)
			{
				case "SetEffective":
					access.SetEffective(entity, new FlyweightMovementConfig { Speed = 11f, Footwear = 4 });
					oracle.SetEffective(movement, new FlyweightMovementConfig { Speed = 11f, Footwear = 4 });
					break;

				case "GetWritable":
				{
					bool surfaceThrew = false;
					bool oracleThrew = false;

					try
					{
						ref var writable = ref access.GetWritable<FlyweightMovementConfig>(entity);
						_ = writable.Speed;
					}
					catch (InvalidOperationException)
					{
						surfaceThrew = true;
					}

					try
					{
						oracle.GetWritable(movement);
					}
					catch (InvalidOperationException)
					{
						oracleThrew = true;
					}

					Assert.AreEqual(surfaceThrew, oracleThrew, "GetWritable throw parity");
					break;
				}

				case "RemoveEffective":
					access.RemoveEffective<FlyweightMovementConfig>(entity);
					oracle.RemoveEffective(movement);
					break;

				case "Revert":
					access.Revert<FlyweightMovementConfig>(entity);
					oracle.Revert(movement);
					break;

				case "RevertAllDeviations":
					Assert.IsTrue(access.RevertAllDeviations(entity));
					oracle.RevertAllDeviations();
					break;

				case "RebindAndReset":
					Assert.IsTrue(access.RebindAndReset(entity, second));
					oracle.RebindAndReset(second);
					break;

				case "MaterializeAndUnbind":
					Assert.IsTrue(access.MaterializeAndUnbind(entity));
					oracle.MaterializeAndUnbind();
					break;

				case "UnbindAndDropDefaults":
					Assert.IsTrue(access.UnbindAndDropDefaults(entity));
					oracle.UnbindAndDropDefaults();
					break;

				case "ResetToPrototype":
					Assert.IsTrue(access.ResetToPrototype(entity));
					oracle.ResetToPrototype(recipe);
					break;
			}
		}

		[Test]
		[TestCaseSource(nameof(OperationMatrixCells))]
		public void OP1_OperationMatrix_MatchesOracle(string startState, string op)
		{
			var (entity, second, recipe) = BuildMatrixState(startState);

			ApplyOperation(op, entity, second, recipe);

			AssertInspectionMatches(entity);
			AssertChangesMatch();
		}

		#endregion

		#region Comparison helpers

		private void AssertInspectionMatches(EntityRef entity)
		{
			Assert.IsTrue(access.TryInspect(entity, out var inspection));

			var expectedBindingState = oracle.IsBound
				? EFlyweightBindingState.Valid
				: EFlyweightBindingState.Unbound;
			Assert.AreEqual(expectedBindingState, inspection.BindingState);

			var types = new[] { typeof(FlyweightMovementConfig), typeof(FlyweightNamedTag), typeof(FlyweightEnumTag) };

			foreach (var componentType in types)
			{
				var expectedSource = oracle.ResolveSource(componentType);
				var entry = inspection.Entries.FirstOrDefault(e => e.ComponentType == componentType);

				if (entry.ComponentType == null)
				{
					Assert.AreEqual(
						EFlyweightEffectiveSource.None,
						expectedSource,
						$"no inspection entry expected only for an absent component, but the oracle resolved '{componentType}' to {expectedSource}");
					continue;
				}

				Assert.AreEqual(expectedSource, entry.Source, $"source mismatch for {componentType}");
				Assert.AreEqual(oracle.IsInconsistent(componentType), entry.IsInconsistentNativeState, $"inconsistent mismatch for {componentType}");
				Assert.AreEqual(oracle.HasLocal(componentType), entry.HasLocalValue, $"has-local mismatch for {componentType}");
				Assert.AreEqual(oracle.IsSuppressedType(componentType), entry.IsSuppressed, $"suppressed mismatch for {componentType}");
			}
		}

		private void AssertChangesMatch()
		{
			var surfaceChanges = new List<string>();

			foreach (var record in tracker.DrainChanges())
				surfaceChanges.Add(record.ComponentType.Name + ":" + record.Kind);

			var oracleChanges = new List<string>();

			foreach (var change in oracle.DrainChanges())
				oracleChanges.Add(change.ComponentType.Name + ":" + change.Kind);

			surfaceChanges.Sort();
			oracleChanges.Sort();

			CollectionAssert.AreEqual(oracleChanges, surfaceChanges);
		}

		private void AssertValueMatches(object oracleValue, EFlyweightEffectiveSource source, FlyweightMovementConfig surfaceValue)
		{
			if (source == EFlyweightEffectiveSource.None || source == EFlyweightEffectiveSource.Suppressed)
			{
				Assert.IsNull(oracleValue);
				Assert.AreEqual(default(FlyweightMovementConfig), surfaceValue);
			}
			else
			{
				Assert.AreEqual((FlyweightMovementConfig)oracleValue, surfaceValue);
			}
		}

		#endregion

		#region Sibling isolation, whole-component granularity, hygiene, inspection, materialize

		[Test]
		public void SI1_SiblingIsolation_FirstWriteMaterializesCopyInheritedUntouched()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var a = Spawn();
			var b = Spawn();

			Assert.IsTrue(access.TryBind(a, record));
			Assert.IsTrue(access.TryBind(b, record));

			// Both siblings inherit; neither carries a local component yet.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(a, out var aBefore));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(b, out var bBefore));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, aBefore.Source);
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, bBefore.Source);

			// a's first write materializes an isolated local copy and mutates it.
			ref var writable = ref access.GetWritable<FlyweightMovementConfig>(a);
			writable.Speed = 13f;
			writable.Footwear = 8;

			// a now carries a deviation; b still sees the untouched inherited value.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(a, out var aAfter));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(b, out var bAfter));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, aAfter.Source);
			Assert.AreEqual(13f, aAfter.Value.Speed);
			Assert.AreEqual(8, aAfter.Value.Footwear);
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, bAfter.Source);
			Assert.AreEqual(5f, bAfter.Value.Speed);
			Assert.AreEqual(2, bAfter.Value.Footwear);

			// The shared record is untouched.
			ref readonly var shared = ref registry.GetComponent<FlyweightMovementConfig>(record, MovementId);
			Assert.AreEqual(5f, shared.Speed);
			Assert.AreEqual(2, shared.Footwear);
		}

		[Test]
		public void WC1_WholeComponentOverride_LaterRevisionDoesNotPartiallyUpdate()
		{
			var first = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, first));

			// The override replaces the whole component, not one field.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 2 }));

			var second = registry.PublishRevision(grunt, FullEntries(7f, 3f));

			// The overridden entity stays pinned to the first revision: its
			// deviation is untouched by the later revision.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var overridden));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, overridden.Source);
			Assert.AreEqual(9f, overridden.Value.Speed);
			Assert.AreEqual(2, overridden.Value.Footwear);

			// A sibling bound to the later revision sees the full new values.
			var sibling = Spawn();
			Assert.IsTrue(access.TryBind(sibling, second));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(sibling, out var rebound));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, rebound.Source);
			Assert.AreEqual(7f, rebound.Value.Speed);
			Assert.AreEqual(3, rebound.Value.Footwear);

			// Reverting the override returns to the pinned first-revision value,
			// not a partial merge across revisions.
			Assert.IsTrue(access.Revert<FlyweightMovementConfig>(entity));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var reverted));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, reverted.Source);
			Assert.AreEqual(5f, reverted.Value.Speed);
			Assert.AreEqual(2, reverted.Value.Footwear);
		}

		[Test]
		public void HY1_Normalize_RemovesOnlyDeviationsEqualToIntrinsic()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			// An override equal to the intrinsic and one that differs.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 5f, Footwear = 2 }));
			Assert.IsTrue(access.SetEffective(entity, new FlyweightNamedTag { Name = "Different" }));

			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var movement));
			Assert.IsTrue(access.TryResolveEffective<FlyweightNamedTag>(entity, out var tag));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, movement.Source);
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, tag.Source);

			tracker.DrainChanges();

			Assert.IsTrue(access.NormalizeDeviations(entity));

			// The equal deviation returns to its intrinsic source; the differing
			// deviation is preserved.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var movementAfter));
			Assert.IsTrue(access.TryResolveEffective<FlyweightNamedTag>(entity, out var tagAfter));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, movementAfter.Source);
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, tagAfter.Source);

			var changes = new List<string>();
			foreach (var change in tracker.DrainChanges())
				changes.Add(change.ComponentType.Name + ":" + change.Kind);

			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentChanged" }, changes);
		}

		[Test]
		public void HY2_Inspect_ReportsSourceDeviationSuppressionAndRevision()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			// Movement: deviation. Tag: suppressed. EnumTag: intrinsic.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			Assert.IsTrue(access.RemoveEffective<FlyweightNamedTag>(entity));

			Assert.IsTrue(access.TryInspect(entity, out var inspection));
			Assert.AreEqual(EFlyweightBindingState.Valid, inspection.BindingState);
			Assert.AreEqual(record, inspection.Record);
			// The version tracks binding-metadata changes (the suppression below
			// advanced it past the initial binding), so only the floor is pinned.
			Assert.GreaterOrEqual(inspection.BindingVersion, 1u);
			Assert.AreEqual(1u, inspection.RecordRevision);

			var movementEntry = inspection.Entries.First(e => e.ComponentType == typeof(FlyweightMovementConfig));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, movementEntry.Source);
			Assert.IsTrue(movementEntry.HasLocalValue);
			Assert.IsFalse(movementEntry.IsSuppressed);
			Assert.IsFalse(movementEntry.IsInconsistentNativeState);

			var tagEntry = inspection.Entries.First(e => e.ComponentType == typeof(FlyweightNamedTag));
			Assert.AreEqual(EFlyweightEffectiveSource.Suppressed, tagEntry.Source);
			Assert.IsTrue(tagEntry.IsSuppressed);
			Assert.IsFalse(tagEntry.HasLocalValue);

			var enumEntry = inspection.Entries.First(e => e.ComponentType == typeof(FlyweightEnumTag));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, enumEntry.Source);
			Assert.IsFalse(enumEntry.HasLocalValue);
			Assert.IsFalse(enumEntry.IsSuppressed);
		}

		[Test]
		public void MZ1_MaterializeAndUnbind_PreservesEffectiveStateAndOrdinaryExtras()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			// An ordinary local component outside the intrinsic schema.
			Descriptor(entity).TryAddComponent(new FlyweightLocalMarker { Value = 7 });

			// A mix of effective states: Movement deviation, Tag suppressed,
			// EnumTag intrinsic.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			Assert.IsTrue(access.RemoveEffective<FlyweightNamedTag>(entity));

			tracker.DrainChanges();

			Assert.IsTrue(access.MaterializeAndUnbind(entity));

			// The effective state is preserved exactly: no effective change
			// records are emitted.
			Assert.AreEqual(0, tracker.PendingChangeCount);

			Assert.AreEqual(EFlyweightBindingState.Unbound, access.GetBindingState(entity));

			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var movement));
			Assert.IsTrue(access.TryResolveEffective<FlyweightNamedTag>(entity, out var tag));
			Assert.IsTrue(access.TryResolveEffective<FlyweightEnumTag>(entity, out var enumTag));

			// The deviation value is preserved (now a local-only component).
			Assert.AreEqual(EFlyweightEffectiveSource.LocalOnly, movement.Source);
			Assert.AreEqual(9f, movement.Value.Speed);
			Assert.AreEqual(1, movement.Value.Footwear);

			// The suppressed component stays absent (not materialized).
			Assert.AreEqual(EFlyweightEffectiveSource.None, tag.Source);

			// The intrinsic value is preserved (now a local-only component).
			Assert.AreEqual(EFlyweightEffectiveSource.LocalOnly, enumTag.Source);
			Assert.AreEqual(FlyweightRarity.Common, enumTag.Value.Rarity);

			// The ordinary local extra is preserved.
			Assert.IsTrue(Descriptor(entity).HasComponent<FlyweightLocalMarker>());
		}

		#endregion
	}
}