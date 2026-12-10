namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Comparison operations. Less/Greater are strict; the *OrEqual
	/// variants are explicit rather than derived by boolean negation.
	/// </summary>
	public enum ComparisonOp
	{
		Exists,

		Equals,
		NotEquals,

		Less,
		LessOrEqual,

		Greater,
		GreaterOrEqual
	}
}
