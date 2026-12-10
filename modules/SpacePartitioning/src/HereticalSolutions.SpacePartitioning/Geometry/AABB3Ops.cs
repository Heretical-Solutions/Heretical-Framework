using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// 3D bounds operations witness for AABB3 / Vector3.
	/// </summary>
	public struct AABB3Ops : IBoundsOps<AABB3, Vector3>
	{
		public int Dimensions => 3;

		public AABB3 Create(in Vector3 min, in Vector3 max) => new AABB3(min, max);

		public bool Intersects(in AABB3 a, in AABB3 b) => a.Intersects(b);

		public bool Contains(in AABB3 outer, in AABB3 inner) => outer.Contains(inner);

		public bool ContainsPoint(in AABB3 bounds, in Vector3 point) => bounds.Contains(point);

		public AABB3 Encapsulate(in AABB3 a, in AABB3 b) => a.Encapsulate(b);

		public AABB3 Expand(in AABB3 bounds, float amount) => bounds.Expanded(amount);

		public float SurfaceMeasure(in AABB3 bounds) => bounds.SurfaceArea;

		public int LongestAxis(in AABB3 bounds)
		{
			Vector3 size = bounds.Size;

			if (size.X >= size.Y && size.X >= size.Z)
				return 0;

			return size.Y >= size.Z ? 1 : 2;
		}

		public float GetMin(in AABB3 bounds, int axis)
		{
			return axis == 0 ? bounds.Min.X : axis == 1 ? bounds.Min.Y : bounds.Min.Z;
		}

		public float GetMax(in AABB3 bounds, int axis)
		{
			return axis == 0 ? bounds.Max.X : axis == 1 ? bounds.Max.Y : bounds.Max.Z;
		}

		public Vector3 Center(in AABB3 bounds) => bounds.Center;

		public float GetComponent(in Vector3 vector, int axis)
		{
			return axis == 0 ? vector.X : axis == 1 ? vector.Y : vector.Z;
		}

		public Vector3 WithComponent(in Vector3 vector, int axis, float value)
		{
			return axis == 0 ? new Vector3(value, vector.Y, vector.Z)
				: axis == 1 ? new Vector3(vector.X, value, vector.Z)
				: new Vector3(vector.X, vector.Y, value);
		}

		public bool RayIntersect(in AABB3 bounds, in Vector3 origin, in Vector3 direction, out float t)
			=> bounds.RayIntersect(origin, direction, out t);

		public float DistanceSquared(in Vector3 a, in Vector3 b) => Vector3.DistanceSquared(a, b);
	}
}
