using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A slice over the live particle buffer handed to the driver for upload.
	/// The slice references pinned/unmanaged pool memory and is valid only until
	/// the next Tick on the source instance.
	/// </summary>
	public readonly struct ParticleBufferSlice
	{
		/// <summary>Pointer to the start of the particle records block.</summary>
		public readonly IntPtr Data;

		/// <summary>Number of alive particles in this slice.</summary>
		public readonly int Count;

		/// <summary>Byte stride of one particle record.</summary>
		public readonly int Stride;

		/// <summary>The layout describing which fields are active and at what offsets.</summary>
		public readonly ParticleLayout Layout;

		public ParticleBufferSlice(IntPtr data, int count, int stride, ParticleLayout layout)
		{
			Data = data;
			Count = count;
			Stride = stride;
			Layout = layout;
		}
	}
}
