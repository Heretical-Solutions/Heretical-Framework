using System;

using System.Collections.Generic;

namespace HereticalSolutions.Entities.Hierarchy
{
	/// <summary>
	/// Parent/child hierarchy structure over canonical entity references:
	/// set/remove links, child enumeration, and ancestry queries. The service
	/// owns the structure only — it does not spawn, despawn, or validate
	/// entity liveness (that is the entity manager's job) — and it never
	/// contains a cycle: a proposed parent that is the child itself or one of
	/// the child's descendants is rejected and leaves the hierarchy unchanged.
	/// Single-threaded contract: mutations and queries run from one thread and
	/// must not be reentrant.
	/// </summary>
	public interface IEcsHierarchy
	{
		/// <summary>
		/// Links <paramref name="child"/> under <paramref name="parent"/>,
		/// removing it from its previous parent first. Passing
		/// <see cref="EntityRef.None"/> as the parent detaches the child (make
		/// it a root). Returns false — without touching the hierarchy — when
		/// the child reference is invalid, the child is its own parent, or the
		/// proposed parent is a descendant of the child (cycle rejection).
		/// Raises <see cref="ParentChanged"/> on success.
		/// </summary>
		bool TrySetParent(EntityRef child, EntityRef parent);

		/// <summary>
		/// Detaches <paramref name="child"/> from its current parent, making
		/// it a root. Returns false when the child has no parent. Raises
		/// <see cref="ParentChanged"/> with <see cref="EntityRef.None"/> on
		/// success.
		/// </summary>
		bool TryRemoveParent(EntityRef child);

		/// <summary>
		/// Removes every link involving <paramref name="entity"/>: it is
		/// detached from its parent, and each of its children is re-parented to
		/// the removed entity's former parent (or left a root when the removed
		/// entity had none). Idempotent; returns false only for an invalid
		/// reference. Raises <see cref="ParentChanged"/> for the removed entity
		/// (when it had a parent) and for every re-parented child.
		/// </summary>
		bool TryRemoveEntity(EntityRef entity);

		/// <summary>
		/// The child's current parent, or <see cref="EntityRef.None"/> when the
		/// child is a root or unknown to the hierarchy.
		/// </summary>
		EntityRef GetParent(EntityRef child);

		/// <summary>
		/// A snapshot copy of the parent's children in insertion order; empty
		/// when the parent is unknown or childless. Mutating the returned list
		/// never affects the hierarchy.
		/// </summary>
		IReadOnlyList<EntityRef> GetChildren(EntityRef parent);

		/// <summary>
		/// The child's ancestor chain, nearest ancestor first up to the root;
		/// empty when the child is a root or unknown.
		/// </summary>
		IReadOnlyList<EntityRef> GetAncestors(EntityRef child);

		/// <summary>
		/// True when <paramref name="ancestor"/> is a strict ancestor of
		/// <paramref name="descendant"/> (an entity is not its own ancestor).
		/// </summary>
		bool IsAncestor(EntityRef ancestor, EntityRef descendant);

		/// <summary>
		/// Raised after a successful link change with the affected child and
		/// its new parent; the parent is <see cref="EntityRef.None"/> when the
		/// child was detached or re-parented to a root.
		/// </summary>
		event Action<EntityRef, EntityRef> ParentChanged;
	}
}