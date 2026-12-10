using System;

namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// A struct describing how many instances to allocate (create).
	/// When used in the "additional allocations" role, it may specify how many
	/// instances to allocate additionally compared to how many are allocated
	/// right now.
	/// </summary>
	[Serializable]
	public struct AllocationDescriptor
	{
		/// <summary>
		/// The allocation amount rule.
		/// </summary>
		public EAllocationAmountRule Rule;

		/// <summary>
		/// The amount to allocate. Only used when
		/// <see cref="Rule"/> is <see cref="EAllocationAmountRule.ADD_PREDEFINED_AMOUNT"/>.
		/// </summary>
		public int Amount;
	}
}
