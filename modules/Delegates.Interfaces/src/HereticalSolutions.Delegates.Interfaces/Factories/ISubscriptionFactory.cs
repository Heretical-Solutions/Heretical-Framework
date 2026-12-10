using System;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Factory for subscriptions.
	/// </summary>
	/// <remarks>
	/// Implementations may be plain (a new instance per call) or pool-backed
	/// (instances are recycled on <c>Cleanup()</c>/<c>Dispose()</c>).
	/// Pool-backed factories are an explicit opt-in — recycled subscriptions
	/// must not be used after cleanup/disposal.
	/// </remarks>
	public interface ISubscriptionFactory
	{
		/// <summary>
		/// Builds a parameterless subscription wrapping the given handler.
		/// </summary>
		/// <param name="handler">Handler invoked on publish.</param>
		ISubscriptionNoArgs BuildSubscriptionNoArgs(
			Action handler);

		/// <summary>
		/// Builds a single-argument subscription wrapping the given handler.
		/// </summary>
		/// <typeparam name="T1">Argument type.</typeparam>
		/// <param name="handler">Handler invoked on publish.</param>
		ISubscriptionSingleArg<T1> BuildSubscriptionSingleArg<T1>(
			Action<T1> handler);

		/// <summary>
		/// Builds a two-argument subscription wrapping the given handler.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		/// <param name="handler">Handler invoked on publish.</param>
		ISubscriptionTwoArgs<T1, T2> BuildSubscriptionTwoArgs<T1, T2>(
			Action<T1, T2> handler);

		/// <summary>
		/// Builds a three-argument subscription wrapping the given handler.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		/// <typeparam name="T3">Third argument type.</typeparam>
		/// <param name="handler">Handler invoked on publish.</param>
		ISubscriptionThreeArgs<T1, T2, T3> BuildSubscriptionThreeArgs<T1, T2, T3>(
			Action<T1, T2, T3> handler);
	}
}
