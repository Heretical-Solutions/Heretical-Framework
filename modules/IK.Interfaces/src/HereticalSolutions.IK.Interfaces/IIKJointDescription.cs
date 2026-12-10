namespace HereticalSolutions.IK
{
	/// <summary>
	/// Static, per-joint authoring data used to build a chain state.
	/// </summary>
	public interface IIKJointDescription
	{
		/// <summary>
		/// Bone length (distance to the child joint). Non-negative.
		/// </summary>
		float Length { get; }

		/// <summary>
		/// The joint's motion restriction.
		/// </summary>
		IKJointConstraint Constraint { get; }
	}
}
