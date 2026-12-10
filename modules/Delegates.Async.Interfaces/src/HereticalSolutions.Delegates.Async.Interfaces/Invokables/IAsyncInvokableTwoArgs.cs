using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Async invokable wrapper around a two-argument async handler.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <remarks>
	/// Implementations must never return a null <see cref="Task"/>.
	/// </remarks>
	public interface IAsyncInvokableTwoArgs<T1, T2>
	{
		/// <summary>
		/// Invokes the underlying async handler with the given arguments.
		/// </summary>
		/// <param name="arg1">First argument passed to the handler.</param>
		/// <param name="arg2">Second argument passed to the handler.</param>
		/// <param name="asyncContext">Async tail: cancellation token, progress, logger.</param>
		Task InvokeAsync(
			T1 arg1,
			T2 arg2,
			AsyncExecutionContext asyncContext);
	}
}
