using System;

using System.Runtime.InteropServices;

using HereticalSolutions.Collections.Unmanaged;

namespace HereticalSolutions.Collections.Unmanaged.Factories
{
	/// <summary>
	/// Builders for unmanaged (pointer-backed) collections.
	/// </summary>
	/// <remarks>
	/// LIFETIME CONTRACT: the collections are thin structs over
	/// caller-supplied memory — they do NOT own it. The caller allocates
	/// (e.g. <see cref="Marshal.AllocHGlobal(int)"/>) and frees
	/// (<see cref="Marshal.FreeHGlobal(System.IntPtr)"/>); using a
	/// collection after its backing memory is freed is use-after-free.
	/// Element types must be unmanaged/blittable.
	/// </remarks>
	public static class UnmanagedCollectionFactory
	{
		/// <summary>
		/// Builds an instance of UnmanagedArray over caller-supplied memory.
		/// </summary>
		/// <param name="memoryPointer">A pointer to the memory location of the array (must point at
		/// <paramref name="elementSize"/> * <paramref name="elementCapacity"/> valid bytes).</param>
		/// <param name="elementSize">The size of each element in bytes.</param>
		/// <param name="elementCapacity">The initial capacity of the array.</param>
		/// <returns>An instance of UnmanagedArray.</returns>
		/// <exception cref="ArgumentException">
		/// Null pointer (with non-zero capacity), non-positive element
		/// size, or negative capacity.
		/// </exception>
		public static unsafe UnmanagedArray BuildUnmanagedArray(
			byte* memoryPointer,
			int elementSize,
			int elementCapacity = 0)
		{
			ValidateArguments(
				memoryPointer,
				elementSize,
				elementCapacity);

			return new UnmanagedArray(
				memoryPointer,
				elementSize * elementCapacity,
				elementSize,
				elementCapacity);
		}

		/// <summary>
		/// Builds an instance of UnmanagedArray using the generic type parameter.
		/// </summary>
		/// <typeparam name="T">The type of the elements stored in the array.</typeparam>
		/// <param name="memoryPointer">A pointer to the memory location of the array.</param>
		/// <param name="elementCapacity">The initial capacity of the array.</param>
		/// <returns>An instance of UnmanagedArray.</returns>
		/// <exception cref="ArgumentException">
		/// Null pointer (with non-zero capacity) or negative capacity.
		/// </exception>
		public static unsafe UnmanagedArray BuildUnmanagedArrayGeneric<T>(
			byte* memoryPointer,
			int elementCapacity = 0)
		{
			int elementSize = Marshal.SizeOf(typeof(T));

			ValidateArguments(
				memoryPointer,
				elementSize,
				elementCapacity);

			return new UnmanagedArray(
				memoryPointer,
				elementSize * elementCapacity,
				elementSize,
				elementCapacity);
		}

		/// <summary>
		/// Resizes an existing UnmanagedArray onto a new memory location:
		/// copies the contents (up to the smaller of the two capacities)
		/// and repoints the array at the new location. The caller remains
		/// responsible for freeing BOTH the old and the new buffers as
		/// appropriate (the old buffer is NOT freed here).
		/// </summary>
		/// <param name="array">The UnmanagedArray to resize.</param>
		/// <param name="newMemoryPointer">A pointer to the new memory location of the array.</param>
		/// <param name="newElementCapacity">The new capacity of the array.</param>
		/// <exception cref="ArgumentException">
		/// Null new pointer (with non-zero capacity) or negative new
		/// capacity.
		/// </exception>
		public static unsafe void ResizeUnmanagedArray(
			ref UnmanagedArray array,
			byte* newMemoryPointer,
			int newElementCapacity)
		{
			ValidateArguments(
				newMemoryPointer,
				array.ElementSize,
				newElementCapacity);

			// Copy up to the smaller of the two capacities (V1 copied the
			// full OLD span — overflow when shrinking — and never repointed
			// the array nor updated its size).
			int bytesToCopy = Math.Min(
				array.ElementCapacity * array.ElementSize,
				newElementCapacity * array.ElementSize);

			if (bytesToCopy > 0)
			{
				Buffer.MemoryCopy(
					array.MemoryPointer,
					newMemoryPointer,
					newElementCapacity * array.ElementSize,
					bytesToCopy);
			}

			array.MemoryPointer = newMemoryPointer;

			array.MemorySize =
				newElementCapacity * array.ElementSize;

			array.ElementCapacity = newElementCapacity;
		}

		private static unsafe void ValidateArguments(
			byte* memoryPointer,
			int elementSize,
			int elementCapacity)
		{
			if (elementSize < 1)
			{
				throw new ArgumentException(
					$"ELEMENT SIZE MUST BE >= 1, WAS: {elementSize}");
			}

			if (elementCapacity < 0)
			{
				throw new ArgumentException(
					$"ELEMENT CAPACITY MUST BE >= 0, WAS: {elementCapacity}");
			}

			if (elementCapacity > 0
				&& memoryPointer == null)
			{
				throw new ArgumentException(
					"MEMORY POINTER IS NULL WITH NON-ZERO CAPACITY");
			}
		}
	}
}
