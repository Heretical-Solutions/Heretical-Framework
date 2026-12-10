using System;

namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// Extension methods for resolving allocation amounts from an
	/// <see cref="AllocationDescriptor"/>.
	/// Invalid rule/context combinations throw instead of returning a sentinel
	/// value, so misconfiguration fails fast at the resolution site with a
	/// descriptive message.
	/// </summary>
	public static class AllocationDescriptorExtensions
	{
		/// <summary>
		/// Resolves how many instances to allocate during the initial
		/// (first) allocation.
		/// </summary>
		/// <param name="descriptor">The allocation descriptor.</param>
		/// <returns>The amount of instances to allocate.</returns>
		/// <exception cref="ArgumentException">
		/// Thrown when the rule is invalid for the initial allocation
		/// (<see cref="EAllocationAmountRule.DOUBLE_AMOUNT"/>), when a predefined
		/// amount is negative, or when the rule is unknown.
		/// </exception>
		public static int ResolveInitialAmount(
			this AllocationDescriptor descriptor)
		{
			switch (descriptor.Rule)
			{
				case EAllocationAmountRule.ZERO:
					return 0;

				case EAllocationAmountRule.ADD_ONE:
					return 1;

				case EAllocationAmountRule.ADD_PREDEFINED_AMOUNT:
					if (descriptor.Amount < 0)
					{
						throw new ArgumentException(
							$"Invalid initial allocation descriptor: " +
							$"{nameof(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT)} " +
							$"requires a non-negative amount, " +
							$"but was {descriptor.Amount}");
					}

					return descriptor.Amount;

				case EAllocationAmountRule.DOUBLE_AMOUNT:
					throw new ArgumentException(
						$"Invalid initial allocation rule: " +
						$"{nameof(EAllocationAmountRule.DOUBLE_AMOUNT)} " +
						$"is only valid for additional allocations " +
						$"(there is no existing amount to double)");

				default:
					throw new ArgumentException(
						$"Unknown initial allocation rule: " +
						$"{descriptor.Rule}");
			}
		}

		/// <summary>
		/// Resolves how many instances to allocate during an additional
		/// allocation (resize), given the current capacity.
		/// </summary>
		/// <param name="descriptor">The allocation descriptor.</param>
		/// <param name="currentCapacity">
		/// The amount of instances currently allocated. Must be non-negative.
		/// </param>
		/// <returns>The amount of new instances to allocate.</returns>
		/// <exception cref="ArgumentOutOfRangeException">
		/// Thrown when <paramref name="currentCapacity"/> is negative, or when
		/// the rule is <see cref="EAllocationAmountRule.DOUBLE_AMOUNT"/> and
		/// <paramref name="currentCapacity"/> is zero (a zero-capacity container
		/// can never grow by doubling).
		/// </exception>
		/// <exception cref="ArgumentException">
		/// Thrown when the rule is invalid for an additional allocation
		/// (<see cref="EAllocationAmountRule.ZERO"/>), when a predefined amount
		/// is not positive, or when the rule is unknown.
		/// </exception>
		public static int ResolveAdditionalAmount(
			this AllocationDescriptor descriptor,
			int currentCapacity)
		{
			if (currentCapacity < 0)
			{
				throw new ArgumentOutOfRangeException(
					nameof(currentCapacity),
					currentCapacity,
					$"Current capacity must be non-negative");
			}

			switch (descriptor.Rule)
			{
				case EAllocationAmountRule.ADD_ONE:
					return 1;

				case EAllocationAmountRule.DOUBLE_AMOUNT:
					if (currentCapacity == 0)
					{
						throw new ArgumentOutOfRangeException(
							nameof(currentCapacity),
							currentCapacity,
							$"Invalid additional allocation: " +
							$"{nameof(EAllocationAmountRule.DOUBLE_AMOUNT)} " +
							$"cannot grow a zero-capacity container " +
							$"(doubling zero yields zero)");
					}

					// Double the total capacity: adding currentCapacity
					// yields currentCapacity * 2 in total.
					return currentCapacity;

				case EAllocationAmountRule.ADD_PREDEFINED_AMOUNT:
					if (descriptor.Amount <= 0)
					{
						throw new ArgumentException(
							$"Invalid additional allocation descriptor: " +
							$"{nameof(EAllocationAmountRule.ADD_PREDEFINED_AMOUNT)} " +
							$"requires a positive amount, " +
							$"but was {descriptor.Amount}");
					}

					return descriptor.Amount;

				case EAllocationAmountRule.ZERO:
					throw new ArgumentException(
						$"Invalid additional allocation rule: " +
						$"{nameof(EAllocationAmountRule.ZERO)} " +
						$"(a resize by zero is a configuration error)");

				default:
					throw new ArgumentException(
						$"Unknown additional allocation rule: " +
						$"{descriptor.Rule}");
			}
		}
	}
}
