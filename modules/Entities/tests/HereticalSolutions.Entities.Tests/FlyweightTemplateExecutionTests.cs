using System;

using System.Collections.Generic;

using Arch.Core;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>Local component for the local-entity-template proofs.</summary>
	public struct TemplateLocalPosition
	{
		public float X;
	}

	/// <summary>
	/// Execution-mode proofs for the intrinsic-aware system templates: the
	/// effective-entity template (mode C) runs exactly once for every
	/// qualifying entity including intrinsic-only entities, selects local
	/// deviations, excludes suppressions, and reads through value and
	/// read-only effective views; the intrinsic-record template (mode B)
	/// computes its pure shared result once per record actually used and
	/// combines in ordinary entity iteration order with event/RNG equivalence
	/// to the per-entity oracle path; the local-entity template (mode A)
	/// composes the existing typed-stream path with no semantic change; and
	/// every template composes the universe's declared-access scheduling
	/// seams rather than a parallel scheduler.
	/// </summary>
	public class FlyweightTemplateExecutionTests
	{
		private const uint MovementId = 21;

		private const uint TagId = 22;

		private const string Domain = "FlyweightTemplateExecutionDomain";

		private IntrinsicRegistry registry;

		private ArchECSEntityManager manager;

		private FlyweightEntityAccess access;

		private IntrinsicRef grunt;

		private IntrinsicRef scout;

		private EntityRef intrinsicOnly;

		private EntityRef deviation;

		private EntityRef suppressed;

		private EntityRef localExtra;

		private EntityRef boundToScout;

		private EntityRef unbound;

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

			intrinsicOnly = Spawn();
			Bind(intrinsicOnly, grunt);

			deviation = Spawn();
			Bind(deviation, grunt);
			Assert.IsTrue(access.SetEffective(deviation,
				new FlyweightMovementConfig { Speed = 9f, Footwear = 2 }));

			suppressed = Spawn();
			Bind(suppressed, grunt);
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(suppressed));

			localExtra = Spawn();
			Bind(localExtra, grunt);
			Assert.IsTrue(Descriptor(localExtra).TryAddComponent(
				new FlyweightLocalMarker { Value = 7 }));

			boundToScout = Spawn();
			Bind(boundToScout, scout);

			unbound = Spawn();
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

		private void Bind(EntityRef entity, IntrinsicRef record)
		{
			Assert.IsTrue(access.TryBind(entity, record));
		}

		private FlyweightSystemTemplateBuilder Builder()
		{
			return new FlyweightSystemTemplateBuilder(manager, access, registry).RequireBinding();
		}

		private static Type[] Types(params Type[] types) => types;

		#region Mode C — effective-entity template

		[Test]
		public void EC01_IntrinsicOnlyEntityQualifies_ThroughItsRecord()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var matched = new List<EntityRef>();
			var observed = new Dictionary<EntityRef, (EFlyweightEffectiveSource Source, float Speed)>();

			template.Run((entity, context) =>
			{
				matched.Add(entity);

				Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(
					entity, out var result));
				observed[entity] = (result.Source, result.Value.Speed);
			});

			TemplateAssertions.Contains(matched, intrinsicOnly);
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, observed[intrinsicOnly].Source);
			Assert.AreEqual(5.5f, observed[intrinsicOnly].Speed);
		}

		[Test]
		public void EC02_LocalDeviationQualifies_ThroughTheDeviation()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Effective,
					(FlyweightMovementConfig movement) => movement.Speed >= 8f)
				.Build();

			var matched = new List<EntityRef>();
			EFlyweightEffectiveSource observedSource = default;

			template.Run((entity, context) =>
			{
				matched.Add(entity);

				Assert.IsTrue(context.TryResolveEffective<FlyweightMovementConfig>(
					entity, out var result));
				observedSource = result.Source;
				Assert.AreEqual(9f, result.Value.Speed);
			});

			Assert.AreEqual(1, matched.Count);
			Assert.AreEqual(deviation, matched[0]);
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, observedSource);
		}

		[Test]
		public void EC03_SuppressedEntitiesDoNotQualify_ThroughEffectiveSource()
		{
			var all = Builder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var allMatched = new List<EntityRef>();
			all.Run((entity, context) => allMatched.Add(entity));

			Assert.IsFalse(allMatched.Contains(suppressed));

			var none = Builder()
				.EffectiveNone(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var noneMatched = new List<EntityRef>();
			none.Run((entity, context) => noneMatched.Add(entity));

			TemplateAssertions.Contains(noneMatched, suppressed);
			TemplateAssertions.DoesNotContain(noneMatched, intrinsicOnly);
		}

		[Test]
		public void EC04_EveryQualifyingEntityExecutesExactlyOnce()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var executions = new Dictionary<EntityRef, int>();
			template.Run((entity, context) =>
				executions[entity] = executions.TryGetValue(entity, out var count) ? count + 1 : 1);

			Assert.AreEqual(5, executions.Count);
			foreach (var execution in executions.Values)
				Assert.AreEqual(1, execution);

			Assert.AreEqual(5, template.MatchCount());

			// A second run repeats the identical exactly-once contract.
			executions.Clear();
			template.Run((entity, context) =>
				executions[entity] = executions.TryGetValue(entity, out var count) ? count + 1 : 1);

			Assert.AreEqual(5, executions.Count);
			foreach (var execution in executions.Values)
				Assert.AreEqual(1, execution);
		}

		[Test]
		public void EC05_LocalExtraQualifies_ThroughItsLocalComponent()
		{
			var template = Builder()
				.LocalAll(Types(typeof(FlyweightLocalMarker)))
				.Build();

			var matched = new List<EntityRef>();

			template.Run((entity, context) =>
			{
				matched.Add(entity);

				Assert.IsTrue(context.TryGetLocal<FlyweightLocalMarker>(entity, out var marker));
				Assert.AreEqual(7, marker.Value);

				// The record still supplies the movement type even though the
				// entity's local extra lies outside the intrinsic schema.
				Assert.IsTrue(context.TryGetIntrinsic<FlyweightMovementConfig>(entity, out var movement));
				Assert.AreEqual(5.5f, movement.Speed);
			});

			Assert.AreEqual(1, matched.Count);
			Assert.AreEqual(localExtra, matched[0]);
		}

		[Test]
		public void EC06_UnboundEntitiesAreNeverCandidates()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var matched = new List<EntityRef>();
			template.Run((entity, context) => matched.Add(entity));

			Assert.IsFalse(matched.Contains(unbound));
			Assert.AreEqual(5, matched.Count);
		}

		[Test]
		public void EC07_InvalidBindingsAreExcluded()
		{
			var foreignRegistry = new IntrinsicRegistry();
			foreignRegistry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			var foreignRecord = foreignRegistry.Publish(
				new IntrinsicDefinitionId("Unit.Foreign"),
				new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(MovementId,
						new FlyweightMovementConfig { Speed = 1f, Footwear = 1 })
				});

			var invalid = Spawn();
			Assert.IsTrue(Descriptor(invalid).TryAddComponent(
				new FlyweightBinding(foreignRecord, 1u, 0ul, null)));

			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var matched = new List<EntityRef>();
			template.Run((entity, context) => matched.Add(entity));

			Assert.IsFalse(matched.Contains(invalid));
		}

		[Test]
		public void EC08_RecordLackingTheFilteredTypeDoesNotQualify()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var matched = new List<EntityRef>();
			template.Run((entity, context) => matched.Add(entity));

			Assert.IsFalse(matched.Contains(boundToScout));

			var intrinsicNone = Builder()
				.IntrinsicNone(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var noneMatched = new List<EntityRef>();
			intrinsicNone.Run((entity, context) => noneMatched.Add(entity));

			Assert.AreEqual(1, noneMatched.Count);
			Assert.AreEqual(boundToScout, noneMatched[0]);
		}

		[Test]
		public void EC09_EmptyAnyImposesNoRestriction()
		{
			var template = Builder()
				.EffectiveAny()
				.Build();

			var matched = new List<EntityRef>();
			template.Run((entity, context) => matched.Add(entity));

			Assert.AreEqual(5, matched.Count);
		}

		[Test]
		public void EC10_PredicateOverAbsentComponentDoesNotMatch()
		{
			var template = Builder()
				.Where(EFlyweightFilterSource.Effective,
					(FlyweightMovementConfig movement) => movement.Speed >= 100f)
				.Build();

			var matched = new List<EntityRef>();
			template.Run((entity, context) => matched.Add(entity));

			// The record-lacking entity's movement is absent (the predicate
			// must not match it), and no present value reaches 100.
			Assert.AreEqual(0, matched.Count);
		}

		[Test]
		public void EC11_DeterministicOrderingSortsByIdentity()
		{
			var template = Builder()
				.OrderByEntityId()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var matched = new List<EntityRef>();
			template.Run((entity, context) => matched.Add(entity));

			Assert.AreEqual(5, matched.Count);

			for (int i = 1; i < matched.Count; i++)
				Assert.LessOrEqual(matched[i - 1].Id, matched[i].Id);

			// The order is stable across runs.
			var second = new List<EntityRef>();
			template.Run((entity, context) => second.Add(entity));
			CollectionAssert.AreEqual(matched, second);
		}

		[Test]
		public void EC12_ContextReadsReturnValuesAndReadOnlyViews()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			template.Run((entity, context) =>
			{
				if (entity != deviation)
					return;

				// The local deviation is readable as a local value...
				Assert.IsTrue(context.TryGetLocal<FlyweightMovementConfig>(entity, out var local));
				Assert.AreEqual(9f, local.Speed);

				// ...the record's value ignores the deviation...
				Assert.IsTrue(context.TryGetIntrinsic<FlyweightMovementConfig>(entity, out var intrinsic));
				Assert.AreEqual(5.5f, intrinsic.Speed);

				// ...and the read-only effective view resolves to the
				// deviation's storage.
				var effective = context.ReadEffectiveReadonly<FlyweightMovementConfig>(entity);
				Assert.AreEqual(9f, effective.Speed);
			});
		}

		#endregion

		#region Mode B — intrinsic-record template

		[Test]
		public void EB01_SharedResultComputedOncePerUsedRecord()
		{
			var unused = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Unused"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Unused" })
			});

			var first = Spawn();
			Bind(first, grunt);
			var second = Spawn();
			Bind(second, grunt);
			var third = Spawn();
			Bind(third, scout);

			var sharedInvocations = new List<IntrinsicRef>();

			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightNamedTag)))
				.Shared(record =>
				{
					sharedInvocations.Add(record);
					Assert.IsTrue(registry.TryGetComponent<FlyweightNamedTag>(
						record, TagId, out var tag));
					return tag.Name;
				});

			var combined = new List<(EntityRef, string)>();
			var matched = template.Run((entity, name) => combined.Add((entity, name)));

			// Two distinct records are used; the unused registry entry is
			// never computed.
			Assert.AreEqual(2, sharedInvocations.Count);
			TemplateAssertions.Contains(sharedInvocations, grunt);
			TemplateAssertions.Contains(sharedInvocations, scout);
			Assert.IsFalse(sharedInvocations.Contains(unused));

			// Every bound, resolving entity matches (Tag is supplied by both
			// records): the fixture's five bound entities plus the three
			// spawned here.
			Assert.AreEqual(8, matched);
			Assert.AreEqual(8, combined.Count);

			int scouts = 0;
			int grunts = 0;

			foreach (var (entity, name) in combined)
			{
				if (name == "Scout")
				{
					scouts++;
				}
				else
				{
					Assert.AreEqual("Grunt", name);
					grunts++;
				}
			}

			// The scout-bound entities are the one spawned here and the
			// fixture's scout entity.
			Assert.AreEqual(2, scouts);
			Assert.AreEqual(6, grunts);
		}

		[Test]
		public void EB02_CombinePhasePreservesEntityIterationOrder()
		{
			var a = Spawn();
			Bind(a, grunt);
			var b = Spawn();
			Bind(b, scout);
			var c = Spawn();
			Bind(c, grunt);

			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightNamedTag)))
				.Shared(record => record.Slot);

			var combined = new List<EntityRef>();
			template.Run((entity, slot) => combined.Add(entity));

			// An independent reference enumeration over the same world, in the
			// same discovery order, filtered the same way.
			var reference = new List<EntityRef>();
			var nativeToRef = new Dictionary<Entity, EntityRef>();
			foreach (var reference2 in manager.AllRefs)
			{
				if (manager.TryGetEntity(reference2, out var descriptor)
					&& descriptor is ArchECSEntityDescriptor ecs && ecs.IsAlive)
					nativeToRef[ecs.Entity] = reference2;
			}

			var description = new QueryDescription();
			description.WithAll<FlyweightBinding>();
			var query = manager.World.Query(description);
			var enumerator = query.GetEnumerator();

			while (enumerator.MoveNext())
			{
				var chunk = enumerator.Current;

				for (int i = 0; i < chunk.Count; i++)
				{
					var native = chunk.Entity(i);

					if (!nativeToRef.TryGetValue(native, out var entityRef))
						continue;

					var binding = manager.World.Get<FlyweightBinding>(native);

					if (!registry.TryResolve(binding.Record, out _))
						continue;

					if (!registry.TryGetComponentId(typeof(FlyweightNamedTag), out var tagId))
						continue;

					if (!registry.TryGetRecordComponentIds(binding.Record, out var ids))
						continue;

					bool supplies = false;
					foreach (var id in ids)
					{
						if (id == tagId)
						{
							supplies = true;
							break;
						}
					}

					if (supplies)
						reference.Add(entityRef);
				}
			}

			CollectionAssert.AreEqual(reference, combined);
		}

		[Test]
		public void EB03_SharedPhaseRunsEntirelyBeforeAnyCombine()
		{
			var a = Spawn();
			Bind(a, grunt);
			var b = Spawn();
			Bind(b, scout);

			var events = new List<string>();

			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightNamedTag)))
				.Shared(record =>
				{
					events.Add("shared");
					return record.Slot;
				});

			template.Run((entity, slot) => events.Add("combine"));

			// Purity is structural: every shared invocation precedes the first
			// combine, so the shared phase cannot observe per-entity state.
			int firstCombine = events.IndexOf("combine");
			Assert.Greater(firstCombine, 0);

			for (int i = 0; i < firstCombine; i++)
				Assert.AreEqual("shared", events[i]);
		}

		[Test]
		public void EB04_CombineEventsAndRngAreEquivalentToThePerEntityOraclePath()
		{
			// The equivalence proof needs entities whose effective state equals
			// their record state: drop the fixture's deviation and suppressed
			// carriers so every oracle resolution is the plain record value.
			Assert.IsTrue(manager.TryDespawn(deviation));
			Assert.IsTrue(manager.TryDespawn(suppressed));

			var a = Spawn();
			Bind(a, grunt);
			var b = Spawn();
			Bind(b, grunt);

			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(record =>
				{
					Assert.IsTrue(registry.TryGetComponent<FlyweightMovementConfig>(
						record, MovementId, out var movement));
					return movement.Speed;
				});

			var templateEvents = new List<(long Id, float Speed, int Derived)>();
			template.Run((entity, speed) =>
			{
				templateEvents.Add((entity.Id, speed, (int)(entity.Id * 2 + 1)));
			});

			// The reference per-entity path: enumerate the same candidates,
			// materialize each entity's record state in its own flattened
			// oracle, and emit the identical event stream from the oracle's
			// resolved values.
			var oracleEvents = new List<(long Id, float Speed, int Derived)>();
			var nativeToRef = new Dictionary<Entity, EntityRef>();
			foreach (var reference in manager.AllRefs)
			{
				if (manager.TryGetEntity(reference, out var descriptor)
					&& descriptor is ArchECSEntityDescriptor ecs && ecs.IsAlive)
					nativeToRef[ecs.Entity] = reference;
			}

			var description = new QueryDescription();
			description.WithAll<FlyweightBinding>();
			var query = manager.World.Query(description);
			var enumerator = query.GetEnumerator();

			while (enumerator.MoveNext())
			{
				var chunk = enumerator.Current;

				for (int i = 0; i < chunk.Count; i++)
				{
					var native = chunk.Entity(i);

					if (!nativeToRef.TryGetValue(native, out var entityRef))
						continue;

					var binding = manager.World.Get<FlyweightBinding>(native);

					if (!registry.TryResolve(binding.Record, out _))
						continue;

					if (!registry.TryGetComponentId(typeof(FlyweightMovementConfig), out var movementId))
						continue;

					if (!registry.TryGetRecordComponentIds(binding.Record, out var ids))
						continue;

					bool supplies = false;
					foreach (var id in ids)
					{
						if (id == movementId)
						{
							supplies = true;
							break;
						}
					}

					if (!supplies)
						continue;

					var oracle = new FlyweightFlattenedOracle(registry);
					oracle.Bind(binding.Record);

					Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic,
						oracle.ResolveSource(typeof(FlyweightMovementConfig)));

					var oracleSpeed =
						((FlyweightMovementConfig)oracle.ResolveValue(typeof(FlyweightMovementConfig))).Speed;

					oracleEvents.Add((entityRef.Id, oracleSpeed, (int)(entityRef.Id * 2 + 1)));
				}
			}

			CollectionAssert.AreEqual(oracleEvents, templateEvents);
			Assert.AreEqual(4, templateEvents.Count);
		}

		[Test]
		public void EB05_SuppressedEntityStillMatches_ThroughItsRecord()
		{
			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(record =>
				{
					Assert.IsTrue(registry.TryGetComponent<FlyweightMovementConfig>(
						record, MovementId, out var movement));
					return movement.Speed;
				});

			var matchedEntities = new List<EntityRef>();
			var speeds = new List<float>();
			template.Run((entity, speed) =>
			{
				matchedEntities.Add(entity);
				speeds.Add(speed);
			});

			TemplateAssertions.Contains(matchedEntities, suppressed);

			foreach (var speed in speeds)
			{
				// The shared result is the record's value, never the entity's
				// deviation or suppression state.
				Assert.AreEqual(5.5f, speed);
			}
		}

		[Test]
		public void EB06_RecordLackingTheTypeIsExcluded_FromAllAndIncludedInNone()
		{
			var all = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightMovementConfig)))
				.Shared(record => record.Slot);

			var allMatched = new List<EntityRef>();
			all.Run((entity, slot) => allMatched.Add(entity));

			Assert.IsFalse(allMatched.Contains(boundToScout));

			var none = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicNone(Types(typeof(FlyweightMovementConfig)))
				.Shared(record => record.Slot);

			var noneMatched = new List<EntityRef>();
			none.Run((entity, slot) => noneMatched.Add(entity));

			Assert.AreEqual(1, noneMatched.Count);
			Assert.AreEqual(boundToScout, noneMatched[0]);
		}

		[Test]
		public void EB07_EmptyIntrinsicAnyImposesNoRestriction()
		{
			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAny()
				.Shared(record => record.Slot);

			var matched = new List<EntityRef>();
			var count = template.Run((entity, slot) => matched.Add(entity));

			Assert.AreEqual(5, count);
			Assert.AreEqual(5, matched.Count);
		}

		[Test]
		public void EB08_NullCombineIsRejected()
		{
			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightNamedTag)))
				.Shared(record => record.Slot);

			Assert.Throws<ArgumentNullException>(() => template.Run(null));
		}

		#endregion

		#region Mode A — local-entity template

		[Test]
		public void EA01_LocalTemplateIsIdenticalToTheExistingStreamPath()
		{
			var withPosition = Spawn();
			Assert.IsTrue(Descriptor(withPosition).TryAddComponent(
				new TemplateLocalPosition { X = 3f }));

			var withoutPosition = Spawn();

			var description = new QueryDescription();
			description.WithAll<TemplateLocalPosition>();

			var template = new FlyweightLocalEntityTemplate(manager, description);

			var templateStream = template.CreateStream<TemplateLocalPosition>();
			var directStream = new ArchEntityStream<TemplateLocalPosition>(manager.World, description);

			Assert.AreEqual(directStream.MatchCount, templateStream.MatchCount);
			Assert.AreEqual(1, templateStream.MatchCount);

			var templateValues = new List<float>();
			var stream = template.CreateStream<TemplateLocalPosition>();
			{
				var enumerator = stream.GetEnumerator();
				while (enumerator.MoveNext())
				{
					var view = enumerator.Current;
					for (int i = 0; i < view.Count; i++)
						templateValues.Add(view.Get(i).X);
				}
			}

			var directValues = new List<float>();
			var directStream2 = new ArchEntityStream<TemplateLocalPosition>(manager.World, description);
			{
				var enumerator = directStream2.GetEnumerator();
				while (enumerator.MoveNext())
				{
					var view = enumerator.Current;
					for (int i = 0; i < view.Count; i++)
						directValues.Add(view.Get(i).X);
				}
			}

			CollectionAssert.AreEqual(directValues, templateValues);
		}

		[Test]
		public void EA02_BindingDoesNotChangeLocalQuerySemantics()
		{
			var description = new QueryDescription();
			description.WithAll<FlyweightMovementConfig>();

			var template = new FlyweightLocalEntityTemplate(manager, description);

			// The baseline already carries the fixture's genuine local
			// deviation; the proof is about deltas, not absolutes.
			int baseline = template.CreateStream<FlyweightMovementConfig>().MatchCount;

			var plain = Spawn();
			var withLocal = Spawn();
			Assert.IsTrue(Descriptor(withLocal).TryAddComponent(
				new FlyweightMovementConfig { Speed = 4f, Footwear = 1 }));

			// Adding a genuine local component changes the query...
			Assert.AreEqual(baseline + 1,
				template.CreateStream<FlyweightMovementConfig>().MatchCount);

			// Binding an entity never fabricates a local component: the query
			// is unchanged (the flyweight surface leaves local semantics
			// untouched).
			Bind(plain, grunt);
			Assert.AreEqual(baseline + 1,
				template.CreateStream<FlyweightMovementConfig>().MatchCount);

			// Binding the local carrier keeps its local component: the query
			// is still unchanged.
			Bind(withLocal, grunt);
			Assert.AreEqual(baseline + 1,
				template.CreateStream<FlyweightMovementConfig>().MatchCount);

			// Removing the local component returns the query to its baseline —
			// ordinary local semantics throughout.
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(withLocal));
			Assert.AreEqual(baseline,
				template.CreateStream<FlyweightMovementConfig>().MatchCount);
		}

		[Test]
		public void EA03_LocalTemplateDeclaresLocalReadsOnly()
		{
			var description = new QueryDescription();
			description.WithAll<TemplateLocalPosition>();
			description.WithNone<FlyweightMovementConfig>();

			var template = new FlyweightLocalEntityTemplate(manager, description);
			var declaration = template.BuildAccessDeclaration(0);

			Assert.IsFalse(declaration.TouchesStructural);
			Assert.AreEqual(1, declaration.DomainAccesses.Length);
			Assert.AreEqual(0, declaration.DomainAccesses[0].DomainId);
			Assert.AreEqual(0, declaration.DomainAccesses[0].WriteComponentTypes.Length);

			var reads = declaration.DomainAccesses[0].ReadComponentTypes;
			TemplateAssertions.Contains(reads, typeof(TemplateLocalPosition));
			TemplateAssertions.Contains(reads, typeof(FlyweightMovementConfig));
			TemplateAssertions.DoesNotContain(reads, typeof(FlyweightBinding));

			// A local writer of the same type conflicts; a disjoint-domain
			// reader does not.
			var writer = new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(0, null, new[] { typeof(TemplateLocalPosition) }) },
				false);
			Assert.IsTrue(declaration.ConflictsWith(writer));

			var otherDomainReader = new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(1, new[] { typeof(TemplateLocalPosition) }, null) },
				false);
			Assert.IsFalse(declaration.ConflictsWith(otherDomainReader));
		}

		#endregion

		#region Scheduling integration

		[Test]
		public void SC01_TemplateExecutesThroughTheExistingSchedulerSeam()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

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
						template.Run((entity, templateContext) => executed++);
					});

				Assert.IsTrue(universe.TryRunScheduledTick(tick: 0));
			}

			Assert.AreEqual(5, executed);
		}

		[Test]
		public void SC02_EffectiveReaderConflictsWithSameTypeDeviationWriter()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.Build();

			var declaration = template.BuildAccessDeclaration(0);

			var deviationWriter = new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(0, null, new[] { typeof(FlyweightMovementConfig) }) },
				false);

			Assert.IsTrue(declaration.ConflictsWith(deviationWriter));
			Assert.IsTrue(deviationWriter.ConflictsWith(declaration));
		}

		[Test]
		public void SC03_IntrinsicRecordTemplateDeclaresBindingAndIntrinsicReads()
		{
			var template = new FlyweightIntrinsicRecordTemplateBuilder(manager, registry)
				.IntrinsicAll(Types(typeof(FlyweightMovementConfig), typeof(FlyweightNamedTag)))
				.Shared(record => record.Slot);

			var declaration = template.BuildAccessDeclaration(0);

			Assert.IsFalse(declaration.TouchesStructural);
			Assert.AreEqual(1, declaration.DomainAccesses.Length);

			var reads = declaration.DomainAccesses[0].ReadComponentTypes;
			TemplateAssertions.Contains(reads, typeof(FlyweightBinding));
			TemplateAssertions.Contains(reads, typeof(FlyweightMovementConfig));
			TemplateAssertions.Contains(reads, typeof(FlyweightNamedTag));
			Assert.AreEqual(0, declaration.DomainAccesses[0].WriteComponentTypes.Length);
		}

		[Test]
		public void SC04_EffectiveTemplateDeclaresBindingAndEveryFilterType()
		{
			var template = Builder()
				.OptionalLocalOutput(Types(typeof(FlyweightLocalMarker)))
				.EffectiveAll(Types(typeof(FlyweightMovementConfig)))
				.IntrinsicNone(Types(typeof(FlyweightNamedTag)))
				.Where(EFlyweightFilterSource.Effective,
					(FlyweightMovementConfig movement) => movement.Speed >= 5f)
				.Build();

			var declaration = template.BuildAccessDeclaration(0);
			var reads = declaration.DomainAccesses[0].ReadComponentTypes;

			TemplateAssertions.Contains(reads, typeof(FlyweightBinding));
			TemplateAssertions.Contains(reads, typeof(FlyweightMovementConfig));
			TemplateAssertions.Contains(reads, typeof(FlyweightNamedTag));
			TemplateAssertions.Contains(reads, typeof(FlyweightLocalMarker));
			Assert.AreEqual(0, declaration.DomainAccesses[0].WriteComponentTypes.Length);
			Assert.IsFalse(declaration.TouchesStructural);
		}

		[Test]
		public void SC05_DisjointDomainOperationsRunIndependently()
		{
			var template = Builder()
				.EffectiveAll(Types(typeof(FlyweightNamedTag)))
				.Build();

			var templateRan = false;
			var otherRan = false;

			using (var universe = new EntityUniverse(universeId: 1))
			{
				Assert.IsTrue(universe.TryRegisterDomain(0, manager));
				Assert.IsTrue(universe.TryRegisterDomain(1, manager));

				universe.ScheduleTickOperation(
					operationId: 1,
					template.BuildAccessDeclaration(0),
					context =>
					{
						template.Run((entity, templateContext) => templateRan = true);
					});

				universe.ScheduleTickOperation(
					operationId: 2,
					new UniverseAccessDeclaration(
						new[] { new UniverseDomainAccess(1, new[] { typeof(TemplateLocalPosition) }, null) },
						false),
					context => otherRan = true);

				Assert.IsTrue(universe.TryRunScheduledTick(tick: 0));
			}

			Assert.IsTrue(templateRan);
			Assert.IsTrue(otherRan);
		}

		#endregion
	}
}