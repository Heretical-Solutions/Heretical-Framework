using System;
using System.Globalization;

namespace HereticalSolutions.Blackboard.Unity
{
	/// <summary>
	/// One inspector-authored blackboard entry. Only scalar types are
	/// supported in the inspector: bool, int, float, double, string. Values
	/// are parsed invariant-culture at initialization time; parse failures
	/// are logged and the entry is skipped.
	/// </summary>
	[Serializable]
	public struct SerializedBlackboardEntry
	{
		public string KeyName;

		public ESerializedBlackboardValueType ValueType;

		public string Value;
	}

	public enum ESerializedBlackboardValueType
	{
		Bool,
		Int,
		Float,
		Double,
		String
	}

	public static class SerializedBlackboardEntryExtensions
	{
		public static Type ToSystemType(
			this ESerializedBlackboardValueType valueType)
		{
			switch (valueType)
			{
				case ESerializedBlackboardValueType.Bool: return typeof(bool);
				case ESerializedBlackboardValueType.Int: return typeof(int);
				case ESerializedBlackboardValueType.Float: return typeof(float);
				case ESerializedBlackboardValueType.Double: return typeof(double);
				case ESerializedBlackboardValueType.String: return typeof(string);
				default: throw new ArgumentOutOfRangeException(nameof(valueType));
			}
		}

		/// <summary>
		/// Parses the serialized string into a boxed value of the declared
		/// type. Returns false (and logs nothing) on failure so the caller
		/// decides how to report it.
		/// </summary>
		public static bool TryParse(
			this SerializedBlackboardEntry entry,
			out object value)
		{
			value = null;

			if (string.IsNullOrEmpty(entry.KeyName))
				return false;

			try
			{
				switch (entry.ValueType)
				{
					case ESerializedBlackboardValueType.Bool:
						if (!bool.TryParse(entry.Value, out bool boolValue))
							return false;

						value = boolValue;

						return true;

					case ESerializedBlackboardValueType.Int:
						if (!int.TryParse(
								entry.Value,
								NumberStyles.Integer,
								CultureInfo.InvariantCulture,
								out int intValue))
							return false;

						value = intValue;

						return true;

					case ESerializedBlackboardValueType.Float:
						if (!float.TryParse(
								entry.Value,
								NumberStyles.Float,
								CultureInfo.InvariantCulture,
								out float floatValue))
							return false;

						value = floatValue;

						return true;

					case ESerializedBlackboardValueType.Double:
						if (!double.TryParse(
								entry.Value,
								NumberStyles.Float,
								CultureInfo.InvariantCulture,
								out double doubleValue))
							return false;

						value = doubleValue;

						return true;

					case ESerializedBlackboardValueType.String:
						value = entry.Value ?? string.Empty;

						return true;

					default:
						return false;
				}
			}
			catch (Exception)
			{
				value = null;

				return false;
			}
		}
	}
}
