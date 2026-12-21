using HereticalSolutions.SpacePartitioning;

using UnityEngine;

namespace HereticalSolutions.Culling.Unity
{
	/// <summary>
	/// Engine-side <see cref="ICullable"/> bound to a GameObject: bounds are
	/// a serialized local-space box placed by the transform (position,
	/// rotation ignored — bounds stay axis-aligned, rotation is folded into
	/// a conservative AABB via the max scale component); the layer mask is
	/// the GameObject's layer.
	/// </summary>
	[AddComponentMenu("HereticalSolutions/Culling/Cullable Proxy")]
	public sealed class CullableProxy : MonoBehaviour, ICullable
	{
		[SerializeField]
		[Tooltip("Local-space center of the bounds box.")]
		private Vector3 localCenter = Vector3.zero;

		[SerializeField]
		[Tooltip("Local-space size of the bounds box (before scale).")]
		private Vector3 localSize = Vector3.one;

		[SerializeField]
		[Tooltip("Per-item max view distance. 0 or negative means unlimited.")]
		private float maxViewDistance;

		/// <summary>Local-space bounds center.</summary>
		public Vector3 LocalCenter
		{
			get => localCenter;
			set => localCenter = value;
		}

		/// <summary>Local-space bounds size.</summary>
		public Vector3 LocalSize
		{
			get => localSize;
			set => localSize = value;
		}

		/// <inheritdoc/>
		public float MaxViewDistance
		{
			get => maxViewDistance;
			set => maxViewDistance = value;
		}

		/// <inheritdoc/>
		public ulong CullingMask => 1UL << gameObject.layer;

		/// <inheritdoc/>
		public AABB3 Bounds
		{
			get
			{
				Vector3 lossy = transform.lossyScale;

				// Conservative under rotation: scale by the largest component
				// and keep the box axis-aligned.
				float scale = Mathf.Max(
					Mathf.Abs(lossy.x),
					Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));

				Vector3 half = new Vector3(
					Mathf.Abs(localSize.x),
					Mathf.Abs(localSize.y),
					Mathf.Abs(localSize.z)) * (scale * 0.5f);

				Vector3 center = transform.TransformPoint(localCenter);

				var min = new System.Numerics.Vector3(
					center.x - half.x, center.y - half.y, center.z - half.z);
				var max = new System.Numerics.Vector3(
					center.x + half.x, center.y + half.y, center.z + half.z);

				return new AABB3(min, max);
			}
		}
	}
}
