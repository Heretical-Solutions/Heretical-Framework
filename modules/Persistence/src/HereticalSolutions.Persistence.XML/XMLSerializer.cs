#if XML_SUPPORT

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.XML
{
	/// <summary>
	/// XML format serializer (<see cref="XmlSerializer"/>). Implements
	/// <see cref="IFormatWithSurrogates"/> — ships XmlRepositoryDTO +
	/// XmlKeyValuePairDTO for dictionary Path B. Populate:
	/// XmlSerializer has no populate — deserialize fresh + visitor populate
	/// semantics.
	/// </summary>
	public partial class XMLSerializer
		: IFormatSerializer,
		  IStringFormat,
		  IFormatWithSurrogates
	{
		private readonly Dictionary<Type, Type> surrogateMap =
			new Dictionary<Type, Type>();

		private readonly ILogger logger;

		public XMLSerializer(
			ILogger logger = null)
		{
			this.logger = logger;

			surrogateMap[typeof(RepositoryDTO)] = typeof(XmlRepositoryDTO);
		}

		#region IFormat

		/// <inheritdoc/>
		public bool IsSequential => false;

		/// <inheritdoc/>
		public bool CanHandleObjects => true;

		/// <inheritdoc/>
		public bool CanHandleTypes => false; // needs [XmlInclude]

		/// <inheritdoc/>
		public bool CanHandleNull => true;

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
			// Map to surrogate if one is registered
			if (surrogateMap.TryGetValue(valueType, out var surrogateType))
			{
				if (!TryMapToSurrogate(valueObject, out var surrogate))
				{
					return false;
				}

				valueType = surrogateType;

				valueObject = surrogate;
			}

			string xml;

			try
			{
				var xmlSerializer = new XmlSerializer(valueType);

				using (var stringWriter = new StringWriter())
				{
					xmlSerializer.Serialize(stringWriter, valueObject);

					xml = stringWriter.ToString();
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"XML SERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<string>(
						dataConversionContext,
						xml);
			}

			return context
				.DataConverter
				.ConvertAndWrite<string>(
					dataConversionContext,
					xml);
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
					out var xml))
			{
				return false;
			}

			// Read as surrogate if one is registered
			var readType = surrogateMap.TryGetValue(valueType, out var surrogateType)
				? surrogateType
				: valueType;

			try
			{
				var xmlSerializer = new XmlSerializer(readType);

				using (var stringReader = new StringReader(xml))
				{
					valueObject = xmlSerializer.Deserialize(stringReader);
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"XML DESERIALIZATION FAILED FOR {readType.Name}: {exception.Message}");

				return false;
			}

			// Map back from surrogate
			if (readType != valueType)
			{
				if (!TryMapFromSurrogate(valueObject, out var dto))
				{
					return false;
				}

				valueObject = dto;
			}

			return true;
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool Populate<TValue>(
			FormatContext context,
			TValue value)
		{
			// XmlSerializer has no populate — deserialize fresh + visitor
			// populate semantics (D3)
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

		#region IFormatWithSurrogates

		/// <inheritdoc/>
		public bool TryGetSurrogateType(
			Type dtoType,
			out Type surrogateType)
		{
			return surrogateMap.TryGetValue(dtoType, out surrogateType);
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Structural mapping only — the surrogate's embedded payloads are filled
		/// by the visitor via the embedding mechanism. The
		/// format declares the type pairing and creates the surrogate shell; the
		/// visitor serializes the KVP members into it.
		/// </remarks>
		public bool TryMapToSurrogate(
			object dto,
			out object surrogate)
		{
			surrogate = default;

			if (dto is RepositoryDTO repositoryDTO)
			{
				surrogate = new XmlRepositoryDTO
				{
					KeyTypeName = repositoryDTO.KeyTypeName,
					ValueTypeName = repositoryDTO.ValueTypeName,
					Entries = new XmlKeyValuePairDTO[repositoryDTO.Entries?.Length ?? 0]
				};

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"NO SURROGATE MAPPING FOR TYPE: {dto?.GetType()?.Name ?? "null"}");

			return false;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Structural mapping only — the visitor deserializes the embedded
		/// payloads back into typed KVP members.
		/// </remarks>
		public bool TryMapFromSurrogate(
			object surrogate,
			out object dto)
		{
			dto = default;

			if (surrogate is XmlRepositoryDTO xmlRepositoryDTO)
			{
				dto = new RepositoryDTO
				{
					KeyTypeName = xmlRepositoryDTO.KeyTypeName,
					ValueTypeName = xmlRepositoryDTO.ValueTypeName,
					Entries = new KeyValuePairDTO[xmlRepositoryDTO.Entries?.Length ?? 0]
				};

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"NO SURROGATE MAPPING FOR TYPE: {surrogate?.GetType()?.Name ?? "null"}");

			return false;
		}

		#endregion
	}
}

#endif
