using System.Numerics;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Immutable axis-aligned bounding box describing the volume a navmesh
	/// generation run covers.
	/// </summary>
	public readonly struct NavmeshBounds
	{
		public Vector3 Center { get; }

		public Vector3 Size { get; }

		public Vector3 Min { get; }

		public Vector3 Max { get; }

		public NavmeshBounds(Vector3 center, Vector3 size)
		{
			Center = center;
			Size = size;
			Min = center - size * 0.5f;
			Max = center + size * 0.5f;
		}

		public NavmeshBounds(Vector3 min, Vector3 max, bool fromMinMax)
		{
			Min = min;
			Max = max;
			Center = (min + max) * 0.5f;
			Size = max - min;
		}

		/// <summary>
		/// Whether the given point lies inside the volume (inclusive).
		/// </summary>
		public bool Contains(Vector3 point)
		{
			return point.X >= Min.X && point.X <= Max.X
				&& point.Y >= Min.Y && point.Y <= Max.Y
				&& point.Z >= Min.Z && point.Z <= Max.Z;
		}
	}
}