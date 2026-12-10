using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async invokable wrapper around a single-argument async handler.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	/// <remarks>
	/// Implementations must never return a null <see cref="Task"/>.
	/// </remarks>
	public interface IAsyncInvokableSingleArg<T1>
	{
		/// <summary>
		/// Invokes the underlying async handler with the given argument.
		/// </summary>
		/// <param name="arg">Argument passed to the handler.</param>
		/// <param name="asyncContext">Async tail: cancellation token, progress, logger.</param>
		Task InvokeAsync(
			T1 arg,
			AsyncExecutionContext asyncContext);
	}
}
