using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.Entities.Hierarchy.Tests
{
	[TestFixture]
	public sealed class EcsHierarchyTests
	{
		private const int WorldId = 7;

		private EcsHierarchy hierarchy;

		private static EntityRef Ref(long id, int generation = 0)
		{
			return new EntityRef(id, generation, WorldId);
		}

		[SetUp]
		public void SetUp()
		{
			hierarchy = new EcsHierarchy();
		}

		#region Parent linkage

		[Test]
		public void SetParentLinksChildUnderParent()
		{
			Assert.That(hierarchy.TrySetParent(Ref(1), Ref(2)), Is.True);

			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(Ref(2)));
			Assert.That(hierarchy.GetChildren(Ref(2)), Is.EqualTo(new[] { Ref(1) }));
		}

		[Test]
		public void SetParentWithNoneDetachesChild()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));

			Assert.That(hierarchy.TrySetParent(Ref(1), EntityRef.None), Is.True);

			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(EntityRef.None));
			Assert.That(hierarchy.GetChildren(Ref(2)), Is.Empty);
		}

		[Test]
		public void ReparentMovesChildBetweenParents()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));

			Assert.That(hierarchy.TrySetParent(Ref(1), Ref(3)), Is.True);

			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(Ref(3)));
			Assert.That(hierarchy.GetChildren(Ref(2)), Is.Empty);
			Assert.That(hierarchy.GetChildren(Ref(3)), Is.EqualTo(new[] { Ref(1) }));
		}

		[Test]
		public void SetParentWithInvalidChildReturnsFalse()
		{
			Assert.That(hierarchy.TrySetParent(EntityRef.None, Ref(2)), Is.False);
			Assert.That(hierarchy.TrySetParent(new EntityRef(-5, 0, WorldId), Ref(2)), Is.False);
		}

		[Test]
		public void SetParentToItselfReturnsFalse()
		{
			Assert.That(hierarchy.TrySetParent(Ref(1), Ref(1)), Is.False);
			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(EntityRef.None));
		}

		[Test]
		public void RemoveParentDetachesChild()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));

			Assert.That(hierarchy.TryRemoveParent(Ref(1)), Is.True);

			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(EntityRef.None));
			Assert.That(hierarchy.GetChildren(Ref(2)), Is.Empty);
		}

		[Test]
		public void RemoveParentWithoutParentReturnsFalse()
		{
			Assert.That(hierarchy.TryRemoveParent(Ref(1)), Is.False);
		}

		#endregion

		#region Child enumeration and ancestry

		[Test]
		public void GetChildrenReturnsInsertionOrderSnapshot()
		{
			hierarchy.TrySetParent(Ref(1), Ref(10));
			hierarchy.TrySetParent(Ref(2), Ref(10));
			hierarchy.TrySetParent(Ref(3), Ref(10));

			IReadOnlyList<EntityRef> children = hierarchy.GetChildren(Ref(10));

			Assert.That(children, Is.EqualTo(new[] { Ref(1), Ref(2), Ref(3) }));

			var mutated = new List<EntityRef>(children);
			mutated.Add(Ref(99));

			Assert.That(hierarchy.GetChildren(Ref(10)), Has.Count.EqualTo(3));
		}

		[Test]
		public void GetChildrenForUnknownParentIsEmpty()
		{
			Assert.That(hierarchy.GetChildren(Ref(42)), Is.Empty);
		}

		[Test]
		public void GetAncestorsReturnsNearestFirst()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(2), Ref(3));
			hierarchy.TrySetParent(Ref(3), Ref(4));

			Assert.That(
				hierarchy.GetAncestors(Ref(1)),
				Is.EqualTo(new[] { Ref(2), Ref(3), Ref(4) }));
		}

		[Test]
		public void GetAncestorsForRootIsEmpty()
		{
			Assert.That(hierarchy.GetAncestors(Ref(1)), Is.Empty);
		}

		[Test]
		public void IsAncestorIsStrict()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(2), Ref(3));

			Assert.That(hierarchy.IsAncestor(Ref(3), Ref(1)), Is.True);
			Assert.That(hierarchy.IsAncestor(Ref(2), Ref(1)), Is.True);
			Assert.That(hierarchy.IsAncestor(Ref(1), Ref(3)), Is.False);
			Assert.That(hierarchy.IsAncestor(Ref(1), Ref(1)), Is.False);
			Assert.That(hierarchy.IsAncestor(EntityRef.None, Ref(1)), Is.False);
		}

		#endregion

		#region Cycle protection

		[Test]
		public void CycleIsRejectedAndStructureStaysUnchanged()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(2), Ref(3));

			// 3 is the root and 1 its deepest descendant; making 3 a child of
			// 1 would close a cycle.
			Assert.That(hierarchy.TrySetParent(Ref(3), Ref(1)), Is.False);

			Assert.That(hierarchy.GetParent(Ref(3)), Is.EqualTo(EntityRef.None));
			Assert.That(hierarchy.GetParent(Ref(2)), Is.EqualTo(Ref(3)));
			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(Ref(2)));
		}

		[Test]
		[Timeout(10000)]
		public void CycleAcrossDeepChainIsRejectedWithoutLooping()
		{
			const int Depth = 200;

			for (int i = 1; i < Depth; i++)
				hierarchy.TrySetParent(Ref(i), Ref(i + 1));

			// Depth is the root; 1 is its deepest descendant.
			Assert.That(hierarchy.TrySetParent(Ref(Depth), Ref(1)), Is.False);

			Assert.That(hierarchy.GetParent(Ref(Depth)), Is.EqualTo(EntityRef.None));
			Assert.That(hierarchy.GetAncestors(Ref(1)), Has.Count.EqualTo(Depth - 1));
		}

		[Test]
		public void CycleRejectionDoesNotDisturbUnrelatedLinks()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(2), Ref(3));
			hierarchy.TrySetParent(Ref(4), Ref(5));

			hierarchy.TrySetParent(Ref(3), Ref(1));

			Assert.That(hierarchy.GetParent(Ref(4)), Is.EqualTo(Ref(5)));
			Assert.That(hierarchy.GetChildren(Ref(5)), Is.EqualTo(new[] { Ref(4) }));
		}

		#endregion

		#region Entity removal

		[Test]
		public void RemoveEntityReparentsChildrenToGrandparent()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(3), Ref(2));
			hierarchy.TrySetParent(Ref(2), Ref(4));

			Assert.That(hierarchy.TryRemoveEntity(Ref(2)), Is.True);

			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(Ref(4)));
			Assert.That(hierarchy.GetParent(Ref(3)), Is.EqualTo(Ref(4)));
			Assert.That(hierarchy.GetChildren(Ref(4)), Is.EqualTo(new[] { Ref(1), Ref(3) }));
			Assert.That(hierarchy.GetParent(Ref(4)), Is.EqualTo(EntityRef.None));
		}

		[Test]
		public void RemoveEntityPromotesChildrenToRoot()
		{
			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(3), Ref(2));

			Assert.That(hierarchy.TryRemoveEntity(Ref(2)), Is.True);

			Assert.That(hierarchy.GetParent(Ref(1)), Is.EqualTo(EntityRef.None));
			Assert.That(hierarchy.GetParent(Ref(3)), Is.EqualTo(EntityRef.None));
			Assert.That(hierarchy.GetChildren(Ref(2)), Is.Empty);
		}

		[Test]
		public void RemoveEntityIsIdempotentAndRejectsInvalidRefs()
		{
			Assert.That(hierarchy.TryRemoveEntity(EntityRef.None), Is.False);
			Assert.That(hierarchy.TryRemoveEntity(Ref(1)), Is.True);
			Assert.That(hierarchy.TryRemoveEntity(Ref(1)), Is.True);
		}

		#endregion

		#region Events

		[Test]
		public void ParentChangedFiresOnSetAndDetach()
		{
			var changes = new List<(EntityRef Child, EntityRef Parent)>();

			hierarchy.ParentChanged += (child, parent) => changes.Add((child, parent));

			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TryRemoveParent(Ref(1));

			Assert.That(
				changes,
				Is.EqualTo(new[]
				{
					(Ref(1), Ref(2)),
					(Ref(1), EntityRef.None)
				}));
		}

		[Test]
		public void ParentChangedFiresForReparentedChildrenOnEntityRemoval()
		{
			var changes = new List<(EntityRef Child, EntityRef Parent)>();

			hierarchy.ParentChanged += (child, parent) => changes.Add((child, parent));

			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(3), Ref(2));
			hierarchy.TrySetParent(Ref(2), Ref(4));

			changes.Clear();

			hierarchy.TryRemoveEntity(Ref(2));

			Assert.That(
				changes,
				Is.EqualTo(new[]
				{
					(Ref(2), EntityRef.None),
					(Ref(1), Ref(4)),
					(Ref(3), Ref(4))
				}));
		}

		[Test]
		public void ParentChangedDoesNotFireOnRejectedCycle()
		{
			var fired = false;

			hierarchy.ParentChanged += (_, __) => fired = true;

			hierarchy.TrySetParent(Ref(1), Ref(2));
			hierarchy.TrySetParent(Ref(2), Ref(3));
			fired = false;

			hierarchy.TrySetParent(Ref(3), Ref(1));

			Assert.That(fired, Is.False);
		}

		#endregion

		#region Reference identity

		[Test]
		public void RecycledSlotGenerationIsADistinctKey()
		{
			hierarchy.TrySetParent(Ref(1, 0), Ref(2, 0));

			Assert.That(hierarchy.GetParent(Ref(1, 1)), Is.EqualTo(EntityRef.None));
			Assert.That(hierarchy.GetParent(Ref(1, 0)), Is.EqualTo(Ref(2, 0)));
		}

		[Test]
		public void ForeignWorldReferencesDoNotCollide()
		{
			hierarchy.TrySetParent(Ref(1, 0), Ref(2, 0));

			var foreign = new EntityRef(2, 0, 8);

			Assert.That(hierarchy.GetChildren(foreign), Is.Empty);
			Assert.That(hierarchy.GetParent(Ref(1, 0)), Is.EqualTo(Ref(2, 0)));
		}

		#endregion
	}
}