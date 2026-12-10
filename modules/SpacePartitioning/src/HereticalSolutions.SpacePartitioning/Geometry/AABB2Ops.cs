using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// 2D bounds operations witness for AABB2 / Vector2.
	/// </summary>
	public struct AABB2Ops : IBoundsOps<AABB2, Vector2>
	{
		public int Dimensions => 2;

		public AABB2 Create(in Vector2 min, in Vector2 max) => new AABB2(min, max);

		public bool Intersects(in AABB2 a, in AABB2 b) => a.Intersects(b);

		public bool Contains(in AABB2 outer, in AABB2 inner) => outer.Contains(inner);

		public bool ContainsPoint(in AABB2 bounds, in Vector2 point) => bounds.Contains(point);

		public AABB2 Encapsulate(in AABB2 a, in AABB2 b) => a.Encapsulate(b);

		public AABB2 Expand(in AABB2 bounds, float amount) => bounds.Expanded(amount);

		public float SurfaceMeasure(in AABB2 bounds) => bounds.Perimeter;

		public int LongestAxis(in AABB2 bounds)
		{
			Vector2 size = bounds.Size;
			return size.X >= size.Y ? 0 : 1;
		}

		public float GetMin(in AABB2 bounds, int axis) => axis == 0 ? bounds.Min.X : bounds.Min.Y;

		public float GetMax(in AABB2 bounds, int axis) => axis == 0 ? bounds.Max.X : bounds.Max.Y;

		public Vector2 Center(in AABB2 bounds) => bounds.Center;

		public float GetComponent(in Vector2 vector, int axis) => axis == 0 ? vector.X : vector.Y;

		public Vector2 WithComponent(in Vector2 vector, int axis, float value)
		{
			return axis == 0 ? new Vector2(value, vector.Y) : new Vector2(vector.X, value);
		}

		public bool RayIntersect(in AABB2 bounds, in Vector2 origin, in Vector2 direction, out float t)
			=> bounds.RayIntersect(origin, direction, out t);

		public float DistanceSquared(in Vector2 a, in Vector2 b) => Vector2.DistanceSquared(a, b);
	}
}
