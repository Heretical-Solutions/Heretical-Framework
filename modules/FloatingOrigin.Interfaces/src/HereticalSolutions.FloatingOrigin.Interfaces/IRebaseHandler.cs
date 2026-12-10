namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// Consumer callback contract for the phased rebase notification:
	/// <see cref="OnRebasePrepare"/> (snapshot) → <see cref="OnRebaseApply"/>
	/// (delta added; adapters move objects) → <see cref="OnRebaseSettled"/>
	/// (resume).
	/// </summary>
	/// <remarks>
	/// Handlers are dispatched in ascending <see cref="Order"/> and are
	/// exception-isolated by the registry: a throwing handler is skipped for
	/// the rest of that phase and reported through the registry's
	/// handler-exception event; it cannot corrupt the rebase or prevent
	/// later handlers from running.
	/// <para>
	/// Invocations are discrete, synchronous calls on the main thread. A
	/// handler must not trigger a nested rebase; the provider refuses them.
	/// </para>
	/// </remarks>
	public interface IRebaseHandler
	{
		/// <summary>
		/// Dispatch order; lower runs first in every phase. Ties break by
		/// registration order.
		/// </summary>
		int Order { get; }

		/// <summary>
		/// Snapshot phase: record whatever state must survive the rebase.
		/// The offset has not changed yet.
		/// </summary>
		void OnRebasePrepare(RebaseArgs args);

		/// <summary>
		/// Move phase: the offset was updated; shift owned
		/// presentation-space objects by <c>-args.Delta</c>.
		/// </summary>
		void OnRebaseApply(RebaseArgs args);

		/// <summary>
		/// Resume phase: all moves are done; resume normal operation.
		/// </summary>
		void OnRebaseSettled(RebaseArgs args);
	}
}
