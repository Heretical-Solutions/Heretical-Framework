namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// Specifies the allocation amount rules for an allocation context.
	/// </summary>
	public enum EAllocationAmountRule
	{
		/// <summary>
		/// Allocates zero amount.
		/// Valid for initial allocations only.
		/// </summary>
		ZERO,

		/// <summary>
		/// Allocates an amount by adding one.
		/// </summary>
		ADD_ONE,

		/// <summary>
		/// Allocates an amount equal to the current capacity,
		/// doubling the total capacity (e.g. 8 becomes 16).
		/// Valid for additional allocations only.
		/// </summary>
		DOUBLE_AMOUNT,

		/// <summary>
		/// Allocates a predefined amount.
		/// </summary>
		ADD_PREDEFINED_AMOUNT
	}
}
