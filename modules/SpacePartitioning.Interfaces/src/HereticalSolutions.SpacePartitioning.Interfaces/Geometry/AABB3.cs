using System;
using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Immutable 3D axis-aligned bounding box over <see cref="System.Numerics.Vector3"/>.
	/// </summary>
	public readonly struct AABB3 : IEquatable<AABB3>
	{
		public readonly Vector3 Min;
		public readonly Vector3 Max;

		public AABB3(Vector3 min, Vector3 max)
		{
			if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
				throw new ArgumentException($"[AABB3] Min {min} must be component-wise <= Max {max}");

			Min = min;
			Max = max;
		}

		public Vector3 Center => (Min + Max) * 0.5f;

		public Vector3 Size => Max - Min;

		public float SurfaceArea
		{
			get
			{
				Vector3 s = Size;
				return 2f * (s.X * s.Y + s.Y * s.Z + s.Z * s.X);
			}
		}

		public static AABB3 FromCenterSize(Vector3 center, Vector3 size)
		{
			Vector3 half = size * 0.5f;
			return new AABB3(center - half, center + half);
		}

		public static AABB3 FromCenterRadius(Vector3 center, float radius)
		{
			Vector3 r = new Vector3(radius, radius, radius);
			return new AABB3(center - r, center + r);
		}

		public bool Intersects(in AABB3 other)
		{
			return Min.X <= other.Max.X && Max.X >= other.Min.X
				&& Min.Y <= other.Max.Y && Max.Y >= other.Min.Y
				&& Min.Z <= other.Max.Z && Max.Z >= other.Min.Z;
		}

		public bool Contains(in AABB3 inner)
		{
			return inner.Min.X >= Min.X && inner.Max.X <= Max.X
				&& inner.Min.Y >= Min.Y && inner.Max.Y <= Max.Y
				&& inner.Min.Z >= Min.Z && inner.Max.Z <= Max.Z;
		}

		public bool Contains(Vector3 point)
		{
			return point.X >= Min.X && point.X <= Max.X
				&& point.Y >= Min.Y && point.Y <= Max.Y
				&& point.Z >= Min.Z && point.Z <= Max.Z;
		}

		public AABB3 Encapsulate(in AABB3 other)
		{
			return new AABB3(Vector3.Min(Min, other.Min), Vector3.Max(Max, other.Max));
		}

		public AABB3 Expanded(float amount)
		{
			Vector3 a = new Vector3(amount, amount, amount);
			return new AABB3(Min - a, Max + a);
		}

		/// <summary>
		/// Slab ray test. Returns true and the entry distance t if the ray hits the box.
		/// </summary>
		public bool RayIntersect(Vector3 origin, Vector3 direction, out float t)
		{
			float tMin = 0f;
			float tMax = float.PositiveInfinity;

			for (int axis = 0; axis < 3; axis++)
			{
				float o = GetComponent(origin, axis);
				float d = GetComponent(direction, axis);
				float min = GetComponent(Min, axis);
				float max = GetComponent(Max, axis);

				if (Math.Abs(d) < 1e-8f)
				{
					if (o < min || o > max)
					{
						t = 0f;
						return false;
					}

					continue;
				}

				float inv = 1f / d;
				float t1 = (min - o) * inv;
				float t2 = (max - o) * inv;

				if (t1 > t2)
					(t1, t2) = (t2, t1);

				tMin = Math.Max(tMin, t1);
				tMax = Math.Min(tMax, t2);

				if (tMin > tMax)
				{
					t = 0f;
					return false;
				}
			}

			t = tMin;
			return true;
		}

		private static float GetComponent(Vector3 v, int axis)
		{
			return axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;
		}

		public bool Equals(AABB3 other)
		{
			return Min.Equals(other.Min) && Max.Equals(other.Max);
		}

		public override bool Equals(object obj) => obj is AABB3 other && Equals(other);

		public override int GetHashCode() => Min.GetHashCode() ^ (Max.GetHashCode() * 397);

		public override string ToString() => $"AABB3({Min} .. {Max})";
	}
}
