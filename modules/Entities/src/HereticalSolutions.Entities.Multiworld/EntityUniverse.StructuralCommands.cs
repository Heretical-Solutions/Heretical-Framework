using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Tick-aligned structural command queue of the entity universe:
	/// structural operations (spawn, despawn, attach, detach, and component
	/// add/remove) are queued during iteration and applied at the declared
	/// drain boundary. Playback validates the full canonical reference and the
	/// current membership state, so no command mutates structure through a
	/// stale or recycled reference.
	/// </summary>
	public sealed partial class EntityUniverse
	{
		private enum EStructuralCommandKind
		{
			Spawn,
			Despawn,
			AttachDomain,
			DetachDomain,
			AddComponent,
			RemoveComponent
		}

		private readonly struct StructuralCommand
		{
			public readonly EStructuralCommandKind Kind;

			public readonly SpawnRequest Request;

			public readonly UniverseEntityRef Entity;

			public readonly int DomainId;

			public readonly long OperationId;

			public readonly ComponentOverride Component;

			public readonly Type ComponentType;

			public StructuralCommand(
				EStructuralCommandKind kind,
				SpawnRequest request = null,
				UniverseEntityRef entity = default,
				int domainId = 0,
				long operationId = 0,
				ComponentOverride component = null,
				Type componentType = null)
			{
				Kind = kind;
				Request = request;
				Entity = entity;
				DomainId = domainId;
				OperationId = operationId;
				Component = component;
				ComponentType = componentType;
			}
		}

		private readonly Queue<StructuralCommand> structuralCommands =
			new Queue<StructuralCommand>();

		private readonly int structuralCommandsPerDrain;

		/// <summary>
		/// The number of structural commands currently queued and not yet
		/// processed by a drain.
		/// </summary>
		public int PendingStructuralCommands => structuralCommands.Count;

		/// <summary>
		/// Queues a canonical spawn for the next drain. The request is
		/// validated with the same policies as
		/// <see cref="TrySpawnCanonical"/> at playback — a request rejected
		/// there (for example a VisualOnly scope or a foreign world) fails the
		/// command honestly and creates nothing. A null request, a disposed
		/// universe, or an unknown domain is a programmer error and throws;
		/// queued commands are not validated against canonical references
		/// (the queued spawn produces the reference only at playback).
		/// </summary>
		public void QueueSpawn(SpawnRequest request, int primaryDomainId)
		{
			if (request == null)
				throw new ArgumentNullException(nameof(request));

			if (disposed)
				throw new ObjectDisposedException(nameof(EntityUniverse));

			RequireDomain(primaryDomainId);

			structuralCommands.Enqueue(new StructuralCommand(
				EStructuralCommandKind.Spawn, request: request, domainId: primaryDomainId));
		}

		/// <summary>
		/// Queues a canonical despawn for the next drain. Playback validates
		/// the full canonical reference: a stale, foreign, or recycled
		/// reference is rejected honestly and never touches a replacement. A
		/// disposed universe is a programmer error and throws.
		/// </summary>
		public void QueueDespawn(UniverseEntityRef entity)
		{
			if (disposed)
				throw new ObjectDisposedException(nameof(EntityUniverse));

			structuralCommands.Enqueue(new StructuralCommand(
				EStructuralCommandKind.Despawn, entity: entity));
		}

		/// <summary>
		/// Queues a secondary domain attach for the next drain, carrying the
		/// operation id that identifies it. Attach is the idempotent operation:
		/// redelivery of the same operation id while its membership is live
		/// (Active) is a successful no-op and never creates a second domain
		/// entity; a different operation id — or a redelivery during a
		/// deferred detach — against an existing membership is a rejected
		/// duplicate. The idempotency window is the membership's lifetime —
		/// once the membership is retired (detach or despawn), a replayed
		/// operation id is an ordinary fresh attach, which cannot duplicate a
		/// domain entity because none exists. Playback validates the full
		/// canonical reference and liveness. A disposed universe is a
		/// programmer error and throws.
		/// </summary>
		public void QueueAttachDomain(UniverseEntityRef entity, int domainId, long operationId)
		{
			if (disposed)
				throw new ObjectDisposedException(nameof(EntityUniverse));

			RequireDomain(domainId);

			structuralCommands.Enqueue(new StructuralCommand(
				EStructuralCommandKind.AttachDomain,
				entity: entity,
				domainId: domainId,
				operationId: operationId));
		}

		/// <summary>
		/// Queues a secondary domain detach for the next drain. Playback
		/// validates the full canonical reference and the membership: the
		/// primary membership is never detached through the queue, and a
		/// missing membership is rejected. A disposed universe is a programmer
		/// error and throws.
		/// </summary>
		public void QueueDetachDomain(UniverseEntityRef entity, int domainId)
		{
			if (disposed)
				throw new ObjectDisposedException(nameof(EntityUniverse));

			RequireDomain(domainId);

			structuralCommands.Enqueue(new StructuralCommand(
				EStructuralCommandKind.DetachDomain,
				entity: entity,
				domainId: domainId));
		}

		/// <summary>
		/// Queues an authoritative component addition for the next drain: at
		/// playback the component type must be owned by the target domain
		/// (authoritative mutation is allowed only in the owning domain), the
		/// membership must resolve, and the component must not already exist —
		/// an existing component is an honest rejection, never a silent
		/// replacement. A null component, a disposed universe, or an unknown
		/// domain is a programmer error and throws.
		/// </summary>
		public void QueueAddComponent(
			UniverseEntityRef entity,
			int domainId,
			ComponentOverride component)
		{
			if (component == null)
				throw new ArgumentNullException(nameof(component));

			if (disposed)
				throw new ObjectDisposedException(nameof(EntityUniverse));

			RequireDomain(domainId);

			structuralCommands.Enqueue(new StructuralCommand(
				EStructuralCommandKind.AddComponent,
				entity: entity,
				domainId: domainId,
				component: component));
		}

		/// <summary>
		/// Queues an authoritative component removal for the next drain: at
		/// playback the component type must be owned by the target domain, the
		/// membership must resolve, and the component must exist — an absent
		/// component is an honest rejection. A null component type, a disposed
		/// universe, or an unknown domain is a programmer error and throws.
		/// </summary>
		public void QueueRemoveComponent(
			UniverseEntityRef entity,
			int domainId,
			Type componentType)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (disposed)
				throw new ObjectDisposedException(nameof(EntityUniverse));

			RequireDomain(domainId);

			structuralCommands.Enqueue(new StructuralCommand(
				EStructuralCommandKind.RemoveComponent,
				entity: entity,
				domainId: domainId,
				componentType: componentType));
		}

		/// <summary>
		/// The declared structural boundary: processes queued commands in FIFO
		/// order and returns how many succeeded (an idempotent attach no-op
		/// counts as a success). At most the universe's structural command
		/// catch-up budget — the commands queued at the start of the call —
		/// are processed: applied, rejected, or idempotently skipped. Commands
		/// left beyond the budget stay queued for the next drain, and commands
		/// queued during playback are applied at the next drain, never in the
		/// one that triggered them. A rejected command is discarded — it is
		/// not retried — and never mutates structure through a stale, foreign,
		/// or recycled reference. Disposing the universe clears the queue.
		/// </summary>
		public int DrainStructuralCommands()
		{
			if (disposed)
				return 0;

			int applied = 0;
			int processed = Math.Min(structuralCommands.Count, structuralCommandsPerDrain);

			for (int i = 0; i < processed; i++)
			{
				var command = structuralCommands.Dequeue();

				if (ApplyStructuralCommand(command))
					applied++;
			}

			return applied;
		}

		private bool ApplyStructuralCommand(StructuralCommand command)
		{
			switch (command.Kind)
			{
				case EStructuralCommandKind.Spawn:
					return TrySpawnCanonical(
						command.Request, command.DomainId, out _, out _);

				case EStructuralCommandKind.Despawn:
					return TryDespawnCanonical(command.Entity);

				case EStructuralCommandKind.AttachDomain:
					return TryAttachMembership(command.Entity, command.DomainId, command.OperationId);

				case EStructuralCommandKind.DetachDomain:
					return TryDetachDomain(command.Entity, command.DomainId);

				case EStructuralCommandKind.AddComponent:
					return ApplyQueuedAddComponent(command);

				case EStructuralCommandKind.RemoveComponent:
					return ApplyQueuedRemoveComponent(command);

				default:
					return false;
			}
		}

		private bool ApplyQueuedAddComponent(StructuralCommand command)
		{
			if (!TryResolveLive(command.Entity, command.DomainId, out var descriptor))
				return false;

			if (!componentOwners.TryGetValue(command.Component.ComponentType, out var owner)
				|| owner != command.DomainId)
				return false;

			return descriptor is IEntityWithComponents components
				&& components.TryAddComponent(
					command.Component.ComponentType,
					command.Component.ComponentValue);
		}

		private bool ApplyQueuedRemoveComponent(StructuralCommand command)
		{
			if (!TryResolveLive(command.Entity, command.DomainId, out var descriptor))
				return false;

			if (!componentOwners.TryGetValue(command.ComponentType, out var owner)
				|| owner != command.DomainId)
				return false;

			return descriptor is IEntityWithComponents components
				&& components.TryRemoveComponent(command.ComponentType);
		}
	}
}