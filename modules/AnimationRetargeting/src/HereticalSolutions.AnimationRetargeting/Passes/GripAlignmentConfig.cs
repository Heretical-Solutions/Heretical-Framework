using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Per-run config for <see cref="GripAlignmentPass"/> (serializable
	/// DTO; architecture doc §8.2: two-point weapon alignment —
	/// stock→shoulder, hands→grips).
	/// </summary>
	public sealed class GripAlignmentConfig
	{
		/// <summary>
		/// The locator table the pass resolves the weapon locators
		/// (<see cref="StockLocatorId"/>, <see cref="GripLocatorId"/>,
		/// <see cref="ForeGripLocatorId"/>) and the body locator
		/// (<see cref="ShoulderPocketLocatorId"/>) against.
		/// </summary>
		public LocatorSet Locators;

		/// <summary>Id of the weapon's stock locator (dynamic).</summary>
		public string StockLocatorId = "Stock";

		/// <summary>
		/// Id of the weapon's grip locator (dynamic) — the RIGHT hand's
		/// target.
		/// </summary>
		public string GripLocatorId = "Grip";

		/// <summary>
		/// Id of the weapon's fore-grip locator (dynamic) — the LEFT hand's
		/// target.
		/// </summary>
		public string ForeGripLocatorId = "ForeGrip";

		/// <summary>
		/// Id of the target rig's shoulder pocket locator (bone-attached or
		/// static) the weapon's stock is aligned onto.
		/// </summary>
		public string ShoulderPocketLocatorId = "ShoulderPocket";

		/// <summary>
		/// When <c>true</c> (default) and the stock locator is dynamic, the
		/// weapon is rigidly rotated/translated per frame so the stock lands
		/// on the shoulder pocket (<see cref="WeaponForwardAxis"/> /
		/// <see cref="WeaponUpAxis"/> aligned onto the pocket frame's
		/// forward/up), and the adjusted weapon locator transforms are
		/// recorded into <see cref="PassContext.DynamicOverrides"/> for the
		/// hand solves.
		/// </summary>
		public bool AlignWeaponToShoulder = true;

		/// <summary>
		/// The weapon's forward axis in weapon (stock locator) space;
		/// aligned onto the shoulder pocket's forward (+Z). Default +Z.
		/// </summary>
		public Vector3 WeaponForwardAxis = Vector3.UnitZ;

		/// <summary>
		/// The weapon's up axis in weapon (stock locator) space; aligned
		/// onto the shoulder pocket's up (+Y). Default +Y.
		/// </summary>
		public Vector3 WeaponUpAxis = Vector3.UnitY;

		/// <summary>
		/// Ordered IK chain bone ids of the RIGHT arm on the TARGET
		/// skeleton, chain root first, hand last (e.g. (upperArm, lowerArm,
		/// hand)); a contiguous parent-child run. <c>null</c>/&lt;2 entries
		/// disables the right hand solve.
		/// </summary>
		public string[] RightArmChainBoneIds;

		/// <summary>
		/// Ordered IK chain bone ids of the LEFT arm on the TARGET skeleton
		/// (same shape as <see cref="RightArmChainBoneIds"/>).
		/// </summary>
		public string[] LeftArmChainBoneIds;

		/// <summary>IK solver for the right arm chain (§7.0 selection).</summary>
		public EChainSolver RightArmSolver = EChainSolver.Auto;

		/// <summary>IK solver for the left arm chain (§7.0 selection).</summary>
		public EChainSolver LeftArmSolver = EChainSolver.Auto;

		/// <summary>Optional static world-space pole hint for the right arm.</summary>
		public Vector3? RightArmPole;

		/// <summary>Optional static world-space pole hint for the left arm.</summary>
		public Vector3? LeftArmPole;

		/// <summary>Enables the right hand → grip solve. Default true.</summary>
		public bool AlignRightHand = true;

		/// <summary>Enables the left hand → fore-grip solve. Default true.</summary>
		public bool AlignLeftHand = true;

		/// <summary>
		/// Blend weight (0..1) of the end-effector rotation goal for both
		/// hands: the hand's world rotation is landed on the grip locator's
		/// world rotation with this weight (0 = position-only, the default;
		/// note a high weight may trade off position accuracy on short
		/// chains — see <see cref="IK.IKGoal.RotationWeight"/>).
		/// </summary>
		public float RotationWeight;

		/// <summary>Alignment window start, in seconds.</summary>
		public float Start;

		/// <summary>
		/// Alignment window end, in seconds. Default
		/// <see cref="float.MaxValue"/> (no end — the alignment holds for
		/// the whole track once entered).
		/// </summary>
		public float End = float.MaxValue;

		/// <summary>
		/// Blend time in seconds at both window edges (smoothstep; the same
		/// envelope semantics as <see cref="LocatorCorrectionPass"/>).
		/// Default 0.1; ≤ 0 = hard cut.
		/// </summary>
		public float Blend = 0.1f;

		/// <summary>
		/// How much the shoulder compensates when reach is short (0..1;
		/// default 0 — off). Semantics: the post-IK residual error (effector
		/// to goal distance remaining after the solve) is partially pushed
		/// up-chain by nudging the shoulder bone's local rotation toward the
		/// goal by this factor. The "shoulder bone" is the chain root's
		/// parent (e.g. the clavicle of an arm chain rooted at the upper
		/// arm): it is rotated by Slerp(identity, FromTo(effector−shoulder,
		/// goal−shoulder), ShoulderAssist) in world space, so the whole arm
		/// assembly swings toward the unreachable goal. Only applied inside
		/// the full window (envelope 1) when the residual exceeds the solve
		/// tolerance.
		/// </summary>
		public float ShoulderAssist;
	}
}
