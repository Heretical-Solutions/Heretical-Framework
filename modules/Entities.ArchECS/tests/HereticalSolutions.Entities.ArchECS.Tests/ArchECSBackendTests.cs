using System.Collections.Generic;

using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities.ArchECS;

namespace HereticalSolutions.Entities.ArchECS.Tests
{
	public struct TestPosition
	{
		public float X;
		public float Y;
	}

	public struct TestHealth
	{
		public int Value;
	}

	/// <summary>
	/// Arch backend behaviour (AR1–AR8): real-world spawn, components,
	/// prototypes as component lists, clone, backend-truth liveness (no ghosts),
	/// reflection cache correctness.
	/// </summary>
	public class ArchECSBackendTests
	{
		[Test]
		public void AR1_Spawn_CreatesLiveArchEntity()
		{
			using var manager = new ArchECSEntityManager();

			var entityRef = manager.Spawn(new SpawnRequest());

			Assert.IsTrue(manager.TryGetEntity(entityRef, out var descriptor));

			var archDescriptor = (ArchECSEntityDescriptor)descriptor;
			Assert.IsTrue(manager.World.IsAlive(archDescriptor.Entity));
			Assert.IsTrue(descriptor.IsAlive);
		}

		[Test]
		public void AR2_Components_GenericAndTypeBasedRoundTrip()
		{
			using var manager = new ArchECSEntityManager();

			manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);

			var components = (IEntityWithComponents)descriptor;

			Assert.IsTrue(components.TryAddComponent(new TestPosition { X = 1, Y = 2 }));
			Assert.IsTrue(components.HasComponent<TestPosition>());
			Assert.IsTrue(components.TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(1, pos.X);

			// Type-based path (cached reflection).
			Assert.IsTrue(components.HasComponent(typeof(TestPosition)));
			Assert.IsTrue(components.TryGetComponent(typeof(TestPosition), out object boxed));
			Assert.AreEqual(1, ((TestPosition)boxed).X);

			Assert.IsTrue(components.TryReplaceComponent(new TestPosition { X = 5, Y = 6 }));
			Assert.IsTrue(components.TryGetComponent<TestPosition>(out pos));
			Assert.AreEqual(5, pos.X);

			Assert.IsTrue(components.TryRemoveComponent<TestPosition>());
			Assert.IsFalse(components.HasComponent<TestPosition>());
		}

		[Test]
		public void AR3_Prototype_ComponentListApplied()
		{
			using var manager = new ArchECSEntityManager();

			manager.Prototypes.TryAddPrototype(
				new PrototypeRef("Enemy"),
				(object)new List<object>
				{
					new TestPosition { X = 10 },
					new TestHealth { Value = 100 }
				});

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype("Enemy"),
				out var descriptor,
				out var error);

			Assert.IsTrue(ok, error.ToString());

			var components = (IEntityWithComponents)descriptor;
			Assert.IsTrue(components.TryGetComponent<TestPosition>(out var pos));
			Assert.AreEqual(10, pos.X);
			Assert.IsTrue(components.TryGetComponent<TestHealth>(out var health));
			Assert.AreEqual(100, health.Value);

			Assert.AreEqual(new PrototypeRef("Enemy"), ((IEntityWithPrototype)descriptor).Prototype);
		}

		[Test]
		public void AR4_UnknownPrototype_FailsAndRollsBack()
		{
			using var manager = new ArchECSEntityManager();

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype("Nope"),
				out _,
				out var error);

			Assert.IsFalse(ok);
			Assert.AreEqual(ESpawnStage.PROTOTYPE_APPLICATION, error.FailedStage);
		}

		[Test]
		public void AR5_CloneSource_CopiesComponents()
		{
			using var manager = new ArchECSEntityManager();

			manager.TrySpawn(new SpawnRequest(), out var source, out _);
			((IEntityWithComponents)source).TryAddComponent(new TestHealth { Value = 55 });

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithCloneSource(source.Ref),
				out var clone,
				out var error);

			Assert.IsTrue(ok, error.ToString());
			Assert.IsTrue(((IEntityWithComponents)clone).TryGetComponent<TestHealth>(out var health));
			Assert.AreEqual(55, health.Value);
		}

		[Test]
		public void AR6_ExternalDestroy_TruthfulLivenessAndReconciliation()
		{
			using var manager = new ArchECSEntityManager();

			manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
			var entityRef = descriptor.Ref;

			// Destroy directly through the world, bypassing the manager.
			manager.World.Destroy(((ArchECSEntityDescriptor)descriptor).Entity);

			Assert.IsFalse(descriptor.IsAlive, "IsAlive must be backend-truth, not a cached flag");

			// Corrected contract: a registered-but-natively-destroyed entity is
			// not live. The manager no longer describes it as resolvable while
			// its registration record survives.
			Assert.IsFalse(
				manager.HasEntity(entityRef),
				"HasEntity must not report a natively destroyed entity as live");
			Assert.IsFalse(
				manager.TryGetEntity(entityRef, out _),
				"TryGetEntity must not resolve a natively destroyed entity");

			// The registration record survives until reconciled — detectable.
			Assert.IsTrue(
				manager.IsRegistered(entityRef),
				"Registration must survive native destruction until reconciled");

			// Manager despawn reconciles: honest true, no crash, no stale record.
			Assert.IsTrue(
				manager.TryDespawn(entityRef),
				"Despawn must reconcile a natively destroyed registration");
			Assert.IsFalse(manager.IsRegistered(entityRef));
			Assert.IsFalse(manager.HasEntity(entityRef));
		}

		[Test]
		public void AR7_DebugEnumeration_ListsComponents()
		{
			using var manager = new ArchECSEntityManager();

			manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
			var components = (IEntityWithComponents)descriptor;
			components.TryAddComponent(new TestPosition { X = 1 });
			components.TryAddComponent(new TestHealth { Value = 1 });

			var debug = (IDebuggableEntityDescriptor)descriptor;

			int count = 0;
			foreach (var _ in debug.AllComponents)
				count++;

			Assert.AreEqual(2, count);
		}

		[Test]
		public void AR8_Despawn_DestroysArchEntity()
		{
			using var manager = new ArchECSEntityManager();

			var entityRef = manager.Spawn(new SpawnRequest());
			manager.TryGetEntity(entityRef, out var descriptor);
			var archEntity = ((ArchECSEntityDescriptor)descriptor).Entity;

			Assert.IsTrue(manager.TryDespawn(entityRef));
			Assert.IsFalse(manager.World.IsAlive(archEntity));
		}
	}
}
