namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// How many elements a pool adds when it grows.
	/// </summary>
	public enum EGrowthRule
	{
		/// <summary>Add exactly one element.</summary>
		ADD_ONE,

		/// <summary>Add a fixed number of elements.</summary>
		ADD_FIXED,

		/// <summary>Double the current capacity.</summary>
		DOUBLE,

		/// <summary>Multiply the current capacity by a factor (≥ 1.0).</summary>
		SCALE_BY,

		/// <summary>Resolve the amount via a custom delegate.</summary>
		CUSTOM
	}
}
