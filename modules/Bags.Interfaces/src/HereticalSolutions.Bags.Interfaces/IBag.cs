using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Bags
{
	/// <summary>
	/// A mutable bag: an expandable, non-indexed collection. You push things
	/// into it and pop them out — like a bag. No index-based or key-based
	/// access.
	/// </summary>
	/// <remarks>
	/// Not thread-safe: all operations must happen on one thread or under
	/// the caller's own lock.
	/// <para/>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained items that
	/// are <see cref="ICleanuppable"/>/<see cref="IDisposable"/>, then clear
	/// the bag. Do not store items whose lifetime is managed elsewhere.
	/// </remarks>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public interface IBag<T>
		: IReadOnlyBag<T>,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Appends an instance to the bag. Duplicates are allowed: pushing
		/// the same instance twice stores it twice.
		/// </summary>
		/// <param name="instance">The instance to push.</param>
		/// <returns>
		/// <c>true</c> when the instance was accepted. Reserved for future
		/// capacity-bounded variants that may refuse; shipped implementations
		/// always return <c>true</c>.
		/// </returns>
		bool Push(T instance);

		/// <summary>
		/// Removes the first matching instance from the bag — bag semantics
		/// ("take this exact thing out"), not LIFO draw. Matching uses
		/// <see cref="System.Collections.Generic.EqualityComparer{T}.Default"/>.
		/// When duplicates are present, only the first match is removed.
		/// </summary>
		/// <param name="instance">The instance to remove.</param>
		/// <returns>
		/// <c>true</c> if the instance was found and removed; otherwise,
		/// <c>false</c>.
		/// </returns>
		bool Pop(T instance);

		/// <summary>
		/// Removes all instances from the bag.
		/// </summary>
		void Clear();
	}
}
