using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="DictionaryVisitor"/>. Handwritten because the
	/// visitor logic is the payload; mirrors the sync decomposition with async
	/// re-entry calls.
	/// </summary>
	public partial class DictionaryVisitor
		: IAsyncSerializationVisitor
	{
		#region IAsyncSerializationVisitor

		#region VisitSave

		/// <inheritdoc/>
		public async Task<bool> VisitSaveAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext)
		{
			return await VisitSaveAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> VisitSaveAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			var command = serializer.CurrentCommand;

			var format = command.FormatSerializer;

			// Path R: medium accepts the dictionary directly + Raw format
			if (format is RawObjectSerializer
				&& command.SerializationMedium is IMediumWithTypeFilter typeFilter
				&& typeFilter.AllowsType(visitableType))
			{
				using (serializer
					.New()
					.BasedOnCurrentCommand(serializer)
					.WithVisitor(new DefaultVisitor())
					.BuildScoped(serializer))
				{
					return await serializer.SerializeAsync(
						visitableType,
						visitableObject,
						asyncContext);
				}
			}

			// Path C: sequential
			if (format.IsSequential)
			{
				return await SaveSequentialAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// Path A: objects + types natively
			if (format.CanHandleObjects && format.CanHandleTypes)
			{
				return await SaveAsRepositoryDTOAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// Path B: surrogates
			if (format.CanHandleObjects && format is IFormatWithSurrogates formatWithSurrogates)
			{
				return await SaveViaSurrogateAsync(
					serializer,
					visitableType,
					visitableObject,
					formatWithSurrogates,
					asyncContext);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"FORMAT {format.GetType().Name} CANNOT SERIALIZE DICTIONARY {visitableType.Name}");

			return false;
		}

		#endregion

		#region VisitLoad

		/// <inheritdoc/>
		public async Task<(bool, TVisitable)> VisitLoadAsync<TVisitable>(
			IAsyncSerializer serializer,
			AsyncExecutionContext asyncContext)
		{
			var (success, visitableObject) = await VisitLoadAsync(
				serializer,
				typeof(TVisitable),
				asyncContext);

			return (success, success ? (TVisitable)visitableObject : default);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> VisitLoadAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext)
		{
			var command = serializer.CurrentCommand;

			var format = command.FormatSerializer;

			if (format.IsSequential)
			{
				return await LoadSequentialAsync(
					serializer,
					visitableType,
					asyncContext);
			}

			if (format.CanHandleObjects && format.CanHandleTypes)
			{
				return await LoadFromRepositoryDTOAsync(
					serializer,
					visitableType,
					asyncContext);
			}

			if (format.CanHandleObjects && format is IFormatWithSurrogates formatWithSurrogates)
			{
				return await LoadViaSurrogateAsync(
					serializer,
					visitableType,
					formatWithSurrogates,
					asyncContext);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"FORMAT {format.GetType().Name} CANNOT DESERIALIZE DICTIONARY {visitableType.Name}");

			return (false, default);
		}

		#endregion

		#region VisitPopulate

		/// <inheritdoc/>
		public async Task<bool> VisitPopulateAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext)
		{
			return await VisitPopulateAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> VisitPopulateAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			// D3: load fresh, then Clear + re-add into the existing target
			var (success, freshObject) = await VisitLoadAsync(
				serializer,
				visitableType,
				asyncContext);

			if (!success)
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

		#region Path C — sequential (async)

		private async Task<bool> SaveSequentialAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			if (!(visitableObject is System.Collections.IDictionary dictionary))
			{
				return false;
			}

			GetKeyValueTypes(visitableType, out var keyType, out var valueType);

			if (!await serializer.SerializeAsync<string>(
				typeResolver.Resolve(keyType),
				asyncContext))
			{
				return false;
			}

			if (!await serializer.SerializeAsync<string>(
				typeResolver.Resolve(valueType),
				asyncContext))
			{
				return false;
			}

			if (!await serializer.SerializeAsync<int>(
				dictionary.Count,
				asyncContext))
			{
				return false;
			}

			foreach (System.Collections.DictionaryEntry entry in dictionary)
			{
				if (!await ObjectDiscriminatorAsync.WriteDiscriminatedAsync(
					serializer,
					keyType,
					entry.Key,
					typeResolver,
					logger,
					asyncContext))
				{
					return false;
				}

				if (!await ObjectDiscriminatorAsync.WriteDiscriminatedAsync(
					serializer,
					valueType,
					entry.Value,
					typeResolver,
					logger,
					asyncContext))
				{
					return false;
				}
			}

			return true;
		}

		private async Task<(bool, object)> LoadSequentialAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext)
		{
			var (keyTypeOk, keyTypeName) = await serializer.DeserializeAsync<string>(asyncContext);

			if (!keyTypeOk)
			{
				return (false, default);
			}

			var (valueTypeOk, valueTypeName) = await serializer.DeserializeAsync<string>(asyncContext);

			if (!valueTypeOk)
			{
				return (false, default);
			}

			var keyType = typeResolver.Resolve(keyTypeName);

			var valueType = typeResolver.Resolve(valueTypeName);

			if (keyType == null || valueType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE DICTIONARY KEY/VALUE TYPES: {keyTypeName} / {valueTypeName}");

				return (false, default);
			}

			var (countOk, count) = await serializer.DeserializeAsync<int>(asyncContext);

			if (!countOk)
			{
				return (false, default);
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			for (int i = 0; i < count; i++)
			{
				var (keyOk, key) = await ObjectDiscriminatorAsync.ReadDiscriminatedAsync(
					serializer,
					keyType,
					typeResolver,
					logger,
					asyncContext);

				if (!keyOk)
				{
					return (false, default);
				}

				var (valueOk, value) = await ObjectDiscriminatorAsync.ReadDiscriminatedAsync(
					serializer,
					valueType,
					typeResolver,
					logger,
					asyncContext);

				if (!valueOk)
				{
					return (false, default);
				}

				dictionary[key] = value;
			}

			return (true, dictionary);
		}

		#endregion

		#region Path A — whole DTO (async)

		private async Task<bool> SaveAsRepositoryDTOAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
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
					Value = entry.Value
				});
			}

			var dto = new RepositoryDTO
			{
				KeyTypeName = typeResolver.Resolve(keyType),
				ValueTypeName = typeResolver.Resolve(valueType),
				Entries = entries.ToArray()
			};

			return await serializer.SerializeAsync(
				typeof(RepositoryDTO),
				dto,
				asyncContext);
		}

		private async Task<(bool, object)> LoadFromRepositoryDTOAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext)
		{
			var (success, dtoObject) = await serializer.DeserializeAsync(
				typeof(RepositoryDTO),
				asyncContext);

			if (!success)
			{
				return (false, default);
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

				return (false, default);
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			foreach (var entry in dto.Entries)
			{
				dictionary[entry.Key] = entry.Value;
			}

			return (true, dictionary);
		}

		#endregion

		#region Path B — surrogate (async)

		private async Task<bool> SaveViaSurrogateAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			IFormatWithSurrogates formatWithSurrogates,
			AsyncExecutionContext asyncContext)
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

			if (!formatWithSurrogates.TryMapToSurrogate(
				dto,
				out var surrogate))
			{
				return false;
			}

			return await serializer.SerializeAsync(
				surrogateType,
				surrogate,
				asyncContext);
		}

		private async Task<(bool, object)> LoadViaSurrogateAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			IFormatWithSurrogates formatWithSurrogates,
			AsyncExecutionContext asyncContext)
		{
			if (!formatWithSurrogates.TryGetSurrogateType(
				typeof(RepositoryDTO),
				out var surrogateType))
			{
				return (false, default);
			}

			var (success, surrogate) = await serializer.DeserializeAsync(
				surrogateType,
				asyncContext);

			if (!success)
			{
				return (false, default);
			}

			if (!formatWithSurrogates.TryMapFromSurrogate(
				surrogate,
				out var dtoObject))
			{
				return (false, default);
			}

			var dto = (RepositoryDTO)dtoObject;

			var keyType = typeResolver.Resolve(dto.KeyTypeName);

			var valueType = typeResolver.Resolve(dto.ValueTypeName);

			if (keyType == null || valueType == null)
			{
				return (false, default);
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			foreach (var entry in dto.Entries)
			{
				dictionary[entry.Key] = entry.Value;
			}

			return (true, dictionary);
		}

		#endregion
	}
}
