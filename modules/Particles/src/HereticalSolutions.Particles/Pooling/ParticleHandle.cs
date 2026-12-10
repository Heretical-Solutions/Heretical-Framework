using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A single live particle handle: the record index plus the layout used to
	/// resolve field offsets. Internal to the pool/emitter; modules receive this
	/// to read/write fields without knowing the layout.
	/// </summary>
	public readonly struct ParticleHandle
	{
		/// <summary>Record index within the pool block.</summary>
		public readonly int Index;

		public ParticleHandle(int index)
		{
			Index = index;
		}
	}
}
