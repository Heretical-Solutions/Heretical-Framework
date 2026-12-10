using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Bags.Concurrent
{
	/// <summary>
	/// Thread-safe <see cref="IBag{T}"/>: a guard over a base
	/// (single-threaded) bag. Every operation is atomic under a single
	/// per-instance lock — including compound ones like
	/// <see cref="Pop(T)"/> (find + remove) and <see cref="Clear"/>.
	/// </summary>
	/// <remarks>
	/// A single lock per instance means no intra-instance deadlock.
	/// Cross-instance lock ordering is the caller's responsibility.
	/// <para/>
	/// <see cref="All"/> is a live view of the underlying bag, NOT a
	/// snapshot: the lock is released before the caller enumerates. Callers
	/// must not mutate the bag concurrently with enumeration (or synchronize
	/// externally).
	/// <para/>
	/// Implementation detail — obtain instances from
	/// <see cref="Factories.IBagFactory"/>-style concurrent factories and
	/// program against <see cref="IBag{T}"/>.
	/// </remarks>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public class ConcurrentBag<T>
		: IBag<T>
	{
		private readonly IBag<T> innerBag;

		private readonly object bagLock;

		public ConcurrentBag(
			IBag<T> innerBag,
			object bagLock)
		{
			this.innerBag = innerBag;

			this.bagLock = bagLock;
		}

		#region IBag

		/// <inheritdoc/>
		public bool Push(
			T instance)
		{
			lock (bagLock)
			{
				return innerBag.Push(instance);
			}
		}

		/// <inheritdoc/>
		public bool Pop(
			T instance)
		{
			lock (bagLock)
			{
				return innerBag.Pop(instance);
			}
		}

		/// <inheritdoc/>
		public void Clear()
		{
			lock (bagLock)
			{
				innerBag.Clear();
			}
		}

		#endregion

		#region IReadOnlyBag

		/// <inheritdoc/>
		public bool Peek(
			out T instance)
		{
			lock (bagLock)
			{
				return innerBag.Peek(
					out instance);
			}
		}

		/// <inheritdoc/>
		public int Count
		{
			get
			{
				lock (bagLock)
				{
					return innerBag.Count;
				}
			}
		}

		/// <inheritdoc/>
		public LinkedListEnumerable<T> All
		{
			get
			{
				lock (bagLock)
				{
					// Live view, NOT a snapshot — see class remarks.
					return innerBag.All;
				}
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			lock (bagLock)
			{
				innerBag.Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			lock (bagLock)
			{
				innerBag.Dispose();
			}
		}

		#endregion
	}
}
