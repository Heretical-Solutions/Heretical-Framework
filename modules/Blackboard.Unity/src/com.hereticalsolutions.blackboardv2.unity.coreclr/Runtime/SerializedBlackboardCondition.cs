using System;

namespace HereticalSolutions.Blackboard.Unity
{
	/// <summary>
	/// One inspector-authored trigger condition: a key, a comparison, and a
	/// serialized expected value. Evaluated against an
	/// <see cref="IBlackboard"/> via <see cref="TryEvaluate"/>.
	/// </summary>
	[Serializable]
	public struct SerializedBlackboardCondition
	{
		public string KeyName;

		public ComparisonOp Comparison;

		public ESerializedBlackboardValueType ValueType;

		public string ExpectedValue;

		/// <summary>
		/// Evaluates the condition. Returns false when the key is missing
		/// or the expected value fails to parse.
		/// </summary>
		public bool TryEvaluate(IBlackboard board)
		{
			if (board == null)
				return false;

			if (string.IsNullOrEmpty(KeyName))
				return false;

			if (Comparison == ComparisonOp.Exists)
				return board.Has(KeyName);

			if (!board.TryGetObject(KeyName, out object current))
				return false;

			var entry = new SerializedBlackboardEntry
			{
				KeyName = KeyName,

				ValueType = ValueType,

				Value = ExpectedValue
			};

			if (!entry.TryParse(out object expected))
				return false;

			return BlackboardComparerRegistry.CompareBoxed(
				ValueType.ToSystemType(),
				current,
				expected,
				Comparison,
				KeyName);
		}
	}
}
