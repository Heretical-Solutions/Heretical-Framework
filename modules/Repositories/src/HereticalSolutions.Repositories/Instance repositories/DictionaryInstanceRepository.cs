using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Stateful;

using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories
{
	/// <summary>
	/// Dictionary-backed <see cref="IInstanceRepository"/>: a
	/// <see cref="Type"/> → <see cref="object"/> registry with generic
	/// sugar, over an <see cref="IRepository{TKey, TValue}"/> of
	/// <c>(Type, object)</c>.
	/// </summary>
	/// <remarks>
	/// Implementation detail — obtain instances from
	/// <see cref="IRepositoryFactory"/> and program against
	/// <see cref="IInstanceRepository"/>.
	/// </remarks>
	public class DictionaryInstanceRepository
		: IInstanceRepository,
		  IGenericClonable<IInstanceRepository>
	{
		private readonly IRepository<Type, object> database;

		private readonly RepositoryFactory repositoryFactory;

		public DictionaryInstanceRepository(
			IRepository<Type, object> database,
			RepositoryFactory repositoryFactory)
		{
			this.database = database;

			this.repositoryFactory = repositoryFactory;
		}

		#region IInstanceRepository

		public void Add<TValue>(
			TValue value)
		{
			database.Add(
				typeof(TValue),
				value);
		}

		public void Add(
			Type valueType,
			object valueObject)
		{
			database.Add(
				valueType,
				valueObject);
		}

		public bool TryAdd<TValue>(
			TValue value)
		{
			return database.TryAdd(
				typeof(TValue),
				value);
		}

		public bool TryAdd(
			Type valueType,
			object valueObject)
		{
			return database.TryAdd(
				valueType,
				valueObject);
		}

		public void Update<TValue>(
			TValue value)
		{
			database.Update(
				typeof(TValue),
				value);
		}

		public void Update(
			Type valueType,
			object valueObject)
		{
			database.Update(
				valueType,
				valueObject);
		}

		public bool TryUpdate<TValue>(
			TValue value)
		{
			return database.TryUpdate(
				typeof(TValue),
				value);
		}

		public bool TryUpdate(
			Type valueType,
			object valueObject)
		{
			return database.TryUpdate(
				valueType,
				valueObject);
		}

		public void AddOrUpdate<TValue>(
			TValue value)
		{
			database.AddOrUpdate(
				typeof(TValue),
				value);
		}

		public void AddOrUpdate(
			Type valueType,
			object valueObject)
		{
			database.AddOrUpdate(
				valueType,
				valueObject);
		}

		/// <inheritdoc/>
		public object this[Type valueType]
		{
			get
			{
				return database[valueType];
			}

			set
			{
				database[valueType] = value;
			}
		}

		public void Remove<TValue>()
		{
			database.Remove(
				typeof(TValue));
		}

		public void Remove(
			Type valueType)
		{
			database.Remove(valueType);
		}

		public bool TryRemove<TValue>()
		{
			return database.TryRemove(
				typeof(TValue));
		}

		public bool TryRemove(
			Type valueType)
		{
			return database.TryRemove(valueType);
		}

		public void Clear()
		{
			database.Clear();
		}

		#endregion

		#region IReadOnlyInstanceRepository

		public bool Has<TValue>()
		{
			return database.Has(
				typeof(TValue));
		}

		public bool Has(
			Type valueType)
		{
			return database.Has(valueType);
		}

		public TValue Get<TValue>()
		{
			return (TValue)database.Get(
				typeof(TValue));
		}

		public object Get(
			Type valueType)
		{
			return database.Get(valueType);
		}

		public bool TryGet<TValue>(
			out TValue value)
		{
			value = default;

			bool result = database.TryGet(
				typeof(TValue),
				out object valueObject);

			if (result)
			{
				value = (TValue)valueObject;
			}

			return result;
		}

		public bool TryGet(
			Type valueType,
			out object valueObject)
		{
			return database.TryGet(
				valueType,
				out valueObject);
		}

		public int Count
		{
			get { return database.Count; }
		}

		public IEnumerable<Type> Keys => database.Keys;

		public IEnumerable<object> Values => database.Values;

		#endregion

		#region IGenericClonable

		/// <inheritdoc/>
		IInstanceRepository
			IGenericClonable<IInstanceRepository>.Clone()
		{
			return repositoryFactory.CloneDictionaryInstanceRepository(
				database);
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			foreach (var value in database.Values)
			{
				if (value is ICleanuppable cleanuppable)
				{
					cleanuppable.Cleanup();
				}
			}

			database.Clear();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			foreach (var value in database.Values)
			{
				if (value is IDisposable disposable)
				{
					disposable.Dispose();
				}
			}

			database.Clear();
		}

		#endregion
	}
}
