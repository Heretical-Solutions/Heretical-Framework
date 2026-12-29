using System;

using System.Collections.Generic;

namespace HereticalSolutions.Entities.Hierarchy
{
	/// <summary>
	/// Dictionary-backed parent/child hierarchy over canonical entity
	/// references. Cycle protection: a proposed parent that is the child itself
	/// or one of the child's descendants is rejected (the ancestry walk from the
	/// proposed parent terminates at the child), leaving the hierarchy
	/// unchanged — the structure can never contain a cycle, so ancestry walks
	/// always terminate. Entity existence and
	/// liveness are not validated here; reference validation belongs to the
	/// entity manager. Single-threaded contract: mutations and queries run from
	/// one thread and must not be reentrant.
	/// </summary>
	public sealed class EcsHierarchy : IEcsHierarchy
	{
		private readonly Dictionary<EntityRef, EntityRef> parents =
			new Dictionary<EntityRef, EntityRef>();

		private readonly Dictionary<EntityRef, List<EntityRef>> children =
			new Dictionary<EntityRef, List<EntityRef>>();

		public event Action<EntityRef, EntityRef> ParentChanged;

		public bool TrySetParent(EntityRef child, EntityRef parent)
		{
			if (!child.IsValid)
				return false;

			if (!parent.IsValid)
				return TryDetach(child);

			if (child == parent)
				return false;

			if (WouldCreateCycle(child, parent))
				return false;

			DetachFromCurrentParent(child);

			parents[child] = parent;
			GetOrCreateChildren(parent).Add(child);

			ParentChanged?.Invoke(child, parent);

			return true;
		}

		public bool TryRemoveParent(EntityRef child)
		{
			return TryDetach(child);
		}

		public bool TryRemoveEntity(EntityRef entity)
		{
			if (!entity.IsValid)
				return false;

			bool hadParent = parents.TryGetValue(entity, out EntityRef formerParent);

			if (hadParent)
			{
				parents.Remove(entity);

				RemoveFromChildrenList(formerParent, entity);

				ParentChanged?.Invoke(entity, EntityRef.None);
			}

			List<EntityRef> orphanedChildren = null;

			if (children.TryGetValue(entity, out var childList))
			{
				orphanedChildren = new List<EntityRef>(childList);

				children.Remove(entity);
			}

			if (orphanedChildren == null)
				return true;

			foreach (var child in orphanedChildren)
			{
				parents.Remove(child);

				if (hadParent)
				{
					parents[child] = formerParent;

					GetOrCreateChildren(formerParent).Add(child);

					ParentChanged?.Invoke(child, formerParent);
				}
				else
				{
					ParentChanged?.Invoke(child, EntityRef.None);
				}
			}

			return true;
		}

		public EntityRef GetParent(EntityRef child)
		{
			return parents.TryGetValue(child, out EntityRef parent)
				? parent
				: EntityRef.None;
		}

		public IReadOnlyList<EntityRef> GetChildren(EntityRef parent)
		{
			return children.TryGetValue(parent, out var childList)
				? childList.ToArray()
				: new EntityRef[0];
		}

		public IReadOnlyList<EntityRef> GetAncestors(EntityRef child)
		{
			var ancestors = new List<EntityRef>();

			var current = child;

			while (parents.TryGetValue(current, out EntityRef parent))
			{
				ancestors.Add(parent);

				current = parent;
			}

			return ancestors.ToArray();
		}

		public bool IsAncestor(EntityRef ancestor, EntityRef descendant)
		{
			if (!ancestor.IsValid || !descendant.IsValid || ancestor == descendant)
				return false;

			var current = descendant;

			while (parents.TryGetValue(current, out EntityRef parent))
			{
				if (parent == ancestor)
					return true;

				current = parent;
			}

			return false;
		}

		private bool TryDetach(EntityRef child)
		{
			if (!child.IsValid || !parents.TryGetValue(child, out EntityRef parent))
				return false;

			DetachFromCurrentParent(child);

			ParentChanged?.Invoke(child, EntityRef.None);

			return true;
		}

		private void DetachFromCurrentParent(EntityRef child)
		{
			if (!parents.TryGetValue(child, out EntityRef parent))
				return;

			parents.Remove(child);

			RemoveFromChildrenList(parent, child);
		}

		private void RemoveFromChildrenList(EntityRef parent, EntityRef child)
		{
			if (!children.TryGetValue(parent, out var childList))
				return;

			childList.Remove(child);

			if (childList.Count == 0)
				children.Remove(parent);
		}

		private List<EntityRef> GetOrCreateChildren(EntityRef parent)
		{
			if (!children.TryGetValue(parent, out var childList))
			{
				childList = new List<EntityRef>();

				children[parent] = childList;
			}

			return childList;
		}

		private bool WouldCreateCycle(EntityRef child, EntityRef proposedParent)
		{
			var current = proposedParent;

			while (current.IsValid)
			{
				if (current == child)
					return true;

				if (!parents.TryGetValue(current, out EntityRef parent))
					break;

				current = parent;
			}

			return false;
		}
	}
}