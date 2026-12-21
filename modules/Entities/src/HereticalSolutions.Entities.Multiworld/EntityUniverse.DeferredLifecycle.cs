using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Deferred attach/detach protocols of the entity universe: the domain
	/// entity creation or destruction can complete later than the request, and
	/// every delayed completion carries the membership operation token that
	/// identifies it. A completion whose token no longer matches the current
	/// membership is rejected and never touches a newer membership.
	/// </summary>
	public sealed partial class EntityUniverse
	{
		/// <summary>
		/// Begins a deferred domain attach: the canonical entity must be alive,
		/// the domain must hold no membership yet (a duplicate begin is
		/// rejected), and a membership record is committed in the Creating
		/// state carrying a reserved operation token — no domain entity exists
		/// yet. The token identifies the operation for
		/// <see cref="TryCompleteDeferredAttach"/> and is observable through
		/// <see cref="TryGetMembership"/>. A failed domain spawn at completion
		/// leaves no partial membership. An unknown domain is a programmer
		/// error and throws.
		/// </summary>
		public bool TryBeginDeferredAttach(
			UniverseEntityRef entity,
			int domainId,
			out long operationToken)
		{
			operationToken = 0;

			if (disposed)
				return false;

			RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record)
				|| record.Closing
				|| !IsCanonicalAlive(entity))
				return false;

			if (record.Memberships.ContainsKey(domainId))
				return false;

			operationToken = nextMembershipToken++;

			record.Memberships[domainId] = new DomainMembership(
				entity, domainId, EntityRef.None,
				EDomainMembershipState.CREATING, operationToken);

			return true;
		}

		/// <summary>
		/// Completes a deferred domain attach with its reserved operation
		/// token: the domain entity is spawned and the Creating membership
		/// commits as Active under the same token. Token rejection is the
		/// seam against delayed delivery: a completion whose token no longer
		/// matches the current membership (the membership was retired and
		/// replaced, or the canonical slot was recycled) fails with false and
		/// cannot affect a newer membership. A duplicate completion carrying
		/// the current token is an idempotent success and never creates a
		/// second domain entity. A completion whose domain spawn fails removes
		/// the Creating membership — no partial Active membership exists. An
		/// unknown domain is a programmer error and throws.
		/// </summary>
		public bool TryCompleteDeferredAttach(
			UniverseEntityRef entity,
			int domainId,
			long operationToken)
		{
			if (disposed)
				return false;

			var manager = RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			if (!record.Memberships.TryGetValue(domainId, out var membership))
				return false;

			if (membership.OperationToken != operationToken)
				return false;

			if (membership.State == EDomainMembershipState.ACTIVE)
				return true;

			if (membership.State != EDomainMembershipState.CREATING)
				return false;

			IEntityDescriptor descriptor;

			if (!manager.TrySpawn(new SpawnRequest(), out descriptor, out _))
			{
				record.Memberships.Remove(domainId);
				return false;
			}

			record.Memberships[domainId] = new DomainMembership(
				entity, domainId, descriptor.Ref, EDomainMembershipState.ACTIVE,
				operationToken);

			return true;
		}

		/// <summary>
		/// Begins a deferred domain detach: an Active secondary membership is
		/// marked Detaching (it stops resolving) while keeping its operation
		/// token, and the domain entity destruction is deferred to
		/// <see cref="TryCompleteDeferredDetach"/>. Only an Active secondary
		/// membership can begin a deferred detach — the primary membership is
		/// never detached in isolation, and a membership already in progress
		/// is not begun again. An unknown domain is a programmer error and
		/// throws.
		/// </summary>
		public bool TryBeginDeferredDetach(UniverseEntityRef entity, int domainId)
		{
			if (disposed)
				return false;

			RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			if (domainId == record.PrimaryDomainId)
				return false;

			if (!record.Memberships.TryGetValue(domainId, out var membership)
				|| membership.State != EDomainMembershipState.ACTIVE)
				return false;

			record.Memberships[domainId] = new DomainMembership(
				entity, domainId, membership.DomainRef,
				EDomainMembershipState.DETACHING, membership.OperationToken);

			return true;
		}

		/// <summary>
		/// Completes a deferred domain detach with its operation token: the
		/// domain entity is despawned through its domain manager with the full
		/// recorded reference and the membership record is removed; the
		/// canonical entity stays alive. Token rejection protects newer
		/// memberships: a completion whose token no longer matches the current
		/// membership, or whose membership is no longer Detaching, fails with
		/// false and destroys nothing. A completion whose domain despawn fails
		/// leaves the membership Detaching — a defined state in which the
		/// membership no longer resolves, the completion is retryable, and a
		/// canonical despawn still retires it. An unknown domain is a
		/// programmer error and throws.
		/// </summary>
		public bool TryCompleteDeferredDetach(
			UniverseEntityRef entity,
			int domainId,
			long operationToken)
		{
			if (disposed)
				return false;

			var manager = RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			if (!record.Memberships.TryGetValue(domainId, out var membership)
				|| membership.OperationToken != operationToken
				|| membership.State != EDomainMembershipState.DETACHING)
				return false;

			if (!manager.TryDespawn(membership.DomainRef))
				return false;

			record.Memberships.Remove(domainId);
			attachOperationLedger.Remove(OperationKey(entity, domainId));
			return true;
		}
	}
}