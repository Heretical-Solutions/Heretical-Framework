using System.Numerics;

namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// A view frustum as six clipping planes (near, far, left, right, top,
	/// bottom), each normalized, normals pointing inward. Snapshot value type:
	/// extracting a <see cref="Frustum3"/> freezes the state of the source
	/// view; use <see cref="IFrustumView"/> for live-pull access.
	/// </summary>
	/// <remarks>
	/// A point is inside the frustum when its signed distance to every plane
	/// is non-negative. All planes are expected to be normalized
	/// (<see cref="Plane3.Normalized"/>); extraction and operations preserve
	/// this invariant.
	/// </remarks>
	public readonly struct Frustum3
	{
		/// <summary>Number of clipping planes in a frustum.</summary>
		public const int PlaneCount = 6;

		/// <summary>Number of corner points of a frustum.</summary>
		public const int CornerCount = 8;

		/// <summary>Left clipping plane.</summary>
		public readonly Plane3 Left;

		/// <summary>Right clipping plane.</summary>
		public readonly Plane3 Right;

		/// <summary>Bottom clipping plane.</summary>
		public readonly Plane3 Bottom;

		/// <summary>Top clipping plane.</summary>
		public readonly Plane3 Top;

		/// <summary>Near clipping plane.</summary>
		public readonly Plane3 Near;

		/// <summary>Far clipping plane.</summary>
		public readonly Plane3 Far;

		public Frustum3(
			Plane3 left,
			Plane3 right,
			Plane3 bottom,
			Plane3 top,
			Plane3 near,
			Plane3 far)
		{
			Left = left;
			Right = right;
			Bottom = bottom;
			Top = top;
			Near = near;
			Far = far;
		}

		/// <summary>
		/// Gets a plane by canonical index.
		/// </summary>
		public Plane3 this[EFrustumPlane plane]
		{
			get
			{
				switch (plane)
				{
					case EFrustumPlane.Left: return Left;
					case EFrustumPlane.Right: return Right;
					case EFrustumPlane.Bottom: return Bottom;
					case EFrustumPlane.Top: return Top;
					case EFrustumPlane.Near: return Near;
					default: return Far;
				}
			}
		}

		/// <summary>
		/// Writes the six planes into <paramref name="destination"/> in
		/// <see cref="EFrustumPlane"/> order (left, right, bottom, top, near,
		/// far). Allocation-free.
		/// </summary>
		public void GetPlanes(Plane3[] destination)
		{
			destination[0] = Left;
			destination[1] = Right;
			destination[2] = Bottom;
			destination[3] = Top;
			destination[4] = Near;
			destination[5] = Far;
		}

		/// <summary>
		/// Builds a frustum from six planes in <see cref="EFrustumPlane"/>
		/// order (left, right, bottom, top, near, far).
		/// </summary>
		public static Frustum3 FromPlanes(Plane3[] planes)
		{
			return new Frustum3(
				planes[0],
				planes[1],
				planes[2],
				planes[3],
				planes[4],
				planes[5]);
		}

		/// <summary>
		/// Returns a copy with every plane normalized. Degenerate planes are
		/// replaced by <see cref="Plane3.EverythingInside"/> so the result
		/// classifies conservatively.
		/// </summary>
		public Frustum3 Normalized()
		{
			return new Frustum3(
				Left.Normalized(),
				Right.Normalized(),
				Bottom.Normalized(),
				Top.Normalized(),
				Near.Normalized(),
				Far.Normalized());
		}

		/// <summary>
		/// A frustum whose planes all classify every point as inside. Used as
		/// the safe result for degenerate inputs (never reports a volume as
		/// outside).
		/// </summary>
		public static Frustum3 EverythingInside
		{
			get
			{
				Plane3 inside = Plane3.EverythingInside;

				return new Frustum3(
					inside, inside, inside, inside, inside, inside);
			}
		}

		public override string ToString() => $"Frustum3(near:{Near} far:{Far})";
	}
}
