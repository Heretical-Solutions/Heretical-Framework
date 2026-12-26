using System;

using System.Collections.Generic;

using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Test-local mirror of the filter cardinality dimension (the shipped
	/// cardinality is encoded in the builder's declaration surface).
	/// </summary>
	internal enum TemplateCardinality
	{
		All,
		Any,
		None,
		OptionalOutput
	}

	/// <summary>
	/// Filter truth-table proofs against the fully materialized oracle: every
	/// presence/filter combination (source x cardinality x value predicate x
	/// binding-required) is evaluated by the template over a fixture of
	/// intrinsic-only, deviation, suppressed, inconsistent-native,
	/// local-extra, record-lacking, unbound, and invalid-binding entities, and
	/// the template's match set is compared against the match set computed
	/// from each entity's independently materialized oracle state. The oracle
	/// carries the canonical resolution truth; the template reads the live
	/// surface; a divergence is a matching bug in one of them.
	/// </summary>
	public class FlyweightTemplateFilterTests
	{
		private const uint MovementId = 11;

		private const uint TagId = 12;

		private const uint EnumTagId = 13;

		private const string Domain = "FlyweightTemplateDomain";

		private enum FixtureKind
		{
			IntrinsicOnly,
			Deviation,
			Suppressed,
			LocalExtra,
			Inconsistent,
			Unbound,
			InvalidBinding,
			BoundToScout
		}

		private sealed class FixtureEntity
		{
			public EntityRef Ref;

			public FlyweightFlattenedOracle Oracle;

			public bool BindingValid;
		}

		private IntrinsicRegistry registry;

		private ArchECSEntityManager manager;

		private FlyweightEntityAccess access;

		private IntrinsicRef grunt;

		private IntrinsicRef scout;

		private readonly Dictionary<FixtureKind, FixtureEntity> fixture =
			new Dictionary<FixtureKind, FixtureEntity>();

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			registry.RegisterComponent<FlyweightNamedTag>(TagId, Domain);
			registry.RegisterComponent<FlyweightEnumTag>(EnumTagId, Domain);

			grunt = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Grunt"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 5.5f, Footwear = 1 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});

			scout = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Scout"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Scout" })
			});

			manager = new ArchECSEntityManager(worldId: 0);
			access = new FlyweightEntityAccess(registry, manager, Domain);

			BuildFixture();
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
		}

		private EntityRef Spawn()
		{
			Assert.IsTrue(manager.TrySpawn(new SpawnRequest(), out var descriptor, out var error),
				$"Spawn failed: {error}");
			return descriptor.Ref;
		}

		private ArchECSEntityDescriptor Descriptor(EntityRef entity)
		{
			Assert.IsTrue(manager.TryGetEntity(entity, out var descriptor));
			return (ArchECSEntityDescriptor)descriptor;
		}

		private void BuildFixture()
		{
			Add(FixtureKind.IntrinsicOnly);
			Add(FixtureKind.Deviation);
			Add(FixtureKind.Suppressed);
			Add(FixtureKind.LocalExtra);
			Add(FixtureKind.Inconsistent);
			Add(FixtureKind.Unbound);
			Add(FixtureKind.InvalidBinding);
			Add(FixtureKind.BoundToScout);
		}

		/// <summary>
		/// Builds one fixture entity on the surface and mirrors the identical
		/// operations into a fully materialized flattened oracle, so the two
		/// sides start from provably the same state.
		/// </summary>
		private void Add(FixtureKind kind)
		{
			var entity = Spawn();
			var item = new FixtureEntity { Ref = entity };

			switch (kind)
			{
				case FixtureKind.IntrinsicOnly:
					Bind(entity, item, grunt);
					break;

				case FixtureKind.Deviation:
					Bind(entity, item, grunt);
					Assert.IsTrue(access.SetEffective(entity,
						new FlyweightMovementConfig { Speed = 9f, Footwear = 2 }));
					item.Oracle.SetEffective(typeof(FlyweightMovementConfig),
						new FlyweightMovementConfig { Speed = 9f, Footwear = 2 });
					break;

				case FixtureKind.Suppressed:
					Bind(entity, item, grunt);
					Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
					item.Oracle.RemoveEffective(typeof(FlyweightMovementConfig));
					break;

				case FixtureKind.LocalExtra:
					Bind(entity, item, grunt);
					Assert.IsTrue(Descriptor(entity).TryAddComponent(
						new FlyweightLocalMarker { Value = 7 }));
					item.Oracle.RawSetLocal(typeof(FlyweightLocalMarker),
						new FlyweightLocalMarker { Value = 7 });
					break;

				case FixtureKind.Inconsistent:
					Bind(entity, item, grunt);
					Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
					item.Oracle.RemoveEffective(typeof(FlyweightMovementConfig));
					// A raw local add does not clear suppression: the
					// inconsistent native state (suppression + local value).
					Assert.IsTrue(Descriptor(entity).TryAddComponent(
						new FlyweightMovementConfig { Speed = 3f, Footwear = 9 }));
					item.Oracle.RawSetLocal(typeof(FlyweightMovementConfig),
						new FlyweightMovementConfig { Speed = 3f, Footwear = 9 });
					break;

				case FixtureKind.Unbound:
					// No binding: the binding requirement excludes it.
					item.BindingValid = false;
					break;

				case FixtureKind.InvalidBinding:
					// A binding component pinned to a record that does not
					// resolve in this registry (a foreign registry epoch).
					var foreignRegistry = new IntrinsicRegistry();
					foreignRegistry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
					var foreignRecord = foreignRegistry.Publish(
						new IntrinsicDefinitionId("Unit.Foreign"),
						new List<IntrinsicComponentEntry>
						{
							new IntrinsicComponentEntry(MovementId,
								new FlyweightMovementConfig { Speed = 1f, Footwear = 1 })
						});

					Assert.IsTrue(Descriptor(entity).TryAddComponent(
						new FlyweightBinding(foreignRecord, 1u, 0ul, null)));
					item.BindingValid = false;
					break;

				case FixtureKind.BoundToScout:
					Bind(entity, item, scout);
					break;

				default:
					throw new ArgumentOutOfRangeException(nameof(kind));
			}

			fixture[kind] = item;
		}

		private void Bind(EntityRef entity, FixtureEntity item, IntrinsicRef record)
		{
			Assert.IsTrue(access.TryBind(entity, record));
			item.Oracle = new FlyweightFlattenedOracle(registry);
			item.Oracle.Bind(record);
			item.BindingValid = true;
		}

		#region Expected-match computation (the independent oracle side)

		private HashSet<EntityRef> ExpectedMatches(
			EFlyweightFilterSource source,
			TemplateCardinality cardinality,
			Type[] types,
			Func<object, bool> predicate = null)
		{
			var expected = new HashSet<EntityRef>();

			foreach (var item in fixture.Values)
			{
				// The binding requirement is Required: unbound and
				// invalid-binding entities are never candidates.
				if (!item.BindingValid)
					continue;

				if (ComputeExpected(item.Oracle, source, cardinality, types, predicate))
					expected.Add(item.Ref);
			}

			return expected;
		}

		private bool ComputeExpected(
			FlyweightFlattenedOracle oracle,
			EFlyweightFilterSource source,
			TemplateCardinality cardinality,
			Type[] types,
			Func<object, bool> predicate)
		{
			bool Present(Type componentType)
			{
				switch (source)
				{
					case EFlyweightFilterSource.Local:
						return oracle.HasLocal(componentType);

					case EFlyweightFilterSource.Intrinsic:
						return RecordSupplies(oracle.Record, componentType);

					case EFlyweightFilterSource.Effective:
						return IsPresentSource(oracle.ResolveSource(componentType));

					default:
						return false;
				}
			}

			switch (cardinality)
			{
				case TemplateCardinality.All:
					foreach (var componentType in types)
					{
						if (!Present(componentType))
							return false;
					}

					break;

				case TemplateCardinality.Any:
					if (types.Length > 0)
					{
						bool any = false;

						foreach (var componentType in types)
						{
							if (Present(componentType))
							{
								any = true;
								break;
							}
						}

						if (!any)
							return false;
					}

					break;

				case TemplateCardinality.None:
					foreach (var componentType in types)
					{
						if (Present(componentType))
							return false;
					}

					break;

				case TemplateCardinality.OptionalOutput:
					// Never filters.
					break;
			}

			if (predicate != null)
			{
				// A value predicate requires presence in the selected source.
				if (!Present(types[0]))
					return false;

				object value;

				switch (source)
				{
					case EFlyweightFilterSource.Local:
						// The local source's value is the entity's raw local
						// component: a suppression never hides it (the
						// inconsistent native state keeps both).
						value = oracle.ReadLocal(types[0]);
						break;

					case EFlyweightFilterSource.Effective:
						value = oracle.ResolveValue(types[0]);
						break;

					case EFlyweightFilterSource.Intrinsic:
						value = ReadRecordValue(oracle.Record, types[0]);
						break;

					default:
						return false;
				}

				if (!predicate(value))
					return false;
			}

			return true;
		}

		private static bool IsPresentSource(EFlyweightEffectiveSource source)
		{
			return source == EFlyweightEffectiveSource.Intrinsic
				|| source == EFlyweightEffectiveSource.Deviation
				|| source == EFlyweightEffectiveSource.LocalOnly;
		}

		private bool RecordSupplies(IntrinsicRef record, Type componentType)
		{
			if (!registry.TryGetComponentId(componentType, out var componentId))
				return false;

			if (!registry.TryGetRecordComponentIds(record, out var componentIds))
				return false;

			foreach (var candidateId in componentIds)
			{
				if (candidateId == componentId)
					return true;
			}

			return false;
		}

		private object ReadRecordValue(IntrinsicRef record, Type componentType)
		{
			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException($"'{componentType}' is not registered.");

			var method = typeof(IIntrinsicRegistry).GetMethod(nameof(IIntrinsicRegistry.TryGetComponent));
			var generic = method.MakeGenericMethod(componentType);
			var arguments = new object[] { record, componentId, null };
			var resolved = (bool)generic.Invoke(registry, arguments);

			Assert.IsTrue(resolved, $"Record does not supply '{componentType}'.");
			return arguments[2];
		}

		#endregion

		#region Template execution side

		private HashSet<EntityRef> CollectMatches(FlyweightEffectiveEntityTemplate template)
		{
			var matched = new HashSet<EntityRef>();
			template.Run((entity, context) => matched.Add(entity));
			return matched;
		}

		private FlyweightSystemTemplateBuilder Builder()
		{
			return new FlyweightSystemTemplateBuilder(manager, access, registry).RequireBinding();
		}

		private static Type[] Types(params Type[] types) => types;

		private EntityRef Ref(FixtureKind kind) => fixture[kind].Ref;

		#endregion

		#region Typed predicate holders (the typed declaration surface)

		private static class Predicates
		{
			public static readonly Func<FlyweightMovementConfig, bool> AtLeastFive =
				movement => movement.Speed >= 5f;

			public static readonly Func<FlyweightMovementConfig, bool> RecordSpeed =
				movement => movement.Speed == 5.5f;

			public static readonly Func<FlyweightMovementConfig, bool> DeviationOnly =
				movement => movement.Speed == 9f;

			public static readonly Func<FlyweightMovementConfig, bool> Nobody =
				movement => movement.Speed >= 100f;

			public static readonly Func<FlyweightNamedTag, bool> ScoutNamed =
				tag => tag.Name == "Scout";
		}

		#endregion

		#region Local source

		[Test]
		public void FT01_LocalAll_Movement_MatchesLocalsOnly()
		{
			var template = Builder()
				.LocalAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(2, expected.Count);
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Deviation));
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Inconsistent));
		}

		[Test]
		public void FT02_LocalAll_LocalExtraOutsideSchema_MatchesOnlyTheExtra()
		{
			var template = Builder()
				.LocalAll(Types(typeof(FlyweightLocalMarker)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.All,
				Types(typeof(FlyweightLocalMarker)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(1, expected.Count);
			TemplateAssertions.Contains(expected, Ref(FixtureKind.LocalExtra));
		}

		[Test]
		public void FT03_LocalAny_MovementOrTag_ImposesTheUnion()
		{
			var template = Builder()
				.LocalAny(Types(typeof(FlyweightMovementConfig), typeof(FlyweightNamedTag)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.Any,
				Types(typeof(FlyweightMovementConfig), typeof(FlyweightNamedTag)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(2, expected.Count);
		}

		[Test]
		public void FT04_LocalNone_Movement_ExcludesEveryLocalMovementCarrier()
		{
			var template = Builder()
				.LocalNone(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.None,
				Types(typeof(FlyweightMovementConfig)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(4, expected.Count);
			Assert.IsFalse(expected.Contains(Ref(FixtureKind.Deviation)));
			Assert.IsFalse(expected.Contains(Ref(FixtureKind.Inconsistent)));
		}

		[Test]
		public void FT05_LocalAny_Empty_ImposesNoRestriction()
		{
			var template = Builder()
				.LocalAny()
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.Any,
				Array.Empty<Type>());

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(6, expected.Count);
		}

		[Test]
		public void FT06_LocalAll_Empty_IsVacuouslySatisfied()
		{
			var template = Builder()
				.LocalAll()
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.All,
				Array.Empty<Type>());

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(6, expected.Count);
		}

		[Test]
		public void FT07_LocalNone_Empty_IsVacuouslySatisfied()
		{
			var template = Builder()
				.LocalNone()
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.None,
				Array.Empty<Type>());

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(6, expected.Count);
		}

		[Test]
		public void FT08_LocalWhere_MatchingPredicate_SelectsPresentMatchingValues()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Local, Predicates.AtLeastFive)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)),
				value => ((FlyweightMovementConfig)value).Speed >= 5f);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(1, expected.Count);
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Deviation));
		}

		[Test]
		public void FT09_LocalWhere_NonMatchingPredicate_MatchesNothing()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Local, Predicates.Nobody)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)),
				value => ((FlyweightMovementConfig)value).Speed >= 100f);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(0, expected.Count);
		}

		[Test]
		public void FT10_LocalWhere_OverAbsentComponent_DoesNotMatch()
		{
			// No fixture entity carries a local tag: the predicate over the
			// absent component must not match anything.
			var template = Builder()
				.Where(EFlyweightFilterSource.Local, Predicates.ScoutNamed)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.All,
				Types(typeof(FlyweightNamedTag)),
				value => true);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(0, expected.Count);
		}

		#endregion

		#region Intrinsic source

		[Test]
		public void FT11_IntrinsicAll_Movement_IgnoresDeviationAndSuppression()
		{
			var template = Builder()
				.IntrinsicAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));

			// The deviation and the suppressed carriers still match: the
			// intrinsic source names the record, not the entity's state.
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Deviation));
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Suppressed));
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Inconsistent));
			Assert.IsFalse(expected.Contains(Ref(FixtureKind.BoundToScout)));
			Assert.AreEqual(5, expected.Count);
		}

		[Test]
		public void FT12_IntrinsicAll_MultipleTypes_RecordSuppliesAll()
		{
			var template = Builder()
				.IntrinsicAll(Types(typeof(FlyweightNamedTag), typeof(FlyweightEnumTag)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.All,
				Types(typeof(FlyweightNamedTag), typeof(FlyweightEnumTag)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(5, expected.Count);
		}

		[Test]
		public void FT13_IntrinsicNone_Movement_MatchesOnlyTheRecordLackingIt()
		{
			var template = Builder()
				.IntrinsicNone(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.None,
				Types(typeof(FlyweightMovementConfig)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(1, expected.Count);
			TemplateAssertions.Contains(expected, Ref(FixtureKind.BoundToScout));
		}

		[Test]
		public void FT14_IntrinsicAny_Empty_ImposesNoRestriction()
		{
			var template = Builder()
				.IntrinsicAny()
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.Any,
				Array.Empty<Type>());

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(6, expected.Count);
		}

		[Test]
		public void FT14b_IntrinsicAny_NonEmpty_SelectsAnyRecordSupplyingAListedType()
		{
			// Non-empty IntrinsicAny: entities whose bound record supplies at
			// least one listed intrinsic type match, regardless of local
			// deviation or suppression (the intrinsic source ignores both).
			var template = Builder()
				.IntrinsicAny(Types(typeof(FlyweightMovementConfig), typeof(FlyweightNamedTag)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.Any,
				Types(typeof(FlyweightMovementConfig), typeof(FlyweightNamedTag)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(6, expected.Count);
		}

		[Test]
		public void FT15_IntrinsicWhere_RecordValue_NotTheDeviation()
		{
			// The predicate reads the record's value (5.5), so the deviation
			// entity (local 9) still matches: the intrinsic source ignores the
			// local override.
			var template = Builder()
				.Where(EFlyweightFilterSource.Intrinsic, Predicates.RecordSpeed)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)),
				value => ((FlyweightMovementConfig)value).Speed == 5.5f);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(5, expected.Count);
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Deviation));
		}

		[Test]
		public void FT16_IntrinsicWhere_OverAbsentComponent_DoesNotMatch()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Intrinsic, Predicates.Nobody)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)),
				value => ((FlyweightMovementConfig)value).Speed >= 100f);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(0, expected.Count);
		}

		#endregion

		#region Effective source

		[Test]
		public void FT17_EffectiveAll_Movement_SelectsPresentEffectiveValues()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));

			// Intrinsic-only and deviation carry present effective values; the
			// suppressed and inconsistent carriers are excluded.
			TemplateAssertions.Contains(expected, Ref(FixtureKind.IntrinsicOnly));
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Deviation));
			Assert.IsFalse(expected.Contains(Ref(FixtureKind.Suppressed)));
			Assert.IsFalse(expected.Contains(Ref(FixtureKind.Inconsistent)));
			Assert.AreEqual(3, expected.Count);
		}

		[Test]
		public void FT18_EffectiveNone_Movement_IncludesSuppressionAndAbsence()
		{
			var template = Builder()
				.EffectiveNone(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.None,
				Types(typeof(FlyweightMovementConfig)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));

			// Explicit suppression (including the inconsistent native state)
			// and the record-lacking entity count as effective absence.
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Suppressed));
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Inconsistent));
			TemplateAssertions.Contains(expected, Ref(FixtureKind.BoundToScout));
			Assert.AreEqual(3, expected.Count);
		}

		[Test]
		public void FT19_EffectiveAny_Empty_ImposesNoRestriction()
		{
			var template = Builder()
				.EffectiveAny()
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.Any,
				Array.Empty<Type>());

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(6, expected.Count);
		}

		[Test]
		public void FT19b_EffectiveAny_NonEmpty_SelectsAnyEffectiveSupplyOfAListedType()
		{
			// Non-empty EffectiveAny: entities whose EFFECTIVE state supplies at
			// least one listed type match — an intrinsic-only carrier qualifies
			// through its record; a suppressed carrier does NOT (effective absence).
			var template = Builder()
				.EffectiveAny(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.Any,
				Types(typeof(FlyweightMovementConfig)));

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
		}

		[Test]
		public void FT20_EffectiveWhere_SelectsEffectiveValuesIncludingIntrinsic()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Effective, Predicates.AtLeastFive)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)),
				value => ((FlyweightMovementConfig)value).Speed >= 5f);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));

			// The intrinsic carriers (5.5) and the deviation (9) match; the
			// suppressed carriers (effective absence) do not.
			Assert.AreEqual(3, expected.Count);
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Deviation));
			Assert.IsFalse(expected.Contains(Ref(FixtureKind.Suppressed)));
		}

		[Test]
		public void FT21_EffectiveWhere_DeviationValueSelected()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Effective, Predicates.DeviationOnly)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)),
				value => ((FlyweightMovementConfig)value).Speed == 9f);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(1, expected.Count);
			TemplateAssertions.Contains(expected, Ref(FixtureKind.Deviation));
		}

		[Test]
		public void FT22_EffectiveWhere_OverAbsentComponent_DoesNotMatch()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Effective, Predicates.Nobody)
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)),
				value => ((FlyweightMovementConfig)value).Speed >= 100f);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(0, expected.Count);
		}

		#endregion

		#region OptionalOutput

		[Test]
		public void FT23_OptionalLocalOutput_NeverFilters()
		{
			var withOutput = Builder()
				.OptionalLocalOutput(Types(typeof(FlyweightMovementConfig)))
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var withoutOutput = Builder()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			TemplateAssertions.AreEquivalent(CollectMatches(withoutOutput), CollectMatches(withOutput));

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.All,
				Types(typeof(FlyweightNamedTag)));

			Assert.AreEqual(6, expected.Count);
		}

		[Test]
		public void FT24_OptionalIntrinsicOutput_NeverFilters()
		{
			var withOutput = Builder()
				.OptionalIntrinsicOutput(Types(typeof(FlyweightEnumTag)))
				.EffectiveNone(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var withoutOutput = Builder()
				.EffectiveNone(Types(typeof(FlyweightMovementConfig)))
				.Build();

			TemplateAssertions.AreEquivalent(CollectMatches(withoutOutput), CollectMatches(withOutput));
		}

		[Test]
		public void FT25_OptionalEffectiveOutput_NeverFilters()
		{
			var template = Builder()
				.OptionalEffectiveOutput(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.Any,
				Array.Empty<Type>());

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(6, expected.Count);
		}

		#endregion

		#region Combined filters and boundaries

		[Test]
		public void FT26_CombinedFilters_AreConjunctive()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.IntrinsicAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var expected = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)));

			var expectedIntrinsic = ExpectedMatches(
				EFlyweightFilterSource.Intrinsic, TemplateCardinality.All,
				Types(typeof(FlyweightNamedTag)));

			expected.IntersectWith(expectedIntrinsic);

			TemplateAssertions.AreEquivalent(expected, CollectMatches(template));
			Assert.AreEqual(3, expected.Count);
		}

		[Test]
		public void FT27_CombinedLocalNoneAndEffectiveAll_ConjoinCorrectly()
		{
			var template = Builder()
				.LocalNone(Types(typeof(FlyweightMovementConfig)))
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var localNone = ExpectedMatches(
				EFlyweightFilterSource.Local, TemplateCardinality.None,
				Types(typeof(FlyweightMovementConfig)));

			var effectiveAll = ExpectedMatches(
				EFlyweightFilterSource.Effective, TemplateCardinality.All,
				Types(typeof(FlyweightMovementConfig)));

			localNone.IntersectWith(effectiveAll);

			TemplateAssertions.AreEquivalent(localNone, CollectMatches(template));
			Assert.AreEqual(2, localNone.Count);
			TemplateAssertions.Contains(localNone, Ref(FixtureKind.IntrinsicOnly));
			TemplateAssertions.Contains(localNone, Ref(FixtureKind.LocalExtra));
		}

		[Test]
		public void FT28_BindingRequirement_NotDeclared_RejectsBuild()
		{
			var builder = new FlyweightSystemTemplateBuilder(manager, access, registry);

			var exception = Assert.Throws<InvalidOperationException>(
				() => builder.EffectiveAll(Types(typeof(FlyweightMovementConfig))).Build());

			StringAssert.Contains("RequireBinding", exception.Message);
		}

		[Test]
		public void FT29_BindingRequirement_ExcludesUnboundAndInvalidEntities()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var matched = CollectMatches(template);

			Assert.IsFalse(matched.Contains(Ref(FixtureKind.Unbound)));
			Assert.IsFalse(matched.Contains(Ref(FixtureKind.InvalidBinding)));
			Assert.AreEqual(6, matched.Count);
		}

		[Test]
		public void FT30_UnregisteredType_IntrinsicFilter_RejectsBuild()
		{
			var builder = Builder();

			var exception = Assert.Throws<ArgumentException>(
				() => builder.IntrinsicAll(Types(typeof(FlyweightLocalMarker))));

			StringAssert.Contains("not registered", exception.Message);
		}

		[Test]
		public void FT31_UnregisteredType_EffectiveFilter_RejectsBuild()
		{
			var builder = Builder();

			var exception = Assert.Throws<ArgumentException>(
				() => builder.EffectiveAll(Types(typeof(FlyweightLocalMarker))));

			StringAssert.Contains("not registered", exception.Message);
		}

		[Test]
		public void FT32_UnregisteredType_Predicate_RejectsBuild()
		{
			var builder = Builder();

			var exception = Assert.Throws<ArgumentException>(
				() => builder.Where(EFlyweightFilterSource.Effective,
					(FlyweightLocalMarker marker) => marker.Value >= 0));

			StringAssert.Contains("not registered", exception.Message);
		}

		[Test]
		public void FT33_NullPredicate_RejectsDeclaration()
		{
			var builder = Builder();

			Assert.Throws<ArgumentNullException>(
				() => builder.Where(EFlyweightFilterSource.Local,
					(Func<FlyweightMovementConfig, bool>)null));
		}

		#endregion
	}

	/// <summary>
	/// Set and containment assertions for the template proofs, kept local so
	/// the proofs do not depend on a specific NUnit collection-assertion
	/// overload set.
	/// </summary>
	internal static class TemplateAssertions
	{
		public static void AreEquivalent(IEnumerable<EntityRef> expected, IEnumerable<EntityRef> actual)
		{
			Assert.IsTrue(
				new HashSet<EntityRef>(expected).SetEquals(new HashSet<EntityRef>(actual)),
				"The match sets differ.");
		}

		public static void Contains<T>(IEnumerable<T> collection, T item)
		{
			Assert.IsTrue(collection.Contains(item), $"Expected the match set to contain {item}.");
		}

		public static void DoesNotContain<T>(IEnumerable<T> collection, T item)
		{
			Assert.IsFalse(collection.Contains(item), $"Expected the match set not to contain {item}.");
		}
	}
}
