using System;
using System.Numerics;

namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Immutable 2D axis-aligned bounding box over <see cref="System.Numerics.Vector2"/>.
	/// Replaces the legacy mutable 10-field Bounds2D class.
	/// </summary>
	public readonly struct AABB2 : IEquatable<AABB2>
	{
		public readonly Vector2 Min;
		public readonly Vector2 Max;

		public AABB2(Vector2 min, Vector2 max)
		{
			if (min.X > max.X || min.Y > max.Y)
				throw new ArgumentException($"[AABB2] Min {min} must be component-wise <= Max {max}");

			Min = min;
			Max = max;
		}

		public Vector2 Center => (Min + Max) * 0.5f;

		public Vector2 Size => Max - Min;

		/// <summary>2D analog of surface area, used by BVH heuristics.</summary>
		public float Perimeter
		{
			get
			{
				Vector2 size = Size;
				return 2f * (size.X + size.Y);
			}
		}

		public static AABB2 FromCenterSize(Vector2 center, Vector2 size)
		{
			Vector2 half = size * 0.5f;
			return new AABB2(center - half, center + half);
		}

		public static AABB2 FromCenterRadius(Vector2 center, float radius)
		{
			Vector2 r = new Vector2(radius, radius);
			return new AABB2(center - r, center + r);
		}

		public bool Intersects(in AABB2 other)
		{
			return Min.X <= other.Max.X && Max.X >= other.Min.X
				&& Min.Y <= other.Max.Y && Max.Y >= other.Min.Y;
		}

		public bool Contains(in AABB2 inner)
		{
			return inner.Min.X >= Min.X && inner.Max.X <= Max.X
				&& inner.Min.Y >= Min.Y && inner.Max.Y <= Max.Y;
		}

		public bool Contains(Vector2 point)
		{
			return point.X >= Min.X && point.X <= Max.X
				&& point.Y >= Min.Y && point.Y <= Max.Y;
		}

		public AABB2 Encapsulate(in AABB2 other)
		{
			return new AABB2(Vector2.Min(Min, other.Min), Vector2.Max(Max, other.Max));
		}

		public AABB2 Expanded(float amount)
		{
			Vector2 a = new Vector2(amount, amount);
			return new AABB2(Min - a, Max + a);
		}

		/// <summary>
		/// Slab ray test. Returns true and the entry distance t if the ray hits the box.
		/// </summary>
		public bool RayIntersect(Vector2 origin, Vector2 direction, out float t)
		{
			float tMin = 0f;
			float tMax = float.PositiveInfinity;

			for (int axis = 0; axis < 2; axis++)
			{
				float o = axis == 0 ? origin.X : origin.Y;
				float d = axis == 0 ? direction.X : direction.Y;
				float min = axis == 0 ? Min.X : Min.Y;
				float max = axis == 0 ? Max.X : Max.Y;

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

		public bool Equals(AABB2 other)
		{
			return Min.Equals(other.Min) && Max.Equals(other.Max);
		}

		public override bool Equals(object obj) => obj is AABB2 other && Equals(other);

		public override int GetHashCode() => Min.GetHashCode() ^ (Max.GetHashCode() * 397);

		public override string ToString() => $"AABB2({Min} .. {Max})";
	}
}
