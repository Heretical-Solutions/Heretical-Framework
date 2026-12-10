using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Base64 converter: byte[] ↔ string via <see cref="Convert.ToBase64String"/>/
	/// <see cref="Convert.FromBase64String"/>. Usable as an explicit converter or
	/// auto-inserted by the Unity stage for prefs mediums. Fills the
	/// empty placeholder.
	/// </summary>
	public partial class Base64Converter
		: IDataConverter,
		  IDataConverterDescriptor,
		  IDataConverterWrapper
	{
		private readonly IDataConverter innerDataConverter;

		private readonly ILogger logger;

		public Base64Converter(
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
			if (typeof(TValue) == typeof(byte[]))
			{
				if (!innerDataConverter.ReadAndConvert<string>(
					context,
					out var base64))
				{
					value = default;

					return false;
				}

				value = (TValue)(object)Convert.FromBase64String(base64);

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
			if (valueType == typeof(byte[]))
			{
				if (!innerDataConverter.ReadAndConvert<string>(
					context,
					out var base64))
				{
					valueObject = default;

					return false;
				}

				valueObject = Convert.FromBase64String(base64);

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
			if (typeof(TValue) == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])(object)value);

				return innerDataConverter.ConvertAndWrite<string>(
					context,
					base64);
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
			if (valueType == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])valueObject);

				return innerDataConverter.ConvertAndWrite<string>(
					context,
					base64);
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
			if (typeof(TValue) == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])(object)value);

				return innerDataConverter.ConvertAndAppend<string>(
					context,
					base64);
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
			if (valueType == typeof(byte[]))
			{
				var base64 = Convert.ToBase64String((byte[])valueObject);

				return innerDataConverter.ConvertAndAppend<string>(
					context,
					base64);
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
		public bool AcceptsInput(Type type) => type == typeof(byte[]);

		/// <inheritdoc/>
		public Type OutputType => typeof(string);

		/// <inheritdoc/>
		public string Describe() => "Base64";

		#endregion
	}
}
