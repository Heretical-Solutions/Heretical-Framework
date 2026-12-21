using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.TwistBoneFollowPassConfig"/>:
	/// helper/twist bone follow weights. Primitive fields only; the
	/// per-bone weight dictionary is packed as parallel arrays:
	/// <see cref="FollowWeightKeys"/>[i] pairs with
	/// <see cref="FollowWeightValues"/>[i]. A <c>null</c> dictionary
	/// crosses as <c>null</c> arrays.
	/// </summary>
	[Serializable]
	public sealed class TwistBoneFollowPassConfigDto
	{
		/// <summary>
		/// Default follow weight for helper bones without a per-bone
		/// entry.
		/// </summary>
		public float DefaultFollowWeight;

		/// <summary>
		/// Target bone ids of the per-bone follow weights; index-aligned
		/// with <see cref="FollowWeightValues"/>.
		/// </summary>
		public string[] FollowWeightKeys;

		/// <summary>
		/// Per-bone follow weights; index-aligned with
		/// <see cref="FollowWeightKeys"/>.
		/// </summary>
		public float[] FollowWeightValues;
	}
}
