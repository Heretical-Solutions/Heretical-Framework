using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.LocatorCorrectionConfig"/>:
	/// a timed re-anchoring of a target effector onto a target locator.
	/// Primitive fields only; <see cref="Solver"/> is a string (ordinal,
	/// case-sensitive — see <see cref="ChainMappingDto.Solver"/>);
	/// <see cref="PolePosition"/> is a flat float array (stride 3) or
	/// <c>null</c> when unset.
	/// </summary>
	[Serializable]
	public sealed class LocatorCorrectionConfigDto
	{
		/// <summary>The locator table the pass resolves ids against.</summary>
		public LocatorSetDto Locators;

		/// <summary>Id of the tracking locator on the source rig.</summary>
		public string SourceTrackingLocatorId;

		/// <summary>
		/// Id of the locator on the target rig/scene the effector is
		/// re-anchored to.
		/// </summary>
		public string TargetLocatorId;

		/// <summary>
		/// Id of the effector bone on the target skeleton;
		/// <c>null</c>/empty = the last chain bone.
		/// </summary>
		public string EffectorBoneId;

		/// <summary>
		/// Ordered IK chain bone ids on the target skeleton, chain root
		/// first, effector last.
		/// </summary>
		public string[] ChainBoneIds;

		/// <summary>IK solver used for the landing (ordinal, case-sensitive).</summary>
		public string Solver;

		/// <summary>
		/// Optional static world-space pole hint (stride 3: x, y, z);
		/// <c>null</c> when unset.
		/// </summary>
		public float[] PolePosition;

		/// <summary>Correction window start, in seconds.</summary>
		public float Start;

		/// <summary>Correction window end, in seconds.</summary>
		public float End;

		/// <summary>Blend time in seconds at both window edges.</summary>
		public float Blend;

		/// <summary>
		/// Whether the effector's world rotation is additionally landed on
		/// the target locator's world rotation.
		/// </summary>
		public bool MatchRotation;
	}
}
