using System;

using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// The pure shared result of the grouped-template proofs: derived once per
	/// record group from the record's components.
	/// </summary>
	public struct GroupedUnitStats
	{
		public bool HasMovement;
		public int SpeedTicks;
		public string TagName;
	}

	/// <summary>
	/// Grouped execution proofs for the intrinsic-group system template: the
	/// grouped path produces the same qualifying entities and the same
	/// per-entity results as the per-entity effective-entity path over a fully
	/// materialized oracle; the pure shared phase runs once per distinct used
	/// record group, entirely before any combine call; the combine phase
	/// preserves the declared stable re-grouped order with event and RNG
	/// equivalence; the group index and match cache are non-owning (a cached
	/// record retires when no lease or binding holds it, and a retired record's
	/// slot reuse never aliases a stale cache entry); cache epochs are monotonic
	/// and rollback-safe (a stale cache cannot resolve after a restore, even
	/// when the restore brings a record's slot and generation back); caches
	/// invalidate on structural change, record retirement, and restore while
	/// idempotent no-ops keep them useful; enumeration revalidates the cheap
	/// untracked facts (entity liveness and ordinary local component presence)
	/// so the grouped path stays equivalent across entity death and local
	/// component changes; and the template composes the universe's declared-access
	/// scheduling seams rather than a parallel scheduler.
	/// </summary>
	public class FlyweightGroupedTemplateTests
	{
		private const uint MovementId = 31;

		private const uint TagId = 32;

		private const string Domain = "FlyweightGroupedTemplateDomain";

		private enum FixtureKind
		{
			IntrinsicOnly,
			Deviation,
			Suppressed,
			LocalExtra,
			BoundToScout,
			Unbound,
			InvalidBinding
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

			grunt = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Grunt"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 5.5f, Footwear = 1 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" })
			});

			scout = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Scout"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Scout" })
			});

			manager = new ArchECSEntityManager(worldId: 0);
			access = new FlyweightEntityAccess(registry, manager, Domain);

			foreach (FixtureKind kind in new[]
			{
				FixtureKind.IntrinsicOnly,
				FixtureKind.Deviation,
				FixtureKind.Suppressed,
				FixtureKind.LocalExtra,
				FixtureKind.BoundToScout,
				FixtureKind.Unbound,
				FixtureKind.InvalidBinding
			})
			{
				Add(kind);
			}
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
		}

		private EntityRef Entity(FixtureKind kind) => fixture[kind].Ref;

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

				case FixtureKind.Unbound:
					item.BindingValid = false;
					break;

				case FixtureKind.InvalidBinding:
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

		private FlyweightIntrinsicGroupTemplateBuilder GroupBuilder()
		{
			return new FlyweightIntrinsicGroupTemplateBuilder(manager, access, registry)
				.RequireBinding()
				.StableGroupOrder();
		}

		private FlyweightSystemTemplateBuilder PerEntityBuilder()
		{
			return new FlyweightSystemTemplateBuilder(manager, access, registry).RequireBinding();
		}

		private static Type[] Types(params Type[] types) => types;

		/// <summary>
		/// The pure shared derivation: the group's result from the record only
		/// (movement speed ticks and the tag name).
		/// </summary>
		private GroupedUnitStats DeriveStats(IntrinsicRef record)
		{
			var stats = new GroupedUnitStats();

			if (registry.TryGetComponentId(typeof(FlyweightMovementConfig), out var movementId)
				&& registry.TryGetComponent(record, movementId, out FlyweightMovementConfig movement))
			{
				stats.HasMovement = true;
				stats.SpeedTicks = (int)(movement.Speed * 10f) + movement.Footwear;
			}

			if (registry.TryGetComponentId(typeof(FlyweightNamedTag), out var tagId)
				&& registry.TryGetComponent(record, tagId, out FlyweightNamedTag tag))
			{
				stats.TagName = tag.Name;
			}

			return stats;
		}

		/// <summary>
		/// The pure shared phase under test: derives the group's result from the
		/// record only, recording every invocation's record reference for the
		/// once-per-group proofs.
		/// </summary>
		private Func<IntrinsicRef, GroupedUnitStats> StatsShared(List<IntrinsicRef> calls)
		{
			return record =>
			{
				calls.Add(record);
				return DeriveStats(record);
			};
		}

		private static GroupedUnitStats ExpectedGruntStats() =>
			new GroupedUnitStats { HasMovement = true, SpeedTicks = 56, TagName = "Grunt" };

		private static GroupedUnitStats ExpectedScoutStats() =>
			new GroupedUnitStats { HasMovement = false, SpeedTicks = 0, TagName = "Scout" };

		#region Equivalence with the per-entity path and the oracle

		[Test]
		public void GT01_GroupedExecution_MatchesOracleAndPerEntityPath_SetEquality()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var grouped = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => grouped.Add(entity));

			var perEntity = new HashSet<EntityRef>();
			PerEntityBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build()
				.Run((entity, context) => perEntity.Add(entity));

			var expected = new HashSet<EntityRef>
			{
				Entity(FixtureKind.IntrinsicOnly),
				Entity(FixtureKind.Deviation),
				Entity(FixtureKind.LocalExtra)
			};

			// The oracle carries the canonical resolution truth: the effective
			// movement is present for the intrinsic-only entity (through its
			// record), the deviation entity (through its local override), and
			// the local-extra entity (through its record); the suppressed
			// entity is absent, the scout-bound entity has no movement at all,
			// and the unbound / invalid-binding entities are never candidates.
			foreach (var item in fixture.Values)
			{
				if (!item.BindingValid)
					continue;

				var source = item.Oracle.ResolveSource(typeof(FlyweightMovementConfig));
				if (source == EFlyweightEffectiveSource.Intrinsic
					|| source == EFlyweightEffectiveSource.Deviation
					|| source == EFlyweightEffectiveSource.LocalOnly)
				{
					expected.Add(item.Ref);
				}
			}

			TemplateAssertions.AreEquivalent(expected, grouped);
			TemplateAssertions.AreEquivalent(expected, perEntity);
			Assert.IsFalse(grouped.Contains(Entity(FixtureKind.Suppressed)));
			Assert.IsFalse(grouped.Contains(Entity(FixtureKind.BoundToScout)));
			Assert.IsFalse(grouped.Contains(Entity(FixtureKind.Unbound)));
			Assert.IsFalse(grouped.Contains(Entity(FixtureKind.InvalidBinding)));
		}

		[Test]
		public void GT02_GroupedExecution_PerEntityResults_EqualToPerEntityPath()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var groupedReads = new Dictionary<EntityRef, (EFlyweightEffectiveSource Source, FlyweightMovementConfig Value)>();
			template.Run((entity, stats, context) =>
			{
				Assert.IsTrue(stats.Equals(ExpectedGruntStats()));

				Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(entity, out var effective));
				groupedReads[entity] = (effective.Source, effective.Value);

				// The record value and the local marker read through the
				// grouped context match the per-entity path's semantics.
				Assert.IsTrue(context.TryGetIntrinsic<FlyweightMovementConfig>(entity, out var intrinsic));
				Assert.AreEqual(5.5f, intrinsic.Speed);

				if (entity == Entity(FixtureKind.LocalExtra))
				{
					Assert.IsTrue(context.TryGetLocal<FlyweightLocalMarker>(entity, out var marker));
					Assert.AreEqual(7, marker.Value);
				}
			});

			var perEntityReads = new Dictionary<EntityRef, (EFlyweightEffectiveSource Source, FlyweightMovementConfig Value)>();
			PerEntityBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build()
				.Run((entity, context) =>
				{
					Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(entity, out var effective));
					perEntityReads[entity] = (effective.Source, effective.Value);
				});

			// Per-entity results are equal across both arms (compared as a
			// set keyed by entity — the grouped arm's order is the declared
			// stable re-grouped order, not the per-entity arm's order).
			Assert.AreEqual(perEntityReads.Count, groupedReads.Count);
			foreach (var pair in perEntityReads)
			{
				Assert.IsTrue(groupedReads.ContainsKey(pair.Key),
					$"Entity {pair.Key} qualified per-entity but not grouped.");

				var grouped = groupedReads[pair.Key];
				Assert.AreEqual(pair.Value.Source, grouped.Source);
				Assert.AreEqual(pair.Value.Value.Speed, grouped.Value.Speed);
				Assert.AreEqual(pair.Value.Value.Footwear, grouped.Value.Footwear);

				// The oracle carries the same resolution truth.
				var oracle = fixture.Values.Single(item => item.Ref == pair.Key).Oracle;
				Assert.AreEqual(oracle.ResolveSource(typeof(FlyweightMovementConfig)), grouped.Source);
			}
		}

		[Test]
		public void GT03_GroupedExecution_ExactlyOncePerQualifyingEntity()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var invocations = new Dictionary<EntityRef, int>();
			var matched = template.Run((entity, stats, context) =>
				invocations[entity] = invocations.TryGetValue(entity, out var count) ? count + 1 : 1);

			Assert.AreEqual(3, matched);
			Assert.AreEqual(3, invocations.Count);
			foreach (var count in invocations.Values)
				Assert.AreEqual(1, count);
		}

		[Test]
		public void GT04_GroupedExecution_EquivalentToPerEntityPath_AcrossFilterMatrix()
		{
			var movement = Types(typeof(FlyweightMovementConfig));
			var tag = Types(typeof(FlyweightNamedTag));
			var marker = Types(typeof(FlyweightLocalMarker));

			var combinations = new List<(string Name, Action<FlyweightSystemTemplateBuilder> PerEntity, Action<FlyweightIntrinsicGroupTemplateBuilder> Grouped)>
			{
				("EffectiveAll", b => b.EffectiveAll(movement), g => g.EffectiveAll(movement)),
				("EffectiveNone", b => b.EffectiveNone(movement), g => g.EffectiveNone(movement)),
				("EffectiveAnyTag", b => b.EffectiveAny(tag), g => g.EffectiveAny(tag)),
				("IntrinsicAll", b => b.IntrinsicAll(movement), g => g.IntrinsicAll(movement)),
				("IntrinsicNoneTag", b => b.IntrinsicNone(tag), g => g.IntrinsicNone(tag)),
				("LocalAllMarker", b => b.LocalAll(marker), g => g.LocalAll(marker)),
				("LocalNoneMarker", b => b.LocalNone(marker), g => g.LocalNone(marker)),
				("EffectivePredicate",
					b => b.Where(EFlyweightFilterSource.Effective, (FlyweightMovementConfig m) => m.Speed >= 5f),
					g => g.Where(EFlyweightFilterSource.Effective, (FlyweightMovementConfig m) => m.Speed >= 5f)),
				("LocalPredicate",
					b => b.Where(EFlyweightFilterSource.Local, (FlyweightLocalMarker m) => m.Value == 7),
					g => g.Where(EFlyweightFilterSource.Local, (FlyweightLocalMarker m) => m.Value == 7)),
				("Combined",
					b => b.EffectiveAll(movement).LocalNone(marker),
					g => g.EffectiveAll(movement).LocalNone(marker))
			};

			foreach (var combination in combinations)
			{
				var perEntity = new HashSet<EntityRef>();
				var perEntityBuilder = PerEntityBuilder();
				combination.PerEntity(perEntityBuilder);
				perEntityBuilder.Build()
					.Run((entity, context) => perEntity.Add(entity));

				var calls = new List<IntrinsicRef>();
				var grouped = new HashSet<EntityRef>();
				var groupedBuilder = GroupBuilder();
				combination.Grouped(groupedBuilder);
				groupedBuilder
					.Shared(_ => 0)
					.Run((entity, stats, context) => grouped.Add(entity));

				TemplateAssertions.AreEquivalent(perEntity, grouped);
			}
		}

		#endregion

		#region Shared phase — once per used record group

		[Test]
		public void GT05_SharedPhase_RunsOncePerUsedGroup_NotPerEntity()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			// The grunt group holds three matching entities (intrinsic-only,
			// deviation, local-extra); the shared phase runs once for the
			// group, not once per entity.
			template.Run((entity, stats, context) => { });

			Assert.AreEqual(1, calls.Count);
			Assert.AreEqual(grunt, calls[0]);
		}

		[Test]
		public void GT06_SharedPhase_UnusedRecord_NeverComputed()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			// The scout record is live and its entity is bound, but the scout
			// record supplies no movement: the scout group is not used by a
			// matching entity, so its shared result is never computed. A record
			// published but never bound has no group at all.
			var unused = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Unused"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 1f, Footwear = 0 })
			});

			template.Run((entity, stats, context) => { });

			Assert.AreEqual(1, calls.Count);
			Assert.AreEqual(grunt, calls[0]);
			Assert.IsFalse(calls.Contains(scout));
			Assert.IsFalse(calls.Contains(unused));
		}

		[Test]
		public void GT07_SharedPhase_EmptyGroup_NoComputationNoCrash()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.LocalAll(Types(typeof(FlyweightLocalMarker)))
				.Shared(StatsShared(calls));

			// A record with no bound entities never enters the index: the run
			// matches, computes no shared result for it, and does not crash.
			var empty = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Empty"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 1f, Footwear = 0 })
			});

			var matched = template.Run((entity, stats, context) => { });

			Assert.AreEqual(1, matched);
			Assert.IsFalse(calls.Contains(empty));
			Assert.AreEqual(1, template.MatchCount());
		}

		[Test]
		public void GT08_SharedPhase_CompletesBeforeAnyCombine_CombineCannotAffectIt()
		{
			var calls = new List<IntrinsicRef>();
			var log = new List<string>();

			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(record =>
				{
					calls.Add(record);
					log.Add("shared");
					return DeriveStats(record);
				});

			var matched = template.Run((entity, stats, context) =>
			{
				log.Add("combine:" + entity.Id);

				// A combine callback that mutates flyweight state cannot
				// affect the shared results: they were computed entirely
				// before any combine call and depend only on the record.
				if (entity == Entity(FixtureKind.IntrinsicOnly))
				{
					Assert.IsTrue(access.SetEffective(entity,
						new FlyweightMovementConfig { Speed = 100f, Footwear = 99 }));
				}
			});

			Assert.AreEqual(3, matched);

			int firstCombine = log.FindIndex(entry => entry.StartsWith("combine:"));
			int lastShared = log.FindLastIndex(entry => entry == "shared");
			Assert.IsTrue(lastShared < firstCombine,
				"Every shared-phase invocation must complete before the first combine call.");

			// The shared results stayed record-derived despite the mid-run
			// mutation: a second run recomputes from the records, unchanged.
			calls.Clear();
			template.Run((entity, stats, context) =>
				Assert.IsTrue(stats.Equals(ExpectedGruntStats())));
		}

		[Test]
		public void GT09_SharedPhase_RetiredRecordGroup_SkippedAtEnumeration()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });
			Assert.AreEqual(1, calls.Count);

			// Unbind every grunt-bound entity (releasing the leases) and retire
			// the record; the cached group's record no longer resolves, so the
			// grouped path skips it at enumeration without the shared phase
			// ever running for it again.
			foreach (FixtureKind kind in new[]
			{
				FixtureKind.IntrinsicOnly, FixtureKind.Deviation,
				FixtureKind.Suppressed, FixtureKind.LocalExtra
			})
			{
				Assert.IsTrue(access.UnbindAndDropDefaults(Entity(kind)));
				fixture[kind].Oracle.UnbindAndDropDefaults();
			}

			Assert.IsTrue(registry.TryRetire(grunt));

			calls.Clear();
			var matched = template.Run((entity, stats, context) => { });

			Assert.AreEqual(0, matched);
			Assert.AreEqual(0, calls.Count);
		}

		#endregion

		#region Combine order, events, and RNG equivalence

		[Test]
		public void GT10_CombineOrder_StableGroupOrderThenEntityIdentity()
		{
			// A definition that sorts BEFORE the orc definitions but was
			// published (and bound) last: group order follows the stable
			// definition identity, not the backend enumeration or slot order.
			var aaa = registry.Publish(new IntrinsicDefinitionId("Unit.Aaa.Elite"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 7f, Footwear = 3 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Elite" })
			});

			var aaaEntity = Spawn();
			Assert.IsTrue(access.TryBind(aaaEntity, aaa));

			// The scout entity gains a movement deviation so the scout group is
			// used too: three used groups, ordered by definition identity.
			Assert.IsTrue(access.SetEffective(Entity(FixtureKind.BoundToScout),
				new FlyweightMovementConfig { Speed = 2f, Footwear = 0 }));
			fixture[FixtureKind.BoundToScout].Oracle.SetEffective(typeof(FlyweightMovementConfig),
				new FlyweightMovementConfig { Speed = 2f, Footwear = 0 });

			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var order = new List<EntityRef>();
			template.Run((entity, stats, context) => order.Add(entity));

			var expected = new List<EntityRef>
			{
				aaaEntity,
				Entity(FixtureKind.IntrinsicOnly),
				Entity(FixtureKind.Deviation),
				Entity(FixtureKind.LocalExtra),
				Entity(FixtureKind.BoundToScout)
			};

			CollectionAssert.AreEqual(expected, order);
			CollectionAssert.AreEqual(
				new List<IntrinsicRef> { aaa, grunt, scout },
				calls);
		}

		[Test]
		public void GT11_CombineEvents_EquivalentToPerEntityOraclePath()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var groupedEvents = new Dictionary<EntityRef, (EFlyweightEffectiveSource Source, float Speed, int Footwear, GroupedUnitStats Stats)>();
			template.Run((entity, stats, context) =>
			{
				Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(entity, out var effective));
				groupedEvents[entity] = (effective.Source, effective.Value.Speed, effective.Value.Footwear, stats);
			});

			var perEntityEvents = new Dictionary<EntityRef, (EFlyweightEffectiveSource Source, float Speed, int Footwear)>();
			PerEntityBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build()
				.Run((entity, context) =>
				{
					Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(entity, out var effective));
					perEntityEvents[entity] = (effective.Source, effective.Value.Speed, effective.Value.Footwear);
				});

			Assert.AreEqual(perEntityEvents.Count, groupedEvents.Count);
			foreach (var pair in perEntityEvents)
			{
				Assert.IsTrue(groupedEvents.ContainsKey(pair.Key));
				var grouped = groupedEvents[pair.Key];
				Assert.AreEqual(pair.Value.Source, grouped.Source);
				Assert.AreEqual(pair.Value.Speed, grouped.Speed);
				Assert.AreEqual(pair.Value.Footwear, grouped.Footwear);
				Assert.IsTrue(grouped.Stats.Equals(ExpectedGruntStats()));

				var oracle = fixture.Values.Single(item => item.Ref == pair.Key).Oracle;
				Assert.AreEqual(oracle.ResolveSource(typeof(FlyweightMovementConfig)), grouped.Source);
			}
		}

		[Test]
		public void GT12_CombineRng_ReplayedInDeclaredOrder_IsDeterministicPerEntity()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var rng = new Random(12345);
			var draws = new Dictionary<EntityRef, int>();
			template.Run((entity, stats, context) => draws[entity] = rng.Next());

			// The expected draws replay the same RNG sequence over the
			// independently computed stable order: the grunt group (the only
			// used group — the scout entity does not qualify) in ascending
			// entity-reference identity order.
			var expectedOrder = new[]
				{
					Entity(FixtureKind.IntrinsicOnly),
					Entity(FixtureKind.Deviation),
					Entity(FixtureKind.LocalExtra)
				}
				.OrderBy(entity => entity.Id)
				.ThenBy(entity => entity.Generation)
				.ToList();

			var expectedRng = new Random(12345);
			var expected = expectedOrder.ToDictionary(entity => entity, entity => expectedRng.Next());

			CollectionAssert.AreEqual(expected.Values.ToList(), draws.Values.ToList());
			foreach (var pair in expected)
			{
				Assert.IsTrue(draws.ContainsKey(pair.Key));
				Assert.AreEqual(pair.Value, draws[pair.Key]);
			}
		}

		#endregion

		#region Non-owning caches

		[Test]
		public void GT13_NonOwningCache_CachedRecordRetiresWhenNoLeaseOrBindingHoldsIt()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			// Build the cache while the grunt group is populated: the cache
			// holds the record's generation-safe reference — a key, never a
			// lease or a retention handle.
			template.Run((entity, stats, context) => { });
			Assert.AreEqual(1, calls.Count);

			foreach (FixtureKind kind in new[]
			{
				FixtureKind.IntrinsicOnly, FixtureKind.Deviation,
				FixtureKind.Suppressed, FixtureKind.LocalExtra
			})
			{
				Assert.IsTrue(access.UnbindAndDropDefaults(Entity(kind)));
				fixture[kind].Oracle.UnbindAndDropDefaults();
			}

			// The retirement succeeds despite the stale cache entry: the cache
			// does not extend the record's lifetime.
			Assert.IsTrue(registry.TryRetire(grunt));
			Assert.IsFalse(registry.TryResolve(grunt, out _));

			calls.Clear();
			var matched = template.Run((entity, stats, context) => { });

			Assert.AreEqual(0, matched);
			Assert.AreEqual(0, calls.Count);
		}

		[Test]
		public void GT14_NonOwningCache_SlotReuse_NeverAliasesStaleEntry()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });

			foreach (FixtureKind kind in new[]
			{
				FixtureKind.IntrinsicOnly, FixtureKind.Deviation,
				FixtureKind.Suppressed, FixtureKind.LocalExtra
			})
			{
				Assert.IsTrue(access.UnbindAndDropDefaults(Entity(kind)));
				fixture[kind].Oracle.UnbindAndDropDefaults();
			}

			Assert.IsTrue(registry.TryRetire(grunt));

			// A new record reuses the retired record's slot with the advanced
			// generation: the stale grunt reference (old generation) never
			// aliases the new record's content.
			var chieftain = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Chieftain"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 12f, Footwear = 4 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Chieftain" })
			});

			Assert.IsFalse(registry.TryResolve(grunt, out _));
			Assert.IsTrue(registry.TryResolve(chieftain, out var info));
			Assert.AreEqual("Unit.Orc.Chieftain", info.DefinitionId.Value);

			Assert.IsTrue(access.TryBind(Entity(FixtureKind.IntrinsicOnly), chieftain));
			fixture[FixtureKind.IntrinsicOnly].Oracle = new FlyweightFlattenedOracle(registry);
			fixture[FixtureKind.IntrinsicOnly].Oracle.Bind(chieftain);

			calls.Clear();
			var grouped = new HashSet<EntityRef>();
			template.Run((entity, stats, context) =>
			{
				grouped.Add(entity);
				Assert.AreEqual("Chieftain", stats.TagName);
				Assert.AreEqual(124, stats.SpeedTicks);
			});

			TemplateAssertions.AreEquivalent(
				new HashSet<EntityRef> { Entity(FixtureKind.IntrinsicOnly) }, grouped);
			Assert.AreEqual(1, calls.Count);
			Assert.AreEqual(chieftain, calls[0]);
		}

		[Test]
		public void GT15_NonOwningCache_RetirementWithLiveBinding_Fails_CacheCreatesNoLease()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });

			// The cached reference creates no lease: a record whose binding
			// holds a lease still cannot be retired — the cache presence does
			// not change the registry's lifetime rule.
			Assert.IsFalse(registry.TryRetire(scout));
			Assert.IsTrue(registry.TryResolve(scout, out _));
		}

		#endregion

		#region Rollback-safe cache epochs

		[Test]
		public void GT16_RestoreInvalidatesCache_PreRestoreEntryCannotResolve()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			// Capture the registry state, then build the cache over it.
			var snapshot = registry.CaptureSnapshot();
			template.Run((entity, stats, context) => { });
			Assert.AreEqual(3, template.MatchCount());

			// Mutate after the capture: a new record the snapshot does not
			// carry, a rebind onto it, and a new deviation.
			var elite = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Elite"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 7f, Footwear = 3 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Elite" })
			});

			Assert.IsTrue(access.RebindAndReset(Entity(FixtureKind.IntrinsicOnly), elite));
			fixture[FixtureKind.IntrinsicOnly].Oracle.RebindAndReset(elite);

			Assert.IsTrue(access.SetEffective(Entity(FixtureKind.BoundToScout),
				new FlyweightMovementConfig { Speed = 2f, Footwear = 0 }));
			fixture[FixtureKind.BoundToScout].Oracle.SetEffective(typeof(FlyweightMovementConfig),
				new FlyweightMovementConfig { Speed = 2f, Footwear = 0 });

			var mutated = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => mutated.Add(entity));
			TemplateAssertions.AreEquivalent(
				new HashSet<EntityRef>
				{
					Entity(FixtureKind.IntrinsicOnly),
					Entity(FixtureKind.Deviation),
					Entity(FixtureKind.LocalExtra),
					Entity(FixtureKind.BoundToScout)
				},
				mutated);

			// Restore the captured registry state and rebuild the binding
			// leases — the documented restore integration point. The restore
			// brings the grunt record's slot and generation back to the exact
			// values the pre-restore cache referenced; the surface's epoch has
			// advanced and never regresses, so the stale cache cannot resolve.
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));
			access.RebuildBindingLeases();

			// The elite record the snapshot does not carry is gone; the
			// rebound entity's binding no longer resolves and is excluded. The
			// deviation and local components of the surviving entities are
			// entity state the registry restore does not roll back.
			Assert.IsFalse(registry.TryResolve(elite, out _));
			Assert.IsTrue(registry.TryResolve(grunt, out _));

			calls.Clear();
			var restored = new HashSet<EntityRef>();
			var restoredStats = new Dictionary<EntityRef, GroupedUnitStats>();
			template.Run((entity, stats, context) =>
			{
				restored.Add(entity);
				restoredStats[entity] = stats;

				Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(entity, out var effective));
				if (entity == Entity(FixtureKind.Deviation))
					Assert.AreEqual(EFlyweightEffectiveSource.Deviation, effective.Source);
				else if (entity == Entity(FixtureKind.BoundToScout))
					Assert.AreEqual(EFlyweightEffectiveSource.LocalOnly, effective.Source);
				else
					Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, effective.Source);
			});

			// A stale pre-restore cache would have included the rebound entity
			// (pre-mutation membership) — the correct post-restore set excludes
			// it and includes the deviation-qualified scout entity.
			TemplateAssertions.AreEquivalent(
				new HashSet<EntityRef>
				{
					Entity(FixtureKind.Deviation),
					Entity(FixtureKind.LocalExtra),
					Entity(FixtureKind.BoundToScout)
				},
				restored);

			Assert.IsFalse(restoredStats.ContainsKey(Entity(FixtureKind.IntrinsicOnly)));
			Assert.IsFalse(calls.Contains(elite));
			Assert.AreEqual(3, template.MatchCacheMissCount);
		}

		[Test]
		public void GT17_RestoreSlotReuse_StaleCacheEntryCannotAliasPostRestoreSlot()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });

			var snapshot = registry.CaptureSnapshot();

			// Unbind every grunt-bound entity, retire the record (the slot is
			// freed and its generation advances), and publish a new record that
			// reuses the slot.
			foreach (FixtureKind kind in new[]
			{
				FixtureKind.IntrinsicOnly, FixtureKind.Deviation,
				FixtureKind.Suppressed, FixtureKind.LocalExtra
			})
			{
				Assert.IsTrue(access.UnbindAndDropDefaults(Entity(kind)));
				fixture[kind].Oracle.UnbindAndDropDefaults();
			}

			Assert.IsTrue(registry.TryRetire(grunt));

			var reused = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Reused"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 8f, Footwear = 2 })
			});

			Assert.IsTrue(access.TryBind(Entity(FixtureKind.LocalExtra), reused));

			calls.Clear();
			template.Run((entity, stats, context) => { });
			Assert.AreEqual(1, calls.Count);
			Assert.AreEqual(reused, calls[0]);

			// Restore: the reused record (not in the snapshot) is gone, and the
			// retired record's slot and generation come back exactly. The
			// stale reference to the reused record carries the pre-retirement
			// generation values and must never resolve against the restored
			// allocator state; the rebound entity's binding is invalid.
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));
			access.RebuildBindingLeases();

			Assert.IsFalse(registry.TryResolve(reused, out _));
			Assert.IsTrue(registry.TryResolve(grunt, out _));

			calls.Clear();
			var matched = template.Run((entity, stats, context) => { });

			Assert.AreEqual(0, matched);
			Assert.AreEqual(0, calls.Count);
			Assert.IsFalse(registry.TryResolve(reused, out _));
		}

		[Test]
		public void GT18_EpochMonotonic_RepeatedMutateRestoreCycles_AlwaysRebuild()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			// First run builds; the next fresh run hits.
			template.Run((entity, stats, context) => { });
			template.Run((entity, stats, context) => { });
			Assert.AreEqual(1, template.MatchCacheMissCount);
			Assert.AreEqual(1, template.MatchCacheHitCount);

			// Cycle 1: a mutation invalidates; a restore invalidates again.
			Assert.IsTrue(access.SetEffective(Entity(FixtureKind.BoundToScout),
				new FlyweightMovementConfig { Speed = 2f, Footwear = 0 }));

			template.Run((entity, stats, context) => { });
			template.Run((entity, stats, context) => { });
			Assert.AreEqual(2, template.MatchCacheMissCount);
			Assert.AreEqual(2, template.MatchCacheHitCount);

			var snapshot = registry.CaptureSnapshot();
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));
			access.RebuildBindingLeases();

			template.Run((entity, stats, context) => { });
			template.Run((entity, stats, context) => { });
			Assert.AreEqual(3, template.MatchCacheMissCount);
			Assert.AreEqual(3, template.MatchCacheHitCount);
			Assert.AreEqual(3, template.GroupIndexRebuildCount);

			// After the restore the scout entity still carries its deviation
			// (entity state the registry restore does not roll back): the
			// rebuilt cache reflects the current state, not the pre-mutation
			// state the restored registry describes. The epoch never regressed,
			// so the repeated logical state cannot alias a stale cache entry.
			var matched = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => matched.Add(entity));
			Assert.AreEqual(4, matched.Count);
			Assert.IsTrue(matched.Contains(Entity(FixtureKind.BoundToScout)));
			Assert.AreEqual(4, template.MatchCacheHitCount);

			// Cycle 2: the same cycle repeats — every restore invalidates,
			// no matter how many times the logical state repeats.
			Assert.IsTrue(access.SetEffective(Entity(FixtureKind.IntrinsicOnly),
				new FlyweightMovementConfig { Speed = 3f, Footwear = 1 }));

			template.Run((entity, stats, context) => { });
			Assert.AreEqual(4, template.MatchCacheMissCount);
			Assert.AreEqual(4, template.GroupIndexRebuildCount);

			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));
			access.RebuildBindingLeases();

			template.Run((entity, stats, context) => { });
			Assert.AreEqual(5, template.MatchCacheMissCount);
			Assert.AreEqual(4, template.MatchCacheHitCount);
			Assert.AreEqual(5, template.GroupIndexRebuildCount);
		}

		#endregion

		#region Cache invalidation

		[Test]
		public void GT19_BindAfterCacheBuild_RebuildsAndIncludes()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });

			var added = Spawn();
			Assert.IsTrue(access.TryBind(added, grunt));

			var grouped = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => grouped.Add(entity));

			var perEntity = new HashSet<EntityRef>();
			PerEntityBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build()
				.Run((entity, context) => perEntity.Add(entity));

			TemplateAssertions.AreEquivalent(perEntity, grouped);
			Assert.IsTrue(grouped.Contains(added));
			Assert.AreEqual(2, template.MatchCacheMissCount);
		}

		[Test]
		public void GT20_RebindAfterCacheBuild_RebuildsMembership()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var first = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => first.Add(entity));
			Assert.IsTrue(first.Contains(Entity(FixtureKind.IntrinsicOnly)));

			Assert.IsTrue(access.RebindAndReset(Entity(FixtureKind.IntrinsicOnly), scout));
			fixture[FixtureKind.IntrinsicOnly].Oracle.RebindAndReset(scout);

			calls.Clear();
			var second = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => second.Add(entity));

			// The rebound entity moved to the scout group, which supplies no
			// movement: it no longer qualifies, and the grunt group's shared
			// result is still computed once.
			Assert.IsFalse(second.Contains(Entity(FixtureKind.IntrinsicOnly)));
			Assert.AreEqual(1, calls.Count);
			Assert.AreEqual(grunt, calls[0]);
		}

		[Test]
		public void GT21_UnbindAfterCacheBuild_RebuildsExcludes()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });

			Assert.IsTrue(access.UnbindAndDropDefaults(Entity(FixtureKind.Deviation)));
			fixture[FixtureKind.Deviation].Oracle.UnbindAndDropDefaults();

			var grouped = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => grouped.Add(entity));

			Assert.IsFalse(grouped.Contains(Entity(FixtureKind.Deviation)));
			Assert.AreEqual(2, grouped.Count);
		}

		[Test]
		public void GT22_DeviationAfterCacheBuild_RebuildsEffectiveChange()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var first = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => first.Add(entity));
			Assert.IsFalse(first.Contains(Entity(FixtureKind.BoundToScout)));

			// A deviation on a record-supplied component: the effective source
			// changes from Intrinsic to Deviation and the value changes — the
			// cached match set rebuilds and the per-entity read reflects it.
			Assert.IsTrue(access.SetEffective(Entity(FixtureKind.IntrinsicOnly),
				new FlyweightMovementConfig { Speed = 100f, Footwear = 9 }));
			fixture[FixtureKind.IntrinsicOnly].Oracle.SetEffective(typeof(FlyweightMovementConfig),
				new FlyweightMovementConfig { Speed = 100f, Footwear = 9 });

			var second = new HashSet<EntityRef>();
			template.Run((entity, stats, context) =>
			{
				second.Add(entity);

				if (entity == Entity(FixtureKind.IntrinsicOnly))
				{
					Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(entity, out var effective));
					Assert.AreEqual(EFlyweightEffectiveSource.Deviation, effective.Source);
					Assert.AreEqual(100f, effective.Value.Speed);
					Assert.AreEqual(9, effective.Value.Footwear);
				}
			});

			Assert.AreEqual(3, second.Count);
			Assert.AreEqual(2, template.MatchCacheMissCount);
		}

		[Test]
		public void GT23_SuppressionAfterCacheBuild_RebuildsExcludes()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });

			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(Entity(FixtureKind.IntrinsicOnly)));
			fixture[FixtureKind.IntrinsicOnly].Oracle.RemoveEffective(typeof(FlyweightMovementConfig));

			var grouped = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => grouped.Add(entity));

			Assert.IsFalse(grouped.Contains(Entity(FixtureKind.IntrinsicOnly)));
			Assert.AreEqual(2, grouped.Count);
		}

		[Test]
		public void GT24_IdempotentNoOps_DoNotInvalidateCaches()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });
			template.Run((entity, stats, context) => { });
			Assert.AreEqual(1, template.MatchCacheHitCount);

			// Removing an already-suppressed effective component and fetching
			// an existing unsuppressed deviation's writable reference are
			// idempotent no-ops: they mutate nothing, so the caches stay
			// useful across repeated no-op boundary operations.
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(Entity(FixtureKind.Suppressed)));
			var writable = access.GetWritable<FlyweightMovementConfig>(Entity(FixtureKind.Deviation));
			_ = writable;

			template.Run((entity, stats, context) => { });
			Assert.AreEqual(2, template.MatchCacheHitCount);
			Assert.AreEqual(1, template.MatchCacheMissCount);

			// A real mutation invalidates: the epoch advances.
			Assert.IsTrue(access.SetEffective(Entity(FixtureKind.Deviation),
				new FlyweightMovementConfig { Speed = 11f, Footwear = 3 }));

			template.Run((entity, stats, context) => { });
			Assert.AreEqual(2, template.MatchCacheMissCount);
		}

		#endregion

		#region Local presence revalidation

		[Test]
		public void GT25_LocalComponentAddedWithoutSurfaceOp_RevalidatedAtEnumeration()
		{
			var marker = Types(typeof(FlyweightLocalMarker));
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.LocalAll(marker)
				.Shared(StatsShared(calls));

			var first = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => first.Add(entity));
			TemplateAssertions.AreEquivalent(new HashSet<EntityRef> { Entity(FixtureKind.LocalExtra) }, first);

			// An ordinary local component added through the backend's ordinary
			// component API does not advance the flyweight surface's epoch;
			// the cached match set revalidates local presence at enumeration
			// and the candidate qualifies exactly as the per-entity path sees.
			Assert.IsTrue(Descriptor(Entity(FixtureKind.IntrinsicOnly)).TryAddComponent(
				new FlyweightLocalMarker { Value = 3 }));
			fixture[FixtureKind.IntrinsicOnly].Oracle.RawSetLocal(typeof(FlyweightLocalMarker),
				new FlyweightLocalMarker { Value = 3 });

			var second = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => second.Add(entity));

			var perEntity = new HashSet<EntityRef>();
			PerEntityBuilder()
				.LocalAll(marker)
				.Build()
				.Run((entity, context) => perEntity.Add(entity));

			TemplateAssertions.AreEquivalent(perEntity, second);
			Assert.IsTrue(second.Contains(Entity(FixtureKind.IntrinsicOnly)));
		}

		[Test]
		public void GT26_LocalComponentRemovedWithoutSurfaceOp_RevalidatedAtEnumeration()
		{
			var marker = Types(typeof(FlyweightLocalMarker));
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.LocalAll(marker)
				.Shared(StatsShared(calls));

			template.Run((entity, stats, context) => { });

			Assert.IsTrue(Descriptor(Entity(FixtureKind.LocalExtra)).TryRemoveComponent<FlyweightLocalMarker>());

			var grouped = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => grouped.Add(entity));

			var perEntity = new HashSet<EntityRef>();
			PerEntityBuilder()
				.LocalAll(marker)
				.Build()
				.Run((entity, context) => perEntity.Add(entity));

			TemplateAssertions.AreEquivalent(perEntity, grouped);
			Assert.AreEqual(0, grouped.Count);
		}

		[Test]
		public void GT27_LocalNoneFilter_TypeAddedAfterCacheBuild_Excluded()
		{
			var marker = Types(typeof(FlyweightLocalMarker));
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.LocalNone(marker)
				.Shared(StatsShared(calls));

			var first = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => first.Add(entity));
			Assert.IsFalse(first.Contains(Entity(FixtureKind.LocalExtra)));

			Assert.IsTrue(Descriptor(Entity(FixtureKind.IntrinsicOnly)).TryAddComponent(
				new FlyweightLocalMarker { Value = 5 }));
			fixture[FixtureKind.IntrinsicOnly].Oracle.RawSetLocal(typeof(FlyweightLocalMarker),
				new FlyweightLocalMarker { Value = 5 });

			var second = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => second.Add(entity));

			var perEntity = new HashSet<EntityRef>();
			PerEntityBuilder()
				.LocalNone(marker)
				.Build()
				.Run((entity, context) => perEntity.Add(entity));

			TemplateAssertions.AreEquivalent(perEntity, second);
			Assert.IsFalse(second.Contains(Entity(FixtureKind.IntrinsicOnly)));
		}

		#endregion

		#region Adversarial boundaries

		[Test]
		public void GT28_EmptyWorld_NoGroupsNoSharedNoCrash()
		{
			var freshManager = new ArchECSEntityManager(worldId: 1);
			var freshAccess = new FlyweightEntityAccess(registry, freshManager, Domain);

			try
			{
				var calls = new List<IntrinsicRef>();
				var template = new FlyweightIntrinsicGroupTemplateBuilder(freshManager, freshAccess, registry)
					.RequireBinding()
					.StableGroupOrder()
					.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
					.Shared(StatsShared(calls));

				Assert.AreEqual(0, template.MatchCount());
				Assert.AreEqual(0, template.Run((entity, stats, context) => Assert.Fail("No entity qualifies.")));
				Assert.AreEqual(0, calls.Count);
			}
			finally
			{
				freshManager.Dispose();
			}
		}

		[Test]
		public void GT29_AllBindingsInvalid_ZeroMatches()
		{
			var foreignRegistry = new IntrinsicRegistry();
			foreignRegistry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			var foreignRecord = foreignRegistry.Publish(
				new IntrinsicDefinitionId("Unit.Foreign"),
				new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 1f, Footwear = 1 })
				});

			var invalidManager = new ArchECSEntityManager(worldId: 2);
			try
			{
				var invalidAccess = new FlyweightEntityAccess(registry, invalidManager, Domain);

				for (int i = 0; i < 3; i++)
				{
					Assert.IsTrue(invalidManager.TrySpawn(new SpawnRequest(), out var descriptor, out _));
					Assert.IsTrue(invalidManager.TryGetEntity(descriptor.Ref, out var spawned));
					Assert.IsTrue(((ArchECSEntityDescriptor)spawned).TryAddComponent(
						new FlyweightBinding(foreignRecord, 1u, 0ul, null)));
				}

				var calls = new List<IntrinsicRef>();
				var template = new FlyweightIntrinsicGroupTemplateBuilder(invalidManager, invalidAccess, registry)
					.RequireBinding()
					.StableGroupOrder()
					.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
					.Shared(StatsShared(calls));

				Assert.AreEqual(0, template.MatchCount());
				Assert.AreEqual(0, calls.Count);
			}
			finally
			{
				invalidManager.Dispose();
			}
		}

		[Test]
		public void GT30_EntityDestroyedAfterCacheBuild_ExcludedByLivenessRevalidation()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var first = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => first.Add(entity));
			Assert.AreEqual(3, first.Count);

			// Entity destruction does not advance the flyweight surface's
			// epoch; the cached match set revalidates liveness at enumeration.
			Assert.IsTrue(manager.TryDespawn(Entity(FixtureKind.Deviation)));

			var second = new HashSet<EntityRef>();
			template.Run((entity, stats, context) => second.Add(entity));

			var perEntity = new HashSet<EntityRef>();
			PerEntityBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build()
				.Run((entity, context) => perEntity.Add(entity));

			TemplateAssertions.AreEquivalent(perEntity, second);
			Assert.IsFalse(second.Contains(Entity(FixtureKind.Deviation)));
			Assert.AreEqual(2, second.Count);
		}

		#endregion

		#region Scheduling composition and declarations

		[Test]
		public void GT31_GroupedTemplate_ComposesScheduledTickSeam()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			var executed = 0;
			var declaration = template.BuildAccessDeclaration(0);

			using (var universe = new EntityUniverse(universeId: 1))
			{
				Assert.IsTrue(universe.TryRegisterDomain(0, manager));

				universe.ScheduleTickOperation(
					operationId: 1,
					declaration,
					context =>
					{
						template.Run((entity, stats, sharedContext) => executed++);
					});

				Assert.IsTrue(universe.TryRunScheduledTick(tick: 0));
			}

			Assert.AreEqual(3, executed);
		}

		[Test]
		public void GT32_GroupedTemplate_AccessDeclarationReadsAndConflicts()
		{
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.LocalAll(Types(typeof(FlyweightLocalMarker)))
				.OptionalEffectiveOutput(Types(typeof(FlyweightNamedTag)))
				.Shared(_ => 0);

			var declaration = template.BuildAccessDeclaration(0);

			Assert.IsFalse(declaration.TouchesStructural);
			Assert.AreEqual(1, declaration.DomainAccesses.Length);
			Assert.AreEqual(0, declaration.DomainAccesses[0].DomainId);
			Assert.AreEqual(0, declaration.DomainAccesses[0].WriteComponentTypes.Length);

			var reads = declaration.DomainAccesses[0].ReadComponentTypes;
			TemplateAssertions.Contains(reads, typeof(FlyweightBinding));
			TemplateAssertions.Contains(reads, typeof(FlyweightMovementConfig));
			TemplateAssertions.Contains(reads, typeof(FlyweightLocalMarker));
			TemplateAssertions.Contains(reads, typeof(FlyweightNamedTag));

			var deviationWriter = new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(0, null, new[] { typeof(FlyweightMovementConfig) }) },
				false);
			Assert.IsTrue(declaration.ConflictsWith(deviationWriter));

			var otherDomainReader = new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(1, new[] { typeof(FlyweightMovementConfig) }, null) },
				false);
			Assert.IsFalse(declaration.ConflictsWith(otherDomainReader));
		}

		[Test]
		public void GT33_Builder_RejectsMissingDeclarationsAndNullShared()
		{
			Assert.Throws<InvalidOperationException>(() =>
				new FlyweightIntrinsicGroupTemplateBuilder(manager, access, registry)
					.StableGroupOrder()
					.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
					.Shared(_ => 0));

			Assert.Throws<InvalidOperationException>(() =>
				new FlyweightIntrinsicGroupTemplateBuilder(manager, access, registry)
					.RequireBinding()
					.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
					.Shared(_ => 0));

			Assert.Throws<InvalidOperationException>(() =>
				new FlyweightIntrinsicGroupTemplateBuilder(manager, access, registry)
					.RequireBinding()
					.StableGroupOrder()
					.Shared(_ => 0));

			Assert.Throws<ArgumentNullException>(() =>
				new FlyweightIntrinsicGroupTemplateBuilder(manager, access, registry)
					.RequireBinding()
					.StableGroupOrder()
					.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
					.Shared((Func<IntrinsicRef, int>)null));

			Assert.Throws<ArgumentNullException>(() =>
				new FlyweightIntrinsicGroupTemplateBuilder(null, access, registry));

			Assert.Throws<ArgumentNullException>(() =>
				new FlyweightIntrinsicGroupTemplateBuilder(manager, null, registry));

			Assert.Throws<ArgumentNullException>(() =>
				new FlyweightIntrinsicGroupTemplateBuilder(manager, access, null));
		}

		#endregion

		#region Cache statistics

		[Test]
		public void GT34_CacheStatistics_HitMissRebuildAccounting()
		{
			var calls = new List<IntrinsicRef>();
			var template = GroupBuilder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(StatsShared(calls));

			Assert.AreEqual(0, template.GroupIndexRebuildCount);
			Assert.AreEqual(0, template.MatchCacheHitCount);
			Assert.AreEqual(0, template.MatchCacheMissCount);

			template.Run((entity, stats, context) => { });
			Assert.AreEqual(1, template.GroupIndexRebuildCount);
			Assert.AreEqual(0, template.MatchCacheHitCount);
			Assert.AreEqual(1, template.MatchCacheMissCount);

			template.MatchCount();
			Assert.AreEqual(1, template.MatchCacheHitCount);

			Assert.IsTrue(access.TryBind(Spawn(), grunt));

			template.Run((entity, stats, context) => { });
			Assert.AreEqual(2, template.GroupIndexRebuildCount);
			Assert.AreEqual(1, template.MatchCacheHitCount);
			Assert.AreEqual(2, template.MatchCacheMissCount);

			template.MatchCount();
			Assert.AreEqual(2, template.MatchCacheHitCount);
			Assert.AreEqual(2, template.MatchCacheMissCount);
			Assert.AreEqual(2, template.GroupIndexRebuildCount);
		}

		#endregion
	}
}