using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Projection composition of the entity universe: a bridge projection can
	/// be registered as a universe-managed projection, so the universe
	/// lifecycle removes projections of despawned domain entities through the
	/// registered path, and a component type can be registered as projected
	/// one-way from its owning domain into a target domain — a projection copy
	/// there is never an authoritative mutable component. The bridge remains
	/// the copy engine; the universe never rebuilds projection copy logic.
	/// </summary>
	public sealed partial class EntityUniverse
	{
		private readonly struct ProjectedComponentDefinition
		{
			public readonly int SourceDomainId;

			public readonly int TargetDomainId;

			public ProjectedComponentDefinition(int sourceDomainId, int targetDomainId)
			{
				SourceDomainId = sourceDomainId;
				TargetDomainId = targetDomainId;
			}
		}

		private readonly struct RegisteredBridgeProjection
		{
			public readonly WorldBridge Bridge;

			public readonly int SourceDomainId;

			public RegisteredBridgeProjection(WorldBridge bridge, int sourceDomainId)
			{
				Bridge = bridge;
				SourceDomainId = sourceDomainId;
			}
		}

		private readonly List<RegisteredBridgeProjection> registeredBridgeProjections =
			new List<RegisteredBridgeProjection>();

		private readonly Dictionary<Type, ProjectedComponentDefinition> projectedComponents =
			new Dictionary<Type, ProjectedComponentDefinition>();

		/// <summary>
		/// Registers a bridge projection as a universe-managed projection for
		/// <paramref name="sourceDomainId"/>: the bridge's source manager must
		/// be the manager registered for that domain (the documented
		/// composition constraint — the universe can only clean projections of
		/// domain entities it can identify). When a canonical despawn retires
		/// a membership in the source domain, every projection the bridge maps
		/// from that membership's domain entity is despawned and unmapped
		/// through the registered path. Registering the same bridge for the
		/// same domain is idempotent; registering the same bridge for a
		/// different domain, or a bridge whose source manager is not the
		/// domain's manager, fails. A null bridge is a programmer error and
		/// throws; an unknown domain is a programmer error and throws.
		/// </summary>
		public bool TryRegisterProjection(WorldBridge bridge, int sourceDomainId)
		{
			if (bridge == null)
				throw new ArgumentNullException(nameof(bridge));

			if (disposed)
				return false;

			RequireDomain(sourceDomainId);

			for (int i = 0; i < registeredBridgeProjections.Count; i++)
			{
				var existing = registeredBridgeProjections[i];

				if (!ReferenceEquals(existing.Bridge, bridge))
					continue;

				return existing.SourceDomainId == sourceDomainId;
			}

			if (!ReferenceEquals(bridge.Source, domains[sourceDomainId]))
				return false;

			registeredBridgeProjections.Add(new RegisteredBridgeProjection(bridge, sourceDomainId));
			return true;
		}

		/// <summary>
		/// Registers that <paramref name="componentType"/> is projected
		/// one-way from <paramref name="sourceDomainId"/> into
		/// <paramref name="targetDomainId"/>: the source domain must be the
		/// type's registered owning domain (register ownership before the
		/// projection — the source holds the authoritative value), the two
		/// domains must differ, and one projection definition per type is
		/// kept. Re-registering the same definition is idempotent; a
		/// conflicting target fails. The target domain can never become the
		/// type's owning domain, so authoritative structural commands cannot
		/// mutate the projection copy — only the registered copy engine
		/// writes it. A null component type is a programmer error and throws;
		/// an unknown domain is a programmer error and throws.
		/// </summary>
		public bool TryRegisterProjectedComponent(
			Type componentType,
			int sourceDomainId,
			int targetDomainId)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (disposed)
				return false;

			RequireDomain(sourceDomainId);
			RequireDomain(targetDomainId);

			if (sourceDomainId == targetDomainId)
				return false;

			if (projectedComponents.TryGetValue(componentType, out var existing))
				return existing.SourceDomainId == sourceDomainId
					&& existing.TargetDomainId == targetDomainId;

			if (!componentOwners.TryGetValue(componentType, out var owner)
				|| owner != sourceDomainId)
				return false;

			projectedComponents[componentType] =
				new ProjectedComponentDefinition(sourceDomainId, targetDomainId);
			return true;
		}

		/// <summary>
		/// Resolves the live projection of a canonical entity through the
		/// registered bridge projections: the entity must have an Active
		/// membership in a registered projection's source domain whose domain
		/// entity is natively alive, the bridge must map that membership's
		/// domain entity, and the mapped projection must be reported live by
		/// the bridge's target manager. The out reference is the projection's
		/// full domain reference. An unprojected, retired, orphaned, or dead
		/// projection fails with false; the out reference is set only on
		/// success.
		/// </summary>
		public bool TryResolveProjection(UniverseEntityRef entity, out EntityRef projection)
		{
			projection = EntityRef.None;

			if (disposed)
				return false;

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			foreach (var registration in registeredBridgeProjections)
			{
				if (!record.Memberships.TryGetValue(registration.SourceDomainId, out var membership)
					|| membership.State != EDomainMembershipState.ACTIVE)
					continue;

				// Backend truth: the membership's domain entity must be
				// natively alive — a natively destroyed authority holds an
				// orphaned projection until the bridge's cleanup pass removes
				// it, and the resolver never reports an orphan as a live
				// projection.
				if (!domains[registration.SourceDomainId].HasEntity(membership.DomainRef))
					continue;

				if (!registration.Bridge.TryGetProjection(membership.DomainRef, out var candidate))
					continue;

				if (registration.Bridge.Target.HasEntity(candidate))
				{
					projection = candidate;
					return true;
				}
			}

			return false;
		}

		private void RemoveBridgeProjections(DomainMembership membership)
		{
			for (int i = 0; i < registeredBridgeProjections.Count; i++)
			{
				var registration = registeredBridgeProjections[i];

				if (registration.SourceDomainId != membership.DomainId)
					continue;

				registration.Bridge.TryRemoveProjection(membership.DomainRef);
			}
		}
	}
}