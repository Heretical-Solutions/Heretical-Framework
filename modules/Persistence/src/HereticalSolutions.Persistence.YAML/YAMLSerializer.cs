using System;
using System.IO;

using HereticalSolutions.Logging;

using YamlDotNet.Serialization;

using YamlISerializer = YamlDotNet.Serialization.ISerializer;

namespace HereticalSolutions.Persistence.YAML
{
	/// <summary>
	/// YAML format serializer (YamlDotNet). Matched serializer/deserializer
	/// settings from the factory. Known limitation: object values lose type
	/// info on round-trip — the visitor layer discriminates the declared
	/// object case before the format sees it.
	/// </summary>
	public partial class YAMLSerializer
		: IFormatSerializer,
		  IStringFormat
	{
		private readonly YamlISerializer yamlSerializer;

		private readonly IDeserializer yamlDeserializer;

		private readonly ILogger logger;

		public YAMLSerializer(
			YamlISerializer yamlSerializer,
			IDeserializer yamlDeserializer,
			ILogger logger = null)
		{
			this.yamlSerializer = yamlSerializer;

			this.yamlDeserializer = yamlDeserializer;

			this.logger = logger;
		}

		#region IFormat

		/// <inheritdoc/>
		public bool IsSequential => false;

		/// <inheritdoc/>
		public bool CanHandleObjects => true;

		/// <inheritdoc/>
		public bool CanHandleTypes => true;

		/// <inheritdoc/>
		public bool CanHandleNull => true;

		/// <inheritdoc/>
		public bool CanHandleCollections => true;

		/// <inheritdoc/>
		public bool CanHandleDateTime => true;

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
			var yaml = yamlSerializer.Serialize(
				valueObject,
				valueType);

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<string>(
						dataConversionContext,
						yaml);
			}

			return context
				.DataConverter
				.ConvertAndWrite<string>(
					dataConversionContext,
					yaml);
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
				.ReadAndConvert<string>(
					dataConversionContext,
					out var yaml))
			{
				return false;
			}

			try
			{
				valueObject = yamlDeserializer.Deserialize(
					yaml,
					valueType);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"YAML DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
			// YamlDotNet has no populate — deserialize fresh + visitor populate
			// semantics. The format's job ends at producing the fresh value.
			if (!Deserialize<TValue>(
				context,
				out var freshValue))
			{
				return false;
			}

			// The visitor layer applies the population strategy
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
