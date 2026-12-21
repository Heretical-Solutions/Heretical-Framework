using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// One foot's plant definition for <see cref="FootPlantPass"/>
	/// (serializable DTO).
	/// </summary>
	public sealed class FootPlantConfig
	{
		/// <summary>
		/// Label of the foot (metric prefix, e.g. <c>"LeftFoot"</c> →
		/// <c>foot.LeftFoot.Skate</c>).
		/// </summary>
		public string FootId;

		/// <summary>
		/// Bone id of the foot on the SOURCE skeleton; its world track
		/// drives contact detection.
		/// </summary>
		public string SourceFootBoneId;

		/// <summary>
		/// Ordered IK chain bone ids of the leg on the TARGET skeleton,
		/// chain root first, foot last (e.g. (upperLeg, lowerLeg, foot)); a
		/// contiguous parent-child run. The chain's joints are all bones
		/// except the foot; the foot bone's position is the chain's
		/// end-effector point (use a foot bone at sole level, or accept the
		/// ankle-height offset).
		/// </summary>
		public string[] ChainBoneIds;

		/// <summary>IK solver for the leg chain (§7.0 selection).</summary>
		public EChainSolver Solver = EChainSolver.Auto;

		/// <summary>
		/// Optional static world-space pole hint biasing the knee
		/// direction.
		/// </summary>
		public Vector3? PolePosition;
	}
}
