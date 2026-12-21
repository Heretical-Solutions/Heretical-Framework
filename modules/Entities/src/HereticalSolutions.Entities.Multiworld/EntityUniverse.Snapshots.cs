using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Snapshot seams of the entity universe: the capture barrier, the
	/// captured-state collection, the restore-plan validation, and the
	/// restore application that the universe snapshot store composes over the
	/// per-domain snapshot ring buffers. The public capture/restore/replay
	/// surface lives on <see cref="UniverseSnapshotStore"/> and
	/// <see cref="UniverseResimulationDriver{TInput}"/>; this partial keeps
	/// the universe's declared state reachable for that composition only.
	/// </summary>
	public sealed partial class EntityUniverse
	{
		internal bool IsDisposed => disposed;

		internal bool TryGetRegisteredDomain(int domainId, out IEntityManager manager)
		{
			return domains.TryGetValue(domainId, out manager);
		}

		/// <summary>
		/// The registered domain ids in ascending order, for deterministic
		/// per-domain capture composition.
		/// </summary>
		internal List<int> GetRegisteredDomainIds()
		{
			var ids = new List<int>(domains.Count);
			foreach (var pair in domains)
				ids.Add(pair.Key);

			ids.Sort();
			return ids;
		}

		/// <summary>
		/// The capture barrier: null when the universe is quiescent and a
		/// capture may proceed, or the reason it may not. A capture requires a
		/// drained structural command queue and no in-flight operation — no
		/// tombstoned record mid-despawn and no Creating or Detaching
		/// membership — so the captured state is a coherent tick boundary and
		/// no domain is halfway through an operation.
		/// </summary>
		internal string GetCaptureBarrierViolation()
		{
			if (structuralCommands.Count > 0)
			{
				return $"Universe capture requires a drained structural command queue; " +
					$"{structuralCommands.Count} command(s) pending.";
			}

			int inFlight = ScheduledOperationsInFlight;

			if (inFlight > 0)
			{
				return $"Universe capture requires no scheduled work in flight; " +
					$"{inFlight} scheduled operation(s) are executing.";
			}

			foreach (var record in canonicalEntities.Values)
			{
				if (record.Closing)
				{
					return $"Universe capture requires a quiescent universe; canonical " +
						 $"despawn of {record.Ref} is in progress.";
				}

				foreach (var membership in record.Memberships.Values)
				{
					if (membership.State == EDomainMembershipState.CREATING)
					{
						return $"Universe capture requires no in-flight deferred operations; " +
							$"membership {record.Ref} in domain {membership.DomainId} is Creating.";
					}

					if (membership.State == EDomainMembershipState.DETACHING)
					{
						return $"Universe capture requires no in-flight deferred operations; " +
							$"membership {record.Ref} in domain {membership.DomainId} is Detaching.";
					}
				}
			}

			return null;
		}

		/// <summary>
		/// Collects the complete declared universe state at the tick: the
		/// canonical allocator state, the canonical registry and membership
		/// mappings, the membership token counter, the ownership registry, the
		/// projected-component definitions, the bridge-projection source
		/// domains, the queued-attach ledger, and the captured universe
		/// relation edges — all sorted for deterministic capture and
		/// comparison. The per-domain world snapshots are composed by the
		/// store after the per-domain ring captures succeed;
		/// <see cref="UniverseSnapshot.Domains"/> is unset here.
		/// </summary>
		internal UniverseSnapshot CollectSnapshotData(uint tick)
		{
			var snapshot = new UniverseSnapshot
			{
				SchemaVersion = UniverseSnapshotStore.CurrentSchemaVersion,
				Tick = tick,
				UniverseId = universeId,
				NextCanonicalId = nextCanonicalId,
				NextMembershipToken = nextMembershipToken
			};

			var canonical = new List<CanonicalEntitySnapshot>(canonicalEntities.Count);

			foreach (var record in canonicalEntities.Values)
			{
				var memberships = new List<DomainMembership>(record.Memberships.Count);
				foreach (var membership in record.Memberships.Values)
					memberships.Add(membership);

				memberships.Sort((a, b) => a.DomainId.CompareTo(b.DomainId));

				canonical.Add(new CanonicalEntitySnapshot(
					record.Ref, record.Scope, record.PrimaryDomainId, memberships.ToArray()));
			}

			canonical.Sort((a, b) =>
			{
				int byId = a.Entity.Id.CompareTo(b.Entity.Id);
				return byId != 0 ? byId : a.Entity.Generation.CompareTo(b.Entity.Generation);
			});

			snapshot.CanonicalEntities = canonical.ToArray();

			var generations = new List<UniverseSlotGeneration>(canonicalGenerations.Count);
			foreach (var pair in canonicalGenerations)
			{
				generations.Add(new UniverseSlotGeneration
				{
					Id = pair.Key,
					Generation = pair.Value
				});
			}

			generations.Sort((a, b) => a.Id.CompareTo(b.Id));
			snapshot.CanonicalGenerations = generations.ToArray();

			// Stack enumeration is top-of-stack first; the captured array
			// preserves that order and restore pushes it back bottom-first.
			var freeSlots = new long[canonicalFreeSlots.Count];
			canonicalFreeSlots.CopyTo(freeSlots, 0);
			snapshot.CanonicalFreeSlots = freeSlots;

			var owners = new List<UniverseOwnershipEntry>(componentOwners.Count);
			foreach (var pair in componentOwners)
			{
				owners.Add(new UniverseOwnershipEntry
				{
					ComponentType = pair.Key,
					DomainId = pair.Value
				});
			}

			owners.Sort(CompareOwnershipByTypeName);
			snapshot.ComponentOwnerships = owners.ToArray();

			var projected = new List<UniverseProjectionEntry>(projectedComponents.Count);
			foreach (var pair in projectedComponents)
			{
				projected.Add(new UniverseProjectionEntry
				{
					ComponentType = pair.Key,
					SourceDomainId = pair.Value.SourceDomainId,
					TargetDomainId = pair.Value.TargetDomainId
				});
			}

			projected.Sort(CompareProjectionByTypeName);
			snapshot.ProjectedComponents = projected.ToArray();

			var bridgeDomains = new List<int>(registeredBridgeProjections.Count);
			foreach (var registration in registeredBridgeProjections)
				bridgeDomains.Add(registration.SourceDomainId);

			bridgeDomains.Sort();
			snapshot.RegisteredBridgeSourceDomains = bridgeDomains.ToArray();

			var ledger = new List<UniverseAttachLedgerEntry>(attachOperationLedger.Count);
			foreach (var pair in attachOperationLedger)
			{
				ledger.Add(new UniverseAttachLedgerEntry
				{
					Entity = pair.Key.Item1,
					DomainId = pair.Key.Item2,
					OperationId = pair.Value
				});
			}

			ledger.Sort((a, b) =>
			{
				int byId = a.Entity.Id.CompareTo(b.Entity.Id);
				if (byId != 0) return byId;

				int byGeneration = a.Entity.Generation.CompareTo(b.Entity.Generation);
				return byGeneration != 0 ? byGeneration : a.DomainId.CompareTo(b.DomainId);
			});

			snapshot.AttachLedger = ledger.ToArray();
			snapshot.Relations = CollectRelationEdges();

			return snapshot;
		}

		/// <summary>
		/// The restore-plan validation, run before any write: every captured
		/// domain must still be registered with the captured world identity;
		/// every captured ownership registration and projected-component
		/// definition must still be present identically; every captured
		/// bridge-projection source domain must still hold a registration; the
		/// captured canonical references, memberships, relation edges, and
		/// ledger entries must be internally consistent; and the captured
		/// allocator state must be sound (unique free slots, disjoint from
		/// live records, known generations). Any violation fails the whole
		/// plan — restore reports false without writing anything.
		/// </summary>
		internal bool ValidateRestorePlan(UniverseSnapshot snapshot)
		{
			var capturedDomains = new HashSet<int>();

			foreach (var domain in snapshot.Domains)
			{
				if (!domains.TryGetValue(domain.DomainId, out var manager))
					return false;

				if (domain.World == null || domain.World.WorldId != manager.WorldId)
					return false;

				capturedDomains.Add(domain.DomainId);
			}

			foreach (var entry in snapshot.ComponentOwnerships)
			{
				if (!componentOwners.TryGetValue(entry.ComponentType, out var owner)
					|| owner != entry.DomainId)
					return false;
			}

			foreach (var entry in snapshot.ProjectedComponents)
			{
				if (!projectedComponents.TryGetValue(entry.ComponentType, out var definition)
					|| definition.SourceDomainId != entry.SourceDomainId
					|| definition.TargetDomainId != entry.TargetDomainId)
					return false;
			}

			foreach (var sourceDomainId in snapshot.RegisteredBridgeSourceDomains)
			{
				bool registered = false;

				foreach (var registration in registeredBridgeProjections)
				{
					if (registration.SourceDomainId == sourceDomainId)
					{
						registered = true;
						break;
					}
				}

				if (!registered)
					return false;
			}

			foreach (var entitySnap in snapshot.CanonicalEntities)
			{
				if (!entitySnap.Entity.IsValid || entitySnap.Entity.UniverseId != universeId)
					return false;

				if (!capturedDomains.Contains(entitySnap.PrimaryDomainId))
					return false;

				foreach (var membership in entitySnap.Memberships)
				{
					if (membership.Entity != entitySnap.Entity)
						return false;

					if (!capturedDomains.Contains(membership.DomainId))
						return false;

					if (membership.State != EDomainMembershipState.ACTIVE)
						return false;
				}
			}

			foreach (var entry in snapshot.AttachLedger)
			{
				bool named = false;

				foreach (var entitySnap in snapshot.CanonicalEntities)
				{
					if (entitySnap.Entity != entry.Entity)
						continue;

					foreach (var membership in entitySnap.Memberships)
					{
						if (membership.DomainId == entry.DomainId)
						{
							named = true;
							break;
						}
					}

					if (named)
						break;
				}

				if (!named)
					return false;
			}

			// Relation edges: every edge must name valid canonical references
			// of this universe with a non-empty key, and one source must not
			// hold two edges under one key (the graph stores one target per
			// key). Endpoint liveness is deliberately not validated: a
			// keep-stale edge whose endpoint was despawned before the capture
			// is declared state and restores verbatim, failing resolution
			// honestly against the restored state.
			var seenRelationEdges = new HashSet<(UniverseEntityRef, string)>();

			foreach (var edge in snapshot.Relations)
			{
				if (!edge.Source.IsValid || edge.Source.UniverseId != universeId)
					return false;

				if (!edge.Target.IsValid || edge.Target.UniverseId != universeId)
					return false;

				if (string.IsNullOrEmpty(edge.Key))
					return false;

				if (!seenRelationEdges.Add((edge.Source, edge.Key)))
					return false;
			}

			var liveSlotIds = new HashSet<long>();
			foreach (var entitySnap in snapshot.CanonicalEntities)
				liveSlotIds.Add(entitySnap.Entity.Id);

			var generationSlotIds = new HashSet<long>();
			foreach (var generation in snapshot.CanonicalGenerations)
				generationSlotIds.Add(generation.Id);

			var seenFreeSlots = new HashSet<long>();
			foreach (var slot in snapshot.CanonicalFreeSlots)
			{
				if (!seenFreeSlots.Add(slot))
					return false;

				if (liveSlotIds.Contains(slot))
					return false;

				if (!generationSlotIds.Contains(slot))
					return false;
			}

			return true;
		}

		/// <summary>
		/// Applies the captured universe state: rebuilds the canonical registry
		/// and membership mappings, the allocator state (generations, free-slot
		/// stack order, and the next canonical id), the membership token
		/// counter, the ownership registry, the projected-component
		/// definitions, the queued-attach ledger, and the relation graph (from
		/// the captured directed edges, with the mirrored received indexes
		/// reconstructed from them) exactly as captured, and clears the
		/// structural command queue — the captured queue state is empty
		/// because the capture barrier requires a drained queue. Run only
		/// after <see cref="ValidateRestorePlan"/> passes; the per-domain
		/// reconcile is composed by the store.
		/// </summary>
		internal void ApplyRestoreData(UniverseSnapshot snapshot)
		{
			canonicalEntities.Clear();

			foreach (var entitySnap in snapshot.CanonicalEntities)
			{
				var record = new CanonicalRecord
				{
					Ref = entitySnap.Entity,
					Scope = entitySnap.Scope,
					PrimaryDomainId = entitySnap.PrimaryDomainId
				};

				foreach (var membership in entitySnap.Memberships)
					record.Memberships[membership.DomainId] = membership;

				canonicalEntities[entitySnap.Entity] = record;
			}

			canonicalGenerations.Clear();
			foreach (var generation in snapshot.CanonicalGenerations)
				canonicalGenerations[generation.Id] = generation.Generation;

			canonicalFreeSlots.Clear();

			// The captured array is top-of-stack first; push bottom-first so
			// the captured top ends up on top of the restored stack and the
			// next allocations recycle slots in the captured order.
			for (int i = snapshot.CanonicalFreeSlots.Length - 1; i >= 0; i--)
				canonicalFreeSlots.Push(snapshot.CanonicalFreeSlots[i]);

			nextCanonicalId = snapshot.NextCanonicalId;
			nextMembershipToken = snapshot.NextMembershipToken;

			componentOwners.Clear();
			foreach (var entry in snapshot.ComponentOwnerships)
				componentOwners[entry.ComponentType] = entry.DomainId;

			projectedComponents.Clear();
			foreach (var entry in snapshot.ProjectedComponents)
			{
				projectedComponents[entry.ComponentType] =
					new ProjectedComponentDefinition(entry.SourceDomainId, entry.TargetDomainId);
			}

			attachOperationLedger.Clear();
			foreach (var entry in snapshot.AttachLedger)
				attachOperationLedger[(entry.Entity, entry.DomainId)] = entry.OperationId;

			RestoreRelationEdges(snapshot.Relations);

			structuralCommands.Clear();
		}

		private static int CompareOwnershipByTypeName(UniverseOwnershipEntry left, UniverseOwnershipEntry right)
		{
			return string.Compare(
				left.ComponentType.FullName ?? left.ComponentType.Name,
				right.ComponentType.FullName ?? right.ComponentType.Name,
				StringComparison.Ordinal);
		}

		private static int CompareProjectionByTypeName(UniverseProjectionEntry left, UniverseProjectionEntry right)
		{
			return string.Compare(
				left.ComponentType.FullName ?? left.ComponentType.Name,
				right.ComponentType.FullName ?? right.ComponentType.Name,
				StringComparison.Ordinal);
		}
	}
}