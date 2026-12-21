namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Per-run config for <see cref="TwistBoneFollowPass"/> (serializable
	/// DTO; architecture doc §7: every pass carries a config).
	/// </summary>
	public sealed class TwistBoneFollowPassConfig
	{
		/// <summary>
		/// Default follow weight for helper bones without a per-bone entry
		/// in <see cref="FollowWeightByBoneId"/>. Default 0.5.
		/// </summary>
		public float DefaultFollowWeight = 0.5f;

		/// <summary>
		/// Optional per-bone follow weights, keyed by target bone id;
		/// override <see cref="DefaultFollowWeight"/>.
		/// </summary>
		public System.Collections.Generic.Dictionary<string, float> FollowWeightByBoneId;

		/// <summary>
		/// Resolves the follow weight for one target bone.
		/// </summary>
		public float GetFollowWeight(string boneId)
		{
			if (FollowWeightByBoneId != null
				&& boneId != null
				&& FollowWeightByBoneId.TryGetValue(boneId, out float weight))
			{
				return weight;
			}

			return DefaultFollowWeight;
		}
	}
}
