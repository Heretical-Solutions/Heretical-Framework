using System;
using System.Collections.Generic;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Registry of per-type comparers. Adding support for a new value type
	/// is a registration, not an edit to a central switch.
	/// </summary>
	public static class BlackboardComparerRegistry
	{
		private static readonly object gate = new object();

		private static readonly Dictionary<Type, object> comparers
			= new Dictionary<Type, object>();

		private static readonly Dictionary<Type, Func<object, object, ComparisonOp, bool>> boxedComparers
			= new Dictionary<Type, Func<object, object, ComparisonOp, bool>>();

		static BlackboardComparerRegistry()
		{
			RegisterBuiltIns();
		}

		public static void Register<T>(IBlackboardComparer<T> comparer)
		{
			if (comparer == null)
				throw new ArgumentNullException(nameof(comparer));

			lock (gate)
			{
				comparers[typeof(T)] = comparer;

				boxedComparers[typeof(T)] = (current, expected, op)
					=> comparer.Compare((T)current, (T)expected, op);
			}
		}

		private static bool TryGetBoxed(
			Type valueType,
			out Func<object, object, ComparisonOp, bool> comparer)
		{
			lock (gate)
			{
				return boxedComparers.TryGetValue(valueType, out comparer);
			}
		}

		public static bool TryGet<T>(out IBlackboardComparer<T> comparer)
		{
			lock (gate)
			{
				if (comparers.TryGetValue(typeof(T), out var raw))
				{
					comparer = (IBlackboardComparer<T>)raw;

					return true;
				}
			}

			comparer = null;

			return false;
		}

		/// <summary>
		/// Compares two boxed values of type <paramref name="valueType"/>.
		/// Cold path used by data-driven conditions (inspector-authored
		/// triggers, network messages). Throws <see cref="BlackboardException"/>
		/// on missing comparer or type mismatch.
		/// </summary>
		public static bool CompareBoxed(
			Type valueType,
			object current,
			object expected,
			ComparisonOp op,
			string keyName)
		{
			if (!TryGetBoxed(valueType, out var comparer))
			{
				throw new BlackboardException(
					keyName,
					op.ToString(),
					$"no comparer registered for type {valueType.Name}.");
			}

			try
			{
				return comparer(current, expected, op);
			}
			catch (NotSupportedException exception)
			{
				throw new BlackboardException(
					keyName,
					op.ToString(),
					exception.Message);
			}
			catch (InvalidCastException)
			{
				throw new BlackboardException(
					keyName,
					op.ToString(),
					$"value type mismatch for {valueType.Name}.");
			}
		}

		/// <summary>
		/// Compares two values of type <typeparamref name="T"/>. Throws
		/// <see cref="BlackboardException"/> if no comparer is registered
		/// or the operation is unsupported for the type.
		/// </summary>
		public static bool Compare<T>(
			T current,
			T expected,
			ComparisonOp op,
			string keyName)
		{
			if (!TryGet<T>(out var comparer))
			{
				throw new BlackboardException(
					keyName,
					op.ToString(),
					$"no comparer registered for type {typeof(T).Name}.");
			}

			try
			{
				return comparer.Compare(current, expected, op);
			}
			catch (NotSupportedException exception)
			{
				throw new BlackboardException(
					keyName,
					op.ToString(),
					exception.Message);
			}
		}

		private static void RegisterBuiltIns()
		{
			Register<int>(new IntComparer());
			Register<float>(new FloatComparer());
			Register<double>(new DoubleComparer());
			Register<bool>(new BoolComparer());
			Register<string>(new StringComparer());
		}

		private static bool CheckOp(
			bool equalitySupported,
			bool orderingSupported,
			ComparisonOp op,
			string typeName)
		{
			switch (op)
			{
				case ComparisonOp.Exists:
					return true;

				case ComparisonOp.Equals:
				case ComparisonOp.NotEquals:
					if (!equalitySupported)
						throw new NotSupportedException(
							$"type {typeName} does not support equality comparison.");

					return false;

				default:
					if (!orderingSupported)
						throw new NotSupportedException(
							$"type {typeName} does not support ordered comparison ({op}).");

					return false;
			}
		}

		private sealed class IntComparer : IBlackboardComparer<int>
		{
			public bool Compare(int current, int expected, ComparisonOp op)
			{
				switch (op)
				{
					case ComparisonOp.Exists: return true;
					case ComparisonOp.Equals: return current == expected;
					case ComparisonOp.NotEquals: return current != expected;
					case ComparisonOp.Less: return current < expected;
					case ComparisonOp.LessOrEqual: return current <= expected;
					case ComparisonOp.Greater: return current > expected;
					case ComparisonOp.GreaterOrEqual: return current >= expected;
					default: throw new NotSupportedException($"unknown op {op}.");
				}
			}
		}

		private sealed class FloatComparer : IBlackboardComparer<float>
		{
			public bool Compare(float current, float expected, ComparisonOp op)
			{
				switch (op)
				{
					case ComparisonOp.Exists:
						return true;

					case ComparisonOp.Equals:
						return NearlyEqual(current, expected);

					case ComparisonOp.NotEquals:
						return !NearlyEqual(current, expected);

					// Ordered comparisons are strict on the raw value. The
					// *OrEqual variants are exactly "equals OR less/greater",
					// so two nearly-equal values satisfy them even when the
					// raw strict comparison fails.
					case ComparisonOp.Less: return current < expected && !NearlyEqual(current, expected);
					case ComparisonOp.LessOrEqual: return current < expected || NearlyEqual(current, expected);
					case ComparisonOp.Greater: return current > expected && !NearlyEqual(current, expected);
					case ComparisonOp.GreaterOrEqual: return current > expected || NearlyEqual(current, expected);

					default: throw new NotSupportedException($"unknown op {op}.");
				}
			}

			/// <summary>
			/// Relative epsilon: scales with the magnitude of the operands.
			/// </summary>
			internal static bool NearlyEqual(float a, float b)
			{
				float difference = Math.Abs(a - b);

				float scale = Math.Max(Math.Abs(a), Math.Abs(b));

				return difference <= Math.Max(1e-6f, 1e-6f * scale);
			}
		}

		private sealed class DoubleComparer : IBlackboardComparer<double>
		{
			public bool Compare(double current, double expected, ComparisonOp op)
			{
				switch (op)
				{
					case ComparisonOp.Exists:
						return true;

					case ComparisonOp.Equals:
						return NearlyEqual(current, expected);

					case ComparisonOp.NotEquals:
						return !NearlyEqual(current, expected);

					case ComparisonOp.Less: return current < expected && !NearlyEqual(current, expected);
					case ComparisonOp.LessOrEqual: return current < expected || NearlyEqual(current, expected);
					case ComparisonOp.Greater: return current > expected && !NearlyEqual(current, expected);
					case ComparisonOp.GreaterOrEqual: return current > expected || NearlyEqual(current, expected);

					default: throw new NotSupportedException($"unknown op {op}.");
				}
			}

			internal static bool NearlyEqual(double a, double b)
			{
				double difference = Math.Abs(a - b);

				double scale = Math.Max(Math.Abs(a), Math.Abs(b));

				return difference <= Math.Max(1e-12, 1e-12 * scale);
			}
		}

		private sealed class BoolComparer : IBlackboardComparer<bool>
		{
			public bool Compare(bool current, bool expected, ComparisonOp op)
			{
				CheckOp(true, false, op, "bool");

				switch (op)
				{
					case ComparisonOp.Exists: return true;
					case ComparisonOp.Equals: return current == expected;
					case ComparisonOp.NotEquals: return current != expected;
					default: throw new NotSupportedException($"unknown op {op}.");
				}
			}
		}

		private sealed class StringComparer : IBlackboardComparer<string>
		{
			public bool Compare(string current, string expected, ComparisonOp op)
			{
				CheckOp(true, false, op, "string");

				switch (op)
				{
					case ComparisonOp.Exists: return true;
					case ComparisonOp.Equals: return string.Equals(current, expected, StringComparison.Ordinal);
					case ComparisonOp.NotEquals: return !string.Equals(current, expected, StringComparison.Ordinal);
					default: throw new NotSupportedException($"unknown op {op}.");
				}
			}
		}
	}
}
