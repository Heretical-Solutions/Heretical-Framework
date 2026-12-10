using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// A volume placed in world space: local-to-world transform + shape + payload.
	/// The registry indexes instances by <see cref="GetWorldBounds"/> and orders
	/// point-query results by <see cref="Priority"/>.
	/// </summary>
	public interface IVolumeInstance
	{
		/// <summary>
		/// The shape in this instance's local space. Shared references are allowed
		/// (multiple instances may reference the same shape object); the instance's
		/// transform is applied around it.
		/// </summary>
		IVolume Shape { get; }

		/// <summary>
		/// Optional typed payload. Consumers that know the payload type cast;
		/// null means "no data". The instance does not interpret its payload.
		/// </summary>
		object Payload { get; }

		/// <summary>
		/// Consumer-assigned ordering key. Point queries deliver containing instances
		/// ordered by descending priority. Blending policy is consumer-side.
		/// </summary>
		int Priority { get; }

		/// <summary>
		/// World position of the local origin.
		/// </summary>
		Vector3 Position { get; }

		/// <summary>
		/// World rotation applied to local geometry.
		/// </summary>
		Quaternion Rotation { get; }

		/// <summary>
		/// Non-negative, near-uniform scale applied to local geometry before rotation
		/// and translation. (Local geometry is transformed by rotation and translation
		/// exactly; distance/containment queries divide by the scale. Extreme
		/// non-uniform scale is not modeled exactly in v1.)
		/// </summary>
		float Scale { get; }

		/// <summary>Transforms a world-space point into shape-local space.</summary>
		Vector3 WorldToLocal(Vector3 worldPoint);

		/// <summary>Transforms a shape-local point into world space.</summary>
		Vector3 LocalToWorld(Vector3 localPoint);

		/// <summary>
		/// Exact local containment mapped to world space.
		/// </summary>
		bool ContainsPoint(Vector3 worldPoint);

		/// <summary>
		/// Signed world-space distance to the shape surface (negative inside).
		/// Local signed distance scaled by <see cref="Scale"/>.
		/// </summary>
		float SignedDistanceToPoint(Vector3 worldPoint);

		/// <summary>
		/// World-space axis-aligned bounds of the placed shape (conservative).
		/// Used as the registry's indexing bounds.
		/// </summary>
		AABB3 GetWorldBounds();
	}
}
