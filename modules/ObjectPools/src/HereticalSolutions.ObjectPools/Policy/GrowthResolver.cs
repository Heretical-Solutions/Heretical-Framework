namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Resolves a <see cref="GrowthRule"/> to a concrete additional-element count,
	/// clamped to the pool's maximum capacity.
	/// </summary>
	public static class GrowthResolver
	{
		/// <summary>
		/// Resolves how many elements to add.
		/// </summary>
		/// <param name="growth">The growth rule.</param>
		/// <param name="currentCapacity">The pool's current capacity.</param>
		/// <param name="maxCapacity">The pool's maximum capacity (null = unbounded).</param>
		/// <returns>The number of elements to add (≥ 0, clamped to capacity).</returns>
		public static int Resolve(
			GrowthRule growth,
			int currentCapacity,
			int? maxCapacity)
		{
			int amount;

			switch (growth.Rule)
			{
				case EGrowthRule.ADD_ONE:
					amount = 1;
					break;

				case EGrowthRule.ADD_FIXED:
					amount = growth.FixedAmount;
					break;

				case EGrowthRule.DOUBLE:
					amount = currentCapacity > 0 ? currentCapacity : 1;
					break;

				case EGrowthRule.SCALE_BY:
					amount = currentCapacity > 0
						? (int)(currentCapacity * growth.Factor) - currentCapacity
						: 1;
					if (amount < 1)
						amount = 1;
					break;

				case EGrowthRule.CUSTOM:
					amount = growth.CustomResolver(currentCapacity);
					break;

				default:
					amount = 1;
					break;
			}

			if (amount < 0)
				amount = 0;

			if (maxCapacity.HasValue)
			{
				int headroom = maxCapacity.Value - currentCapacity;

				if (amount > headroom)
					amount = headroom < 0 ? 0 : headroom;
			}

			return amount;
		}
	}
}
