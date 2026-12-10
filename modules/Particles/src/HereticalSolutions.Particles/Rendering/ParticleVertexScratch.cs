using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Growable scratch memory for CPU vertex expansion: an unmanaged vertex block and
	/// index block plus managed sort-key arrays. Grows geometrically (doubling) and is
	/// reused every frame, so the steady state allocates nothing.
	/// </summary>
	public sealed unsafe class ParticleVertexScratch : IDisposable
	{
		private ParticleVertex* vertices;
		private uint* indices;
		private int particleCapacity;

		/// <summary>Sort scratch: particle indices (reordered by the sort pass).</summary>
		public int[] SortIndices { get; private set; }

		/// <summary>Sort scratch: sort keys parallel to <see cref="SortIndices"/>.</summary>
		public float[] SortKeys { get; private set; }

		/// <summary>Current capacity in particles (4 vertices / 6 indices each).</summary>
		public int ParticleCapacity
		{
			get { return particleCapacity; }
		}

		public IntPtr VerticesPointer
		{
			get { return (IntPtr)vertices; }
		}

		public IntPtr IndicesPointer
		{
			get { return (IntPtr)indices; }
		}

		public ParticleVertex* Vertices
		{
			get { return vertices; }
		}

		public uint* Indices
		{
			get { return indices; }
		}

		public ParticleVertexScratch(int initialParticleCapacity)
		{
			if (initialParticleCapacity < 1)
				initialParticleCapacity = 1;

			particleCapacity = initialParticleCapacity;
			Allocate(particleCapacity);

			SortIndices = new int[particleCapacity];
			SortKeys = new float[particleCapacity];
		}

		/// <summary>Ensure the scratch holds at least <paramref name="particleCount"/> particles.</summary>
		public void EnsureCapacity(int particleCount)
		{
			if (particleCount <= particleCapacity)
				return;

			int newCapacity = particleCapacity;
			while (newCapacity < particleCount)
				newCapacity *= 2;

			Free();
			particleCapacity = newCapacity;
			Allocate(particleCapacity);

			SortIndices = new int[particleCapacity];
			SortKeys = new float[particleCapacity];
		}

		private void Allocate(int particles)
		{
			vertices = (ParticleVertex*)Marshal.AllocHGlobal((IntPtr)((long)particles * 4 * ParticleVertex.SizeInBytes));
			indices = (uint*)Marshal.AllocHGlobal((IntPtr)((long)particles * 6 * sizeof(uint)));
		}

		private void Free()
		{
			if (vertices != null)
			{
				Marshal.FreeHGlobal((IntPtr)vertices);
				vertices = null;
			}
			if (indices != null)
			{
				Marshal.FreeHGlobal((IntPtr)indices);
				indices = null;
			}
		}

		public void Dispose()
		{
			Free();
			SortIndices = null;
			SortKeys = null;
		}
	}
}
