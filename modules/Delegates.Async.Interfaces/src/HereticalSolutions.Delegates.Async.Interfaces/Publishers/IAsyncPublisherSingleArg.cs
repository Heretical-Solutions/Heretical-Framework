using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async publisher that publishes events with a single strongly-typed argument.
	/// </summary>
	/// <typeparam name="T1">Argument type. Contravariant.</typeparam>
	/// <remarks>
	/// Publishing iterates over a snapshot copy of the current subscription
	/// set and awaits each active handler sequentially in subscription order.
	/// Exceptions thrown by handlers propagate and abort the ongoing publish;
	/// the snapshot copy is returned to the pool regardless.
	/// </remarks>
	public interface IAsyncPublisherSingleArg<in T1>
	{
		/// <summary>
		/// Publishes an event with the given argument to all active
		/// subscribers, awaiting each handler in turn.
		/// </summary>
		/// <param name="arg">Argument passed to every subscriber's handler.</param>
		/// <param name="asyncContext">Async tail: cancellation token, progress, logger.</param>
		Task PublishAsync(
			T1 arg,
			AsyncExecutionContext asyncContext);
	}
}
