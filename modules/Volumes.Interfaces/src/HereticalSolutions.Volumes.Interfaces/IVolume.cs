using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// A bounded region of 3D world space. Pure math: no transform, no payload, no identity.
	/// Distances are signed: negative inside, zero on the boundary, positive outside.
	/// </summary>
	public interface IVolume
	{
		/// <summary>
		/// Conservative world-space axis-aligned bounds of the shape.
		/// Must contain every point for which <see cref="ContainsPoint"/> is true.
		/// </summary>
		AABB3 Bounds { get; }

		/// <summary>
		/// True if the point is inside or on the boundary of the volume.
		/// </summary>
		bool ContainsPoint(Vector3 point);

		/// <summary>
		/// Signed distance to the volume surface: negative inside, zero on the boundary,
		/// positive outside. Used as blending currency by consumers; approximations are
		/// documented per shape where exact closest-point math is impractical.
		/// </summary>
		float SignedDistanceToPoint(Vector3 point);

		/// <summary>
		/// Classifies an axis-aligned box against the volume.
		/// <see cref="EVolumeClassification.Inside"/> means every point of the box is inside
		/// the volume; <see cref="EVolumeClassification.Outside"/> means no point of the box
		/// is inside. May conservatively report <see cref="EVolumeClassification.Intersecting"/>
		/// where an exact answer is impractical (documented per shape).
		/// </summary>
		EVolumeClassification Classify(in AABB3 bounds);
	}
}
