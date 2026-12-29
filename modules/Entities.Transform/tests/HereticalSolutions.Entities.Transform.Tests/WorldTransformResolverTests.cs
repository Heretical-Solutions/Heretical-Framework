using System;

using System.Collections.Generic;

using System.Numerics;

using NUnit.Framework;

using HereticalSolutions.Entities.Hierarchy;

using HereticalSolutions.Entities.Transform.Tests.Fakes;

namespace HereticalSolutions.Entities.Transform.Tests
{
	[TestFixture]
	public sealed class WorldTransformResolverTests
	{
		private const int WorldId = 7;

		private EcsHierarchy hierarchy;

		private DictionaryLocalTransformProvider provider;

		private WorldTransformResolver resolver;

		private static EntityRef Ref(long id)
		{
			return new EntityRef(id, 0, WorldId);
		}

		private static LocalTransform Transform(
			float x,
			float y,
			float z,
			Vector3 scale = default)
		{
			if (scale == default)
				scale = Vector3.One;

			return new LocalTransform(
				new Vector3(x, y, z),
				Quaternion.Identity,
				scale);
		}

		[SetUp]
		public void SetUp()
		{
			hierarchy = new EcsHierarchy();
			provider = new DictionaryLocalTransformProvider();
			resolver = new WorldTransformResolver(hierarchy, provider);
		}

		[Test]
		public void ConstructorRejectsNullDependencies()
		{
			Assert.That(
				() => new WorldTransformResolver(null, provider),
				Throws.TypeOf<ArgumentNullException>());

			Assert.That(
				() => new WorldTransformResolver(hierarchy, null),
				Throws.TypeOf<ArgumentNullException>());
		}

		[Test]
		public void TryGetBeforeResolveReturnsFalse()
		{
			provider.SetTransform(Ref(1), Transform(1f, 2f, 3f));

			Assert.That(resolver.TryGetWorldTransform(Ref(1), out _), Is.False);
		}

		[Test]
		public void RootEntityWorldTransformEqualsLocalMatrix()
		{
			var local = Transform(1f, 2f, 3f, new Vector3(2f, 2f, 2f));
			provider.SetTransform(Ref(1), local);

			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(1), out var snapshot), Is.True);
			Assert.That(snapshot.Matrix, Is.EqualTo(local.ToMatrix()));
			Assert.That(snapshot.Version, Is.EqualTo(1u));
		}

		[Test]
		public void MultiLevelChainComposesLocalTimesParentWorld()
		{
			var root = Transform(10f, 0f, 0f);
			var child = Transform(5f, 0f, 0f);
			var grandchild = Transform(2f, 0f, 0f);

			provider.SetTransform(Ref(1), root);
			provider.SetTransform(Ref(2), child);
			provider.SetTransform(Ref(3), grandchild);

			hierarchy.TrySetParent(Ref(2), Ref(1));
			hierarchy.TrySetParent(Ref(3), Ref(2));

			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(3), out var snapshot), Is.True);

			Matrix4x4 expected = grandchild.ToMatrix()
				* child.ToMatrix()
				* root.ToMatrix();

			Assert.That(snapshot.Matrix, Is.EqualTo(expected));

			// Row-vector convention: translations add down the chain.
			Assert.That(snapshot.Matrix.M41, Is.EqualTo(17f));
		}

		[Test]
		public void RotationAndScaleComposeDownTheChain()
		{
			var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * 0.5f);

			var root = new LocalTransform(Vector3.Zero, rotation, Vector3.One);
			var child = new LocalTransform(
				new Vector3(1f, 0f, 0f),
				Quaternion.Identity,
				new Vector3(2f, 2f, 2f));

			provider.SetTransform(Ref(1), root);
			provider.SetTransform(Ref(2), child);

			hierarchy.TrySetParent(Ref(2), Ref(1));

			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(2), out var snapshot), Is.True);
			Assert.That(
				snapshot.Matrix,
				Is.EqualTo(child.ToMatrix() * root.ToMatrix()));
		}

		[Test]
		public void ParentWithoutTransformContributesItsAncestorChain()
		{
			var root = Transform(10f, 0f, 0f);
			var child = Transform(5f, 0f, 0f);

			provider.SetTransform(Ref(1), root);
			provider.SetTransform(Ref(3), child);

			hierarchy.TrySetParent(Ref(2), Ref(1));
			hierarchy.TrySetParent(Ref(3), Ref(2));

			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(3), out var snapshot), Is.True);
			Assert.That(
				snapshot.Matrix,
				Is.EqualTo(child.ToMatrix() * root.ToMatrix()));

			// Ancestors touched by the composition also receive snapshots.
			Assert.That(resolver.TryGetWorldTransform(Ref(2), out var grouping), Is.True);
			Assert.That(grouping.Matrix, Is.EqualTo(root.ToMatrix()));
		}

		[Test]
		public void VersionStaysAcrossUnchangedPassesAndBumpsOnChange()
		{
			provider.SetTransform(Ref(1), Transform(1f, 0f, 0f));

			resolver.ResolveAll();
			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(1), out var unchanged), Is.True);
			Assert.That(unchanged.Version, Is.EqualTo(1u));

			provider.SetTransform(Ref(1), Transform(2f, 0f, 0f));

			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(1), out var changed), Is.True);
			Assert.That(changed.Version, Is.EqualTo(2u));
			Assert.That(changed.Matrix.M41, Is.EqualTo(2f));
		}

		[Test]
		public void ReparentingChangesTheResolvedWorldTransform()
		{
			var oldParent = Transform(10f, 0f, 0f);
			var newParent = Transform(20f, 0f, 0f);
			var child = Transform(1f, 0f, 0f);

			provider.SetTransform(Ref(1), oldParent);
			provider.SetTransform(Ref(2), newParent);
			provider.SetTransform(Ref(3), child);

			hierarchy.TrySetParent(Ref(3), Ref(1));
			resolver.ResolveAll();

			Assert.That(
				resolver.TryGetWorldTransform(Ref(3), out var before),
				Is.True);

			hierarchy.TrySetParent(Ref(3), Ref(2));
			resolver.ResolveAll();

			Assert.That(
				resolver.TryGetWorldTransform(Ref(3), out var after),
				Is.True);

			Assert.That(after.Matrix.M41, Is.EqualTo(21f));
			Assert.That(before.Matrix.M41, Is.EqualTo(11f));
			Assert.That(after.Version, Is.GreaterThan(before.Version));
		}

		[Test]
		public void TryRemoveEntityClearsSnapshot()
		{
			provider.SetTransform(Ref(1), Transform(1f, 0f, 0f));

			resolver.ResolveAll();

			Assert.That(resolver.TryRemoveEntity(Ref(1)), Is.True);
			Assert.That(resolver.TryGetWorldTransform(Ref(1), out _), Is.False);
		}

		[Test]
		public void ResolveRecreatesSnapshotWhileProviderStillReportsEntity()
		{
			provider.SetTransform(Ref(1), Transform(1f, 0f, 0f));

			resolver.ResolveAll();
			resolver.TryRemoveEntity(Ref(1));

			// Resolver state is derived from the provider: an entity the
			// provider still reports is resolved again on the next pass.
			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(1), out _), Is.True);

			provider.RemoveTransform(Ref(1));
			resolver.TryRemoveEntity(Ref(1));
			resolver.ResolveAll();

			Assert.That(resolver.TryGetWorldTransform(Ref(1), out _), Is.False);
		}

		[Test]
		public void TryRemoveEntityRejectsInvalidRef()
		{
			Assert.That(resolver.TryRemoveEntity(EntityRef.None), Is.False);
		}

		[Test]
		public void CyclicParentChainTerminatesWithoutLooping()
		{
			// The real hierarchy rejects cycles at construction; this fake
			// proves the resolver's defensive identity seed bounds a corrupted
			// chain instead of recursing forever.
			var cyclic = new CyclicFakeHierarchy(new Dictionary<EntityRef, EntityRef>
			{
				{ Ref(1), Ref(2) },
				{ Ref(2), Ref(1) }
			});

			var corruptedResolver = new WorldTransformResolver(cyclic, provider);

			provider.SetTransform(Ref(1), Transform(1f, 0f, 0f));
			provider.SetTransform(Ref(2), Transform(2f, 0f, 0f));

			corruptedResolver.ResolveAll();

			Assert.That(corruptedResolver.TryGetWorldTransform(Ref(1), out _), Is.True);
			Assert.That(corruptedResolver.TryGetWorldTransform(Ref(2), out _), Is.True);
		}
	}
}