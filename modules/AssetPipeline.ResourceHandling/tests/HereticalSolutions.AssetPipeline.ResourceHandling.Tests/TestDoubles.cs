using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.AssetPipeline.ResourceHandling.Tests
{
	/// <summary>
	/// Dictionary-backed test double for the landed repository contract.
	/// </summary>
	internal sealed class TestRepository<TKey, TValue> : IRepository<TKey, TValue>
	{
		private readonly Dictionary<TKey, TValue> database = new Dictionary<TKey, TValue>();

		public bool Has(
			TKey key)
		{
			return database.ContainsKey(
				key);
		}

		public TValue Get(
			TKey key)
		{
			return database[
				key];
		}

		public bool TryGet(
			TKey key,
			out TValue value)
		{
			return database.TryGetValue(
				key,
				out value);
		}

		public TValue this[
			TKey key]
		{
			get => database[
				key];
			set => database[
				key] = value;
		}

		public int Count => database.Count;

		public IEnumerable<TKey> Keys => database.Keys;

		public IEnumerable<TValue> Values => database.Values;

		public void Add(
			TKey key,
			TValue value)
		{
			database.Add(
				key,
				value);
		}

		public bool TryAdd(
			TKey key,
			TValue value)
		{
			return database.TryAdd(
				key,
				value);
		}

		public void Update(
			TKey key,
			TValue value)
		{
			if (!database.ContainsKey(key))
				throw new KeyNotFoundException();

			database[
				key] = value;
		}

		public bool TryUpdate(
			TKey key,
			TValue value)
		{
			if (!database.ContainsKey(key))
				return false;

			database[
				key] = value;

			return true;
		}

		public void AddOrUpdate(
			TKey key,
			TValue value)
		{
			database[
				key] = value;
		}

		public void Remove(
			TKey key)
		{
			if (!database.ContainsKey(key))
				throw new KeyNotFoundException();

			database.Remove(
				key);
		}

		public bool TryRemove(
			TKey key)
		{
			return database.Remove(
				key);
		}

		public void Clear()
		{
			database.Clear();
		}

		public void Cleanup()
		{
			database.Clear();
		}

		public void Dispose()
		{
			database.Clear();
		}
	}

	/// <summary>
	/// Recording test double for the landed logging contracts.
	/// </summary>
	internal sealed class TestLogger : ILogger
	{
		public readonly List<string> Messages = new List<string>();

		public readonly List<ESeverity> Severities = new List<ESeverity>();

		public void Log(
			string message)
		{
			Messages.Add(
				message);
		}

		public void LogWarning(
			string message)
		{
			Messages.Add(
				message);
		}

		public void LogError(
			string message)
		{
			Messages.Add(
				message);
		}

		public string FormatException(
			string message)
		{
			return message;
		}

		public ILogStatement Prepare()
		{
			return new TestLogStatement(
				this);
		}

		public ILogStatement Prepare(
			Type sourceType)
		{
			return new TestLogStatement(
				this);
		}

		public ILogStatement Prepare<TSource>()
		{
			return new TestLogStatement(
				this);
		}

		public ILogStatement Prepare(
			Type sourceType,
			ESeverity severity)
		{
			Severities.Add(
				severity);

			return new TestLogStatement(
				this);
		}

		public ILogStatement Prepare<TSource>(
			ESeverity severity)
		{
			Severities.Add(
				severity);

			return new TestLogStatement(
				this);
		}
	}

	/// <summary>
	/// Chainable test double for the landed log-statement contract.
	/// </summary>
	internal sealed class TestLogStatement : ILogStatement
	{
		private readonly TestLogger logger;

		public TestLogStatement(
			TestLogger logger)
		{
			this.logger = logger;
		}

		public bool IsActive => true;

		public ILogStatement SetSeverity(
			ESeverity severity)
		{
			return this;
		}

		public ILogStatement SetSource(
			Type sourceType)
		{
			return this;
		}

		public ILogStatement SetSource<TSource>()
		{
			return this;
		}

		public ILogStatement SetSource(
			string sourceName)
		{
			return this;
		}

		public ILogStatement AddStackTrace()
		{
			return this;
		}

		public ILogStatement AddMetadata(
			string key,
			object value)
		{
			return this;
		}

		public void Log(
			string message)
		{
			logger.Messages.Add(
				message);
		}

		public void Log(
			string message,
			object[] arguments)
		{
			logger.Messages.Add(
				message);
		}

		public void LogWarning(
			string message)
		{
			logger.Messages.Add(
				message);
		}

		public void LogWarning(
			string message,
			object[] arguments)
		{
			logger.Messages.Add(
				message);
		}

		public void LogError(
			string message)
		{
			logger.Messages.Add(
				message);
		}

		public void LogError(
			string message,
			object[] arguments)
		{
			logger.Messages.Add(
				message);
		}

		public string FormatException(
			string message)
		{
			return message;
		}
	}

	/// <summary>
	/// Queue-backed test double for the landed pool contract.
	/// </summary>
	internal sealed class TestPool<T> : IPool<T>
	{
		private readonly Queue<T> elements = new Queue<T>();

		public int Count => elements.Count;

		public T Pop()
		{
			if (elements.Count == 0)
				throw new InvalidOperationException(
					"The test pool is empty.");

			return elements.Dequeue();
		}

		public T Pop(
			IPoolPopArgument[] args)
		{
			return Pop();
		}

		public bool TryPop(
			out T element)
		{
			if (elements.Count == 0)
			{
				element = default;

				return false;
			}

			element = elements.Dequeue();

			return true;
		}

		public void Push(
			T element)
		{
			elements.Enqueue(
				element);
		}
	}

	/// <summary>
	/// Minimal class-typed resource used by the registry fixtures.
	/// </summary>
	internal sealed class TestResource
	{
		public TestResource(
			int id)
		{
			Id = id;
		}

		public int Id { get; }
	}
}