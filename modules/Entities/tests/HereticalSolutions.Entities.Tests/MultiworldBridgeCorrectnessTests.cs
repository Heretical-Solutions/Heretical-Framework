using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>Mutable class component: rejected by default, isolated via a registered translator.</summary>
	public class TestInventory
	{
		public List<int> Items = new List<int>();
	}

	/// <summary>Class component for the declared-shareable policy probe.</summary>
	public class TestTag
	{
		public string Label;
	}

	/// <summary>Struct component embedding an entity reference: requires a registered translator.</summary>
	public struct TestRelation
	{
		public EntityRef Target;
		public int Weight;
	}

	/// <summary>Class component embedding an entity reference.</summary>
	public class TestBinding
	{
		public EntityRef Target;
	}

	/// <summary>Marker component for the marker-lifecycle probes.</summary>
	public struct TestMarker
	{
		public int Serial;
	}

	/// <summary>
	/// WorldBridge correctness under generation reuse, wrong-world references,
	/// component/marker removal, target loss, copy policies, and repeated
	/// passes. Uses the real Arch backend managers like the basic Multiworld
	/// tests.
	/// </summary>
	public class MultiworldBridgeCorrectnessTests
	{
		private static IEntityWithComponents ComponentsOf(IEntityDescriptor descriptor)
		{
			return (IEntityWithComponents)descriptor;
		}

		[Test]
		public void AuthorityDespawned_SlotRecycled_FreshProjectionAndStaleCleanup()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			ComponentsOf(authority).TryAddComponent(new TestPosition { X = 1, Y = 2 });
			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var firstProjection));

			sim.TryDespawn(authority.Ref);
			sim.TrySpawn(new SpawnRequest(), out var recycled, out _);

			Assert.AreEqual(authority.Ref.Id, recycled.Ref.Id, "The slot id must be reused");
			Assert.AreNotEqual(authority.Ref.Generation, recycled.Ref.Generation,
				"The generation must differ after recycling");

			bridge.Sync();

			Assert.IsFalse(render.HasEntity(firstProjection),
				"The stale projection must be despawned");
			Assert.IsTrue(bridge.TryGetProjection(recycled.Ref, out var freshProjection));
			Assert.AreNotEqual(firstProjection, freshProjection,
				"A recycled authority must not inherit the old projection");
			Assert.IsTrue(render.HasEntity(freshProjection));
			Assert.IsFalse(bridge.TryGetProjection(authority.Ref, out _),
				"The stale authority reference must not resolve");
		}

		[Test]
		public void DelayedStaleCleanup_DoesNotDestroyReplacementProjection()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var firstProjection);

			sim.TryDespawn(authority.Ref);
			bridge.Sync();
			Assert.IsFalse(render.HasEntity(firstProjection));
			Assert.AreEqual(0, bridge.Projections.Count);

			sim.TrySpawn(new SpawnRequest(), out var recycled, out _);
			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(recycled.Ref, out var replacement));
			Assert.IsTrue(render.HasEntity(replacement));

			bridge.Sync();
			bridge.Sync();

			Assert.IsTrue(render.HasEntity(replacement),
				"Repeated cleanup passes must not destroy the replacement projection");
			Assert.AreEqual(1, bridge.Projections.Count);
			Assert.IsTrue(bridge.TryGetProjection(recycled.Ref, out _));
			Assert.IsFalse(bridge.TryGetProjection(authority.Ref, out _));
		}

		[Test]
		public void TargetRegistrationRemoved_ReprojectedWithoutResurrection()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			ComponentsOf(authority).TryAddComponent(new TestPosition { X = 5, Y = 6 });
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var firstProjection);

			Assert.IsTrue(render.TryDespawn(firstProjection),
				"The target-side despawn must succeed");
			Assert.IsFalse(render.HasEntity(firstProjection));

			bridge.Sync();

			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var reprojection));
			Assert.AreNotEqual(firstProjection, reprojection);
			Assert.IsTrue(render.HasEntity(reprojection));

			render.TryGetEntity(reprojection, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(5, pos.X);
			Assert.AreEqual(6, pos.Y);
		}

		[Test]
		public void TargetSlotReusedByUnrelatedEntity_NotWrittenTo()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			ComponentsOf(authority).TryAddComponent(new TestPosition { X = 7, Y = 8 });
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var firstProjection);

			render.TryDespawn(firstProjection);
			render.TrySpawn(new SpawnRequest(), out var unrelated, out _);
			Assert.AreEqual(firstProjection.Id, unrelated.Ref.Id);
			Assert.AreNotEqual(firstProjection.Generation, unrelated.Ref.Generation);

			bridge.Sync();

			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var reprojection));
			Assert.AreNotEqual(unrelated.Ref, reprojection);
			Assert.IsTrue(render.HasEntity(unrelated.Ref),
				"The unrelated recycled entity must survive");

			render.TryGetEntity(unrelated.Ref, out var unrelatedDescriptor);
			Assert.IsFalse(ComponentsOf(unrelatedDescriptor).HasComponent<TestPosition>(),
				"The bridge must not write into the recycled slot");

			render.TryGetEntity(reprojection, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(7, pos.X);
			Assert.AreEqual(8, pos.Y);
		}

		[Test]
		public void TargetNativelyDestroyed_ReprojectedWithoutResurrection()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			ComponentsOf(authority).TryAddComponent(new TestPosition { X = 9, Y = 10 });
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var firstProjection);

			// Destroy the projection's native entity directly through the world,
			// bypassing the manager. The registration survives, so only the
			// backend-truth liveness query reveals the death.
			render.TryGetEntity(firstProjection, out var firstDescriptor);
			render.World.Destroy(((ArchECSEntityDescriptor)firstDescriptor).Entity);
			Assert.IsFalse(firstDescriptor.IsAlive);

			bridge.Sync();

			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var reprojection));
			Assert.AreNotEqual(firstProjection, reprojection);
			Assert.IsTrue(render.HasEntity(reprojection));
			Assert.IsFalse(render.HasEntity(firstProjection),
				"The stale projection slot must be recycled, not resurrected");

			render.TryGetEntity(reprojection, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(9, pos.X);
			Assert.AreEqual(10, pos.Y);
		}

		[Test]
		public void WrongWorldAndStaleReferences_NeverAlias()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out _));

			var foreignWorld = new EntityRef(authority.Ref.Id, authority.Ref.Generation, 99);
			Assert.IsFalse(bridge.TryGetProjection(foreignWorld, out _),
				"A foreign positive world reference must not alias");

			var worldAgnostic = new EntityRef(authority.Ref.Id, authority.Ref.Generation, -1);
			Assert.IsFalse(bridge.TryGetProjection(worldAgnostic, out _),
				"World-agnostic references must not match full-reference mappings");

			var staleGeneration = new EntityRef(
				authority.Ref.Id, authority.Ref.Generation + 1, sim.WorldId);
			Assert.IsFalse(bridge.TryGetProjection(staleGeneration, out _));

			Assert.IsFalse(bridge.TryGetProjection(EntityRef.None, out _));
		}

		[Test]
		public void ComponentRemoval_RemovesTargetComponent_ThenReAdd()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var authorityComponents = ComponentsOf(authority);
			authorityComponents.TryAddComponent(new TestPosition { X = 1 });
			bridge.Sync();

			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			var projectionComponents = ComponentsOf(projection);
			Assert.IsTrue(projectionComponents.HasComponent<TestPosition>());

			authorityComponents.TryRemoveComponent<TestPosition>();
			bridge.Sync();

			Assert.IsFalse(projectionComponents.HasComponent<TestPosition>(),
				"Removing a mirrored source component must remove it from the projection");

			authorityComponents.TryAddComponent(new TestPosition { X = 77 });
			bridge.Sync();

			Assert.IsTrue(projectionComponents.HasComponent<TestPosition>());
			Assert.IsTrue(projectionComponents.TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(77, pos.X);
		}

		[Test]
		public void ComponentAddReplaceRemoveReAdd_FullSequence()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(
				sim, render, new[] { typeof(TestPosition), typeof(TestHealth) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var authorityComponents = ComponentsOf(authority);

			authorityComponents.TryAddComponent(new TestPosition { X = 1 });
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			var projectionComponents = ComponentsOf(projection);
			Assert.IsTrue(projectionComponents.HasComponent<TestPosition>());

			authorityComponents.TryReplaceComponent(new TestPosition { X = 2 });
			bridge.Sync();
			Assert.IsTrue(projectionComponents.TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(2, pos.X);

			authorityComponents.TryAddComponent(new TestHealth { Value = 3 });
			bridge.Sync();
			Assert.IsTrue(projectionComponents.HasComponent<TestHealth>());

			authorityComponents.TryRemoveComponent<TestPosition>();
			authorityComponents.TryRemoveComponent<TestHealth>();
			bridge.Sync();
			Assert.IsFalse(projectionComponents.HasComponent<TestPosition>());
			Assert.IsFalse(projectionComponents.HasComponent<TestHealth>());

			authorityComponents.TryAddComponent(new TestPosition { X = 4 });
			bridge.Sync();
			Assert.IsTrue(projectionComponents.HasComponent<TestPosition>());
			Assert.IsTrue(projectionComponents.TryGetComponent<TestPosition>(out pos));
			Assert.AreEqual(4, pos.X);
			Assert.IsFalse(projectionComponents.HasComponent<TestHealth>());
		}

		[Test]
		public void MarkerLifecycle_AbsentPresentRemovedReAdded()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(
				sim, render, new[] { typeof(TestPosition) }, typeof(TestMarker));

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var authorityComponents = ComponentsOf(authority);

			bridge.Sync();
			Assert.AreEqual(0, bridge.Projections.Count,
				"An unmarked authority must not be projected");
			Assert.IsFalse(bridge.TryGetProjection(authority.Ref, out _));

			authorityComponents.TryAddComponent(new TestMarker { Serial = 1 });
			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var firstProjection));
			Assert.IsTrue(render.HasEntity(firstProjection));

			authorityComponents.TryRemoveComponent<TestMarker>();
			bridge.Sync();
			Assert.IsFalse(render.HasEntity(firstProjection),
				"Losing the marker must despawn the projection");
			Assert.AreEqual(0, bridge.Projections.Count);

			authorityComponents.TryAddComponent(new TestMarker { Serial = 2 });
			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var secondProjection));
			Assert.AreNotEqual(firstProjection, secondProjection,
				"Re-adding the marker must create a fresh projection, not revive the old one");
			Assert.IsTrue(render.HasEntity(secondProjection));

			authorityComponents.TryRemoveComponent<TestMarker>();
			authorityComponents.TryAddComponent(new TestMarker { Serial = 3 });
			bridge.Sync();
			Assert.IsTrue(render.HasEntity(secondProjection),
				"The bridge samples at sync boundaries: an unobserved marker loss is invisible");
			Assert.AreEqual(1, bridge.Projections.Count);
		}

		[Test]
		public void AuthorityNativelyDestroyed_CleansUpProjection()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			Assert.IsTrue(render.HasEntity(projectionRef));

			sim.TryGetEntity(authority.Ref, out var authorityDescriptor);
			sim.World.Destroy(((ArchECSEntityDescriptor)authorityDescriptor).Entity);

			bridge.Sync();

			Assert.IsFalse(render.HasEntity(projectionRef),
				"A natively destroyed authority must clean up its projection");
			Assert.AreEqual(0, bridge.Projections.Count);
		}

		[Test]
		public void RepeatedSync_Idempotent_NoDuplicates()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var authorityComponents = ComponentsOf(authority);
			authorityComponents.TryAddComponent(new TestPosition { X = 3, Y = 4 });
			authorityComponents.TryAddComponent(new TestHealth { Value = 99 });

			bridge.Sync();
			bridge.Sync();
			bridge.Sync();

			Assert.AreEqual(1, bridge.Projections.Count,
				"Repeated syncs must not create duplicate projections");

			int renderEntityCount = 0;
			foreach (var descriptor in render.AllEntities)
				renderEntityCount++;
			Assert.AreEqual(1, renderEntityCount,
				"Repeated syncs must not create duplicate target entities");

			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			var projectionComponents = ComponentsOf(projection);
			Assert.IsTrue(projectionComponents.TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(3, pos.X);
			Assert.AreEqual(4, pos.Y);
			Assert.IsFalse(projectionComponents.HasComponent<TestHealth>());
		}

		[Test]
		public void RepeatedCleanup_NoThrowNoDoubleDespawn()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var projectionRef);

			sim.TryDespawn(authority.Ref);

			bridge.Sync();
			Assert.IsFalse(render.HasEntity(projectionRef));

			Assert.DoesNotThrow(() =>
			{
				bridge.Sync();
				bridge.Sync();
			}, "Repeated cleanup passes must be no-ops");

			Assert.AreEqual(0, bridge.Projections.Count);
		}

		[Test]
		public void MultipleAuthorities_IndependentProjections()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(
				sim, render, new[] { typeof(TestPosition), typeof(TestHealth) });

			sim.TrySpawn(new SpawnRequest(), out var first, out _);
			sim.TrySpawn(new SpawnRequest(), out var second, out _);
			ComponentsOf(first).TryAddComponent(new TestPosition { X = 1 });
			ComponentsOf(second).TryAddComponent(new TestPosition { X = 2 });
			ComponentsOf(second).TryAddComponent(new TestHealth { Value = 50 });

			bridge.Sync();

			Assert.AreEqual(2, bridge.Projections.Count);
			Assert.IsTrue(bridge.TryGetProjection(first.Ref, out var firstProjection));
			Assert.IsTrue(bridge.TryGetProjection(second.Ref, out var secondProjection));
			Assert.AreNotEqual(firstProjection, secondProjection);

			render.TryGetEntity(firstProjection, out var firstDescriptor);
			render.TryGetEntity(secondProjection, out var secondDescriptor);
			Assert.IsTrue(ComponentsOf(firstDescriptor).TryGetComponent<TestPosition>(out var firstPos));
			Assert.AreEqual(1, firstPos.X);
			Assert.IsFalse(ComponentsOf(firstDescriptor).HasComponent<TestHealth>());
			Assert.IsTrue(ComponentsOf(secondDescriptor).TryGetComponent<TestPosition>(out var secondPos));
			Assert.AreEqual(2, secondPos.X);
			Assert.IsTrue(ComponentsOf(secondDescriptor).HasComponent<TestHealth>());

			sim.TryDespawn(first.Ref);
			bridge.Sync();

			Assert.IsFalse(render.HasEntity(firstProjection));
			Assert.IsTrue(render.HasEntity(secondProjection));
			Assert.AreEqual(1, bridge.Projections.Count);
			Assert.IsTrue(bridge.TryGetProjection(second.Ref, out _));
		}

		[Test]
		public void TwoBridges_SamePair_IndependentMappings()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var mirrored = new[] { typeof(TestPosition) };
			var bridgeOne = new WorldBridge(sim, render, mirrored);
			var bridgeTwo = new WorldBridge(sim, render, mirrored);

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			ComponentsOf(authority).TryAddComponent(new TestPosition { X = 6 });

			bridgeOne.Sync();
			bridgeTwo.Sync();

			Assert.AreEqual(1, bridgeOne.Projections.Count);
			Assert.AreEqual(1, bridgeTwo.Projections.Count);
			bridgeOne.TryGetProjection(authority.Ref, out var projectionOne);
			bridgeTwo.TryGetProjection(authority.Ref, out var projectionTwo);
			Assert.AreNotEqual(projectionOne, projectionTwo,
				"Each bridge must own its own projection");
			Assert.IsTrue(bridgeOne.TryGetProjection(authority.Ref, out _),
				"The second bridge's sync must not corrupt the first bridge's mapping");

			render.TryGetEntity(projectionTwo, out var secondDescriptor);
			Assert.IsTrue(ComponentsOf(secondDescriptor).TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(6, pos.X);

			sim.TryDespawn(authority.Ref);
			bridgeOne.Sync();
			bridgeTwo.Sync();

			Assert.IsFalse(render.HasEntity(projectionOne));
			Assert.IsFalse(render.HasEntity(projectionTwo));
			Assert.AreEqual(0, bridgeOne.Projections.Count);
			Assert.AreEqual(0, bridgeTwo.Projections.Count);
		}

		[Test]
		public void ReentrantSync_Throws_AndBridgeRemainsUsable()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			bool reentered = false;
			render.AddPostSpawnHandler(new ReentrantSyncProbe(() =>
			{
				if (!reentered)
				{
					reentered = true;
					bridge.Sync();
				}
			}));

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);

			var exception = Assert.Throws<InvalidOperationException>(
				() => bridge.Sync(),
				"A reentrant Sync during a pass must throw");
			Assert.That(exception.Message, Does.Contain("reentrant"));
			Assert.IsTrue(reentered);
			Assert.AreEqual(0, bridge.Projections.Count,
				"The interrupted pass must leave no mapping behind");

			bridge.Sync();

			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var projectionRef));
			Assert.IsTrue(render.HasEntity(projectionRef));
		}

		[Test]
		public void MutableReferenceComponent_RejectedByDefault_ThenIsolatedByTranslator()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestInventory) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var inventory = new TestInventory();
			inventory.Items.Add(1);
			inventory.Items.Add(2);
			ComponentsOf(authority).TryAddComponent(inventory);

			Assert.Throws<InvalidOperationException>(
				() => bridge.Sync(),
				"Unregistered reference-type components must be rejected");

			bridge.RegisterCopyTranslator(typeof(TestInventory), value =>
			{
				var source = (TestInventory)value;
				var copy = new TestInventory();
				copy.Items.AddRange(source.Items);
				return copy;
			});

			bridge.Sync();

			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestInventory>(out var projected));
			Assert.AreNotSame(inventory, projected,
				"The projected value must be an isolated copy");
			Assert.AreEqual(2, projected.Items.Count);
			Assert.AreEqual(1, projected.Items[0]);
			Assert.AreEqual(2, projected.Items[1]);

			inventory.Items.Add(3);
			Assert.AreEqual(2, projected.Items.Count,
				"Mutating the authority value must not leak into the projection");

			bridge.RegisterCopyTranslator(typeof(TestInventory), value => null);
			Assert.Throws<InvalidOperationException>(
				() => bridge.Sync(),
				"A translator returning null must be rejected");
		}

		[Test]
		public void StringComponent_CopiedDirectly_SharedImmutable()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(string) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			const string label = "alpha";
			ComponentsOf(authority).TryAddComponent(label);
			bridge.Sync();

			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<string>(out var projected));
			Assert.AreEqual("alpha", projected);
			Assert.AreSame(label, projected,
				"Strings are immutable: the bridge copies them by reference");
		}

		[Test]
		public void DeclaredShareableComponent_SharedByReference()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestTag) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			var tag = new TestTag { Label = "shared" };
			ComponentsOf(authority).TryAddComponent(tag);

			Assert.Throws<InvalidOperationException>(() => bridge.Sync(),
				"An undeclared reference-type component must be rejected");

			bridge.AllowSharedComponent(typeof(TestTag));
			bridge.Sync();

			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestTag>(out var projected));
			Assert.AreSame(tag, projected,
				"Declared-shareable values are shared by reference");

			tag.Label = "mutated";
			Assert.AreEqual("mutated", projected.Label,
				"Sharing is declared: mutations through the authority are visible on the projection");
		}

		[Test]
		public void EntityRefCarryingStruct_RequiresTranslator_SameDomainPassForeignReject()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestRelation) });

			sim.TrySpawn(new SpawnRequest(), out var referenced, out _);
			sim.TrySpawn(new SpawnRequest(), out var authority, out _);

			ComponentsOf(authority).TryAddComponent(new TestRelation
			{
				Target = new EntityRef(referenced.Ref.Id, referenced.Ref.Generation, sim.WorldId),
				Weight = 5
			});

			Assert.Throws<InvalidOperationException>(
				() => bridge.Sync(),
				"Entity-reference-carrying components must be rejected without a translator");

			bridge.RegisterCopyTranslator(typeof(TestRelation), value =>
			{
				var relation = (TestRelation)value;

				if (relation.Target.IsValid && relation.Target.WorldId != sim.WorldId)
					throw new InvalidOperationException(
						$"Entity reference to world {relation.Target.WorldId} " +
						"is outside the projection domain.");

				return value;
			});

			bridge.Sync();
			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestRelation>(out var projected));
			Assert.AreEqual(5, projected.Weight);
			Assert.AreEqual(referenced.Ref, projected.Target,
				"A same-domain reference passes through the registered translator");

			ComponentsOf(authority).TryReplaceComponent(new TestRelation
			{
				Target = new EntityRef(
					referenced.Ref.Id, referenced.Ref.Generation, 99),
				Weight = 6
			});

			Assert.Throws<InvalidOperationException>(
				() => bridge.Sync(),
				"The registered translator must be able to reject foreign-world references");
		}

		[Test]
		public void EntityRefCarryingClass_RejectedByDefault()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestBinding) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			sim.TrySpawn(new SpawnRequest(), out var referenced, out _);
			ComponentsOf(authority).TryAddComponent(new TestBinding
			{
				Target = new EntityRef(
					referenced.Ref.Id, referenced.Ref.Generation, sim.WorldId)
			});

			Assert.Throws<InvalidOperationException>(
				() => bridge.Sync(),
				"Reference-type components embedding entity references must be rejected");
		}

		[Test]
		public void EntityRefCarryingTypes_ShareableDeclarationDoesNotBypass_Rejection_TranslatorPrecedes()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			using var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(
				sim, render, new[] { typeof(TestRelation), typeof(TestBinding) });

			sim.TrySpawn(new SpawnRequest(), out var referenced, out _);
			sim.TrySpawn(new SpawnRequest(), out var authority, out _);
			ComponentsOf(authority).TryAddComponent(new TestRelation
			{
				Target = new EntityRef(referenced.Ref.Id, referenced.Ref.Generation, sim.WorldId),
				Weight = 5
			});
			ComponentsOf(authority).TryAddComponent(new TestBinding
			{
				Target = new EntityRef(
					referenced.Ref.Id, referenced.Ref.Generation, sim.WorldId)
			});

			bridge.AllowSharedComponent(typeof(TestRelation));
			bridge.AllowSharedComponent(typeof(TestBinding));

			Assert.Throws<InvalidOperationException>(
				() => bridge.Sync(),
				"A shareable declaration must not bypass the entity-reference " +
				"rejection for struct or class component types");

			bridge.RegisterCopyTranslator(typeof(TestRelation), value => value);
			bridge.RegisterCopyTranslator(typeof(TestBinding), value =>
			{
				var source = (TestBinding)value;
				return new TestBinding { Target = source.Target };
			});

			Assert.DoesNotThrow(() => bridge.Sync(),
				"A registered translator must still take precedence over the " +
				"shareable declaration for entity-reference-carrying types");

			bridge.TryGetProjection(authority.Ref, out var projectionRef);
			render.TryGetEntity(projectionRef, out var projection);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestRelation>(out var relation));
			Assert.AreEqual(5, relation.Weight);
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<TestBinding>(out var binding));
			Assert.AreEqual(referenced.Ref, binding.Target);
		}

		[Test]
		public void ProjectionSpawnFailure_SkipsWithoutThrow()
		{
			using var sim = new ArchECSEntityManager(worldId: 0);
			var render = new ArchECSEntityManager(worldId: 1);
			var bridge = new WorldBridge(sim, render, new[] { typeof(TestPosition) });

			sim.TrySpawn(new SpawnRequest(), out var authority, out _);

			render.Dispose();

			Assert.DoesNotThrow(() => bridge.Sync(),
				"A failing projection spawn must skip the authority without throwing");
			Assert.IsFalse(bridge.TryGetProjection(authority.Ref, out _));
			Assert.AreEqual(0, bridge.Projections.Count);
		}

		private sealed class ReentrantSyncProbe : IPostSpawnHandler
		{
			private readonly Action onSpawn;

			public ReentrantSyncProbe(Action onSpawn)
			{
				this.onSpawn = onSpawn;
			}

			public void OnPostSpawn(SpawnContext context) => onSpawn();
		}
	}
}