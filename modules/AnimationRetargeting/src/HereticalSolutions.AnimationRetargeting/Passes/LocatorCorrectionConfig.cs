using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Per-run config for <see cref="LocatorCorrectionPass"/> (serializable
	/// DTO; architecture doc §7: every pass carries a config; §8.1:
	/// re-anchoring rule).
	/// </summary>
	/// <remarks>
	/// The grenade-from-belt case: <see cref="SourceTrackingLocatorId"/> is
	/// the hand/grenade locator on the source rig,
	/// <see cref="TargetLocatorId"/> is the belt pouch on the target rig,
	/// and during the window the effector lands on the belt.
	/// </remarks>
	public sealed class LocatorCorrectionConfig
	{
		/// <summary>
		/// The locator table the pass resolves
		/// <see cref="SourceTrackingLocatorId"/> and
		/// <see cref="TargetLocatorId"/> against.
		/// </summary>
		public LocatorSet Locators;

		/// <summary>
		/// Id of the tracking locator on the SOURCE rig (e.g. the grenade
		/// in the source hand). Evaluated from the source pose per frame
		/// and reported in the metrics (the world gap being corrected).
		/// </summary>
		public string SourceTrackingLocatorId;

		/// <summary>
		/// Id of the locator on the TARGET rig/scene the effector is
		/// re-anchored to (e.g. the belt pouch). Its world position is the
		/// IK goal; its world rotation is the rotation goal when
		/// <see cref="MatchRotation"/> is set.
		/// </summary>
		public string TargetLocatorId;

		/// <summary>
		/// Id of the effector bone on the target skeleton (the bone whose
		/// world position lands on the target locator). Must equal the last
		/// entry of <see cref="ChainBoneIds"/> when set; when
		/// <c>null</c>/empty, the last chain bone is the effector.
		/// </summary>
		public string EffectorBoneId;

		/// <summary>
		/// Ordered IK chain bone ids on the TARGET skeleton, chain root
		/// first, effector last (e.g. (upperArm, lowerArm, hand)). Must be
		/// a contiguous parent-child run (validated like
		/// <see cref="ChainFillPass"/>). The chain's joints are all bones
		/// except the effector; the effector's position is the chain's
		/// end-effector point.
		/// </summary>
		public string[] ChainBoneIds;

		/// <summary>IK solver used for the landing (§7.0 selection).</summary>
		public EChainSolver Solver = EChainSolver.Auto;

		/// <summary>
		/// Optional static world-space pole hint biasing the interior joint
		/// (elbow/knee direction) when the chain is a limb.
		/// </summary>
		public Vector3? PolePosition;

		/// <summary>Correction window start, in seconds.</summary>
		public float Start;

		/// <summary>Correction window end, in seconds.</summary>
		public float End;

		/// <summary>
		/// Blend time in seconds: the correction envelope ramps 0→1 over
		/// [<see cref="Start"/>−Blend, <see cref="Start"/>] and 1→0 over
		/// [<see cref="End"/>, <see cref="End"/>+Blend] (smoothstep);
		/// outside the blended range the FK result is untouched. Default
		/// 0.1; ≤ 0 = hard cut.
		/// </summary>
		public float Blend = 0.1f;

		/// <summary>
		/// When <c>true</c>, the effector bone's world rotation is
		/// additionally landed on the target locator's world rotation (the
		/// solver's rotation-goal step drives the last chain joint so the
		/// effector frame matches).
		/// </summary>
		public bool MatchRotation;
	}
}
