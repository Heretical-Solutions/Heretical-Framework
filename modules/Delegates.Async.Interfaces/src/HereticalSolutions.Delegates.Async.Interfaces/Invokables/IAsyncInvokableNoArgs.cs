using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async invokable wrapper around a parameterless async handler
	/// (<see cref="System.Func{TResult}"/> of <see cref="Task"/> with an
	/// <see cref="AsyncExecutionContext"/> tail).
	/// </summary>
	/// <remarks>
	/// Implementations must never return a null <see cref="Task"/>
	/// (<see cref="Task.CompletedTask"/> for absent handlers).
	/// </remarks>
	public interface IAsyncInvokableNoArgs
	{
		/// <summary>
		/// Invokes the underlying async handler.
		/// </summary>
		/// <param name="asyncContext">Async tail: cancellation token, progress, logger.</param>
		Task InvokeAsync(
			AsyncExecutionContext asyncContext);
	}
}
