using System;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Evaluates shrink triggers and computes how many elements to evict. Cold-path
	/// only (called after a push or on an idle tick, never on pop).
	/// </summary>
	public static class ShrinkEvaluator
	{
		/// <summary>
		/// Returns true if a push-triggered shrink should fire.
		/// </summary>
		public static bool ShouldShrinkOnPush(
			in PoolPolicy policy,
			int availableCount,
			int capacity)
		{
			if (policy.ShrinkTrigger != EShrinkTrigger.ON_PUSH_RATIO)
				return false;

			if (capacity <= 0)
				return false;

			float ratio = (float)availableCount / capacity;

			return ratio > policy.ShrinkRatio;
		}

		/// <summary>
		/// Computes how many elements to evict, clamped so the result never drops
		/// below the policy's minimum capacity.
		/// </summary>
		public static int ResolveEvictionCount(
			in PoolPolicy policy,
			int availableCount,
			int capacity)
		{
			int target;

			switch (policy.ShrinkAmount)
			{
				case EShrinkAmount.REMOVE_FIXED:
					target = capacity - policy.ShrinkFixedAmount;
					break;

				case EShrinkAmount.HALVE:
					target = capacity / 2;
					break;

				case EShrinkAmount.DOWN_TO_MIN:
				default:
					target = policy.MinCapacity;
					break;
			}

			if (target < policy.MinCapacity)
				target = policy.MinCapacity;

			int evict = capacity - target;

			// Can only evict elements that are actually available.
			if (evict > availableCount)
				evict = availableCount;

			return evict < 0 ? 0 : evict;
		}
	}
}
