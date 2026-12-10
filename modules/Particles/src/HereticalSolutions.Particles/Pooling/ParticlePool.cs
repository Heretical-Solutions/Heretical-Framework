using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Unmanaged pool of particle records. One native block; records are contiguous
	/// (AOS-of-records), each field at a computed offset per <see cref="ParticleLayout"/>.
	/// Alive particles are packed at [0, AliveCount); death is swap-back compaction so
	/// the live set stays dense and iteration is cache-friendly.
	///
	/// Memory is <see cref="M:System.Runtime.InteropServices.Marshal.AllocHGlobal(System.IntPtr)"/> (Stage-0 pinned baseline), freed on
	/// <see cref="Dispose"/>. Not thread-safe by itself — a single owning emitter drives it.
	/// </summary>
	public sealed unsafe class ParticlePool : IDisposable
	{
		private readonly int capacity;
		private byte* memory;

		/// <summary>The layout describing active fields and their offsets.</summary>
		public ParticleLayout Layout { get; }

		/// <summary>Maximum number of particle records the block holds.</summary>
		public int Capacity
		{
			get { return capacity; }
		}

		/// <summary>Current number of alive (packed) particles.</summary>
		public int AliveCount { get; private set; }

		/// <summary>Total bytes allocated (capacity × stride).</summary>
		public long PoolBytes
		{
			get { return (long)capacity * Layout.Stride; }
		}

		/// <summary>Whether the pool has room for at least one more particle.</summary>
		public bool HasCapacity
		{
			get { return AliveCount < capacity; }
		}

		/// <summary>Raw base pointer (for buffer-slice handoff to drivers).</summary>
		public IntPtr BasePointer
		{
			get { return (IntPtr)memory; }
		}

		public ParticlePool(ParticleLayout layout, int capacity)
		{
			if (layout == null)
				throw new ArgumentNullException(nameof(layout));
			if (capacity <= 0)
				throw new ArgumentOutOfRangeException(nameof(capacity));

			Layout = layout;
			this.capacity = capacity;

			long bytes = (long)capacity * layout.Stride;
			memory = (byte*)Marshal.AllocHGlobal((IntPtr)bytes);

			// Zero the block so freshly-spawned particles start from a known state
			// even if a module forgets to initialize a field it reads.
			Clear(0, capacity);

			AliveCount = 0;
		}

		private byte* RecordAt(int index)
		{
			return memory + (long)index * Layout.Stride;
		}

		private void Clear(int startIndex, int count)
		{
			byte* ptr = RecordAt(startIndex);
			long bytes = (long)count * Layout.Stride;
			for (long i = 0; i < bytes; i++)
				ptr[i] = 0;
		}

		/// <summary>
		/// Allocate a slot for a new particle. Returns the handle, or false when the
		/// pool is full (overflow policy decided by the caller — drop + count).
		/// </summary>
		public bool TrySpawn(out ParticleHandle handle)
		{
			if (AliveCount >= capacity)
			{
				handle = default(ParticleHandle);
				return false;
			}

			int index = AliveCount;
			AliveCount++;

			// Zero the record so unwritten fields are deterministic.
			Clear(index, 1);

			handle = new ParticleHandle(index);
			return true;
		}

		/// <summary>
		/// Kill the particle at <paramref name="index"/> by swapping the last alive
		/// record into its slot, keeping [0, AliveCount) dense. Any other handle
		/// referencing the last record must be refreshed by the caller after this call.
		/// </summary>
		public void Kill(int index)
		{
			if (index < 0 || index >= AliveCount)
				return;

			int lastIndex = AliveCount - 1;
			if (index != lastIndex)
			{
				// Copy last record over the dead one.
				byte* src = RecordAt(lastIndex);
				byte* dst = RecordAt(index);
				int stride = Layout.Stride;
				for (int i = 0; i < stride; i++)
					dst[i] = src[i];
			}

			AliveCount--;
		}

		/// <summary>Remove all alive particles.</summary>
		public void ClearAll()
		{
			AliveCount = 0;
		}

		// ---- Typed field accessors (ref access into the record, no copies) ----

		/// <summary>Reference to a scalar field of the particle.</summary>
		public ref float GetScalar(in ParticleHandle handle, ParticleField field)
		{
			return ref GetScalar(handle.Index, field);
		}

		/// <summary>Reference to a scalar field of the record at <paramref name="index"/>.</summary>
		public ref float GetScalar(int index, ParticleField field)
		{
			byte* record = RecordAt(index);
			int offset = Layout.OffsetOf(field.Id);
			return ref *(float*)(record + offset);
		}

		/// <summary>Reference to a Vector2 field of the particle.</summary>
		public ref Vector2 GetVector2(in ParticleHandle handle, ParticleField field)
		{
			return ref GetVector2(handle.Index, field);
		}

		/// <summary>Reference to a Vector2 field of the record at <paramref name="index"/>.</summary>
		public ref Vector2 GetVector2(int index, ParticleField field)
		{
			byte* record = RecordAt(index);
			int offset = Layout.OffsetOf(field.Id);
			return ref *(Vector2*)(record + offset);
		}

		/// <summary>Reference to a Vector3 field of the particle.</summary>
		public ref Vector3 GetVector3(in ParticleHandle handle, ParticleField field)
		{
			return ref GetVector3(handle.Index, field);
		}

		/// <summary>Reference to a Vector3 field of the record at <paramref name="index"/>.</summary>
		public ref Vector3 GetVector3(int index, ParticleField field)
		{
			byte* record = RecordAt(index);
			int offset = Layout.OffsetOf(field.Id);
			return ref *(Vector3*)(record + offset);
		}

		/// <summary>Reference to a Vector4 field of the particle.</summary>
		public ref Vector4 GetVector4(in ParticleHandle handle, ParticleField field)
		{
			return ref GetVector4(handle.Index, field);
		}

		/// <summary>Reference to a Vector4 field of the record at <paramref name="index"/>.</summary>
		public ref Vector4 GetVector4(int index, ParticleField field)
		{
			byte* record = RecordAt(index);
			int offset = Layout.OffsetOf(field.Id);
			return ref *(Vector4*)(record + offset);
		}

		/// <summary>True if the field is active in this pool's layout.</summary>
		public bool HasField(ParticleField field)
		{
			return Layout.HasField(field.Id);
		}

		public void Dispose()
		{
			if (memory != null)
			{
				Marshal.FreeHGlobal((IntPtr)memory);
				memory = null;
			}

			AliveCount = 0;
		}
	}
}
