using System;

namespace HereticalSolutions.Profiling.Backends.Tracy
{
	/// <summary>
	/// Reports a named memory allocation to Tracy and frees it on dispose.
	/// Named allocations are grouped under their name in Tracy's Memory view,
	/// which makes it possible to tell one pool from another.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Use this to account for unmanaged or pooled memory that Tracy would
	/// otherwise not see.
	/// </para>
	/// <para>
	/// Usage:
	/// <code>
	/// using (TracyTrackedAllocation.Alloc(handle, byteCount, "Physics/Broadphase"))
	/// {
	///     // memory is live here
	/// }
	/// </code>
	/// </para>
	/// </remarks>
	public readonly struct TracyTrackedAllocation
		: IDisposable
	{
		private readonly string name;
		private readonly IntPtr pointer;

		private TracyTrackedAllocation(
			IntPtr pointer,
			string name)
		{
			this.pointer = pointer;
			this.name = name;
		}

		/// <summary>
		/// Reports an allocation of <paramref name="size"/> bytes at
		/// <paramref name="pointer"/>, grouped under <paramref name="name"/>.
		/// </summary>
		public static TracyTrackedAllocation Alloc(
			IntPtr pointer,
			ulong size,
			string name)
		{
			TracyNative.MemoryAllocNamed(pointer, size, name);

			return new TracyTrackedAllocation(pointer, name);
		}

		/// <summary>
		/// Reports a free of a previous
		/// <see cref="Alloc"/>.
		/// </summary>
		public void Dispose()
		{
			TracyNative.MemoryFreeNamed(pointer, name);
		}
	}

	/// <summary>
	/// Static helpers for reporting plain, untracked-lifetime memory events.
	/// </summary>
	public static class TracyMemoryTracking
	{
		/// <summary>
		/// Reports an allocation to Tracy under the given name.
		/// </summary>
		public static void TrackAllocation(
			IntPtr pointer,
			ulong size,
			string name = null)
		{
			if (string.IsNullOrEmpty(name))
				TracyNative.MemoryAlloc(pointer, size);
			else
				TracyNative.MemoryAllocNamed(pointer, size, name);
		}

		/// <summary>
		/// Reports a free to Tracy.
		/// </summary>
		public static void TrackFree(
			IntPtr pointer,
			string name = null)
		{
			if (string.IsNullOrEmpty(name))
				TracyNative.MemoryFree(pointer);
			else
				TracyNative.MemoryFreeNamed(pointer, name);
		}
	}
}
