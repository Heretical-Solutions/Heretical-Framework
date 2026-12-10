using System;
using System.Linq;
using System.Runtime.InteropServices;

using NUnit.Framework;

using HereticalSolutions.Collections.Unmanaged;
using HereticalSolutions.Collections.Unmanaged.Factories;

namespace HereticalSolutions.Collections.Tests
{
	/// <summary>
	/// Unmanaged collections (U1–U5): memory pool lifecycle, array
	/// read/write/growth, packed-array swap-remove, circular buffer
	/// FIFO/wrap/overwrite, factory validation. All unmanaged memory is
	/// allocated with <see cref="Marshal.AllocHGlobal(int)"/> and freed in
	/// <c>finally</c> — the collections never own it (lifetime contract).
	/// </summary>
	public unsafe class UnmanagedTests
	{
		[Test]
		public void U1_MemoryPool_AllocateFreeReuse_ExhaustionThrows()
		{
			const int ELEMENT_SIZE = 8;
			const int CAPACITY = 4;

			IntPtr memory = Marshal.AllocHGlobal(
				ELEMENT_SIZE * CAPACITY);

			IntPtr descriptors = Marshal.AllocHGlobal(
				sizeof(MemoryPoolAllocationDescriptor) * CAPACITY);

			try
			{
				byte* mem = (byte*)memory;

				var descs = (MemoryPoolAllocationDescriptor*)descriptors;

				for (int i = 0; i < CAPACITY; i++)
				{
					descs[i] = new MemoryPoolAllocationDescriptor(
						mem + i * ELEMENT_SIZE);
				}

				var pool = new MemoryPool(
					mem,
					ELEMENT_SIZE * CAPACITY,
					ELEMENT_SIZE,
					CAPACITY,
					descs);

				// Pop everything.
				var popped = new IntPtr[CAPACITY];

				for (int i = 0; i < CAPACITY; i++)
				{
					Assert.IsTrue(pool.HasFreeSpace);

					popped[i] = (IntPtr)pool.PopPointer();
				}

				CollectionAssert.AllItemsAreUnique(popped);

				Assert.IsFalse(pool.HasFreeSpace);

				// Exhausted → throws (documented validation path).
				Assert.Throws<Exception>(
					() => pool.PopPointer());

				// Push one back; it is re-issued on the next pop.
				pool.PushPointer(
					(void*)popped[1]);

				Assert.IsTrue(pool.HasFreeSpace);

				Assert.AreEqual(
					popped[1],
					(IntPtr)pool.PopPointer());
			}
			finally
			{
				Marshal.FreeHGlobal(memory);
				Marshal.FreeHGlobal(descriptors);
			}
		}

		[Test]
		public void U2_Array_ReadWriteGrowth_OverPoolMemory()
		{
			IntPtr memory = Marshal.AllocHGlobal(
				sizeof(int) * 2);

			try
			{
				// Typed array over caller memory.
				var typed = new UnmanagedGenericArray<int>(
					(int*)memory,
					sizeof(int) * 2,
					sizeof(int),
					2);

				typed[0] = 10;
				typed[1] = 20;

				Assert.AreEqual(10, typed[0]);
				Assert.AreEqual(20, *typed.GetPointer(1));
				Assert.AreEqual(
					1,
					typed.IndexOfPointer(
						typed.GetPointer(1)));

				// Growth via the factory resize (non-generic view).
				var array =
					UnmanagedCollectionFactory
						.BuildUnmanagedArrayGeneric<int>(
							(byte*)memory,
							2);

				*array.GetGeneric<int>(0) = 30;
				*array.GetGeneric<int>(1) = 40;

				IntPtr bigger = Marshal.AllocHGlobal(
					sizeof(int) * 4);

				try
				{
					UnmanagedCollectionFactory.ResizeUnmanagedArray(
						ref array,
						(byte*)bigger,
						4);

					Assert.AreEqual(4, array.ElementCapacity);

					// Contents preserved.
					Assert.AreEqual(30, *array.GetGeneric<int>(0));
					Assert.AreEqual(40, *array.GetGeneric<int>(1));

					// New space usable.
					*array.GetGeneric<int>(3) = 70;

					Assert.AreEqual(70, *array.GetGeneric<int>(3));
				}
				finally
				{
					Marshal.FreeHGlobal(bigger);
				}
			}
			finally
			{
				Marshal.FreeHGlobal(memory);
			}
		}

		[Test]
		public void U3_PackedArray_SwapRemove_KeepsPackingInvariant()
		{
			IntPtr memory = Marshal.AllocHGlobal(
				sizeof(int) * 5);

			try
			{
				var array = new UnmanagedGenericPackedArray<int>(
					(int*)memory,
					sizeof(int) * 5,
					sizeof(int),
					5);

				for (int i = 0; i < 5; i++)
				{
					array.Pop(out _) = i;
				}

				Assert.AreEqual(5, array.Count);

				// Remove index 1: the last element (4) moves into the hole.
				int movedFrom = array.PushIndex(1);

				Assert.AreEqual(4, movedFrom);
				Assert.AreEqual(4, array.Count);

				Assert.AreEqual(0, array[0]);
				Assert.AreEqual(4, array[1]);
				Assert.AreEqual(2, array[2]);
				Assert.AreEqual(3, array[3]);

				// Remove the last element directly.
				Assert.AreEqual(-1, array.PushIndex(3));
				Assert.AreEqual(3, array.Count);
			}
			finally
			{
				Marshal.FreeHGlobal(memory);
			}
		}

		[Test]
		public void U4_UnmanagedCircularBuffer_FifoWrapOverwrite()
		{
			IntPtr memory = Marshal.AllocHGlobal(
				sizeof(int) * 3);

			try
			{
				var buffer = new UnmanagedGenericCircularBuffer<int>(
					(int*)memory,
					sizeof(int) * 3,
					sizeof(int),
					3);

				Assert.IsTrue(buffer.IsEmpty);

				*buffer.PushBackReference() = 1;
				*buffer.PushBackReference() = 2;
				*buffer.PushBackReference() = 3;

				Assert.IsTrue(buffer.IsFull);

				// FIFO from the front (relative index 0).
				Assert.AreEqual(1, *buffer.Get(0));

				// Full → the oldest element is overwritten (documented
				// overwrite-when-full semantics).
				*buffer.PushBackReference() = 4;

				Assert.AreEqual(3, buffer.Count);
				Assert.AreEqual(2, *buffer.Get(0));

				// Pop front, then wrap around.
				Assert.AreEqual(2, *buffer.PopFrontReference());
				Assert.AreEqual(3, *buffer.Get(0));

				buffer.PushBack() = 5;

				Assert.AreEqual(3, *buffer.PopFrontReference());
				Assert.AreEqual(4, *buffer.PopFrontReference());
				Assert.AreEqual(5, *buffer.PopFrontReference());

				Assert.IsTrue(buffer.IsEmpty);

				Assert.Throws<InvalidOperationException>(
					() => buffer.PopFrontReference());
			}
			finally
			{
				Marshal.FreeHGlobal(memory);
			}
		}

		[Test]
		public void U5_FactoryValidation_NullPointerAndBadSizes_Throw()
		{
			Assert.Throws<ArgumentException>(
				() => UnmanagedCollectionFactory.BuildUnmanagedArray(
					null,
					8,
					4));

			Assert.Throws<ArgumentException>(
				() => UnmanagedCollectionFactory.BuildUnmanagedArray(
					(byte*)1,
					0,
					4));

			Assert.Throws<ArgumentException>(
				() => UnmanagedCollectionFactory.BuildUnmanagedArray(
					(byte*)1,
					8,
					-1));

			IntPtr memory = Marshal.AllocHGlobal(
				sizeof(int) * 2);

			try
			{
				var array =
					UnmanagedCollectionFactory
						.BuildUnmanagedArrayGeneric<int>(
							(byte*)memory,
							2);

				Assert.Throws<ArgumentException>(
					() => UnmanagedCollectionFactory.ResizeUnmanagedArray(
						ref array,
						null,
						4));

				Assert.Throws<ArgumentException>(
					() => UnmanagedCollectionFactory.ResizeUnmanagedArray(
						ref array,
						(byte*)memory,
						-1));
			}
			finally
			{
				Marshal.FreeHGlobal(memory);
			}
		}
	}
}
