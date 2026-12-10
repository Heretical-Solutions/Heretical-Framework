using System;
using System.Numerics;

namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// A 3D plane in normalized form: a unit-length <see cref="Normal"/> and a
	/// <see cref="Distance"/> such that the signed distance of a point from the
	/// plane is <c>dot(Normal, point) + Distance</c>.
	/// </summary>
	/// <remarks>
	/// Positive signed distance means the point lies on the side the normal
	/// points to. Plane normals of a frustum point INWARD (toward the visible
	/// volume), so a point is inside when its signed distance to every plane
	/// is non-negative.
	/// </remarks>
	public readonly struct Plane3 : IEquatable<Plane3>
	{
		/// <summary>
		/// Unit-length plane normal. Points toward the positive half-space.
		/// </summary>
		public readonly Vector3 Normal;

		/// <summary>
		/// Plane offset. A point <c>p</c> lies on the plane when
		/// <c>dot(Normal, p) + Distance == 0</c>.
		/// </summary>
		public readonly float Distance;

		public Plane3(Vector3 normal, float distance)
		{
			Normal = normal;
			Distance = distance;
		}

		/// <summary>
		/// Builds a plane from a unit normal and a point on the plane.
		/// </summary>
		public static Plane3 FromPointNormal(Vector3 point, Vector3 normal)
		{
			return new Plane3(normal, -Vector3.Dot(normal, point));
		}

		/// <summary>
		/// Signed distance of <paramref name="point"/> from the plane.
		/// Positive on the side the normal points to.
		/// </summary>
		public float SignedDistanceTo(Vector3 point)
		{
			return Vector3.Dot(Normal, point) + Distance;
		}

		/// <summary>
		/// True when the point lies on the plane or in the positive
		/// half-space (the side the normal points to).
		/// </summary>
		public bool IsOnPositiveSide(Vector3 point)
		{
			return SignedDistanceTo(point) >= 0f;
		}

		/// <summary>
		/// Orthogonally projects the point onto the plane.
		/// </summary>
		public Vector3 ClosestPoint(Vector3 point)
		{
			return point - Normal * SignedDistanceTo(point);
		}

		/// <summary>
		/// Returns a normalized copy (unit normal). When the normal is
		/// degenerate (NaN or near zero length) the plane is replaced by a
		/// safe fallback that classifies every point as inside, so
		/// conservative consumers never produce false negatives.
		/// </summary>
		public Plane3 Normalized()
		{
			float lengthSq = Normal.LengthSquared();

			if (float.IsNaN(lengthSq)
				|| float.IsInfinity(lengthSq)
				|| lengthSq < 1e-12f)
			{
				return EverythingInside;
			}

			float invLength = 1f / MathF.Sqrt(lengthSq);

			return new Plane3(Normal * invLength, Distance * invLength);
		}

		/// <summary>
		/// True when the plane is usable: finite components and a
		/// non-degenerate normal.
		/// </summary>
		public bool IsValid
		{
			get
			{
				float lengthSq = Normal.LengthSquared();

				return !float.IsNaN(lengthSq)
					&& !float.IsInfinity(lengthSq)
					&& lengthSq >= 1e-12f
					&& !float.IsNaN(Distance)
					&& !float.IsInfinity(Distance);
			}
		}

		/// <summary>
		/// Returns a plane with the same orientation on the opposite side.
		/// </summary>
		public Plane3 Flipped()
		{
			return new Plane3(-Normal, -Distance);
		}

		/// <summary>
		/// Degenerate plane with a zero normal and a positive distance:
		/// every point classifies as strictly inside. Used as the safe
		/// fallback for degenerate input.
		/// </summary>
		public static Plane3 EverythingInside => new Plane3(Vector3.Zero, 1f);

		public bool Equals(Plane3 other)
		{
			return Normal.Equals(other.Normal) && Distance == other.Distance;
		}

		public override bool Equals(object obj) => obj is Plane3 other && Equals(other);

		public override int GetHashCode() => Normal.GetHashCode() ^ (Distance.GetHashCode() * 397);

		public override string ToString() => $"Plane3(n:{Normal} d:{Distance})";
	}
}
