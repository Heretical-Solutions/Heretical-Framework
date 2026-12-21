using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.GripAlignmentConfig"/>:
	/// two-point weapon alignment (stock→shoulder, hands→grips).
	/// Primitive fields only; solver fields are strings (ordinal,
	/// case-sensitive — see <see cref="ChainMappingDto.Solver"/>); axis
	/// and pole fields are flat float arrays (stride 3), poles
	/// <c>null</c> when unset.
	/// </summary>
	[Serializable]
	public sealed class GripAlignmentConfigDto
	{
		/// <summary>The locator table the pass resolves ids against.</summary>
		public LocatorSetDto Locators;

		/// <summary>Id of the weapon's stock locator (dynamic).</summary>
		public string StockLocatorId;

		/// <summary>Id of the weapon's grip locator (right hand target).</summary>
		public string GripLocatorId;

		/// <summary>
		/// Id of the weapon's fore-grip locator (left hand target).
		/// </summary>
		public string ForeGripLocatorId;

		/// <summary>Id of the target rig's shoulder pocket locator.</summary>
		public string ShoulderPocketLocatorId;

		/// <summary>
		/// Whether the weapon is rigidly aligned onto the shoulder pocket
		/// before the hand solves.
		/// </summary>
		public bool AlignWeaponToShoulder;

		/// <summary>The weapon's forward axis in stock space (stride 3).</summary>
		public float[] WeaponForwardAxis;

		/// <summary>The weapon's up axis in stock space (stride 3).</summary>
		public float[] WeaponUpAxis;

		/// <summary>Ordered right arm IK chain bone ids on the target skeleton.</summary>
		public string[] RightArmChainBoneIds;

		/// <summary>Ordered left arm IK chain bone ids on the target skeleton.</summary>
		public string[] LeftArmChainBoneIds;

		/// <summary>IK solver for the right arm chain (ordinal, case-sensitive).</summary>
		public string RightArmSolver;

		/// <summary>IK solver for the left arm chain (ordinal, case-sensitive).</summary>
		public string LeftArmSolver;

		/// <summary>
		/// Optional static world-space pole hint for the right arm
		/// (stride 3); <c>null</c> when unset.
		/// </summary>
		public float[] RightArmPole;

		/// <summary>
		/// Optional static world-space pole hint for the left arm
		/// (stride 3); <c>null</c> when unset.
		/// </summary>
		public float[] LeftArmPole;

		/// <summary>Enables the right hand → grip solve.</summary>
		public bool AlignRightHand;

		/// <summary>Enables the left hand → fore-grip solve.</summary>
		public bool AlignLeftHand;

		/// <summary>
		/// Blend weight (0..1) of the end-effector rotation goal for both
		/// hands.
		/// </summary>
		public float RotationWeight;

		/// <summary>Alignment window start, in seconds.</summary>
		public float Start;

		/// <summary>Alignment window end, in seconds.</summary>
		public float End;

		/// <summary>Blend time in seconds at both window edges.</summary>
		public float Blend;

		/// <summary>
		/// How much the shoulder compensates when reach is short (0..1).
		/// </summary>
		public float ShoulderAssist;
	}
}
