using System;
using System.Numerics;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// Phased rebase event: couples a <see cref="WorldOffsetProvider"/> (the
	/// offset state and policy evaluation) with the
	/// <see cref="RebaseRegistry"/> dispatch pipeline (Prepare → Apply →
	/// Settled notifications).
	/// </summary>
	/// <remarks>
	/// Consumers subscribe through <see cref="Registry"/> (full
	/// <see cref="IRebaseHandler"/> contract, ordered and exception-isolated)
	/// or through <see cref="WorldOffsetProvider.RebaseCompleted"/> (plain
	/// listeners notified after Settled). Exceptions thrown by consumers are
	/// caught by the registry and surfaced through
	/// <see cref="HandlerException"/> — per the module conventions there is
	/// no logging dependency; reporting goes through this delegate event
	/// only.
	/// </remarks>
	public sealed class RebaseEvent
	{
		private readonly WorldOffsetProvider _provider;

		public RebaseEvent(IRebasePolicy policy)
		{
			_provider = new WorldOffsetProvider(
				policy ?? throw new ArgumentNullException(nameof(policy)));
		}

		/// <summary>The offset provider (state, policy, orchestration).</summary>
		public WorldOffsetProvider Provider => _provider;

		/// <summary>The ordered, exception-isolated handler pipeline.</summary>
		public RebaseRegistry Registry => _provider.Registry;

		/// <summary>
		/// Reports an exception thrown by a consumer during any rebase phase.
		/// Parameters: the offending handler, the phase, the exception.
		/// </summary>
		public event Action<IRebaseHandler, ERebasePhase, Exception> HandlerException
		{
			add => _provider.Registry.HandlerException += value;
			remove => _provider.Registry.HandlerException -= value;
		}
	}
}
