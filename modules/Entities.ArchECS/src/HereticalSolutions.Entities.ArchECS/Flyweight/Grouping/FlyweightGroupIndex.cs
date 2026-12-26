using System;

using System.Collections.Generic;

using Arch.Core;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// One bound candidate member of a record group: the entity's logical
	/// generation-safe reference and its native Arch handle, captured at index
	/// build time. A struct of value handles — it holds no lease, no record
	/// copy, and no boxed value, so it never extends a record's lifetime.
	/// </summary>
	internal struct FlyweightGroupMember
	{
		public EntityRef Ref;

		public Entity Native;
	}

	/// <summary>
	/// One intrinsic-record group: the pinned record reference and the bound
	/// candidate entities that carry it. The group's stable identity is the
	/// record's definition identity and revision; the member list is ordered by
	/// canonical entity-reference identity. Groups are derived, non-owning
	/// state: they hold generation-safe record references and entity handles,
	/// never leases or record content, so a cached record retires when no
	/// lease or binding holds it.
	/// </summary>
	internal sealed class FlyweightRecordGroup
	{
		public IntrinsicRef Record;

		public IntrinsicDefinitionId DefinitionId;

		public uint Revision;

		public List<FlyweightGroupMember> Members = new List<FlyweightGroupMember>();
	}

	/// <summary>
	/// The derived group index of one grouped template: intrinsic record
	/// reference to the bound candidate entities carrying it, in stable group
	/// order (definition identity ordinal, then revision, then record slot)
	/// with members in canonical entity-reference identity order within each
	/// group. The index is stamped with the binding surface's structural epoch
	/// at build time: an index whose stamp differs from the surface's current
	/// epoch is stale and must be rebuilt before use. The index is non-owning
	/// derived state — it holds no leases and no record content, is never
	/// snapshot content, and is invalidated (rebuilt) after a structural
	/// change, a record retirement that the per-group revalidation observes, or
	/// a snapshot restore.
	/// </summary>
	internal sealed class FlyweightGroupIndex
	{
		public bool IsBuilt;

		public ulong StructuralEpoch;

		public List<FlyweightRecordGroup> Groups = new List<FlyweightRecordGroup>();
	}
}