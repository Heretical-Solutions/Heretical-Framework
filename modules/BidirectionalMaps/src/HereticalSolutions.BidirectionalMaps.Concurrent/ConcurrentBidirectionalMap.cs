using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.BidirectionalMaps.Concurrent
{
	/// <summary>
	/// Thread-safe <see cref="IBidirectionalMap{TLeft, TRight}"/>: a guard
	/// over a base (single-threaded) map. Every operation is atomic under a
	/// single per-instance lock — including compound ones
	/// (<see cref="TryAdd(TLeft, TRight)"/> = validate + insert on both
	/// sides, updates, removals).
	/// </summary>
	/// <remarks>
	/// A single lock per instance means no intra-instance deadlock. Cross-instance
	/// lock ordering is the caller's responsibility.
	/// <para/>
	/// <see cref="Pairs"/>, <see cref="LeftValues"/> and
	/// <see cref="RightValues"/> are live views of the underlying map, NOT
	/// snapshots: the lock is released before the caller enumerates.
	/// Callers must not mutate the map concurrently with enumeration (or
	/// synchronize externally).
	/// <para/>
	/// Implementation detail — obtain instances from the concurrent factory
	/// and program against <see cref="IBidirectionalMap{TLeft, TRight}"/>.
	/// </remarks>
	/// <typeparam name="TLeft">The type of the left values.</typeparam>
	/// <typeparam name="TRight">The type of the right values.</typeparam>
	public class ConcurrentBidirectionalMap<TLeft, TRight>
		: IBidirectionalMap<TLeft, TRight>
	{
		private readonly IBidirectionalMap<TLeft, TRight> innerMap;

		private readonly object mapLock;

		public ConcurrentBidirectionalMap(
			IBidirectionalMap<TLeft, TRight> innerMap,
			object mapLock)
		{
			this.innerMap = innerMap;

			this.mapLock = mapLock;
		}

		#region IBidirectionalMap

		/// <inheritdoc/>
		public void Add(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				innerMap.Add(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public bool TryAdd(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				return innerMap.TryAdd(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public void UpdateByLeft(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				innerMap.UpdateByLeft(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public void UpdateByRight(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				innerMap.UpdateByRight(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public bool TryUpdateByLeft(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				return innerMap.TryUpdateByLeft(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public bool TryUpdateByRight(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				return innerMap.TryUpdateByRight(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public void AddOrUpdateByLeft(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				innerMap.AddOrUpdateByLeft(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public void AddOrUpdateByRight(
			TLeft leftValue,
			TRight rightValue)
		{
			lock (mapLock)
			{
				innerMap.AddOrUpdateByRight(
					leftValue,
					rightValue);
			}
		}

		/// <inheritdoc/>
		public void RemoveByLeft(
			TLeft leftValue)
		{
			lock (mapLock)
			{
				innerMap.RemoveByLeft(leftValue);
			}
		}

		/// <inheritdoc/>
		public void RemoveByRight(
			TRight rightValue)
		{
			lock (mapLock)
			{
				innerMap.RemoveByRight(rightValue);
			}
		}

		/// <inheritdoc/>
		public bool TryRemoveByLeft(
			TLeft leftValue)
		{
			lock (mapLock)
			{
				return innerMap.TryRemoveByLeft(leftValue);
			}
		}

		/// <inheritdoc/>
		public bool TryRemoveByRight(
			TRight rightValue)
		{
			lock (mapLock)
			{
				return innerMap.TryRemoveByRight(rightValue);
			}
		}

		/// <inheritdoc/>
		public void Clear()
		{
			lock (mapLock)
			{
				innerMap.Clear();
			}
		}

		#endregion

		#region IReadOnlyBidirectionalMap

		/// <inheritdoc/>
		public bool HasLeft(
			TLeft key)
		{
			lock (mapLock)
			{
				return innerMap.HasLeft(key);
			}
		}

		/// <inheritdoc/>
		public bool HasRight(
			TRight key)
		{
			lock (mapLock)
			{
				return innerMap.HasRight(key);
			}
		}

		/// <inheritdoc/>
		public TRight GetRight(
			TLeft key)
		{
			lock (mapLock)
			{
				return innerMap.GetRight(key);
			}
		}

		/// <inheritdoc/>
		public TLeft GetLeft(
			TRight key)
		{
			lock (mapLock)
			{
				return innerMap.GetLeft(key);
			}
		}

		/// <inheritdoc/>
		public bool TryGetRight(
			TLeft key,
			out TRight value)
		{
			lock (mapLock)
			{
				return innerMap.TryGetRight(
					key,
					out value);
			}
		}

		/// <inheritdoc/>
		public bool TryGetLeft(
			TRight key,
			out TLeft value)
		{
			lock (mapLock)
			{
				return innerMap.TryGetLeft(
					key,
					out value);
			}
		}

		/// <inheritdoc/>
		public int Count
		{
			get
			{
				lock (mapLock)
				{
					return innerMap.Count;
				}
			}
		}

		/// <inheritdoc/>
		public IEnumerable<KeyValuePair<TLeft, TRight>> Pairs
		{
			get
			{
				lock (mapLock)
				{
					// Live view, NOT a snapshot — see class remarks.
					return innerMap.Pairs;
				}
			}
		}

		/// <inheritdoc/>
		public IEnumerable<TLeft> LeftValues
		{
			get
			{
				lock (mapLock)
				{
					// Live view, NOT a snapshot — see class remarks.
					return innerMap.LeftValues;
				}
			}
		}

		/// <inheritdoc/>
		public IEnumerable<TRight> RightValues
		{
			get
			{
				lock (mapLock)
				{
					// Live view, NOT a snapshot — see class remarks.
					return innerMap.RightValues;
				}
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			lock (mapLock)
			{
				innerMap.Cleanup();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			lock (mapLock)
			{
				innerMap.Dispose();
			}
		}

		#endregion
	}
}
