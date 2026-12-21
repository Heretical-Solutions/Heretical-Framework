using System;
using System.Globalization;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// CLR ↔ <see cref="DiligentValue"/> marshalling at the host boundary.
	/// Primitives map to their kinds; everything else travels as Object refs.
	/// Numeric mismatches are converted (checked) via the conversion service.
	/// </summary>
	public static class DiligentMarshalling
	{
		/// <summary>Fallback conversions when no machine context is available
		/// (direct host-side binding invocations, tests).</summary>
		private static readonly IDiligentTypeConversions defaultConversions =
			new DiligentTypeConversions();

		#region CLR → value

		public static DiligentValue ToValue<T>(T value)
		{
			object boxed = value;

			return ToValue(boxed, typeof(T));
		}

		public static DiligentValue ToValue(object value, Type type)
		{
			if (value == null)
				return DiligentValue.Null;

			if (value is DiligentValue diligentValue)
				return diligentValue;

			switch (Type.GetTypeCode(type))
			{
				case TypeCode.Boolean: return DiligentValue.FromBool((bool)value);
				case TypeCode.Int32: return DiligentValue.FromInt((int)value);
				case TypeCode.Int64: return DiligentValue.FromLong((long)value);
				case TypeCode.Double: return DiligentValue.FromFloat((double)value);
				case TypeCode.Single: return DiligentValue.FromFloat((float)value);
				case TypeCode.String: return DiligentValue.FromString((string)value);
				case TypeCode.Byte: return DiligentValue.FromInt((byte)value);
				case TypeCode.Int16: return DiligentValue.FromInt((short)value);
				case TypeCode.Char: return DiligentValue.FromInt((char)value);
			}

			if (type.IsEnum)
				return DiligentValue.FromLong(Convert.ToInt64(value));

			if (value is Type typeValue)
				return DiligentValue.FromType(typeValue);

			if (value is DiligentList list)
				return DiligentValue.FromList(list);

			return DiligentValue.FromObject(value);
		}

		#endregion

		#region value → CLR

		public static T FromValue<T>(
			in DiligentValue value,
			IDiligentTypeConversions conversions,
			DiligentFunctionBinding errorContext = null)
		{
			return (T)FromValue(value, typeof(T), conversions, errorContext);
		}

		public static object FromValue(
			in DiligentValue value,
			Type targetType,
			IDiligentTypeConversions conversions,
			DiligentFunctionBinding errorContext = null)
		{
			conversions = conversions ?? defaultConversions;

			if (targetType == typeof(DiligentValue))
				return value;

			if (targetType == typeof(object))
				return value.Ref ?? BoxedNumeric(value);

			switch (Type.GetTypeCode(targetType))
			{
				case TypeCode.Boolean: return ConvertNumeric(value, EDiligentValueKind.Bool, conversions, targetType, errorContext);
				case TypeCode.Int32: return ConvertNumeric(value, EDiligentValueKind.Int, conversions, targetType, errorContext);
				case TypeCode.Int64: return ConvertNumeric(value, EDiligentValueKind.Long, conversions, targetType, errorContext);
				case TypeCode.Double: return ConvertNumeric(value, EDiligentValueKind.Float, conversions, targetType, errorContext);
				case TypeCode.Single:
					var f = ConvertNumeric(value, EDiligentValueKind.Float, conversions, targetType, errorContext);
					return (float)(double)f;
				case TypeCode.String: return ConvertToString(value, conversions, targetType, errorContext);
				case TypeCode.Byte:
					var b = ConvertNumeric(value, EDiligentValueKind.Int, conversions, targetType, errorContext);
					return checked((byte)(int)b);
				case TypeCode.Int16:
					var s = ConvertNumeric(value, EDiligentValueKind.Int, conversions, targetType, errorContext);
					return checked((short)(int)s);
			}

			if (targetType.IsEnum)
			{
				var l = ConvertNumeric(value, EDiligentValueKind.Long, conversions, targetType, errorContext);

				return Enum.ToObject(targetType, (long)l);
			}

			// Reference targets: direct assignment/cast.
			if (value.Kind == EDiligentValueKind.Null)
			{
				if (targetType.IsValueType)
					throw ConversionFault(value, targetType, errorContext);

				return null;
			}

			if (value.Ref != null && targetType.IsInstanceOfType(value.Ref))
				return value.Ref;

			throw ConversionFault(value, targetType, errorContext);
		}

		private static object ConvertNumeric(
			in DiligentValue value,
			EDiligentValueKind target,
			IDiligentTypeConversions conversions,
			Type targetType,
			DiligentFunctionBinding errorContext)
		{
			if (!conversions.TryConvert(value, target, out var converted))
				throw ConversionFault(value, targetType, errorContext);

			switch (target)
			{
				case EDiligentValueKind.Bool: return converted.Numeric != 0;
				case EDiligentValueKind.Int: return (int)converted.Numeric;
				case EDiligentValueKind.Long: return converted.Numeric;
				case EDiligentValueKind.Float: return converted.Real;
			}

			throw ConversionFault(value, targetType, errorContext);
		}

		private static object ConvertToString(
			in DiligentValue value,
			IDiligentTypeConversions conversions,
			Type targetType,
			DiligentFunctionBinding errorContext)
		{
			if (value.Kind == EDiligentValueKind.String)
				return value.Ref;

			if (!conversions.TryConvert(value, EDiligentValueKind.String, out var converted))
				throw ConversionFault(value, targetType, errorContext);

			return converted.Ref;
		}

		private static object BoxedNumeric(in DiligentValue value)
		{
			switch (value.Kind)
			{
				case EDiligentValueKind.Bool: return value.Numeric != 0;
				case EDiligentValueKind.Int:
				case EDiligentValueKind.Long:
				case EDiligentValueKind.Handle: return value.Numeric;
				case EDiligentValueKind.Float: return value.Real;
				default: return null;
			}
		}

		private static Exception ConversionFault(
			in DiligentValue value,
			Type targetType,
			DiligentFunctionBinding errorContext)
		{
			string binding = errorContext != null
				? $" FOR BINDING '{errorContext.Name}'"
				: string.Empty;

			return new InvalidCastException(
				$"CANNOT MARSHAL {value.Kind} TO {targetType.Name}{binding} (value: {value})");
		}

		#endregion
	}
}
