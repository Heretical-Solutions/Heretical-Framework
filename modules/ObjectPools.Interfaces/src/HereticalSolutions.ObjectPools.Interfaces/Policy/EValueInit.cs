namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// When a lease's value is allocated (lease pools only).
	/// </summary>
	public enum EValueInit
	{
		/// <summary>Allocate the value during population.</summary>
		EAGER,

		/// <summary>Allocate the value on first pop.</summary>
		LAZY
	}
}
