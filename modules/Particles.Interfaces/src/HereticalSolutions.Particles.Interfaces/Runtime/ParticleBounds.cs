using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// An axis-aligned bounding box (min/max corners) over the alive particles.
	/// </summary>
	public readonly struct ParticleBounds
	{
		public readonly Vector3 Min;
		public readonly Vector3 Max;

		public ParticleBounds(Vector3 min, Vector3 max)
		{
			Min = min;
			Max = max;
		}

		public Vector3 Center
		{
			get { return (Min + Max) * 0.5f; }
		}

		public Vector3 Extents
		{
			get { return (Max - Min) * 0.5f; }
		}
	}
}
