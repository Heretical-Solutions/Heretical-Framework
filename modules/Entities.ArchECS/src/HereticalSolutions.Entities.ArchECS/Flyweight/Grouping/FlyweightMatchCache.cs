using System;

using System.Collections.Generic;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// One cached candidate of a grouped template's match cache: the group
	/// member, its build-time qualification under the template's filters, and
	/// the local component presence observed for every local-source filter type
	/// at build time. The cached presence facts let enumeration revalidate the
	/// cheap, untracked part of a candidate's state (an ordinary local component
	/// added or removed without a flyweight-surface operation) and fall back to
	/// a full filter re-evaluation for that candidate when the facts changed.
	/// Expensive results — effective inspection, record resolution, and value
	/// predicates — are cached, never re-run while the cache is fresh; the
	/// cache never stores effective values beyond the qualification decision.
	/// </summary>
	internal sealed class FlyweightMatchCacheEntry
	{
		public FlyweightGroupMember Member;

		public bool QualifiedAtBuild;

		public bool[] LocalPresenceAtBuild;
	}

	/// <summary>
	/// One cached group of the match cache: the record reference and every
	/// bound candidate member of that group with its build-time qualification.
	/// Candidates that did not qualify at build time are cached too: an
	/// ordinary local component change can make them qualify, and enumeration
	/// revalidates them without re-running the expensive evaluation.
	/// </summary>
	internal sealed class FlyweightMatchCacheGroup
	{
		public IntrinsicRef Record;

		public List<FlyweightMatchCacheEntry> Entries = new List<FlyweightMatchCacheEntry>();
	}

	/// <summary>
	/// The derived match cache of one grouped template: per record group, the
	/// bound candidates and their build-time filter qualification, in the same
	/// stable group order as the group index. The cache is stamped with the
	/// binding surface's structural epoch at build time: a cache whose stamp
	/// differs from the surface's current epoch is stale and must be rebuilt
	/// from the group index before use. The cache is non-owning derived state —
	/// it holds no leases, no record content, and no full effective-value
	/// cache — and is invalidated (rebuilt) after a structural change, a
	/// record retirement, or a snapshot restore.
	/// </summary>
	internal sealed class FlyweightMatchCache
	{
		public bool IsBuilt;

		public ulong StructuralEpoch;

		public List<FlyweightMatchCacheGroup> Groups = new List<FlyweightMatchCacheGroup>();
	}
}