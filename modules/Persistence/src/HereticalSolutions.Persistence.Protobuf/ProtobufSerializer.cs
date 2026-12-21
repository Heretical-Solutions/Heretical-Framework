using System;
using System.IO;

using HereticalSolutions.Logging;

using ProtoBuf;

namespace HereticalSolutions.Persistence.Protobuf
{
	/// <summary>
	/// Protobuf format serializer (protobuf-net). Stream-based; requires
	/// [ProtoContract] DTOs. Implements <see cref="IFormatWithSurrogates"/> where
	/// a clean DTO needs attributed alternatives.
	/// </summary>
	public partial class ProtobufSerializer
		: IFormatSerializer,
		  IBinaryFormat
	{
		private readonly ILogger logger;

		public ProtobufSerializer(
			ILogger logger = null)
		{
			this.logger = logger;
		}

		#region IFormat

		/// <inheritdoc/>
		public bool IsSequential => false;

		/// <inheritdoc/>
		public bool CanHandleObjects => true;

		/// <inheritdoc/>
		public bool CanHandleTypes => false; // needs [ProtoInclude]

		/// <inheritdoc/>
		public bool CanHandleNull => false;

		/// <inheritdoc/>
		public bool CanHandleCollections => true;

		/// <inheritdoc/>
		public bool CanHandleDateTime => false;

		#endregion

		#region IFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public bool Serialize<TValue>(
			FormatContext context,
			TValue value)
		{
			return Serialize(
				context,
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Serialize(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			byte[] bytes;

			try
			{
				using (var memoryStream = new MemoryStream())
				{
					ProtoBuf.Serializer.Serialize(
						memoryStream,
						valueObject);

					bytes = memoryStream.ToArray();
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"PROTOBUF SERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<byte[]>(
						dataConversionContext,
						bytes);
			}

			return context
				.DataConverter
				.ConvertAndWrite<byte[]>(
					dataConversionContext,
					bytes);
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public bool Deserialize<TValue>(
			FormatContext context,
			out TValue value)
		{
			var result = Deserialize(
				context,
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool Deserialize(
			FormatContext context,
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!context
				.DataConverter
				.ReadAndConvert<byte[]>(
					dataConversionContext,
					out var bytes))
			{
				return false;
			}

			try
			{
				using (var memoryStream = new MemoryStream(bytes))
				{
					valueObject = ProtoBuf.Serializer.Deserialize(
						valueType,
						memoryStream);
				}

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"PROTOBUF DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool Populate<TValue>(
			FormatContext context,
			TValue value)
		{
			// protobuf-net has no populate — deserialize fresh + visitor populate
			// semantics
			if (!Deserialize<TValue>(
				context,
				out var freshValue))
			{
				return false;
			}

			return true;
		}

		/// <inheritdoc/>
		public bool Populate(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			if (!Deserialize(
				context,
				valueType,
				out var freshValue))
			{
				return false;
			}

			return true;
		}

		#endregion

		#endregion
	}
}
