using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.Persistence.Codegen;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Visitor for dictionaries and dictionary-like repositories
	/// (<see cref="Dictionary{TKey,TValue}"/>, <see cref="IDictionary{TKey,TValue}"/>).
	/// The reference implementation and the design-validation case.
	/// </summary>
	/// <remarks>
	/// Save paths:
	/// A — format handles objects+types (JSON/YAML): whole RepositoryDTO.
	/// B — format handles objects, not types (XML/Protobuf): surrogate via
	///     IFormatWithSurrogates; KVP members pre-serialized via embedding.
	/// C — sequential (SeqBinary): member-by-member onto the open stream.
	/// R — medium accepts the dictionary type directly + Raw format:
	///     no decomposition at all.
	/// Populate: Clear + re-add into the existing instance.
	/// Heterogeneous values (declared value type object/abstract/interface):
	/// ObjectDiscriminator per value.
	/// </remarks>
	[GenerateVariants(Family = "Visitor")]
	public partial class DictionaryVisitor
		: ISerializationVisitor
	{
		private readonly ITypeResolver typeResolver;

		private readonly ILogger logger;

		public DictionaryVisitor(
			ITypeResolver typeResolver,
			ILogger logger = null)
		{
			this.typeResolver = typeResolver;

			this.logger = logger;
		}

		#region ISerializationVisitor

		#region CanVisit

		/// <inheritdoc/>
		public bool CanVisit<TVisitable>(
			TVisitable visitable)
		{
			return CanVisit(
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool CanVisit(
			Type visitableType,
			object visitableObject)
		{
			return IsDictionaryType(visitableType);
		}

		#endregion

		#region VisitSave

		/// <inheritdoc/>
		public bool VisitSave<TVisitable>(
			ISerializer serializer,
			TVisitable visitable)
		{
			return VisitSave(
				serializer,
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool VisitSave(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			var command = serializer.CurrentCommand;

			var format = command.FormatSerializer;

			// Path R: medium accepts the dictionary directly + Raw format (12.4 M1)
			if (format is RawObjectSerializer
				&& command.SerializationMedium is IMediumWithTypeFilter typeFilter
				&& typeFilter.AllowsType(visitableType))
			{
				return serializer
					.New()
					.BasedOnCurrentCommand(serializer)
					.WithVisitor(new DefaultVisitor())
					.BuildScoped(serializer)
					.RunScoped(() =>
						serializer.Serialize(visitableType, visitableObject));
			}

			// Path C: sequential format — member-by-member (12.5 A1)
			if (format.IsSequential)
			{
				return SaveSequential(
					serializer,
					visitableType,
					visitableObject);
			}

			// Path A: format handles objects + types natively (JSON/YAML)
			if (format.CanHandleObjects && format.CanHandleTypes)
			{
				return SaveAsRepositoryDTO(
					serializer,
					visitableType,
					visitableObject);
			}

			// Path B: format handles objects, needs surrogates (XML/Protobuf)
			if (format.CanHandleObjects && format is IFormatWithSurrogates formatWithSurrogates)
			{
				return SaveViaSurrogate(
					serializer,
					visitableType,
					visitableObject,
					formatWithSurrogates);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"FORMAT {format.GetType().Name} CANNOT SERIALIZE DICTIONARY {visitableType.Name}: " +
					$"neither sequential, nor object+type capable, nor surrogate-capable");

			return false;
		}

		#endregion

		#region VisitLoad

		/// <inheritdoc/>
		public bool VisitLoad<TVisitable>(
			ISerializer serializer,
			out TVisitable visitable)
		{
			var result = VisitLoad(
				serializer,
				typeof(TVisitable),
				out var visitableObject);

			visitable = result
				? (TVisitable)visitableObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool VisitLoad(
			ISerializer serializer,
			Type visitableType,
			out object visitableObject)
		{
			visitableObject = default;

			var command = serializer.CurrentCommand;

			var format = command.FormatSerializer;

			if (format.IsSequential)
			{
				return LoadSequential(
					serializer,
					visitableType,
					out visitableObject);
			}

			if (format.CanHandleObjects && format.CanHandleTypes)
			{
				return LoadFromRepositoryDTO(
					serializer,
					visitableType,
					out visitableObject);
			}

			if (format.CanHandleObjects && format is IFormatWithSurrogates formatWithSurrogates)
			{
				return LoadViaSurrogate(
					serializer,
					visitableType,
					out visitableObject,
					formatWithSurrogates);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"FORMAT {format.GetType().Name} CANNOT DESERIALIZE DICTIONARY {visitableType.Name}");

			return false;
		}

		#endregion

		#region VisitPopulate

		/// <inheritdoc/>
		public bool VisitPopulate<TVisitable>(
			ISerializer serializer,
			TVisitable visitable)
		{
			return VisitPopulate(
				serializer,
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool VisitPopulate(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			// D3: load fresh, then Clear + re-add into the existing target
			if (!VisitLoad(
				serializer,
				visitableType,
				out var freshObject))
			{
				return false;
			}

			if (!(visitableObject is System.Collections.IDictionary targetDictionary)
				|| !(freshObject is System.Collections.IDictionary freshDictionary))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"POPULATE TARGET OR FRESH VALUE IS NOT A DICTIONARY: {visitableType.Name}");

				return false;
			}

			targetDictionary.Clear();

			foreach (System.Collections.DictionaryEntry entry in freshDictionary)
			{
				targetDictionary[entry.Key] = entry.Value;
			}

			return true;
		}

		#endregion

		#endregion

		#region Path C — sequential

		private bool SaveSequential(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			if (!(visitableObject is System.Collections.IDictionary dictionary))
			{
				return false;
			}

			GetKeyValueTypes(visitableType, out var keyType, out var valueType);

			// Type names
			if (!serializer.Serialize<string>(typeResolver.Resolve(keyType)))
			{
				return false;
			}

			if (!serializer.Serialize<string>(typeResolver.Resolve(valueType)))
			{
				return false;
			}

			// Count
			if (!serializer.Serialize<int>(dictionary.Count))
			{
				return false;
			}

			// Entries
			foreach (System.Collections.DictionaryEntry entry in dictionary)
			{
				if (!ObjectDiscriminator.WriteDiscriminated(
					serializer,
					keyType,
					entry.Key,
					typeResolver,
					logger))
				{
					return false;
				}

				if (!ObjectDiscriminator.WriteDiscriminated(
					serializer,
					valueType,
					entry.Value,
					typeResolver,
					logger))
				{
					return false;
				}
			}

			return true;
		}

		private bool LoadSequential(
			ISerializer serializer,
			Type visitableType,
			out object visitableObject)
		{
			visitableObject = default;

			if (!serializer.Deserialize<string>(out var keyTypeName))
			{
				return false;
			}

			if (!serializer.Deserialize<string>(out var valueTypeName))
			{
				return false;
			}

			var keyType = typeResolver.Resolve(keyTypeName);

			var valueType = typeResolver.Resolve(valueTypeName);

			if (keyType == null || valueType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE DICTIONARY KEY/VALUE TYPES: {keyTypeName} / {valueTypeName}");

				return false;
			}

			if (!serializer.Deserialize<int>(out var count))
			{
				return false;
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			for (int i = 0; i < count; i++)
			{
				if (!ObjectDiscriminator.ReadDiscriminated(
					serializer,
					keyType,
					out var key,
					typeResolver,
					logger))
				{
					return false;
				}

				if (!ObjectDiscriminator.ReadDiscriminated(
					serializer,
					valueType,
					out var value,
					typeResolver,
					logger))
				{
					return false;
				}

				dictionary[key] = value;
			}

			visitableObject = dictionary;

			return true;
		}

		#endregion

		#region Path A — whole DTO

		private bool SaveAsRepositoryDTO(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			if (!(visitableObject is System.Collections.IDictionary dictionary))
			{
				return false;
			}

			GetKeyValueTypes(visitableType, out var keyType, out var valueType);

			var entries = new List<KeyValuePairDTO>(dictionary.Count);

			foreach (System.Collections.DictionaryEntry entry in dictionary)
			{
				entries.Add(new KeyValuePairDTO
				{
					Key = entry.Key,
					Value = entry.Value,
					// D5: per-entry runtime type names — formats that don't carry
					// primitive type info (JSON bare values) need them to round-trip
					KeyTypeName = entry.Key != null
						? typeResolver.Resolve(entry.Key.GetType())
						: null,
					ValueTypeName = entry.Value != null
						? typeResolver.Resolve(entry.Value.GetType())
						: null
				});
			}

			var dto = new RepositoryDTO
			{
				KeyTypeName = typeResolver.Resolve(keyType),
				ValueTypeName = typeResolver.Resolve(valueType),
				Entries = entries.ToArray()
			};

			return serializer.Serialize(
				typeof(RepositoryDTO),
				dto);
		}

		private bool LoadFromRepositoryDTO(
			ISerializer serializer,
			Type visitableType,
			out object visitableObject)
		{
			visitableObject = default;

			if (!serializer.Deserialize(
				typeof(RepositoryDTO),
				out var dtoObject))
			{
				return false;
			}

			var dto = (RepositoryDTO)dtoObject;

			var keyType = typeResolver.Resolve(dto.KeyTypeName);

			var valueType = typeResolver.Resolve(dto.ValueTypeName);

			if (keyType == null || valueType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE DICTIONARY KEY/VALUE TYPES: {dto.KeyTypeName} / {dto.ValueTypeName}");

				return false;
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			foreach (var entry in dto.Entries)
			{
				// D5: re-type each member to its per-entry runtime type — formats
				// that don't carry primitive type info (JSON bare values) produce
				// wrong-typed members (e.g. string "1" for int 1)
				if (!RetypeEntryMember(
					entry.Key,
					entry.KeyTypeName,
					keyType,
					out var typedKey))
				{
					return false;
				}

				if (!RetypeEntryMember(
					entry.Value,
					entry.ValueTypeName,
					valueType,
					out var typedValue))
				{
					return false;
				}

				dictionary[typedKey] = typedValue;
			}

			visitableObject = dictionary;

			return true;
		}

		/// <summary>
		/// Re-types a deserialized entry member to its runtime type. The per-entry
		/// type name is authoritative; the declared type is the fallback.
		/// Primitives are converted via invariant-culture Convert; complex types
		/// pass through as-is (the format handled them).
		/// </summary>
		private bool RetypeEntryMember(
			object member,
			string runtimeTypeName,
			Type declaredType,
			out object typedMember)
		{
			typedMember = member;

			if (member == null)
			{
				return true;
			}

			// Resolve the runtime type (per-entry name preferred, else declared)
			var runtimeType = !string.IsNullOrEmpty(runtimeTypeName)
				? typeResolver.Resolve(runtimeTypeName)
				: declaredType;

			if (runtimeType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE ENTRY MEMBER TYPE: {runtimeTypeName ?? declaredType.Name}");

				return false;
			}

			// Already the right type
			if (runtimeType.IsInstanceOfType(member))
			{
				return true;
			}

			// Primitive conversion (invariant culture) — the JSON bare-value case
			if (runtimeType.IsPrimitive
				|| runtimeType == typeof(string)
				|| runtimeType == typeof(decimal)
				|| runtimeType == typeof(DateTime)
				|| runtimeType == typeof(Guid)
				|| runtimeType == typeof(TimeSpan))
			{
				try
				{
					if (runtimeType == typeof(Guid))
					{
						typedMember = Guid.Parse(member.ToString());

						return true;
					}

					if (runtimeType == typeof(DateTime))
					{
						typedMember = DateTime.Parse(
							member.ToString(),
							System.Globalization.CultureInfo.InvariantCulture,
							System.Globalization.DateTimeStyles.RoundtripKind);

						return true;
					}

					if (runtimeType == typeof(TimeSpan))
					{
						typedMember = TimeSpan.Parse(
							member.ToString(),
							System.Globalization.CultureInfo.InvariantCulture);

						return true;
					}

					typedMember = Convert.ChangeType(
						member,
						runtimeType,
						System.Globalization.CultureInfo.InvariantCulture);

					return true;
				}
				catch (Exception exception)
				{
					logger?
						.Prepare(GetType(), ESeverity.ERROR)
						.LogError(
							$"COULD NOT CONVERT ENTRY MEMBER '{member}' TO {runtimeType.Name}: {exception.Message}");

					return false;
				}
			}

			// Complex type — the format handled it; pass through
			return true;
		}

		#endregion

		#region Path B — surrogate

		private bool SaveViaSurrogate(
			ISerializer serializer,
			Type visitableType,
			object visitableObject,
			IFormatWithSurrogates formatWithSurrogates)
		{
			if (!formatWithSurrogates.TryGetSurrogateType(
				typeof(RepositoryDTO),
				out var surrogateType))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"NO SURROGATE REGISTERED FOR RepositoryDTO ON FORMAT {formatWithSurrogates.GetType().Name}");

				return false;
			}

			// Build the DTO, then map to the surrogate via the format
			if (!(visitableObject is System.Collections.IDictionary dictionary))
			{
				return false;
			}

			GetKeyValueTypes(visitableType, out var keyType, out var valueType);

			var entries = new List<KeyValuePairDTO>(dictionary.Count);

			foreach (System.Collections.DictionaryEntry entry in dictionary)
			{
				entries.Add(new KeyValuePairDTO
				{
					Key = entry.Key,
					Value = entry.Value
				});
			}

			var dto = new RepositoryDTO
			{
				KeyTypeName = typeResolver.Resolve(keyType),
				ValueTypeName = typeResolver.Resolve(valueType),
				Entries = entries.ToArray()
			};

			// Structural map: the format creates the surrogate shell (empty entries
			// array of the surrogate entry type)
			if (!formatWithSurrogates.TryMapToSurrogate(
				dto,
				out var surrogate))
			{
				return false;
			}

			// Fill the surrogate's embedded entries via the embedding mechanism
			// (scoped child command, JSON inner format) — Stage 4.1 Path B
			if (!FillSurrogateEntries(
				serializer,
				dto,
				surrogate))
			{
				return false;
			}

			return serializer.Serialize(
				surrogateType,
				surrogate);
		}

		/// <summary>
		/// Fills the surrogate's embedded KVP entries: each key/value is serialized
		/// to a string via a scoped child command (JSON inner format), and the
		/// surrogate's entry array (of IEmbeddedKeyValuePair elements) is populated.
		/// </summary>
		private bool FillSurrogateEntries(
			ISerializer serializer,
			RepositoryDTO dto,
			object surrogate)
		{
			// Get the surrogate's Entries array (IEmbeddedKeyValuePair elements)
			var surrogateEntries = GetSurrogateEntries(surrogate);

			if (surrogateEntries == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"SURROGATE {surrogate.GetType().Name} HAS NO Entries ARRAY");

				return false;
			}

			var entryType = surrogateEntries.GetType().GetElementType();

			if (!typeof(IEmbeddedKeyValuePair).IsAssignableFrom(entryType))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"SURROGATE ENTRY TYPE {entryType?.Name ?? "null"} DOES NOT IMPLEMENT IEmbeddedKeyValuePair");

				return false;
			}

			for (int i = 0; i < dto.Entries.Length; i++)
			{
				var embeddedEntry = (IEmbeddedKeyValuePair)Activator.CreateInstance(entryType);

				// Embed the key
				if (!EmbedToString(
					serializer,
					dto.Entries[i].Key,
					out var embeddedKey))
				{
					return false;
				}

				// Embed the value
				if (!EmbedToString(
					serializer,
					dto.Entries[i].Value,
					out var embeddedValue))
				{
					return false;
				}

				embeddedEntry.Key = embeddedKey;

				embeddedEntry.Value = embeddedValue;

				surrogateEntries.SetValue(embeddedEntry, i);
			}

			return true;
		}

		/// <summary>
		/// Serializes a value to a string via a scoped child command (JSON inner
		/// format + cached string medium) — the embedding mechanism.
		/// </summary>
		private bool EmbedToString(
			ISerializer serializer,
			object value,
			out string embedded)
		{
			embedded = default;

			if (value == null)
			{
				embedded = "null";

				return true;
			}

			var valueType = value.GetType();

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.EraseMedium()
				.AsCachedString()
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				// Use the current command's format for the embedding (the inner
				// format for XML surrogates is JSON, but the current command already
				// carries the right format for the embedding context)
				if (!serializer.Serialize(
					valueType,
					value))
				{
					return false;
				}

				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				embedded = cachedMedium?.Value;
			}

			return embedded != null;
		}


		private bool LoadViaSurrogate(
			ISerializer serializer,
			Type visitableType,
			out object visitableObject,
			IFormatWithSurrogates formatWithSurrogates)
		{
			visitableObject = default;

			if (!formatWithSurrogates.TryGetSurrogateType(
				typeof(RepositoryDTO),
				out var surrogateType))
			{
				return false;
			}

			if (!serializer.Deserialize(
				surrogateType,
				out var surrogate))
			{
				return false;
			}

			// Structural map: the format produces the DTO shell (type names); the
			// embedded payloads stay on the surrogate's entries
			if (!formatWithSurrogates.TryMapFromSurrogate(
				surrogate,
				out var dtoObject))
			{
				return false;
			}

			var dto = (RepositoryDTO)dtoObject;

			var keyType = typeResolver.Resolve(dto.KeyTypeName);

			var valueType = typeResolver.Resolve(dto.ValueTypeName);

			if (keyType == null || valueType == null)
			{
				return false;
			}

			// Read the surrogate's embedded entries directly (the DTO shell's
			// entries are empty — the payloads live on the surrogate)
			var surrogateEntries = GetSurrogateEntries(surrogate);

			if (surrogateEntries == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"SURROGATE {surrogate.GetType().Name} HAS NO Entries ARRAY");

				return false;
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			foreach (var entryObject in surrogateEntries)
			{
				var embeddedEntry = (IEmbeddedKeyValuePair)entryObject;

				if (!DeserializeEmbedded(
					serializer,
					embeddedEntry.Key,
					keyType,
					out var key))
				{
					return false;
				}

				if (!DeserializeEmbedded(
					serializer,
					embeddedEntry.Value,
					valueType,
					out var value))
				{
					return false;
				}

				dictionary[key] = value;
			}

			visitableObject = dictionary;

			return true;
		}

		/// <summary>
		/// Reads the surrogate's Entries array (IEmbeddedKeyValuePair elements) via
		/// reflection (field or property).
		/// </summary>
		private static System.Array GetSurrogateEntries(
			object surrogate)
		{
			var surrogateType = surrogate.GetType();

			var entriesField = surrogateType.GetField("Entries");

			if (entriesField != null)
			{
				return entriesField.GetValue(surrogate) as System.Array;
			}

			var entriesProperty = surrogateType.GetProperty("Entries");

			return entriesProperty?.GetValue(surrogate) as System.Array;
		}

		/// <summary>
		/// Deserializes an embedded (string) payload back to its typed value via a
		/// scoped child command (cached string medium) — the embedding read path.
		/// </summary>
		private bool DeserializeEmbedded(
			ISerializer serializer,
			string embedded,
			Type valueType,
			out object value)
		{
			value = default;

			if (embedded == "null")
			{
				value = null;

				return true;
			}

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.EraseMedium()
				.AsCachedString()
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				if (cachedMedium == null)
				{
					return false;
				}

				cachedMedium.Value = embedded;

				return serializer.Deserialize(
					valueType,
					out value);
			}
		}

		#endregion

		#region Helpers

		private static bool IsDictionaryType(
			Type type)
		{
			if (type.IsGenericType
				&& type.GetGenericTypeDefinition() == typeof(Dictionary<,>))
			{
				return true;
			}

			foreach (var iface in type.GetInterfaces())
			{
				if (iface.IsGenericType
					&& iface.GetGenericTypeDefinition() == typeof(IDictionary<,>))
				{
					return true;
				}
			}

			return false;
		}

		private static void GetKeyValueTypes(
			Type dictionaryType,
			out Type keyType,
			out Type valueType)
		{
			if (dictionaryType.IsGenericType
				&& dictionaryType.GetGenericTypeDefinition() == typeof(Dictionary<,>))
			{
				var arguments = dictionaryType.GetGenericArguments();

				keyType = arguments[0];

				valueType = arguments[1];

				return;
			}

			foreach (var iface in dictionaryType.GetInterfaces())
			{
				if (iface.IsGenericType
					&& iface.GetGenericTypeDefinition() == typeof(IDictionary<,>))
				{
					var arguments = iface.GetGenericArguments();

					keyType = arguments[0];

					valueType = arguments[1];

					return;
				}
			}

			keyType = typeof(object);

			valueType = typeof(object);
		}

		#endregion
	}
}
