using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Collections.Unmanaged
{
	// Courtesy of https://github.com/joaoportela/CircularBuffer-CSharp/blob/master/CircularBuffer/CircularBuffer.cs
	[StructLayout(LayoutKind.Sequential)]
	public unsafe struct UnmanagedCircularBuffer
	{
		/// <summary>
		/// Pointer to the unmanaged heap memory the array is stored in.
		/// </summary>
		public byte* MemoryPointer;

		/// <summary>
		/// Unmanaged memory size in bytes.
		/// </summary>
		public int MemorySize;

		/// <summary>
		/// The size in bytes of particular element in array.
		/// </summary>
		public int ElementSize;

		/// <summary>
		/// The maximum amount of elements allowed in the array.
		/// </summary>
		public int ElementCapacity;

		/// <summary>
		/// Index of the first element in buffer.
		/// </summary>
		private int Start;

		/// <summary>
		/// Index after the last element in the buffer.
		/// </summary>
		private int End;

		/// <summary>
		/// The amount of elements currently allocated in the buffer.
		/// </summary>
		public int Count;

		/// <summary>
		/// Gets a value indicating whether boolean indicating if Circular is at full capacity.
		/// Adding more elements when the buffer is full will
		/// cause elements to be removed from the other end
		/// of the buffer.
		/// </summary>
		public readonly bool IsFull
		{
			get
			{
				return Count == ElementCapacity;
			}
		}

		/// <summary>
		/// Gets a value indicating whether true if has no elements.
		/// </summary>
		public readonly bool IsEmpty
		{
			get
			{
				return Count == 0;
			}
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="UnmanagedCircularBuffer"/> struct.
		/// Create the buffer. Its elements are initially undefined.
		/// </summary>
		/// <param name="memoryPointer">Pointer to the unmanaged heap memory the array is stored in.</param>
		/// <param name="memorySize">Unmanaged memory size in bytes.</param>
		/// <param name="elementSize">The size of one element of the array in bytes.</param>
		/// <param name="elementCapacity">Number of elements in the array.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public UnmanagedCircularBuffer(
			byte* memoryPointer,
			int memorySize,
			int elementSize,
			int elementCapacity)
		{
			MemoryPointer = memoryPointer;

			MemorySize = memorySize;

			ElementSize = elementSize;

			ElementCapacity = elementCapacity;

			Start = 0;

			End = 0;

			Count = 0;
		}

		/// <summary>
		/// Is given index valid for the array.
		/// </summary>
		/// <param name="index">Target index.</param>
		/// <returns>Is index valid.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public readonly bool IndexValid(int index)
		{
			return (index > -1)
				&& (index < ElementCapacity);
		}

		/// <summary>
		/// Get a pointer to an element in the array.
		/// </summary>
		/// <param name="index">Index of the element to get a pointer to.</param>
		public void* this[int index]
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get
			{
				int actualIndex = InternalIndex(index);

				return MemoryPointer + (ElementSize * actualIndex);
			}
		}

		/// <summary>
		/// Get a pointer to an element in the array.
		/// </summary>
		/// <param name="index">Index of the element to get a pointer to.</param>
		public void* this[uint index]
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get
			{
				int actualIndex = InternalIndex(index);

				return MemoryPointer + (ElementSize * actualIndex);
			}
		}

		/// <summary>
		/// Get a pointer to an element in the array.
		/// </summary>
		/// <param name="index">Index of the element to get a pointer to.</param>
		/// <typeparam name="T">Element type.</typeparam>
		/// <returns>Element in the array at specified index.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public T* Get<T>(int index)
			where T : unmanaged
		{
			_ = InternalIndex(index);

			return (T*)(MemoryPointer + (ElementSize * index));
		}

		/// <summary>
		/// Get a pointer to an element in the array.
		/// </summary>
		/// <param name="index">Index of the element to get a pointer to.</param>
		/// <typeparam name="T">Element type.</typeparam>
		/// <returns>Element in the array at specified index.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public T* Get<T>(uint index)
			where T : unmanaged
		{
			_ = InternalIndex(index);

			return (T*)(MemoryPointer + (ElementSize * index));
		}

		/// <summary>
		/// Get the element's index in the array.
		/// </summary>
		/// <param name="element">Target element.</param>
		/// <returns>Element index.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public readonly int IndexOf(void* element)
		{
			long distance = (byte*)element - MemoryPointer;

			int index = (int)(distance / ElementSize);

			return (index >= Start)
				? (index - Start)
				: (index + (ElementCapacity - Start));
		}

		/// <summary>
		/// Get the element's index in the array.
		/// </summary>
		/// <param name="element">Target element.</param>
		/// <returns>Element index.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public readonly int IndexOf<T>(T* element)
			where T : unmanaged
		{
			long distance = (byte*)element - MemoryPointer;

			int index = (int)(distance / ElementSize);

			return (index >= Start)
				? (index - Start)
				: (index + (ElementCapacity - Start));
		}

		/// <summary>
		/// Pushes a new element to the back of the buffer. Back()/this[Size-1]
		/// will now return this element.
		///
		/// When the buffer is full, the element at Front()/this[0] will be
		/// popped to allow for this new element to fit.
		/// </summary>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void* PushBack()
		{
			// V2 FIX: direct absolute access (V1 used this[End], applying
			// InternalIndex to an already-absolute index)
			void* result = MemoryPointer + (ElementSize * End);

			End = Increment(End);

			if (IsFull)
			{
				// V2 FIX: Start tracks End exactly when full (V1 advanced
				// Start one slot too far, silently dropping an extra element)
				Start = End;
			}
			else
			{
				++Count;
			}

			return result;
		}

		/// <summary>
		/// Removes the element at the front of the buffer. Decreasing the
		/// Buffer size by 1.
		/// </summary>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void* PopFront()
		{
			ThrowIfEmpty("Cannot take elements from an empty buffer.");

			// V2 FIX: direct absolute access (see PushBack)
			void* result = MemoryPointer + (ElementSize * Start);

			Start = Increment(Start);

			--Count;

			return result;
		}

		/// <summary>
		/// Clears the contents of the array. Size = 0, Capacity is unchanged.
		/// </summary>
		/// <exception cref="NotImplementedException"></exception>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Clear()
		{
			Start = 0;

			End = 0;

			Count = 0;

			// Optional
			// Buffer.Clear(memoryChunk.Memory, 0, memoryChunk.Size);
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void ThrowIfEmpty(string message = "Cannot access an empty buffer.")
		{
			if (IsEmpty)
			{
				throw new InvalidOperationException(message);
			}
		}

		/// <summary>
		/// Increments the provided index variable by one, wrapping
		/// around if necessary.
		/// </summary>
		/// <param name="index"></param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private readonly int Increment(int index)
		{
			if (++index == ElementCapacity)
			{
				index = 0;
			}

			return index;
		}

		/// <summary>
		/// Decrements the provided index variable by one, wrapping
		/// around if necessary.
		/// </summary>
		/// <param name="index"></param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private readonly int Decrement(int index)
		{
			if (index == 0)
			{
				index = ElementCapacity;
			}

			index--;

			return index;
		}

		/// <summary>
		/// Converts the index in the argument to an index in buffer.
		/// </summary>
		/// <returns>
		/// The transformed index.
		/// </returns>
		/// <param name='index'>
		/// External index.
		/// </param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private readonly int InternalIndex(int index)
		{
			return Start + (
				(index < (ElementCapacity - Start))
					? index
					: index - ElementCapacity);
		}

		/// <summary>
		/// Converts the index in the argument to an index in buffer.
		/// </summary>
		/// <returns>
		/// The transformed index.
		/// </returns>
		/// <param name='index'>
		/// External index.
		/// </param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private readonly int InternalIndex(uint index)
		{
			var result = Start + (
				(index < (ElementCapacity - Start))
					? index
					: index - ElementCapacity);

			return (int)result;
		}
	}
}
