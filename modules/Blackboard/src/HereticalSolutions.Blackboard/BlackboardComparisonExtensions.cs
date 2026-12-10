using System;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Compares the value stored under a key with an expected value using
	/// the comparer registered for the value type. This is the runtime
	/// heart of trigger conditions.
	/// </summary>
	public static class BlackboardComparisonExtensions
	{
		public static bool Compare<T>(
			this IBlackboard board,
			BlackboardKey<T> key,
			T expected,
			ComparisonOp op)
		{
			if (op == ComparisonOp.Exists)
				return board.Has(key);

			if (!board.TryGet(key, out T current))
				return false;

			return BlackboardComparerRegistry.Compare(
				current,
				expected,
				op,
				key.Name);
		}
	}
}
