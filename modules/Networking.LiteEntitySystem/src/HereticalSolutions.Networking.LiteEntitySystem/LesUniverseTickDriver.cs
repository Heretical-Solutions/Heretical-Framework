using System;
using HereticalSolutions.Entities.Multiworld;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Tick-driver composition: aligns the replication manager's wall-clock-driven
	/// update with the universe's declared tick phases. One driver update runs the
	/// replication manager update, fires the observation phase, fires the command
	/// phase, runs the universe's scheduled tick, and fires the publication phase,
	/// in that fixed order. The driver composes; it never mutates state itself —
	/// consumers attach phase handlers that apply validated commands and publish
	/// replicated state.
	/// </summary>
	public sealed class LesUniverseTickDriver
	{
		private readonly EntityManager entityManager;
		private readonly EntityUniverse universe;

		/// <summary>
		/// Fires for each declared phase, in order, with the universe tick the
		/// driver run belongs to.
		/// </summary>
		public event Action<LesTickPhase, uint> PhaseExecuted;

		/// <summary>
		/// Creates a tick-driver composition.
		/// </summary>
		/// <param name="entityManager">
		/// The replication manager (server or client) the driver updates.
		/// </param>
		/// <param name="universe">The entity universe whose scheduled tick the driver runs.</param>
		/// <exception cref="ArgumentNullException">Any argument is null.</exception>
		public LesUniverseTickDriver(EntityManager entityManager, EntityUniverse universe)
		{
			this.entityManager = entityManager ?? throw new ArgumentNullException(nameof(entityManager));
			this.universe = universe ?? throw new ArgumentNullException(nameof(universe));
		}

		/// <summary>The replication manager the driver updates.</summary>
		public EntityManager EntityManager => entityManager;

		/// <summary>The entity universe whose scheduled tick the driver runs.</summary>
		public EntityUniverse Universe => universe;

		/// <summary>
		/// Runs one driver update: replication manager update, observation phase,
		/// command phase, universe scheduled tick, publication phase.
		/// </summary>
		/// <param name="universeTick">The universe tick this driver run belongs to.</param>
		/// <returns>Whether the universe's scheduled tick completed.</returns>
		public bool RunTick(uint universeTick)
		{
			entityManager.Update();
			PhaseExecuted?.Invoke(LesTickPhase.AfterManagerUpdate, universeTick);
			PhaseExecuted?.Invoke(LesTickPhase.BeforeUniversePhase, universeTick);

			bool completed = universe.TryRunScheduledTick(universeTick);
			PhaseExecuted?.Invoke(LesTickPhase.AfterUniversePhase, universeTick);

			return completed;
		}
	}
}