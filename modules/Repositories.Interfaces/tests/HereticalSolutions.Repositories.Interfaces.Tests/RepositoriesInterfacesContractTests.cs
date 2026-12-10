using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Collections;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Repositories.Interfaces.Tests
{
	[TestFixture]
	public class RepositoriesInterfacesContractTests
	{
		private static string[] MethodNames(Type type)
		{
			return type
				.GetMethods()
				.Where(method => !method.IsSpecialName)
				.Select(method => method.Name)
				.Distinct()
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();
		}

		private static string[] PropertyNames(Type type)
		{
			return type
				.GetProperties()
				.Select(property => property.Name)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();
		}

		[Test]
		public void RepositoryContracts_ExposeExpectedInterfaceSurface()
		{
			var contracts = new[]
			{
				typeof(IReadOnlyRepository<,>),
				typeof(IRepository<,>),
				typeof(IReadOnlyInstanceRepository),
				typeof(IInstanceRepository),
				typeof(IRepositoryFactory),
				typeof(IBPlusTreeRepositoryFactory),
				typeof(IConcurrentRepositoryFactory)
			};

			foreach (var contract in contracts)
			{
				Assert.IsTrue(contract.IsInterface, contract.FullName);
				Assert.AreEqual(
					"HereticalSolutions.Repositories.Interfaces",
					contract.Assembly.GetName().Name,
					contract.FullName);
			}

			Assert.AreEqual(2, typeof(IReadOnlyRepository<,>).GetGenericArguments().Length);
			Assert.AreEqual(2, typeof(IRepository<,>).GetGenericArguments().Length);
			Assert.AreEqual(0, typeof(IReadOnlyInstanceRepository).GetGenericArguments().Length);
			Assert.AreEqual(0, typeof(IInstanceRepository).GetGenericArguments().Length);
		}

		[Test]
		public void IReadOnlyRepository_ExposesReadSurface()
		{
			CollectionAssert.AreEqual(
				new[] { "Get", "Has", "TryGet" },
				MethodNames(typeof(IReadOnlyRepository<,>)));

			CollectionAssert.AreEqual(
				new[] { "Count", "Item", "Keys", "Values" },
				PropertyNames(typeof(IReadOnlyRepository<,>)));

			var readOnly = typeof(IReadOnlyRepository<,>);

			Assert.AreEqual(typeof(bool), readOnly.GetMethod("Has").ReturnType);
			Assert.AreEqual(typeof(int), readOnly.GetProperty("Count").PropertyType);

			Assert.IsTrue(
				IsGenericEnumerableOf(
					readOnly.GetProperty("Keys").PropertyType,
					readOnly.GetGenericArguments()[0]));
			Assert.IsTrue(
				IsGenericEnumerableOf(
					readOnly.GetProperty("Values").PropertyType,
					readOnly.GetGenericArguments()[1]));

			Assert.IsTrue(readOnly.GetProperty("Item").CanRead);
			Assert.IsFalse(readOnly.GetProperty("Item").CanWrite);
		}

		[Test]
		public void IRepository_ExtendsReadOnlyAndLifecycleAndAddsMutableSurface()
		{
			CollectionAssert.AreEqual(
				new[]
				{
					"Add",
					"AddOrUpdate",
					"Clear",
					"Remove",
					"TryAdd",
					"TryRemove",
					"TryUpdate",
					"Update"
				},
				MethodNames(typeof(IRepository<,>)));

			CollectionAssert.AreEqual(new[] { "Item" }, PropertyNames(typeof(IRepository<,>)));

			Assert.IsTrue(typeof(IRepository<string, int>).GetProperty("Item").CanWrite);

			var inherited = typeof(IRepository<string, int>).GetInterfaces();

			Assert.IsTrue(inherited.Contains(typeof(IReadOnlyRepository<string, int>)));
			Assert.IsTrue(inherited.Contains(typeof(ICleanuppable)));
			Assert.IsTrue(inherited.Contains(typeof(IDisposable)));
		}

		[Test]
		public void IReadOnlyInstanceRepository_ExposesTypeKeyedReadSurface()
		{
			CollectionAssert.AreEqual(
				new[] { "Get", "Has", "TryGet" },
				MethodNames(typeof(IReadOnlyInstanceRepository)));

			CollectionAssert.AreEqual(
				new[] { "Count", "Item", "Keys", "Values" },
				PropertyNames(typeof(IReadOnlyInstanceRepository)));

			var readOnly = typeof(IReadOnlyInstanceRepository);
			var has = readOnly.GetMethods().Where(method => method.Name == "Has").ToArray();

			Assert.AreEqual(2, has.Length);
			Assert.AreEqual(typeof(bool), has[0].ReturnType);
			Assert.AreEqual(typeof(Type), has[1].GetParameters()[0].ParameterType);

			Assert.IsTrue(IsGenericEnumerableOf(readOnly.GetProperty("Keys").PropertyType, typeof(Type)));
			Assert.IsTrue(IsGenericEnumerableOf(readOnly.GetProperty("Values").PropertyType, typeof(object)));

			Assert.IsTrue(readOnly.GetProperty("Item").CanRead);
			Assert.IsFalse(readOnly.GetProperty("Item").CanWrite);
			Assert.AreEqual(typeof(Type), readOnly.GetProperty("Item").GetIndexParameters()[0].ParameterType);
		}

		[Test]
		public void IInstanceRepository_ExtendsReadOnlyAndLifecycleAndAddsMutableSurface()
		{
			CollectionAssert.AreEqual(
				new[]
				{
					"Add",
					"AddOrUpdate",
					"Clear",
					"Remove",
					"TryAdd",
					"TryRemove",
					"TryUpdate",
					"Update"
				},
				MethodNames(typeof(IInstanceRepository)));

			CollectionAssert.AreEqual(new[] { "Item" }, PropertyNames(typeof(IInstanceRepository)));

			Assert.IsTrue(typeof(IInstanceRepository).GetProperty("Item").CanWrite);

			var inherited = typeof(IInstanceRepository).GetInterfaces();

			Assert.IsTrue(inherited.Contains(typeof(IReadOnlyInstanceRepository)));
			Assert.IsTrue(inherited.Contains(typeof(ICleanuppable)));
			Assert.IsTrue(inherited.Contains(typeof(IDisposable)));

			var add = typeof(IInstanceRepository)
				.GetMethods()
				.Where(method => method.Name == "Add")
				.ToArray();

			Assert.AreEqual(2, add.Length);
			Assert.AreEqual(1, add.Single(method => method.GetGenericArguments().Length == 1).GetParameters().Length);
			Assert.AreEqual(2, add.Single(method => method.GetGenericArguments().Length == 0).GetParameters().Length);
		}

		[Test]
		public void IRepositoryFactory_ExposesFactorySurface()
		{
			CollectionAssert.AreEqual(
				new[] { "BuildDictionaryInstanceRepository", "BuildDictionaryRepository" },
				MethodNames(typeof(IRepositoryFactory)));

			var factory = typeof(IRepositoryFactory);
			var build = factory.GetMethods().Where(method => method.Name == "BuildDictionaryRepository").ToArray();

			Assert.AreEqual(2, build.Length);
			Assert.AreEqual(typeof(IRepository<,>), build[0].ReturnType.GetGenericTypeDefinition());
			Assert.AreEqual(1, build.Single(method => method.GetParameters().Length == 1).GetParameters().Length);
			Assert.AreEqual(
				typeof(IEqualityComparer<>),
				build.Single(method => method.GetParameters().Length == 1).GetParameters()[0].ParameterType.GetGenericTypeDefinition());

			Assert.AreEqual(
				typeof(IInstanceRepository),
				factory.GetMethod("BuildDictionaryInstanceRepository").ReturnType);
		}

		[Test]
		public void IBPlusTreeRepositoryFactory_ExposesFactorySurface()
		{
			CollectionAssert.AreEqual(
				new[] { "BuildBPlusTreeRepository" },
				MethodNames(typeof(IBPlusTreeRepositoryFactory)));

			var build = typeof(IBPlusTreeRepositoryFactory).GetMethods().ToArray();

			Assert.AreEqual(2, build.Length);
			Assert.AreEqual(typeof(IRepository<,>), build[0].ReturnType.GetGenericTypeDefinition());
			Assert.AreEqual(
				typeof(IBPlusTreeMap<,>),
				build.Single(method => method.GetParameters().Length == 1).GetParameters()[0].ParameterType.GetGenericTypeDefinition());
		}

		[Test]
		public void IConcurrentRepositoryFactory_ExposesFactorySurface()
		{
			CollectionAssert.AreEqual(
				new[]
				{
					"BuildConcurrentBPlusTreeRepository",
					"BuildConcurrentDictionaryInstanceRepository",
					"BuildConcurrentDictionaryRepository"
				},
				MethodNames(typeof(IConcurrentRepositoryFactory)));

			var factory = typeof(IConcurrentRepositoryFactory);

			Assert.AreEqual(
				typeof(IRepository<,>),
				factory.GetMethod("BuildConcurrentDictionaryRepository").ReturnType.GetGenericTypeDefinition());
			Assert.AreEqual(
				typeof(IRepository<,>),
				factory.GetMethod("BuildConcurrentBPlusTreeRepository").ReturnType.GetGenericTypeDefinition());
			Assert.AreEqual(
				typeof(IInstanceRepository),
				factory.GetMethod("BuildConcurrentDictionaryInstanceRepository").ReturnType);
		}

		[Test]
		public void IReadOnlyRepository_IsImplementableWithDictionarySemantics()
		{
			var concrete = new DictionaryRepository();

			IReadOnlyRepository<string, int> repository = concrete;

			concrete.Add("a", 1);

			Assert.IsTrue(repository.Has("a"));
			Assert.AreEqual(1, repository.Get("a"));
			Assert.IsTrue(repository.TryGet("a", out int value));
			Assert.AreEqual(1, value);
			Assert.AreEqual(1, repository["a"]);
			Assert.AreEqual(1, repository.Count);
			Assert.IsTrue(repository.Keys.Contains("a"));
			Assert.IsTrue(repository.Values.Contains(1));
		}

		[Test]
		public void IRepository_IsImplementableWithLifecycleAndMutability()
		{
			IRepository<string, int> repository = new DictionaryRepository();

			Assert.IsTrue(repository.TryAdd("a", 1));
			Assert.IsFalse(repository.TryAdd("a", 2));

			repository.AddOrUpdate("a", 5);
			Assert.AreEqual(5, repository["a"]);

			Assert.IsTrue(repository.TryUpdate("a", 7));
			Assert.AreEqual(7, repository.Get("a"));

			repository["a"] = 9;
			Assert.AreEqual(9, repository.Get("a"));

			Assert.IsTrue(repository.TryRemove("a"));
			Assert.IsFalse(repository.Has("a"));

			((ICleanuppable)repository).Cleanup();
			Assert.AreEqual(0, repository.Count);
		}

		[Test]
		public void IInstanceRepository_IsImplementableWithTypeKeyedRegistry()
		{
			IInstanceRepository registry = new InstanceRegistry();

			registry.Add("text");
			registry.Add(typeof(int), 42);

			Assert.IsTrue(registry.Has<string>());
			Assert.AreEqual("text", registry.Get<string>());
			Assert.AreEqual(42, registry.Get(typeof(int)));
			Assert.IsTrue(registry.TryGet<string>(out string text));
			Assert.AreEqual("text", text);
			Assert.AreEqual(2, registry.Count);

			registry.Remove<string>();
			Assert.IsFalse(registry.Has<string>());

			((IDisposable)registry).Dispose();
			Assert.AreEqual(0, registry.Count);
		}

		[Test]
		public void FactoryContracts_AreImplementable()
		{
			IRepositoryFactory dictionary = new DictionaryFactory();
			IBPlusTreeRepositoryFactory tree = new TreeFactory();
			IConcurrentRepositoryFactory concurrent = new ConcurrentFactory();

			IRepository<string, int> fromDictionary = dictionary.BuildDictionaryRepository<string, int>();

			Assert.IsNotNull(fromDictionary);
			Assert.IsNotNull(dictionary.BuildDictionaryRepository<string, int>(StringComparer.Ordinal));
			Assert.IsNotNull(dictionary.BuildDictionaryInstanceRepository());
			Assert.IsNotNull(tree.BuildBPlusTreeRepository<string, int>((IBPlusTreeMap<string, int>)null));
			Assert.IsNotNull(concurrent.BuildConcurrentDictionaryRepository<string, int>());
			Assert.IsNotNull(concurrent.BuildConcurrentDictionaryInstanceRepository());
		}

		private static bool IsGenericEnumerableOf(Type type, Type argument)
		{
			return type.IsGenericType
				&& type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
				&& type.GetGenericArguments()[0] == argument;
		}

		private sealed class DictionaryRepository : IRepository<string, int>
		{
			private readonly Dictionary<string, int> values = new Dictionary<string, int>();

			public bool Has(string key) => values.ContainsKey(key);

			public int Get(string key) => values[key];

			public bool TryGet(string key, out int value) => values.TryGetValue(key, out value);

			public int this[string key]
			{
				get => values[key];
				set => values[key] = value;
			}

			public int Count => values.Count;

			public IEnumerable<string> Keys => values.Keys;

			public IEnumerable<int> Values => values.Values;

			public void Add(string key, int value) => values.Add(key, value);

			public bool TryAdd(string key, int value)
			{
				if (values.ContainsKey(key))
				{
					return false;
				}

				values[key] = value;

				return true;
			}

			public void Update(string key, int value) => values[key] = value;

			public bool TryUpdate(string key, int value)
			{
				if (!values.ContainsKey(key))
				{
					return false;
				}

				values[key] = value;

				return true;
			}

			public void AddOrUpdate(string key, int value) => values[key] = value;

			public void Remove(string key) => values.Remove(key);

			public bool TryRemove(string key) => values.Remove(key);

			public void Clear() => values.Clear();

			public void Cleanup() => values.Clear();

			public void Dispose() => values.Clear();
		}

		private sealed class InstanceRegistry : IInstanceRepository
		{
			private readonly Dictionary<Type, object> values = new Dictionary<Type, object>();

			public bool Has<TValue>() => values.ContainsKey(typeof(TValue));

			public bool Has(Type valueType) => values.ContainsKey(valueType);

			public TValue Get<TValue>() => (TValue)values[typeof(TValue)];

			public object Get(Type valueType) => values[valueType];

			public bool TryGet<TValue>(out TValue value)
			{
				if (values.TryGetValue(typeof(TValue), out object stored))
				{
					value = (TValue)stored;

					return true;
				}

				value = default;

				return false;
			}

			public bool TryGet(Type valueType, out object valueObject)
				=> values.TryGetValue(valueType, out valueObject);

			public object this[Type valueType]
			{
				get => values[valueType];
				set => values[valueType] = value;
			}

			public int Count => values.Count;

			public IEnumerable<Type> Keys => values.Keys;

			public IEnumerable<object> Values => values.Values;

			public void Add<TValue>(TValue value) => values.Add(typeof(TValue), value);

			public void Add(Type valueType, object valueObject) => values.Add(valueType, valueObject);

			public bool TryAdd<TValue>(TValue value) => TryAdd(typeof(TValue), value);

			public bool TryAdd(Type valueType, object valueObject)
			{
				if (values.ContainsKey(valueType))
				{
					return false;
				}

				values[valueType] = valueObject;

				return true;
			}

			public void Update<TValue>(TValue value) => values[typeof(TValue)] = value;

			public void Update(Type valueType, object valueObject) => values[valueType] = valueObject;

			public bool TryUpdate<TValue>(TValue value) => TryUpdate(typeof(TValue), value);

			public bool TryUpdate(Type valueType, object valueObject)
			{
				if (!values.ContainsKey(valueType))
				{
					return false;
				}

				values[valueType] = valueObject;

				return true;
			}

			public void AddOrUpdate<TValue>(TValue value) => values[typeof(TValue)] = value;

			public void AddOrUpdate(Type valueType, object valueObject) => values[valueType] = valueObject;

			public void Remove<TValue>() => values.Remove(typeof(TValue));

			public void Remove(Type valueType) => values.Remove(valueType);

			public bool TryRemove<TValue>() => values.Remove(typeof(TValue));

			public bool TryRemove(Type valueType) => values.Remove(valueType);

			public void Clear() => values.Clear();

			public void Cleanup() => values.Clear();

			public void Dispose() => values.Clear();
		}

		private sealed class DictionaryFactory : IRepositoryFactory
		{
			public IRepository<TKey, TValue> BuildDictionaryRepository<TKey, TValue>()
				=> new DictionaryRepositoryStub<TKey, TValue>();

			public IRepository<TKey, TValue> BuildDictionaryRepository<TKey, TValue>(
				IEqualityComparer<TKey> comparer)
				=> new DictionaryRepositoryStub<TKey, TValue>();

			public IInstanceRepository BuildDictionaryInstanceRepository() => new InstanceRegistry();
		}

		private sealed class TreeFactory : IBPlusTreeRepositoryFactory
		{
			public IRepository<TKey, TValue> BuildBPlusTreeRepository<TKey, TValue>()
				=> new DictionaryRepositoryStub<TKey, TValue>();

			public IRepository<TKey, TValue> BuildBPlusTreeRepository<TKey, TValue>(
				IBPlusTreeMap<TKey, TValue> database)
				=> new DictionaryRepositoryStub<TKey, TValue>();
		}

		private sealed class ConcurrentFactory : IConcurrentRepositoryFactory
		{
			public IRepository<TKey, TValue> BuildConcurrentDictionaryRepository<TKey, TValue>()
				=> new DictionaryRepositoryStub<TKey, TValue>();

			public IRepository<TKey, TValue> BuildConcurrentBPlusTreeRepository<TKey, TValue>()
				=> new DictionaryRepositoryStub<TKey, TValue>();

			public IInstanceRepository BuildConcurrentDictionaryInstanceRepository() => new InstanceRegistry();
		}

		private sealed class DictionaryRepositoryStub<TKey, TValue> : IRepository<TKey, TValue>
		{
			public bool Has(TKey key) => false;

			public TValue Get(TKey key) => default;

			public bool TryGet(TKey key, out TValue value)
			{
				value = default;

				return false;
			}

			public TValue this[TKey key]
			{
				get => default;
				set { }
			}

			public int Count => 0;

			public IEnumerable<TKey> Keys => Array.Empty<TKey>();

			public IEnumerable<TValue> Values => Array.Empty<TValue>();

			public void Add(TKey key, TValue value) { }

			public bool TryAdd(TKey key, TValue value) => false;

			public void Update(TKey key, TValue value) { }

			public bool TryUpdate(TKey key, TValue value) => false;

			public void AddOrUpdate(TKey key, TValue value) { }

			public void Remove(TKey key) { }

			public bool TryRemove(TKey key) => false;

			public void Clear() { }

			public void Cleanup() { }

			public void Dispose() { }
		}
	}
}
