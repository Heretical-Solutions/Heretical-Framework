using System;
using System.Threading.Tasks;

namespace HereticalSolutions.Allocations.Async.Factories
{
	/// <summary>
	/// A library of async allocation delegate adapters, intended for
	/// method-group conversion (e.g. assigning
	/// <see cref="ActivatorAllocationDelegate{T}"/> straight to a
	/// <see cref="Func{TResult}"/> of <see cref="Task{T}"/>).
	/// Adapters wrapping inherently synchronous work return completed tasks via
	/// <see cref="Task.FromResult{TResult}"/> — no fake <c>async</c> state
	/// machines. Genuine asynchrony enters through
	/// <see cref="AsyncFuncAllocationDelegate{T}"/> (a consumer-supplied
	/// <see cref="Func{TResult}"/> of <see cref="Task{T}"/> pass-through) or
	/// <see cref="OffloadFuncAllocationDelegate{T}"/>.
	/// </summary>
	public static class AsyncAllocationDelegates
	{
		/// <summary>
		/// Allocates nothing, returning the default value of
		/// <typeparamref name="T"/> in a completed task.
		/// </summary>
		public static Task<T> NullAllocationDelegate<T>()
		{
			return Task.FromResult(
				default(T));
		}

		/// <summary>
		/// Allocates by returning a pre-existing instance in a completed task.
		/// </summary>
		public static Task<T> InstanceAllocationDelegate<T>(
			T instance)
		{
			return Task.FromResult(
				instance);
		}

		/// <summary>
		/// Allocates by invoking a synchronous allocation delegate and wrapping
		/// the result in a completed task. Returns the default value of
		/// <typeparamref name="T"/> when the supplied delegate is null.
		/// </summary>
		public static Task<T> SyncFuncAllocationDelegate<T>(
			Func<T> allocationDelegate)
		{
			return Task.FromResult(
				(allocationDelegate != null)
					? allocationDelegate.Invoke()
					: default(T));
		}

		/// <summary>
		/// Allocates by invoking a synchronous allocation delegate, converting
		/// the result to <typeparamref name="TResult"/> and wrapping it in a
		/// completed task. Returns the default value of
		/// <typeparamref name="TResult"/> when the supplied delegate is null.
		/// </summary>
		public static Task<TResult> SyncFuncAllocationDelegate<TResult, TValue>(
			Func<TValue> allocationDelegate)
			where TValue : TResult
		{
			TValue result = (allocationDelegate != null)
				? allocationDelegate.Invoke()
				: default(TValue);

			return Task.FromResult(
				(TResult)result);
		}

		/// <summary>
		/// Allocates by invoking a genuinely asynchronous allocation delegate
		/// (pass-through). This is where true asynchrony enters: the consumer
		/// supplies a delegate backed by an asynchronous source (e.g. asset
		/// loading, network I/O, async initialization).
		/// </summary>
		public static Task<T> AsyncFuncAllocationDelegate<T>(
			Func<Task<T>> allocationDelegate)
		{
			return (allocationDelegate != null)
				? allocationDelegate.Invoke()
				: Task.FromResult(default(T));
		}

		/// <summary>
		/// Allocates by offloading a synchronous allocation delegate to a
		/// thread pool thread via <see cref="Task.Run(Func{TResult})"/>.
		/// <para>WARNING: this is the only way to run inherently synchronous CPU
		/// work "in the background" — by hopping threads. Pointless for cheap
		/// constructors. INVALID for <c>UnityEngine.Object</c> creation (Unity
		/// APIs have main-thread affinity). The caller owns thread-safety of the
		/// allocated object and of anything the allocation callback touches
		/// afterwards.</para>
		/// </summary>
		public static Task<T> OffloadFuncAllocationDelegate<T>(
			Func<T> allocationDelegate)
		{
			return Task.Run(
				allocationDelegate);
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="T"/> via
		/// <see cref="Activator.CreateInstance(Type)"/>, wrapping the result in
		/// a completed task.
		/// </summary>
		public static Task<T> ActivatorAllocationDelegate<T>()
		{
			return Task.FromResult(
				(T)Activator.CreateInstance(typeof(T)));
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="TValue"/> via
		/// <see cref="Activator.CreateInstance(Type)"/>, returning it as
		/// <typeparamref name="TResult"/> in a completed task.
		/// </summary>
		public static Task<TResult> ActivatorAllocationDelegate<TResult, TValue>()
			where TValue : TResult
		{
			return Task.FromResult(
				(TResult)Activator.CreateInstance(typeof(TValue)));
		}

		/// <summary>
		/// Allocates by creating an instance of the supplied type via
		/// <see cref="Activator.CreateInstance(Type)"/>, wrapping the result in
		/// a completed task.
		/// </summary>
		public static Task<object> ActivatorAllocationDelegate(
			Type valueType)
		{
			return Task.FromResult(
				Activator.CreateInstance(valueType));
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="T"/> via
		/// <see cref="Activator.CreateInstance(Type, object[])"/> with the
		/// supplied constructor arguments, wrapping the result in a completed
		/// task.
		/// </summary>
		public static Task<T> ActivatorAllocationDelegate<T>(
			object[] arguments)
		{
			return Task.FromResult(
				(T)Activator.CreateInstance(
					typeof(T),
					arguments));
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="TValue"/> via
		/// <see cref="Activator.CreateInstance(Type, object[])"/> with the
		/// supplied constructor arguments, returning it as
		/// <typeparamref name="TResult"/> in a completed task.
		/// </summary>
		public static Task<TResult> ActivatorAllocationDelegate<TResult, TValue>(
			object[] arguments)
			where TValue : TResult
		{
			return Task.FromResult(
				(TResult)Activator.CreateInstance(
					typeof(TValue),
					arguments));
		}

		/// <summary>
		/// Allocates by creating an instance of the supplied type via
		/// <see cref="Activator.CreateInstance(Type, object[])"/> with the
		/// supplied constructor arguments, wrapping the result in a completed
		/// task.
		/// </summary>
		public static Task<object> ActivatorAllocationDelegate(
			Type valueType,
			object[] arguments)
		{
			return Task.FromResult(
				Activator.CreateInstance(
					valueType,
					arguments));
		}
	}
}
