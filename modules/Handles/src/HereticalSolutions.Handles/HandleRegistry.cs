using System;
using System.Collections.Generic;

namespace HereticalSolutions.Handles
{
	/// <summary>
	/// Slot-array registry with per-slot generation counters. Slot indices are
	/// recycled; a generation counter is bumped immediately on unregister and
	/// never reissued until the counter wraps (over two billion reuses of a
	/// single slot), so stale handles fail resolution instead of aliasing a
	/// recycled slot.
	/// </summary>
	/// <typeparam name="T">The registered resource type.</typeparam>
	public sealed class HandleRegistry<T>
	{
		private const int InitialCapacity = 16;

		private T[] values = new T[InitialCapacity];

		private int[] generations = new int[InitialCapacity];

		private readonly Stack<uint> freeSlots = new Stack<uint>();

		private uint nextIndex;

		/// <summary>
		/// Registers a value and returns its handle. Reused slots keep their
		/// index but advance their generation, so handles issued against the
		/// previous occupant stop resolving.
		/// </summary>
		public Handle<T> Register(T value)
		{
			uint index = freeSlots.Count > 0
				? freeSlots.Pop()
				: nextIndex++;

			EnsureCapacity(index + 1);

			values[index] = value;

			if (generations[index] == 0)
				generations[index] = 1;

			return new Handle<T>(index, generations[index]);
		}

		/// <summary>
		/// Resolves a handle only when its generation matches the slot's
		/// current generation; stale handles (issued before a recycle) fail.
		/// </summary>
		public bool TryResolve(Handle<T> handle, out T value)
		{
			value = default;

			if (!handle.IsValid
				|| handle.Index >= nextIndex
				|| generations[handle.Index] != handle.Generation)
				return false;

			value = values[handle.Index];

			return true;
		}

		/// <summary>
		/// Removes a registered value and frees its slot. The generation is
		/// bumped immediately so the removed handle (and any older handle for
		/// the slot) fails resolution at once. Returns false for unknown or
		/// already-removed handles.
		/// </summary>
		public bool Unregister(Handle<T> handle)
		{
			if (!TryResolve(handle, out _))
				return false;

			values[handle.Index] = default;

			int next = generations[handle.Index] + 1;

			generations[handle.Index] = next <= 0
				? 1
				: next;

			freeSlots.Push(handle.Index);

			return true;
		}

		/// <summary>
		/// Index-only resolve for hot paths where the caller holds the slot
		/// alive by other means. Not ABA-safe — prefer <see cref="TryResolve"/>
		/// when a generation-stamped handle is available. The emptiness guard
		/// distinguishes cleared slots only for reference-type registrations;
		/// for value-type registrations any in-range index resolves.
		/// </summary>
		public bool TryResolveByIndex(uint index, out T value)
		{
			value = default;

			if (index >= nextIndex)
				return false;

			value = values[index];

			return values[index] != null;
		}

		private void EnsureCapacity(uint required)
		{
			if (required < values.Length)
				return;

			uint newSize = System.Math.Max(
				required,
				(uint)values.Length * 2);

			Array.Resize(ref values, (int)newSize);
			Array.Resize(ref generations, (int)newSize);
		}
	}
}