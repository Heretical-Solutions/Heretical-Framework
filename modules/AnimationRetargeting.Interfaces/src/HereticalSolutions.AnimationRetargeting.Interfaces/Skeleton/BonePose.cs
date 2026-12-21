using System.Numerics;

namespace HereticalSolutions.AnimationRetargeting.Skeleton
{
	/// <summary>
	/// Local-space pose of one bone (position / rotation / scale).
	/// </summary>
	public struct BonePose
	{
		/// <summary>Local-space position.</summary>
		public Vector3 LocalPosition;

		/// <summary>Local-space rotation.</summary>
		public Quaternion LocalRotation;

		/// <summary>Local-space scale.</summary>
		public Vector3 LocalScale;

		/// <summary>
		/// A default pose: identity rotation, unit scale, zero position.
		/// </summary>
		public static BonePose Default
		{
			get
			{
				return new BonePose
				{
					LocalPosition = Vector3.Zero,
					LocalRotation = Quaternion.Identity,
					LocalScale = Vector3.One
				};
			}
		}
	}
}
