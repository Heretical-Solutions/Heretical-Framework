using HereticalSolutions.Allocations;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// Pool sizing for a registered message type.
	/// </summary>
	/// <remarks>
	/// <c>default(MessagePoolConfiguration)</c> is normalized to
	/// <see cref="Default"/> at registration (a configuration with both
	/// amounts unset is treated as "not specified").
	/// </remarks>
	public struct MessagePoolConfiguration
	{
		/// <summary>
		/// How many instances are allocated when the channel is created.
		/// </summary>
		public AllocationDescriptor InitialAllocation;

		/// <summary>
		/// How many instances are allocated each time the pool runs dry.
		/// </summary>
		public AllocationDescriptor AdditionalAllocation;

		private const int DEFAULT_INITIAL_ALLOCATION_AMOUNT = 8;

		private const int DEFAULT_ADDITIONAL_ALLOCATION_AMOUNT = 8;

		/// <summary>
		/// Framework defaults: 8 initial, 8 additional, both
		/// <see cref="EAllocationAmountRule.ADD_PREDEFINED_AMOUNT"/>.
		/// </summary>
		public static MessagePoolConfiguration Default =>
			new MessagePoolConfiguration
			{
				InitialAllocation =
					new AllocationDescriptor
					{
						Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,

						Amount = DEFAULT_INITIAL_ALLOCATION_AMOUNT,
					},

				AdditionalAllocation =
					new AllocationDescriptor
					{
						Rule = EAllocationAmountRule.ADD_PREDEFINED_AMOUNT,

						Amount = DEFAULT_ADDITIONAL_ALLOCATION_AMOUNT,
					},
			};

		/// <summary>
		/// True when both amounts are unset (i.e. <c>default</c> was passed).
		/// </summary>
		internal bool IsUnset =>
			InitialAllocation.Amount == 0
			&& AdditionalAllocation.Amount == 0;

		/// <summary>
		/// Returns <see cref="Default"/> when unset, otherwise this.
		/// </summary>
		internal MessagePoolConfiguration NormalizeOrDefault() =>
			IsUnset
				? Default
				: this;
	}
}
