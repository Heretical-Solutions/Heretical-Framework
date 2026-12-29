using System.Collections.Generic;

using System.Linq;

using System.Numerics;

using Arch.Core;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;

using HereticalSolutions.Entities.Hierarchy;

using HereticalSolutions.Entities.Transform;

namespace HereticalSolutions.Entities.Transform.ArchECS.Tests
{
	[TestFixture]
	public sealed class ArchWorldTransformTests
	{
		private World world;

		private ArchECSEntityManager manager;

		private EcsHierarchy hierarchy;

		private ArchLocalTransformProvider provider;

		private WorldTransformResolver resolver;

		private Entity SpawnNative()
		{
			var reference = manager.Spawn(new SpawnRequest());

			Assert.That(manager.TryGetEntity(reference, out var descriptor), Is.True);
			Assert.That(descriptor.EntityObject, Is.TypeOf<Entity>());

			return (Entity)descriptor.EntityObject;
		}

		private EntityRef ResolveRef(Entity entity)
		{
			foreach (var reference in manager.AllRefs)
			{
				if (!manager.TryGetEntity(reference, out var descriptor))
					continue;

				if (descriptor.EntityObject is Entity candidate && candidate == entity)
					return reference;
			}

			Assert.Fail($"No registered reference resolves to native entity {entity}");

			return EntityRef.None;
		}

		private void SetTransform(Entity entity, float x, float y, float z)
		{
			world.Add(entity, new LocalTransformComponent
			{
				Transform = new LocalTransform(
					new Vector3(x, y, z),
					Quaternion.Identity,
					Vector3.One)
			});
		}

		[SetUp]
		public void SetUp()
		{
			world = World.Create();
			manager = new ArchECSEntityManager(world);
			hierarchy = new EcsHierarchy();
			provider = new ArchLocalTransformProvider(world, manager);
			resolver = new WorldTransformResolver(hierarchy, provider);
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
			world.Dispose();
		}

		[Test]
		public void ResolvesWorldTransformsThroughManagerRegistration()
		{
			var root = SpawnNative();
			var child = SpawnNative();
			var grandchild = SpawnNative();

			SetTransform(root, 10f, 0f, 0f);
			SetTransform(child, 5f, 0f, 0f);
			SetTransform(grandchild, 2f, 0f, 0f);

			var rootRef = ResolveRef(root);
			var childRef = ResolveRef(child);
			var grandchildRef = ResolveRef(grandchild);

			hierarchy.TrySetParent(childRef, rootRef);
			hierarchy.TrySetParent(grandchildRef, childRef);

			resolver.ResolveAll();

			Assert.That(
				resolver.TryGetWorldTransform(grandchildRef, out var snapshot),
				Is.True);

			Assert.That(snapshot.Matrix.M41, Is.EqualTo(17f));
			Assert.That(snapshot.Version, Is.EqualTo(1u));
		}

		[Test]
		public void EnumerationSkipsEntitiesWithoutTransformComponent()
		{
			var withTransform = SpawnNative();
			var withoutTransform = SpawnNative();

			SetTransform(withTransform, 1f, 0f, 0f);

			IEnumerable<EntityRef> enumerated = provider.GetTransformEntities().ToList();

			Assert.That(enumerated, Has.Count.EqualTo(1));
			Assert.That(enumerated.First(), Is.EqualTo(ResolveRef(withTransform)));
		}

		[Test]
		public void EnumerationDropsDespawnedEntities()
		{
			var first = SpawnNative();
			var second = SpawnNative();

			SetTransform(first, 1f, 0f, 0f);
			SetTransform(second, 2f, 0f, 0f);

			Assert.That(provider.GetTransformEntities().ToList(), Has.Count.EqualTo(2));

			manager.TryDespawn(ResolveRef(first));

			IEnumerable<EntityRef> remaining = provider.GetTransformEntities().ToList();

			Assert.That(remaining, Has.Count.EqualTo(1));
			Assert.That(remaining.First(), Is.EqualTo(ResolveRef(second)));
		}

		[Test]
		public void EnumerationDropsNativelyDestroyedEntities()
		{
			var destroyed = SpawnNative();
			var kept = SpawnNative();

			var destroyedRef = ResolveRef(destroyed);
			var keptRef = ResolveRef(kept);

			SetTransform(destroyed, 1f, 0f, 0f);
			SetTransform(kept, 2f, 0f, 0f);

			world.Destroy(destroyed);

			IEnumerable<EntityRef> remaining = provider.GetTransformEntities().ToList();

			Assert.That(remaining, Has.Count.EqualTo(1));
			Assert.That(remaining.First(), Is.EqualTo(keptRef));

			Assert.That(
				provider.TryGetLocalTransform(destroyedRef, out _),
				Is.False);
		}

		[Test]
		public void TryGetLocalTransformRejectsUnregisteredRefs()
		{
			Assert.That(
				provider.TryGetLocalTransform(new EntityRef(999, 0, 0), out _),
				Is.False);

			Assert.That(
				provider.TryGetLocalTransform(EntityRef.None, out _),
				Is.False);
		}
	}
}