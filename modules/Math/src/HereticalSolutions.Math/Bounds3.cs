using System.Numerics;

namespace HereticalSolutions.Math
{
	/// <summary>
	/// Axis-aligned bounding box over <see cref="Vector3"/>.
	/// </summary>
	public struct Bounds3
	{
		public Vector3 Min;

		public Vector3 Max;

		public Vector3 Center
		{
			get => (Min + Max) * 0.5f;
			set
			{
				Vector3 extents = Extents;
				Min = value - extents;
				Max = value + extents;
			}
		}

		public Vector3 Size
		{
			get => Max - Min;
			set
			{
				Vector3 center = Center;
				Vector3 half = value * 0.5f;
				Min = center - half;
				Max = center + half;
			}
		}

		public Vector3 Extents
		{
			get => (Max - Min) * 0.5f;
			set => Size = value * 2f;
		}

		public Bounds3(Vector3 center, Vector3 size)
		{
			Vector3 half = size * 0.5f;
			Min = center - half;
			Max = center + half;
		}

		public static Bounds3 FromMinMax(Vector3 min, Vector3 max)
		{
			return new Bounds3 { Min = min, Max = max };
		}

		/// <summary>
		/// An inside-out bounds ready to be grown by Encapsulate.
		/// </summary>
		public static Bounds3 Empty()
		{
			return new Bounds3
			{
				Min = new Vector3(float.MaxValue),
				Max = new Vector3(float.MinValue)
			};
		}

		public void Encapsulate(Vector3 point)
		{
			Min = Vector3.Min(Min, point);
			Max = Vector3.Max(Max, point);
		}

		public void Encapsulate(Bounds3 bounds)
		{
			Encapsulate(bounds.Min);
			Encapsulate(bounds.Max);
		}

		public bool Contains(Vector3 point)
		{
			return point.X >= Min.X && point.X <= Max.X
				&& point.Y >= Min.Y && point.Y <= Max.Y
				&& point.Z >= Min.Z && point.Z <= Max.Z;
		}

		public override string ToString()
		{
			return $"Bounds3(Center: {Center}, Size: {Size})";
		}
	}
}
