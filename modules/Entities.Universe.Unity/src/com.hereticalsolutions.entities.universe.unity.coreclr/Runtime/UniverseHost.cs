using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;

namespace HereticalSolutions.Entities.Universe.Unity
{
	/// <summary>
	/// The Unity-host composition root of the entity universe: creates the
	/// universe, creates and registers host-owned Arch-backed domain managers,
	/// and owns their combined lifetime. The universe itself is composed
	/// engine-independently — every lifecycle, scheduling, and projection
	/// operation is the universe's own surface, reached through
	/// <see cref="Universe"/>; the host adds the Unity-side bootstrap (domain
	/// creation over the concrete Arch manager) and disposal coherence (the
	/// universe never disposes registered managers — the host disposes the
	/// managers it created).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Wiring is explicit composition (no service locators): construct the
	/// host, create the domains with <see cref="CreateDomain"/>, register
	/// component ownership, projections, and scheduled operations through
	/// <see cref="Universe"/>, and drive ticks with
	/// <see cref="UniverseTickBehaviour"/>. Consumer-owned domain managers
	/// register through the universe directly and are NOT disposed by the host
	/// (the universe's documented ownership policy leaves registered managers
	/// to the caller).
	/// </para>
	/// </remarks>
	public sealed class UniverseHost : IDisposable
	{
		private readonly EntityUniverse universe;

		private readonly List<ArchECSEntityManager> ownedManagers =
			new List<ArchECSEntityManager>(4);

		private bool disposed;

		/// <summary>
		/// Creates the host over a new universe.
		/// <paramref name="universeId"/> identifies the universe;
		/// <paramref name="structuralCommandsPerDrain"/> bounds one structural
		/// drain (the universe's queued-command budget). Invalid arguments
		/// throw, mirroring the universe's own validation.
		/// </summary>
		public UniverseHost(int universeId, int structuralCommandsPerDrain = 64)
		{
			universe = new EntityUniverse(universeId, structuralCommandsPerDrain);
		}

		/// <summary>
		/// The composed universe — the host's full lifecycle, scheduling, and
		/// projection surface (canonical spawn/despawn, deferred attach/detach,
		/// component ownership, structural command queues, scheduled operations,
		/// registered projections, and snapshot capture/restore).
		/// </summary>
		public EntityUniverse Universe => universe;

		/// <summary>True after <see cref="Dispose"/> ran.</summary>
		public bool IsDisposed => disposed;

		/// <summary>
		/// Creates a host-owned domain: a fresh <see cref="ArchECSEntityManager"/>
		/// (its own Arch world, manager-owned lifetime) registered as
		/// <paramref name="domainId"/>. <paramref name="worldId"/> names the
		/// manager's native world identity — the caller composes it; the universe
		/// does not require distinct world ids across domains. The host disposes
		/// the manager on <see cref="Dispose"/>. Throws when the host is disposed,
		/// the domain id is not positive, or the domain is already registered with
		/// a different manager — a registration failure disposes the just-created
		/// manager, so no Arch world leaks.
		/// </summary>
		public ArchECSEntityManager CreateDomain(int domainId, int worldId = 0)
		{
			if (disposed)
				throw new InvalidOperationException("The universe host is disposed.");

			if (domainId <= 0)
				throw new ArgumentOutOfRangeException(
					nameof(domainId), domainId, "Domain ids must be positive.");

			var manager = new ArchECSEntityManager(worldId: worldId);

			if (!universe.TryRegisterDomain(domainId, manager))
			{
				manager.Dispose();
				throw new InvalidOperationException(
					$"Domain {domainId} is already registered with a different manager.");
			}

			ownedManagers.Add(manager);
			return manager;
		}

		/// <summary>
		/// Disposes the universe and every host-owned domain manager.
		/// Consumer-owned managers (registered through the universe directly) are
		/// NOT disposed — the universe's documented policy leaves registered
		/// managers to the caller. Idempotent.
		/// </summary>
		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			universe.Dispose();

			foreach (var manager in ownedManagers)
				manager.Dispose();

			ownedManagers.Clear();
		}
	}
}