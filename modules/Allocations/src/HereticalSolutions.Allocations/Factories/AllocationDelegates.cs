using System;

namespace HereticalSolutions.Allocations.Factories
{
	/// <summary>
	/// A library of allocation delegate adapters, intended for method-group
	/// conversion (e.g. assigning
	/// <see cref="ActivatorAllocationDelegate{T}"/> straight to a
	/// <see cref="Func{T}"/>).
	/// </summary>
	public static class AllocationDelegates
	{
		/// <summary>
		/// Allocates nothing, returning the default value of <typeparamref name="T"/>.
		/// </summary>
		public static T NullAllocationDelegate<T>()
		{
			return default;
		}

		/// <summary>
		/// Allocates by returning a pre-existing instance.
		/// </summary>
		public static T InstanceAllocationDelegate<T>(
			T instance)
		{
			return instance;
		}

		/// <summary>
		/// Allocates by invoking another allocation delegate.
		/// Returns the default value of <typeparamref name="T"/> when the
		/// supplied delegate is null.
		/// </summary>
		public static T FuncAllocationDelegate<T>(
			Func<T> allocationDelegate)
		{
			return (allocationDelegate != null)
				? allocationDelegate.Invoke()
				: default;
		}

		/// <summary>
		/// Allocates by invoking another allocation delegate, converting the
		/// result to <typeparamref name="TResult"/>.
		/// Returns the default value of <typeparamref name="TResult"/> when the
		/// supplied delegate is null.
		/// </summary>
		public static TResult FuncAllocationDelegate<TResult, TValue>(
			Func<TValue> allocationDelegate)
			where TValue : TResult
		{
			TValue result = (allocationDelegate != null)
				? allocationDelegate.Invoke()
				: default;

			return (TResult)result;
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="T"/> via
		/// <see cref="Activator.CreateInstance(Type)"/>.
		/// </summary>
		public static T ActivatorAllocationDelegate<T>()
		{
			return (T)Activator.CreateInstance(typeof(T));
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="TValue"/> via
		/// <see cref="Activator.CreateInstance(Type)"/>, returning it as
		/// <typeparamref name="TResult"/>.
		/// </summary>
		public static TResult ActivatorAllocationDelegate<TResult, TValue>()
			where TValue : TResult
		{
			return (TResult)Activator.CreateInstance(typeof(TValue));
		}

		/// <summary>
		/// Allocates by creating an instance of the supplied type via
		/// <see cref="Activator.CreateInstance(Type)"/>.
		/// </summary>
		public static object ActivatorAllocationDelegate(
			Type valueType)
		{
			return Activator.CreateInstance(valueType);
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="T"/> via
		/// <see cref="Activator.CreateInstance(Type, object[])"/> with the
		/// supplied constructor arguments.
		/// </summary>
		public static T ActivatorAllocationDelegate<T>(
			object[] arguments)
		{
			return (T)Activator.CreateInstance(
				typeof(T),
				arguments);
		}

		/// <summary>
		/// Allocates by creating an instance of <typeparamref name="TValue"/> via
		/// <see cref="Activator.CreateInstance(Type, object[])"/> with the
		/// supplied constructor arguments, returning it as
		/// <typeparamref name="TResult"/>.
		/// </summary>
		public static TResult ActivatorAllocationDelegate<TResult, TValue>(
			object[] arguments)
			where TValue : TResult
		{
			return (TResult)Activator.CreateInstance(
				typeof(TValue),
				arguments);
		}

		/// <summary>
		/// Allocates by creating an instance of the supplied type via
		/// <see cref="Activator.CreateInstance(Type, object[])"/> with the
		/// supplied constructor arguments.
		/// </summary>
		public static object ActivatorAllocationDelegate(
			Type valueType,
			object[] arguments)
		{
			return Activator.CreateInstance(
				valueType,
				arguments);
		}
	}
}
