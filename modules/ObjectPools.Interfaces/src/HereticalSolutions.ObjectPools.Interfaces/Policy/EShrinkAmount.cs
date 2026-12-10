namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// How many elements a shrink removes.
	/// </summary>
	public enum EShrinkAmount
	{
		/// <summary>Remove a fixed number of elements.</summary>
		REMOVE_FIXED,

		/// <summary>Halve the current capacity.</summary>
		HALVE,

		/// <summary>Shrink down to the minimum capacity.</summary>
		DOWN_TO_MIN
	}
}
