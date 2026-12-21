using System;

namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Tagged-union VM value. 32 bytes on 64-bit — primitives never allocate.
	/// Layout note: no FieldOffset union — C# forbids overlapping object
	/// references with value-type fields.
	/// </summary>
	public readonly struct DiligentValue
		: IEquatable<DiligentValue>
	{
		public readonly EDiligentValueKind Kind;

		/// <summary>
		/// Bool (0/1), Int, Long, Handle, host binding id payloads.
		/// </summary>
		public readonly long Numeric;

		/// <summary>
		/// Float payload.
		/// </summary>
		public readonly double Real;

		/// <summary>
		/// String / Object / DiligentList / script function ref / Type payloads.
		/// </summary>
		public readonly object Ref;

		private DiligentValue(
			EDiligentValueKind kind,
			long numeric,
			double real,
			object @ref)
		{
			Kind = kind;

			Numeric = numeric;

			Real = real;

			Ref = @ref;
		}

		#region Factories

		public static readonly DiligentValue Null =
			new DiligentValue(EDiligentValueKind.Null, 0, 0.0, null);

		public static DiligentValue FromBool(bool value)
			=> new DiligentValue(EDiligentValueKind.Bool, value ? 1 : 0, 0.0, null);

		public static DiligentValue FromInt(int value)
			=> new DiligentValue(EDiligentValueKind.Int, value, 0.0, null);

		public static DiligentValue FromLong(long value)
			=> new DiligentValue(EDiligentValueKind.Long, value, 0.0, null);

		public static DiligentValue FromFloat(double value)
			=> new DiligentValue(EDiligentValueKind.Float, 0, value, null);

		public static DiligentValue FromString(string value)
			=> new DiligentValue(EDiligentValueKind.String, 0, 0.0, value);

		public static DiligentValue FromHandle(int value)
			=> new DiligentValue(EDiligentValueKind.Handle, value, 0.0, null);

		public static DiligentValue FromObject(object value)
			=> new DiligentValue(EDiligentValueKind.Object, 0, 0.0, value);

		public static DiligentValue FromList(DiligentList value)
			=> new DiligentValue(EDiligentValueKind.List, 0, 0.0, value);

		public static DiligentValue FromBinding(int bindingId)
			=> new DiligentValue(EDiligentValueKind.Function, bindingId, 0.0, null);

		public static DiligentValue FromFunction(object functionRef)
			=> new DiligentValue(EDiligentValueKind.Function, 0, 0.0, functionRef);

		public static DiligentValue FromEvent(int bindingId)
			=> new DiligentValue(EDiligentValueKind.Event, bindingId, 0.0, null);

		public static DiligentValue FromFiber(int fiberId)
			=> new DiligentValue(EDiligentValueKind.Fiber, fiberId, 0.0, null);

		public static DiligentValue FromType(Type value)
			=> new DiligentValue(EDiligentValueKind.Type, 0, 0.0, value);

		#endregion

		#region Kind checks

		public bool IsNumeric
			=> Kind == EDiligentValueKind.Int
			|| Kind == EDiligentValueKind.Long
			|| Kind == EDiligentValueKind.Float;

		public bool IsInteger
			=> Kind == EDiligentValueKind.Int
			|| Kind == EDiligentValueKind.Long;

		/// <summary>
		/// Numeric payload as double (only meaningful when <see cref="IsNumeric"/>).
		/// </summary>
		public double AsDouble
			=> Kind == EDiligentValueKind.Float ? Real : Numeric;

		#endregion

		#region Equality

		public bool Equals(DiligentValue other)
		{
			if (Kind != other.Kind)
				return false;

			switch (Kind)
			{
				case EDiligentValueKind.Null:
					return true;

				case EDiligentValueKind.Float:
					return Real.Equals(other.Real);

				case EDiligentValueKind.String:
					return string.Equals(Ref as string, other.Ref as string, StringComparison.Ordinal);

				case EDiligentValueKind.Object:
				case EDiligentValueKind.List:
				case EDiligentValueKind.Type:
					return ReferenceEquals(Ref, other.Ref);

				default:
					return Numeric == other.Numeric;
			}
		}

		public override bool Equals(object obj)
			=> obj is DiligentValue other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = (int)Kind * 397;

				switch (Kind)
				{
					case EDiligentValueKind.Float:
						hash ^= Real.GetHashCode();

						break;

					case EDiligentValueKind.String:
					case EDiligentValueKind.Object:
					case EDiligentValueKind.List:
					case EDiligentValueKind.Type:
						hash ^= Ref?.GetHashCode() ?? 0;

						break;

					default:
						hash ^= Numeric.GetHashCode();

						break;
				}

				return hash;
			}
		}

		public static bool operator ==(DiligentValue left, DiligentValue right)
			=> left.Equals(right);

		public static bool operator !=(DiligentValue left, DiligentValue right)
			=> !left.Equals(right);

		#endregion

		public override string ToString()
		{
			switch (Kind)
			{
				case EDiligentValueKind.Null: return "null";
				case EDiligentValueKind.Bool: return Numeric != 0 ? "true" : "false";
				case EDiligentValueKind.Int:
				case EDiligentValueKind.Long:
				case EDiligentValueKind.Handle: return Numeric.ToString();
				case EDiligentValueKind.Float: return Real.ToString("R");
				case EDiligentValueKind.String: return $"\"{Ref}\"";
				case EDiligentValueKind.Type: return $"type({(Ref as Type)?.Name ?? "?"})";
				default: return $"{Kind}({Ref?.ToString() ?? Numeric.ToString()})";
			}
		}
	}
}
