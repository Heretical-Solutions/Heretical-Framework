using System;
using System.Numerics;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// The <see cref="IWorldOffsetProvider"/> implementation: owns the
	/// current offset, evaluates the <see cref="IRebasePolicy"/>, and
	/// orchestrates the phased rebase (Prepare → Apply → Settled) through a
	/// <see cref="RebaseRegistry"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The provider has no engine loop dependency: the host advances its
	/// clock via <see cref="AdvanceTime"/> and offers the pivot anchor's
	/// presentation-space position via <see cref="Tick"/>. All offset changes
	/// are discrete events raised synchronously on the calling thread, never
	/// mid-frame from a worker (determinism rule).
	/// </para>
	/// <para>
	/// Handlers and event subscribers are invoked in this order during a
	/// rebase: <see cref="ERebasePhase.Prepare"/> handlers (offset still
	/// old) → offset updated → <see cref="ERebasePhase.Apply"/> handlers →
	/// <see cref="ERebasePhase.Settled"/> handlers →
	/// <see cref="RebaseCompleted"/>. Handler exceptions are isolated and
	/// reported by the registry; a failing consumer cannot corrupt the
	/// rebase.
	/// </para>
	/// <para>
	/// A handler must not trigger a nested rebase; nested
	/// <see cref="RequestRebase"/>/<see cref="ForceRebase"/> calls return
	/// false while a rebase is in flight.
	/// </para>
	/// </remarks>
	public sealed class WorldOffsetProvider : IWorldOffsetProvider
	{
		private readonly IRebasePolicy _policy;

		private readonly RebaseRegistry _registry;

		private Vector3 _currentOffset;

		private float _timeSinceLastRebase;

		private long _sequence;

		private bool _rebasing;

		public WorldOffsetProvider(
			IRebasePolicy policy,
			RebaseRegistry registry)
		{
			_policy = policy ?? throw new ArgumentNullException(nameof(policy));

			_registry = registry ?? new RebaseRegistry();

			_currentOffset = Vector3.Zero;

			// Positive infinity: the first rebase is never blocked by the
			// cooldown.
			_timeSinceLastRebase = float.PositiveInfinity;
		}

		public WorldOffsetProvider(IRebasePolicy policy)
			: this(policy, null)
		{
		}

		/// <summary>The registry this provider dispatches rebase phases through.</summary>
		public RebaseRegistry Registry => _registry;

		/// <summary>The active shift policy.</summary>
		public IRebasePolicy Policy => _policy;

		/// <summary>Number of rebases performed so far.</summary>
		public long RebaseCount => _sequence;

		/// <summary>
		/// Time since the previous rebase (seconds). Starts at positive
		/// infinity so the first rebase is never cooldown-blocked.
		/// </summary>
		public float TimeSinceLastRebase => _timeSinceLastRebase;

		/// <summary>True while a rebase dispatch is in flight.</summary>
		public bool Rebasing => _rebasing;

		/// <summary>
		/// Raised synchronously after a rebase completed (after
		/// <see cref="ERebasePhase.Settled"/>). Payload is the new offset.
		/// Intended for plain listeners that are not full
		/// <see cref="IRebaseHandler"/> consumers (e.g. the WorldStreaming
		/// <c>IWorldOffsetProvider</c> adapter).
		/// </summary>
		public event Action<Vector3> RebaseCompleted;

		#region IWorldOffsetProvider

		/// <inheritdoc/>
		public Vector3 CurrentOffset => _currentOffset;

		/// <inheritdoc/>
		public Vector3 ToPresentation(GlobalPosition global)
		{
			return global.Value - _currentOffset;
		}

		/// <inheritdoc/>
		public GlobalPosition ToGlobal(Vector3 presentation)
		{
			return new GlobalPosition(presentation + _currentOffset);
		}

		#endregion

		#region Clock

		/// <summary>
		/// Advances the cooldown clock. Non-negative deltas only; negative
		/// deltas are clamped to zero.
		/// </summary>
		public void AdvanceTime(float deltaTime)
		{
			if (float.IsNaN(deltaTime) || deltaTime < 0f)
			{
				deltaTime = 0f;
			}

			_timeSinceLastRebase += deltaTime;
		}

		#endregion

		#region Rebase

		/// <summary>
		/// Advances the clock by <paramref name="deltaTime"/> and evaluates
		/// the policy against the pivot's presentation-space position.
		/// Returns true when a rebase happened.
		/// </summary>
		public bool Tick(Vector3 pivotPresentation, float deltaTime)
		{
			AdvanceTime(deltaTime);

			return RequestRebase(pivotPresentation);
		}

		/// <summary>
		/// Evaluates the policy without advancing the clock; rebases when it
		/// triggers. Returns true when a rebase happened.
		/// </summary>
		public bool RequestRebase(Vector3 pivotPresentation)
		{
			if (_rebasing)
			{
				return false;
			}

			if (!_policy.ShouldRebase(pivotPresentation, _timeSinceLastRebase))
			{
				return false;
			}

			ExecuteRebase(
				_policy.ComputeNewOffset(_currentOffset, pivotPresentation));

			return true;
		}

		/// <summary>
		/// Forces a rebase to an explicit new offset, bypassing policy and
		/// cooldown (e.g. after loading a save: the offset is transient
		/// runtime state, so the loader picks the offset near the loaded
		/// pivot). Returns false when a rebase is already in flight or the
		/// new offset equals the current one.
		/// </summary>
		public bool ForceRebase(Vector3 newOffset)
		{
			if (_rebasing)
			{
				return false;
			}

			if (newOffset == _currentOffset)
			{
				return false;
			}

			ExecuteRebase(newOffset);

			return true;
		}

		private void ExecuteRebase(Vector3 newOffset)
		{
			Vector3 previousOffset = _currentOffset;

			_sequence++;

			_rebasing = true;

			try
			{
				var args = new RebaseArgs(
					previousOffset,
					newOffset,
					_sequence,
					ERebasePhase.Prepare);

				// Prepare: offset still old, consumers snapshot.
				_registry.Dispatch(in args);

				// The delta is added exactly here, between Prepare and Apply.
				_currentOffset = newOffset;

				_timeSinceLastRebase = 0f;

				// Apply: adapters move presentation-space objects by -Delta.
				var applyArgs = args.ForPhase(ERebasePhase.Apply);

				_registry.Dispatch(in applyArgs);

				// Settled: consumers resume.
				var settledArgs = args.ForPhase(ERebasePhase.Settled);

				_registry.Dispatch(in settledArgs);
			}
			finally
			{
				_rebasing = false;
			}

			RebaseCompleted?.Invoke(newOffset);
		}

		#endregion
	}
}
