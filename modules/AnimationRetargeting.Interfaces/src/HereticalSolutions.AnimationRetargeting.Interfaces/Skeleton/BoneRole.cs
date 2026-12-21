namespace HereticalSolutions.AnimationRetargeting.Skeleton
{
	/// <summary>
	/// Semantic role of a skeleton bone.
	/// </summary>
	/// <remarks>
	/// Roles drive retargeting decisions (which bones transfer rotation,
	/// which are tracked as IK targets, which are pure attachment points).
	/// The additive-pose concept is deliberately absent: additive is a bake
	/// mode, not a bone role.
	/// </remarks>
	public enum BoneRole
	{
		/// <summary>A bone that deforms skinned geometry.</summary>
		Deforming,

		/// <summary>A named attachment point (no skinning contribution).</summary>
		Locator,

		/// <summary>A bone consumed as an IK effector/target.</summary>
		IkTarget,

		/// <summary>A helper bone (twist roll-offs, corrective drivers).</summary>
		Helper
	}
}
