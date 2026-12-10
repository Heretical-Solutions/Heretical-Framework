using System;

using HereticalSolutions.Logging;
using HereticalSolutions.TypeConversion.JSON;

namespace HereticalSolutions.TypeConversion
{
	/// <summary>
	/// String-target converter: converts between <see cref="string"/> and other
	/// value types. Strings pass through, <c>byte[]</c> converts via UTF-8,
	/// primitive types convert through
	/// <see cref="Convert.ChangeType(object, Type)"/>, and any other type falls
	/// back to an optional <see cref="IJSONifier"/> for JSON text conversion.
	/// Failures are reported as <c>false</c> with a logged error; a null source
	/// string on the string-target path throws <see cref="InvalidCastException"/>.
	/// </summary>
	public class StringConverter
		: ITypeConverter<string>
	{
		private readonly ILogger logger;

		private readonly IJSONifier jsonifier;

		public StringConverter(
			IJSONifier jsonifier,

			ILogger logger)
		{
			this.jsonifier = jsonifier;

			this.logger = logger;
		}

		/// <inheritdoc/>
		public bool ConvertFromTargetType<TValue>(
			string @string,
			out TValue value)
		{
			if (typeof(TValue) == typeof(string))
			{
				value = @string is TValue typedValue
					? typedValue
					: throw new InvalidCastException($"Cannot cast string to {typeof(TValue)}");

				return true;
			}

			if (typeof(TValue) == typeof(byte[]))
			{
				value = (TValue)(object)System
					.Text
					.Encoding
					.UTF8
					.GetBytes(
					@string);

				return true;
			}

			if (typeof(TValue).IsPrimitive)
			{
				value = (TValue)Convert.ChangeType(
					@string,
					typeof(TValue));

				return true;
			}

			if (jsonifier != null
				&& jsonifier.TryFromJSON<TValue>(
					@string,
					out value))
			{
				return true;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.ERROR)
				.LogError(
					$"UNSUPPORTED TYPE: {typeof(TValue).Name}");

			value = default;

			return false;
		}

		/// <inheritdoc/>
		public bool ConvertFromTargetType(
			Type valueType,
			string @string,
			out object valueObject)
		{
			if (valueType == typeof(string))
			{
				valueObject = @string;

				return true;
			}

			if (valueType == typeof(byte[]))
			{
				valueObject = (object)System
					.Text
					.Encoding
					.UTF8
					.GetBytes(
					@string);

				return true;
			}

			if (valueType.IsPrimitive)
			{
				valueObject = Convert.ChangeType(
					@string,
					valueType);

				return true;
			}

			if (jsonifier != null
				&& jsonifier.TryFromJSON(
					@string,
					valueType,
					out valueObject))
			{
				return true;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.ERROR)
				.LogError(
					$"UNSUPPORTED TYPE: {valueType.Name}");

			valueObject = default;

			return false;
		}

		/// <inheritdoc/>
		public bool ConvertToTargetType<TValue>(
			TValue value,
			out string @string)
		{
			if (typeof(TValue) == typeof(string))
			{
				@string = CastFromTo<TValue, string>(
					value);

				return true;
			}

			if (typeof(TValue) == typeof(byte[]))
			{
				@string = System
					.Text
					.Encoding
					.UTF8
					.GetString(
					value as byte[]);

				return true;
			}

			if (typeof(TValue).IsPrimitive)
			{
				@string = value.ToString();

				return true;
			}

			if (jsonifier != null)
			{
				@string = jsonifier.ToJSON(
					value);

				if (!string.IsNullOrEmpty(@string))
				{
					return true;
				}
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.ERROR)
				.LogError(
					$"UNSUPPORTED TYPE: {typeof(TValue).Name}");

			@string = default;

			return false;
		}

		/// <inheritdoc/>
		public bool ConvertToTargetType(
			Type valueType,
			object valueObject,
			out string @string)
		{
			if (valueType == typeof(string))
			{
				@string = CastFromTo<object, string>(
					valueObject);

				return true;
			}

			if (valueType == typeof(byte[]))
			{
				@string = System
					.Text
					.Encoding
					.UTF8
					.GetString(
					valueObject as byte[]);

				return true;
			}

			if (valueType.IsPrimitive)
			{
				@string = valueObject.ToString();

				return true;
			}

			if (jsonifier != null)
			{
				@string = jsonifier.ToJSON(
					valueObject);

				if (!string.IsNullOrEmpty(@string))
				{
					return true;
				}
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.ERROR)
				.LogError(
					$"UNSUPPORTED TYPE: {valueType.Name}");

			@string = default;

			return false;
		}

		private static TResult CastFromTo<TSource, TResult>(
			TSource source)
		{
			return (TResult)Convert.ChangeType(
				source,
				typeof(TResult));
		}
	}
}