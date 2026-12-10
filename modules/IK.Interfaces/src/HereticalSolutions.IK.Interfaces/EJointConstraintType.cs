namespace HereticalSolutions.IK
{
	/// <summary>
	/// The kind of motion restriction applied to a joint.
	/// </summary>
	public enum EJointConstraintType
	{
		/// <summary>
		/// No restriction — the joint may rotate freely (3 degrees of freedom).
		/// </summary>
		None,

		/// <summary>
		/// Rotation is allowed only about a single axis defined in the joint's
		/// rest-pose local frame (1 degree of freedom), clamped to an angle range.
		/// </summary>
		Hinge,

		/// <summary>
		/// Rotation is limited to an elliptical swing cone around the bone axis
		/// plus a twist range around the bone axis (3 restricted degrees of
		/// freedom). Enforced via swing-twist decomposition.
		/// </summary>
		BallAndSocket
	}
}
