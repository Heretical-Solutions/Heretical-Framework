using System;
using System.Text;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// UTF-8 encoding converter: string ↔ byte[] via
	/// <see cref="Encoding.UTF8"/>. User-chained explicitly (e.g. normalize text
	/// encoding before storage) — distinct from the fallback converters, which
	/// are builder-inserted for format↔medium adaptation.
	/// </summary>
	public partial class Utf8EncodingConverter
		: IDataConverter,
		  IDataConverterDescriptor,
		  IDataConverterWrapper
	{
		private readonly IDataConverter innerDataConverter;

		private readonly ILogger logger;

		public Utf8EncodingConverter(
			IDataConverter innerDataConverter,
			ILogger logger = null)
		{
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
			if (typeof(TValue) == typeof(string))
			{
				if (!innerDataConverter.ReadAndConvert<byte[]>(
					context,
					out var bytes))
				{
					value = default;

					return false;
				}

				value = (TValue)(object)Encoding.UTF8.GetString(bytes);

				return true;
			}

			return innerDataConverter.ReadAndConvert<TValue>(
				context,
				out value);
		}

		/// <inheritdoc/>
		public bool ReadAndConvert(
			DataConversionContext context,
			Type valueType,
			out object valueObject)
		{
			if (valueType == typeof(string))
			{
				if (!innerDataConverter.ReadAndConvert<byte[]>(
					context,
					out var bytes))
				{
					valueObject = default;

					return false;
				}

				valueObject = Encoding.UTF8.GetString(bytes);

				return true;
			}

			return innerDataConverter.ReadAndConvert(
				context,
				valueType,
				out valueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool ConvertAndWrite<TValue>(
			DataConversionContext context,
			TValue value)
		{
			if (typeof(TValue) == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)(object)value);

				return innerDataConverter.ConvertAndWrite<byte[]>(
					context,
					bytes);
			}

			return innerDataConverter.ConvertAndWrite<TValue>(
				context,
				value);
		}

		/// <inheritdoc/>
		public bool ConvertAndWrite(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			if (valueType == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)valueObject);

				return innerDataConverter.ConvertAndWrite<byte[]>(
					context,
					bytes);
			}

			return innerDataConverter.ConvertAndWrite(
				context,
				valueType,
				valueObject);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool ConvertAndAppend<TValue>(
			DataConversionContext context,
			TValue value)
		{
			if (typeof(TValue) == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)(object)value);

				return innerDataConverter.ConvertAndAppend<byte[]>(
					context,
					bytes);
			}

			return innerDataConverter.ConvertAndAppend<TValue>(
				context,
				value);
		}

		/// <inheritdoc/>
		public bool ConvertAndAppend(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			if (valueType == typeof(string))
			{
				var bytes = Encoding.UTF8.GetBytes((string)valueObject);

				return innerDataConverter.ConvertAndAppend<byte[]>(
					context,
					bytes);
			}

			return innerDataConverter.ConvertAndAppend(
				context,
				valueType,
				valueObject);
		}

		#endregion

		#endregion

		#region IDataConverterWrapper

		/// <inheritdoc/>
		public IDataConverter Inner => innerDataConverter;

		#endregion

		#region IDataConverterDescriptor

		/// <inheritdoc/>
		public bool AcceptsInput(Type type) => type == typeof(string);

		/// <inheritdoc/>
		public Type OutputType => typeof(byte[]);

		/// <inheritdoc/>
		public string Describe() => "UTF-8";

		#endregion
	}
}
