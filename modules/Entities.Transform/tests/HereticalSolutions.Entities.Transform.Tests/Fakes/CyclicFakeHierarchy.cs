using System;

using System.Collections.Generic;

using HereticalSolutions.Entities;

using HereticalSolutions.Entities.Hierarchy;

namespace HereticalSolutions.Entities.Transform.Tests.Fakes
{
	/// <summary>
	/// Hierarchy fake that reports a fixed parent map regardless of the
	/// structure — used to prove the resolver's defensive cycle guard bounds a
	/// corrupted parent chain that the real hierarchy contract would reject at
	/// construction.
	/// </summary>
	public sealed class CyclicFakeHierarchy : IEcsHierarchy
	{
		private readonly Dictionary<EntityRef, EntityRef> parents;

		public CyclicFakeHierarchy(Dictionary<EntityRef, EntityRef> parents)
		{
			this.parents = parents;
		}

		public event Action<EntityRef, EntityRef> ParentChanged
		{
			add { }
			remove { }
		}

		public bool TrySetParent(EntityRef child, EntityRef parent) => false;

		public bool TryRemoveParent(EntityRef child) => false;

		public bool TryRemoveEntity(EntityRef entity) => false;

		public EntityRef GetParent(EntityRef child)
		{
			return parents.TryGetValue(child, out EntityRef parent)
				? parent
				: EntityRef.None;
		}

		public IReadOnlyList<EntityRef> GetChildren(EntityRef parent) => new EntityRef[0];

		public IReadOnlyList<EntityRef> GetAncestors(EntityRef child) => new EntityRef[0];

		public bool IsAncestor(EntityRef ancestor, EntityRef descendant) => false;
	}
}