using System;
using System.Globalization;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Script-side type conversion service (v1: built-in matrix; user-registered
	/// converters are not yet available).
	/// Rules (normative):
	/// 1. Numeric widening (int→long→float) is implicit and lossless.
	/// 2. Narrowing is explicit-only and checked (overflow/non-integral faults).
	/// 3. String↔numeric is invariant-culture.
	/// 4. Bool converts only to/from "true"/"false" strings and 0/1 ints,
	///    explicitly. No truthiness of arbitrary values.
	/// 5. Everything else faults (CONV) or yields Null (TRYCONV).
	/// </summary>
	public sealed class DiligentTypeConversions
		: IDiligentTypeConversions
	{
		#region IDiligentTypeConversions

		public bool TryPromoteNumeric(
			ref DiligentValue a,
			ref DiligentValue b)
		{
			if (!a.IsNumeric || !b.IsNumeric)
				return false;

			var kind = WiderKind(a.Kind, b.Kind);

			if (a.Kind != kind)
				a = Promote(a, kind);

			if (b.Kind != kind)
				b = Promote(b, kind);

			return true;
		}

		public bool TryConvert(
			in DiligentValue from,
			EDiligentValueKind to,
			out DiligentValue result)
		{
			if (from.Kind == to)
			{
				result = from;

				return true;
			}

			switch (to)
			{
				case EDiligentValueKind.Int: return TryConvertToInt(from, out result);
				case EDiligentValueKind.Long: return TryConvertToLong(from, out result);
				case EDiligentValueKind.Float: return TryConvertToFloat(from, out result);
				case EDiligentValueKind.Bool: return TryConvertToBool(from, out result);
				case EDiligentValueKind.String: return TryConvertToString(from, out result);
			}

			result = DiligentValue.Null;

			return false;
		}

		public string ToStringValue(in DiligentValue value)
		{
			switch (value.Kind)
			{
				case EDiligentValueKind.Null: return "null";
				case EDiligentValueKind.Bool: return value.Numeric != 0 ? "true" : "false";
				case EDiligentValueKind.Int:
				case EDiligentValueKind.Long:
				case EDiligentValueKind.Handle:
					return value.Numeric.ToString(CultureInfo.InvariantCulture);
				case EDiligentValueKind.Float:
					return value.Real.ToString("R", CultureInfo.InvariantCulture);
				case EDiligentValueKind.String:
					return value.Ref as string ?? string.Empty;
				case EDiligentValueKind.Type:
					return (value.Ref as Type)?.Name ?? "type";
				default:
					return value.Ref?.ToString() ?? value.Kind.ToString();
			}
		}

		#endregion

		#region Promotion

		public static EDiligentValueKind WiderKind(
			EDiligentValueKind a,
			EDiligentValueKind b)
		{
			if (a == EDiligentValueKind.Float || b == EDiligentValueKind.Float)
				return EDiligentValueKind.Float;

			if (a == EDiligentValueKind.Long || b == EDiligentValueKind.Long)
				return EDiligentValueKind.Long;

			return EDiligentValueKind.Int;
		}

		private static DiligentValue Promote(DiligentValue value, EDiligentValueKind kind)
		{
			switch (kind)
			{
				case EDiligentValueKind.Long: return DiligentValue.FromLong(value.Numeric);
				case EDiligentValueKind.Float: return DiligentValue.FromFloat(value.AsDouble);
				default: return value;
			}
		}

		#endregion

		#region Conversions

		private static bool TryConvertToInt(in DiligentValue from, out DiligentValue result)
		{
			switch (from.Kind)
			{
				case EDiligentValueKind.Int:
					result = from;

					return true;

				case EDiligentValueKind.Long:
					if (from.Numeric < int.MinValue || from.Numeric > int.MaxValue)
						break;

					result = DiligentValue.FromInt((int)from.Numeric);

					return true;

				case EDiligentValueKind.Float:
					double d = from.Real;

					if (d != Math.Truncate(d) || d < int.MinValue || d > int.MaxValue)
						break;

					result = DiligentValue.FromInt((int)d);

					return true;

				case EDiligentValueKind.Bool:
					result = DiligentValue.FromInt(from.Numeric != 0 ? 1 : 0);

					return true;

				case EDiligentValueKind.Handle:
					result = DiligentValue.FromInt((int)from.Numeric);

					return true;

				case EDiligentValueKind.String:
					if (int.TryParse(from.Ref as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
					{
						result = DiligentValue.FromInt(i);

						return true;
					}
					break;
			}

			result = DiligentValue.Null;

			return false;
		}

		private static bool TryConvertToLong(in DiligentValue from, out DiligentValue result)
		{
			switch (from.Kind)
			{
				case EDiligentValueKind.Long:
					result = from;

					return true;

				case EDiligentValueKind.Int:
				case EDiligentValueKind.Handle:
				case EDiligentValueKind.Bool:
					result = DiligentValue.FromLong(from.Numeric);

					return true;

				case EDiligentValueKind.Float:
					double d = from.Real;

					if (d != Math.Truncate(d) || d < long.MinValue || d > long.MaxValue)
						break;

					result = DiligentValue.FromLong((long)d);

					return true;

				case EDiligentValueKind.String:
					if (long.TryParse(from.Ref as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
					{
						result = DiligentValue.FromLong(l);

						return true;
					}
					break;
			}

			result = DiligentValue.Null;

			return false;
		}

		private static bool TryConvertToFloat(in DiligentValue from, out DiligentValue result)
		{
			switch (from.Kind)
			{
				case EDiligentValueKind.Float:
					result = from;

					return true;

				case EDiligentValueKind.Int:
				case EDiligentValueKind.Long:
				case EDiligentValueKind.Handle:
				case EDiligentValueKind.Bool:
					result = DiligentValue.FromFloat(from.Numeric);

					return true;

				case EDiligentValueKind.String:
					if (double.TryParse(from.Ref as string, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
					{
						result = DiligentValue.FromFloat(d);

						return true;
					}
					break;
			}

			result = DiligentValue.Null;

			return false;
		}

		private static bool TryConvertToBool(in DiligentValue from, out DiligentValue result)
		{
			switch (from.Kind)
			{
				case EDiligentValueKind.Bool:
					result = from;

					return true;

				case EDiligentValueKind.Int:
				case EDiligentValueKind.Long:
					if (from.Numeric == 0 || from.Numeric == 1)
					{
						result = DiligentValue.FromBool(from.Numeric != 0);

						return true;
					}
					break;

				case EDiligentValueKind.String:
					string s = from.Ref as string;

					if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase))
					{
						result = DiligentValue.FromBool(true);

						return true;
					}

					if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase))
					{
						result = DiligentValue.FromBool(false);

						return true;
					}
					break;
			}

			result = DiligentValue.Null;

			return false;
		}

		private static string FormatPrimitive(in DiligentValue value)
		{
			switch (value.Kind)
			{
				case EDiligentValueKind.Null: return "null";
				case EDiligentValueKind.Bool: return value.Numeric != 0 ? "true" : "false";
				case EDiligentValueKind.Float:
					return value.Real.ToString("R", CultureInfo.InvariantCulture);
				default:
					return value.Numeric.ToString(CultureInfo.InvariantCulture);
			}
		}

		private static bool TryConvertToString(in DiligentValue from, out DiligentValue result)
		{
			switch (from.Kind)
			{
				case EDiligentValueKind.String:
					result = from;

					return true;

				case EDiligentValueKind.Null:
				case EDiligentValueKind.Bool:
				case EDiligentValueKind.Int:
				case EDiligentValueKind.Long:
				case EDiligentValueKind.Float:
				case EDiligentValueKind.Handle:
					result = DiligentValue.FromString(FormatPrimitive(from));

					return true;
			}

			result = DiligentValue.Null;

			return false;
		}

		#endregion
	}
}
