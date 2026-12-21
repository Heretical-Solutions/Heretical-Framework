using System.Collections.Generic;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// Test-harness projection sink: the consumer-side replication schema that
	/// turns replicated field changes into projection-component writes. Dispatch is
	/// keyed by the client manager so concurrent clients never cross-write.
	/// </summary>
	public static class LesProbeProjection
	{
		private sealed class Entry
		{
			public LesClientProjectionAdapter Adapter;
			public EntityUniverse Universe;
			public ArchECSEntityManager World;
			public int ProjectionDomainId;
		}

		private static readonly Dictionary<EntityManager, Entry> Entries =
			new Dictionary<EntityManager, Entry>();

		/// <summary>Registers a client's projection context.</summary>
		public static void Register(
			ClientEntityManager manager,
			LesClientProjectionAdapter adapter,
			EntityUniverse universe,
			ArchECSEntityManager world,
			int projectionDomainId)
		{
			Entries[manager] = new Entry
			{
				Adapter = adapter,
				Universe = universe,
				World = world,
				ProjectionDomainId = projectionDomainId,
			};
		}

		/// <summary>Unregisters a client's projection context.</summary>
		public static void Unregister(EntityManager manager) => Entries.Remove(manager);

		/// <summary>Clears every registered context.</summary>
		public static void Clear() => Entries.Clear();

		private static bool TryGetProjectedState(
			EntityLogic entity,
			out ArchECSEntityManager world,
			out ProbeStateComponent state)
		{
			world = null;
			state = null;

			if (entity == null || !Entries.TryGetValue(entity.EntityManager, out var entry))
				return false;

			if (!entry.Adapter.TryResolveCanonical(entity, out var canonical))
				return false;

			if (!entry.Universe.TryGetMembership(canonical, entry.ProjectionDomainId, out var membership))
				return false;

			if (!entry.World.TryGetEntity(membership.DomainRef, out var descriptor))
				return false;

			return descriptor.TryGetComponent(out state);
		}

		/// <summary>
		/// Writes a replicated score into the projection component of the entity's
		/// projection domain; skips silently when the entity is not (yet) projected.
		/// </summary>
		public static void WriteScore(EntityLogic entity, int value)
		{
			if (TryGetProjectedState(entity, out var world, out var state))
				state.Score = value;
		}

		/// <summary>
		/// Reads the projected score of a replicated entity, or null when the entity
		/// is not projected.
		/// </summary>
		public static int? ReadProjectedScore(ClientEntityManager manager, ReplicatedProbe probe)
		{
			if (TryGetProjectedState(probe, out _, out var state))
				return state.Score;

			return null;
		}

		/// <summary>
		/// Records input production at the prediction boundary of the client that
		/// owns the given manager; no-op for foreign or unregistered managers.
		/// </summary>
		public static void NoteInputProduced(EntityManager manager)
		{
			if (manager is ClientEntityManager client && Entries.TryGetValue(client, out var entry))
				entry.Adapter.NoteInputProduced();
		}

		/// <summary>
		/// Reconciles a server-confirmed recreation of a predicted entity through
		/// the client's projection adapter; returns false for foreign or
		/// unregistered managers.
		/// </summary>
		public static bool ReconcilePredictedRecreation(
			EntityManager manager,
			EntityLogic recreatedEntity,
			PredictableEntityLogic localPredictedEntity)
		{
			if (manager is ClientEntityManager client && Entries.TryGetValue(client, out var entry))
				return entry.Adapter.ReconcilePredictedRecreation(recreatedEntity, localPredictedEntity);

			return false;
		}
	}
}