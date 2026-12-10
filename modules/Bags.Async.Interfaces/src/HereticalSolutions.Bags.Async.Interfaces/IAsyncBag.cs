using System;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Bags.Async
{
	/// <summary>
	/// A mutable async bag: an expandable, non-indexed collection whose
	/// operations may be asynchronous (e.g. backed by a remote store).
	/// You push things into it and pop them out — like a bag. No
	/// index-based or key-based access.
	/// </summary>
	/// <remarks>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained items that
	/// are <see cref="ICleanuppable"/>/<see cref="IDisposable"/>, then clear
	/// the bag (synchronously — lifetime management is inherently
	/// synchronous in this framework).
	/// </remarks>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public interface IAsyncBag<T>
		: IAsyncReadOnlyBag<T>,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Appends an instance to the bag. Duplicates are allowed.
		/// </summary>
		/// <returns>
		/// <c>true</c> when the instance was accepted (reserved for future
		/// capacity-bounded variants).
		/// </returns>
		Task<bool> PushAsync(
			T instance,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes the first matching instance from the bag — bag semantics
		/// ("take this exact thing out"), not LIFO draw.
		/// </summary>
		/// <returns>
		/// <c>true</c> if the instance was found and removed; otherwise,
		/// <c>false</c>.
		/// </returns>
		Task<bool> PopAsync(
			T instance,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Removes all instances from the bag.
		/// </summary>
		Task ClearAsync(
			CancellationToken cancellationToken = default);
	}
}
