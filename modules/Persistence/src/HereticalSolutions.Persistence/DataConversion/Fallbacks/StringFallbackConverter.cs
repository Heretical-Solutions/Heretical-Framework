using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// String fallback converter: when the medium doesn't accept the value type
	/// but does accept <see cref="string"/>, converts the value to/from string
	/// via the framework's <see cref="HereticalSolutions.TypeConversion.ITypeConverter{TTarget}"/>.
	/// Single ShouldUseFallback implementation.
	/// </summary>
	public partial class StringFallbackConverter
		: IDataConverter,
		  IDataConverterDescriptor,
		  IDataConverterWrapper
	{
		private readonly TypeConversion.ITypeConverter<string> stringConverter;

		private readonly IDataConverter innerDataConverter;

		private readonly ILogger logger;

		public StringFallbackConverter(
			TypeConversion.ITypeConverter<string> stringConverter,
			IDataConverter innerDataConverter,
			ILogger logger = null)
		{
			this.stringConverter = stringConverter;

			this.innerDataConverter = innerDataConverter;

			this.logger = logger;
		}

		#region IDataConverter

		#region Read

		/// <inheritdoc/>
		public bool ReadAndConvert<TValue>(
			DataConversionContext context,
			out TValue value)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					value = default;

					return false;
				}

				return innerDataConverter.ReadAndConvert<TValue>(
					context,
					out value);
			}

			if (!innerDataConverter.ReadAndConvert<string>(
				context,
				out var fallbackValue))
			{
				value = default;

				return false;
			}

			return stringConverter.ConvertFromTargetType<TValue>(
				fallbackValue,
				out value);
		}

		/// <inheritdoc/>
		public bool ReadAndConvert(
			DataConversionContext context,
			Type valueType,
			out object valueObject)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					valueObject = default;

					return false;
				}

				return innerDataConverter.ReadAndConvert(
					context,
					valueType,
					out valueObject);
			}

			if (!innerDataConverter.ReadAndConvert<string>(
				context,
				out var fallbackValue))
			{
				valueObject = default;

				return false;
			}

			return stringConverter.ConvertFromTargetType(
				valueType,
				fallbackValue,
				out valueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool ConvertAndWrite<TValue>(
			DataConversionContext context,
			TValue value)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					return false;
				}

				return innerDataConverter.ConvertAndWrite<TValue>(
					context,
					value);
			}

			if (!stringConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndWrite<string>(
				context,
				fallbackValue);
		}

		/// <inheritdoc/>
		public bool ConvertAndWrite(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					return false;
				}

				return innerDataConverter.ConvertAndWrite(
					context,
					valueType,
					valueObject);
			}

			if (!stringConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndWrite<string>(
				context,
				fallbackValue);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool ConvertAndAppend<TValue>(
			DataConversionContext context,
			TValue value)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					return false;
				}

				return innerDataConverter.ConvertAndAppend<TValue>(
					context,
					value);
			}

			if (!stringConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndAppend<string>(
				context,
				fallbackValue);
		}

		/// <inheritdoc/>
		public bool ConvertAndAppend(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					return false;
				}

				return innerDataConverter.ConvertAndAppend(
					context,
					valueType,
					valueObject);
			}

			if (!stringConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndAppend<string>(
				context,
				fallbackValue);
		}

		#endregion

		#endregion

		#region IDataConverterWrapper

		/// <inheritdoc/>
		public IDataConverter Inner => innerDataConverter;

		#endregion

		#region IDataConverterDescriptor

		/// <inheritdoc/>
		public bool AcceptsInput(Type type) => true;

		/// <inheritdoc/>
		public Type OutputType => typeof(string);

		/// <inheritdoc/>
		public string Describe() => "StringFallback";

		#endregion

		#region Fallback decision (single implementation, Stage 12.3 C2)

		private bool ShouldUseFallback<TValue>(
			DataConversionContext context,
			out bool success)
		{
			return ShouldUseFallback(
				context,
				typeof(TValue),
				out success);
		}

		private bool ShouldUseFallback(
			DataConversionContext context,
			Type valueType,
			out bool success)
		{
			if (!(context.Medium is IMediumWithTypeFilter mediumWithTypeFilter)
				|| mediumWithTypeFilter.AllowsType(valueType))
			{
				success = true;

				return false;
			}

			if (valueType != typeof(string)
				&& mediumWithTypeFilter.AllowsType<string>())
			{
				success = true;

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} NEITHER ALLOWS TYPE {valueType.Name} NOR string");

			success = false;

			return false;
		}

		#endregion
	}
}
