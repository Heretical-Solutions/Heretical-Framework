using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

using HereticalSolutions.Persistence;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.Persistence
{
	/// <summary>
	/// Visitor for <see cref="IRepository{TKey,TValue}"/> /
	/// <see cref="IReadOnlyRepository{TKey,TValue}"/>. Decomposes
	/// into the shared <see cref="RepositoryDTO"/>. Populate = Clear +
	/// re-add into the target repository.
	/// </summary>
	[HereticalSolutions.Persistence.Codegen.GenerateVariants(Family = "Visitor")]
	public partial class RepositoryVisitor<TKey, TValue>
		: ISerializationVisitor
	{
		private readonly ITypeResolver typeResolver;

		private readonly RepositoryFactory repositoryFactory;

		private readonly ILogger logger;

		public RepositoryVisitor(
			ITypeResolver typeResolver,
			RepositoryFactory repositoryFactory,
			ILogger logger = null)
		{
			this.typeResolver = typeResolver;

			this.repositoryFactory = repositoryFactory;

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
			return typeof(IReadOnlyRepository<TKey, TValue>).IsAssignableFrom(visitableType);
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
			if (!(visitableObject is IReadOnlyRepository<TKey, TValue> repository))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"VISITABLE OBJECT IS NOT A REPOSITORY: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var entries = new List<KeyValuePairDTO>(repository.Count);

			foreach (var key in repository.Keys)
			{
				entries.Add(new KeyValuePairDTO
				{
					Key = key,
					Value = repository.Get(key)
				});
			}

			var dto = new RepositoryDTO
			{
				KeyTypeName = typeResolver.Resolve(typeof(TKey)),
				ValueTypeName = typeResolver.Resolve(typeof(TValue)),
				Entries = entries.ToArray()
			};

			return serializer.Serialize(
				typeof(RepositoryDTO),
				dto);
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

			if (!serializer.Deserialize(
				typeof(RepositoryDTO),
				out var dtoObject))
			{
				return false;
			}

			var dto = (RepositoryDTO)dtoObject;

			var repository = repositoryFactory.BuildDictionaryRepository<TKey, TValue>();

			foreach (var entry in dto.Entries)
			{
				repository.Add(
					(TKey)entry.Key,
					(TValue)entry.Value);
			}

			visitableObject = repository;

			return true;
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

			if (!(visitableObject is IRepository<TKey, TValue> targetRepository)
				|| !(freshObject is IReadOnlyRepository<TKey, TValue> freshRepository))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"POPULATE TARGET OR FRESH VALUE IS NOT A REPOSITORY: {visitableType.Name}");

				return false;
			}

			targetRepository.Clear();

			foreach (var key in freshRepository.Keys)
			{
				targetRepository.Add(
					key,
					freshRepository.Get(key));
			}

			return true;
		}

		#endregion

		#endregion
	}
}
