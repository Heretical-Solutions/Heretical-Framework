using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Factory for async subscriptions.
	/// </summary>
	/// <remarks>
	/// Implementations may be plain (a new instance per call) or pool-backed
	/// (instances are recycled on <c>Cleanup()</c>/<c>Dispose()</c>).
	/// Pool-backed factories are an explicit opt-in — recycled subscriptions
	/// must not be used after cleanup/disposal.
	/// </remarks>
	public interface IAsyncSubscriptionFactory
	{
		/// <summary>
		/// Builds an async parameterless subscription wrapping the given handler.
		/// </summary>
		/// <param name="handler">Async handler invoked and awaited on publish.</param>
		IAsyncSubscriptionNoArgs BuildAsyncSubscriptionNoArgs(
			Func<AsyncExecutionContext, Task> handler);

		/// <summary>
		/// Builds an async single-argument subscription wrapping the given handler.
		/// </summary>
		/// <typeparam name="T1">Argument type.</typeparam>
		/// <param name="handler">Async handler invoked and awaited on publish.</param>
		IAsyncSubscriptionSingleArg<T1> BuildAsyncSubscriptionSingleArg<T1>(
			Func<T1, AsyncExecutionContext, Task> handler);

		/// <summary>
		/// Builds an async two-argument subscription wrapping the given handler.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		/// <param name="handler">Async handler invoked and awaited on publish.</param>
		IAsyncSubscriptionTwoArgs<T1, T2> BuildAsyncSubscriptionTwoArgs<T1, T2>(
			Func<T1, T2, AsyncExecutionContext, Task> handler);

		/// <summary>
		/// Builds an async three-argument subscription wrapping the given handler.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		/// <typeparam name="T3">Third argument type.</typeparam>
		/// <param name="handler">Async handler invoked and awaited on publish.</param>
		IAsyncSubscriptionThreeArgs<T1, T2, T3> BuildAsyncSubscriptionThreeArgs<T1, T2, T3>(
			Func<T1, T2, T3, AsyncExecutionContext, Task> handler);
	}
}
