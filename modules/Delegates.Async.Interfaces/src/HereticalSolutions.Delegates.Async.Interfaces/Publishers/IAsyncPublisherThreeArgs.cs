using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async publisher that publishes events with three strongly-typed arguments.
	/// </summary>
	/// <typeparam name="T1">First argument type. Contravariant.</typeparam>
	/// <typeparam name="T2">Second argument type. Contravariant.</typeparam>
	/// <typeparam name="T3">Third argument type. Contravariant.</typeparam>
	/// <remarks>
	/// Publishing iterates over a snapshot copy of the current subscription
	/// set and awaits each active handler sequentially in subscription order.
	/// Exceptions thrown by handlers propagate and abort the ongoing publish;
	/// the snapshot copy is returned to the pool regardless.
	/// </remarks>
	public interface IAsyncPublisherThreeArgs<in T1, in T2, in T3>
	{
		/// <summary>
		/// Publishes an event with the given arguments to all active
		/// subscribers, awaiting each handler in turn.
		/// </summary>
		/// <param name="arg1">First argument passed to every subscriber's handler.</param>
		/// <param name="arg2">Second argument passed to every subscriber's handler.</param>
		/// <param name="arg3">Third argument passed to every subscriber's handler.</param>
		/// <param name="asyncContext">Async tail: cancellation token, progress, logger.</param>
		Task PublishAsync(
			T1 arg1,
			T2 arg2,
			T3 arg3,
			AsyncExecutionContext asyncContext);
	}
}
