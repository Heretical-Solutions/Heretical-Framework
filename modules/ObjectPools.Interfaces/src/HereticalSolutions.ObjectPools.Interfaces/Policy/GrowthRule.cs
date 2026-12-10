using System;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// An immutable growth rule: how many elements to add when a pool expands.
	/// Wraps <see cref="EGrowthRule"/> plus its parameter (fixed amount, scale
	/// factor, or custom delegate) in a single copyable value.
	/// </summary>
	public readonly struct GrowthRule
	{
		/// <summary>The rule kind.</summary>
		public readonly EGrowthRule Rule;

		/// <summary>Fixed amount (for <see cref="EGrowthRule.ADD_FIXED"/>).</summary>
		public readonly int FixedAmount;

		/// <summary>Scale factor (for <see cref="EGrowthRule.SCALE_BY"/>).</summary>
		public readonly float Factor;

		/// <summary>Custom resolver (for <see cref="EGrowthRule.CUSTOM"/>).</summary>
		public readonly Func<int, int> CustomResolver;

		private GrowthRule(
			EGrowthRule rule,
			int fixedAmount,
			float factor,
			Func<int, int> customResolver)
		{
			Rule = rule;
			FixedAmount = fixedAmount;
			Factor = factor;
			CustomResolver = customResolver;
		}

		/// <summary>Grow by exactly one element.</summary>
		public static GrowthRule AddOne()
			=> new GrowthRule(EGrowthRule.ADD_ONE, 1, 1f, null);

		/// <summary>Grow by a fixed number of elements.</summary>
		public static GrowthRule Fixed(
			int amount)
			=> new GrowthRule(EGrowthRule.ADD_FIXED, amount, 1f, null);

		/// <summary>Double the current capacity.</summary>
		public static GrowthRule Double()
			=> new GrowthRule(EGrowthRule.DOUBLE, 0, 2f, null);

		/// <summary>Multiply the current capacity by <paramref name="factor"/> (≥ 1.0).</summary>
		public static GrowthRule ScaleBy(
			float factor)
			=> new GrowthRule(EGrowthRule.SCALE_BY, 0, factor, null);

		/// <summary>Resolve the growth amount via a custom delegate.</summary>
		public static GrowthRule Custom(
			Func<int, int> resolver)
			=> new GrowthRule(EGrowthRule.CUSTOM, 0, 1f, resolver);
	}
}
