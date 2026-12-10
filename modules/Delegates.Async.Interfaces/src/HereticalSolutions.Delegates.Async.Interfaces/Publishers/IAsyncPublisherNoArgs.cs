using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async publisher that publishes events without arguments.
	/// </summary>
	/// <remarks>
	/// Publishing iterates over a snapshot copy of the current subscription
	/// set and awaits each active handler sequentially in subscription order.
	/// Subscriptions added during the ongoing publish are invoked from the
	/// next publish on; subscriptions removed during the ongoing publish are
	/// skipped if their turn has not come yet. Exceptions thrown by handlers
	/// propagate to the caller and abort the ongoing publish; the snapshot
	/// copy is returned to the pool regardless.
	/// </remarks>
	public interface IAsyncPublisherNoArgs
	{
		/// <summary>
		/// Publishes an event to all active subscribers, awaiting each
		/// handler in turn.
		/// </summary>
		/// <param name="asyncContext">Async tail: cancellation token, progress, logger.</param>
		Task PublishAsync(
			AsyncExecutionContext asyncContext);
	}
}
