using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Byte[] fallback converter: when the medium doesn't accept the value type
	/// but does accept <see cref="byte"/>[], converts the value to/from byte[]
	/// via the framework's <see cref="HereticalSolutions.TypeConversion.ITypeConverter{TTarget}"/>.
	/// Mirrors <see cref="StringFallbackConverter"/>.
	/// </summary>
	public partial class ByteArrayFallbackConverter
		: IDataConverter,
		  IDataConverterDescriptor,
		  IDataConverterWrapper
	{
		private readonly TypeConversion.ITypeConverter<byte[]> byteArrayConverter;

		private readonly IDataConverter innerDataConverter;

		private readonly ILogger logger;

		public ByteArrayFallbackConverter(
			TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			IDataConverter innerDataConverter,
			ILogger logger = null)
		{
			this.byteArrayConverter = byteArrayConverter;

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

			if (!innerDataConverter.ReadAndConvert<byte[]>(
				context,
				out var fallbackValue))
			{
				value = default;

				return false;
			}

			return byteArrayConverter.ConvertFromTargetType<TValue>(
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

			if (!innerDataConverter.ReadAndConvert<byte[]>(
				context,
				out var fallbackValue))
			{
				valueObject = default;

				return false;
			}

			return byteArrayConverter.ConvertFromTargetType(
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

			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndWrite<byte[]>(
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

			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndWrite<byte[]>(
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

			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndAppend<byte[]>(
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

			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			return innerDataConverter.ConvertAndAppend<byte[]>(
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
		public Type OutputType => typeof(byte[]);

		/// <inheritdoc/>
		public string Describe() => "ByteArrayFallback";

		#endregion

		#region Fallback decision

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

			if (valueType != typeof(byte[])
				&& mediumWithTypeFilter.AllowsType<byte[]>())
			{
				success = true;

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} NEITHER ALLOWS TYPE {valueType.Name} NOR byte[]");

			success = false;

			return false;
		}

		#endregion
	}
}
