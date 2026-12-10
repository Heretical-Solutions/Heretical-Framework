namespace HereticalSolutions.Collections.Unmanaged
{
	/// <summary>
	/// Specifies the status of an allocation.
	/// </summary>
	/// <remarks>
	/// A two-state marker used by unmanaged allocation descriptors: a slot is
	/// either <see cref="FREE"/> and available for use, or <see cref="USED"/>.
	/// Values are 0 and 1 respectively.
	/// </remarks>
	public enum EAllocationStatus
	{
		/// <summary>
		/// Indicates that the allocation is free and available for use.
		/// </summary>
		FREE,

		/// <summary>
		/// Indicates that the allocation is currently being used.
		/// </summary>
		USED
	}
}
