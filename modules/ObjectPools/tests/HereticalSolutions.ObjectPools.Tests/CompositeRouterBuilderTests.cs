using System.Collections.Generic;

using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Address;
using HereticalSolutions.ObjectPools.Decorators.Address.Builders;
using HereticalSolutions.ObjectPools.Decorators.Address.Factories;
using HereticalSolutions.ObjectPools.Decorators.Variants;
using HereticalSolutions.ObjectPools.Decorators.Variants.Builders;
using HereticalSolutions.ObjectPools.Decorators.Variants.Factories;
using HereticalSolutions.RandomGeneration;
using HereticalSolutions.Repositories;
using HereticalSolutions.UUID.Generation;
using HereticalSolutions.UUID.Mapping;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Composite router builder tests: Address and Variants child-building builder
	/// extensions assemble a router with registered child pools.
	/// </summary>
	public class CompositeRouterBuilderTests
	{
		// Minimal settings graph for the composite router assembly.
		private sealed class ElementSettings
		{
			public string Name;

			public float Chance;
		}

		private sealed class PoolSettings
		{
			public ElementSettings[] Elements;
		}

		private static LeaseObjectPoolBuilder<int> MakeChildBuilder()
		{
			return new LeaseObjectPoolBuilder<int>(
				Factories.PoolCoreFactories.Instance,
				Factories.LeasePoolFactories.Instance)
				.New()
				.WithStorage(EPoolStorageKind.LINKED_LIST)
				.WithAllocationDelegate(() => 0);
		}

		[Test]
		public void DecoratedWithVariants_BuildsRouterWithChildren()
		{
			var settings = new PoolSettings
			{
				Elements = new[]
				{
					new ElementSettings { Name = "a", Chance = 0.5f },
					new ElementSettings { Name = "b", Chance = 0.5f },
				},
			};

			var childPools = new DictionaryRepository<int, ILeasePool<int>>();

			var rootBuilder = new LeaseObjectPoolBuilder<int>(
				Factories.PoolCoreFactories.Instance,
				Factories.LeasePoolFactories.Instance);

			var pool = rootBuilder
				.New()
				.WithStorage(EPoolStorageKind.LINKED_LIST)
				.WithAllocationDelegate(() => 0)
				.DecoratedWithVariants<int, PoolSettings, ElementSettings>(
					settings,
					getChildrenCount: s => s.Elements.Length,
					getChildContext: (s, i) => s.Elements[i],
					getChance: c => c.Chance,
					getChildPoolBuilder: c => MakeChildBuilder(),
					factory: VariantDecoratorPoolFactory.Instance,
					childPools: childPools,
					randomGenerator: new TestRandomGenerator(0f))
				.Build();

			Assert.IsInstanceOf<VariantDecoratorLeasePool<int>>(pool);

			var router = (VariantDecoratorLeasePool<int>)pool;

			Assert.AreEqual(2, router.ChildPools.Count);
		}

		[Test]
		public void DecoratedWithAddresses_BuildsRouterWithChildren()
		{
			var settings = new PoolSettings
			{
				Elements = new[]
				{
					new ElementSettings { Name = "soldier" },
					new ElementSettings { Name = "archer" },
				},
			};

			var childPools = new DictionaryRepository<byte, ILeasePool<int>>();

			var uuidRegistry = new TestUUIDRegistry<byte>();

			var uuidAllocator = new TestUUIDAllocationController<byte>();

			var rootBuilder = new LeaseObjectPoolBuilder<int>(
				Factories.PoolCoreFactories.Instance,
				Factories.LeasePoolFactories.Instance);

			var pool = rootBuilder
				.New()
				.WithStorage(EPoolStorageKind.LINKED_LIST)
				.WithAllocationDelegate(() => 0)
				.DecoratedWithAddresses<byte, int, PoolSettings, ElementSettings>(
					settings,
					getChildrenCount: s => s.Elements.Length,
					getChildContext: (s, i) => s.Elements[i],
					getAddress: c => c.Name,
					getChildPoolBuilder: c => MakeChildBuilder(),
					factory: AddressDecoratorPoolFactory.Instance,
					childPools: childPools,
					uuidRegistry: uuidRegistry,
					uuidAllocationController: uuidAllocator)
				.Build();

			Assert.IsInstanceOf<AddressDecoratorLeasePool<byte, int>>(pool);

			var router = (AddressDecoratorLeasePool<byte, int>)pool;

			Assert.AreEqual(2, router.ChildPools.Count);

			Assert.IsTrue(uuidRegistry.HasPath("soldier"));
			Assert.IsTrue(uuidRegistry.HasPath("archer"));
		}

		#region Test doubles

		private sealed class TestRandomGenerator : IRandomGenerator
		{
			private readonly float value;

			public TestRandomGenerator(float value) => this.value = value;

			public float Random(float min, float max) => value;
		}

		// Minimal dictionary-backed repository for the router's child pools.
		private sealed class DictionaryRepository<TKey, TValue>
			: IRepository<TKey, TValue>
		{
			private readonly Dictionary<TKey, TValue> map = new Dictionary<TKey, TValue>();

			public bool Has(TKey key) => map.ContainsKey(key);

			public TValue Get(TKey key) => map[key];

			public bool TryGet(TKey key, out TValue value) => map.TryGetValue(key, out value);

			public int Count => map.Count;

			public IEnumerable<TKey> Keys => map.Keys;

			public IEnumerable<TValue> Values => map.Values;

			public TValue this[TKey key] { get => map[key]; set => map[key] = value; }

			public void Add(TKey key, TValue value) => map.Add(key, value);

			public bool TryAdd(TKey key, TValue value)
			{
				if (map.ContainsKey(key)) return false;

				map[key] = value;

				return true;
			}

			public void Update(TKey key, TValue value) => map[key] = value;

			public bool TryUpdate(TKey key, TValue value)
			{
				if (!map.ContainsKey(key)) return false;

				map[key] = value;

				return true;
			}

			public void AddOrUpdate(TKey key, TValue value) => map[key] = value;

			public void Remove(TKey key) => map.Remove(key);

			public bool TryRemove(TKey key) => map.Remove(key);

			public void Clear() => map.Clear();

			public void Cleanup() => map.Clear();

			public void Dispose() => map.Clear();
		}

		private sealed class TestUUIDRegistry<TUUID> : IUUIDRegistry<TUUID>
			where TUUID : struct
		{
			private readonly Dictionary<string, TUUID> byPath = new Dictionary<string, TUUID>();

			private readonly Dictionary<TUUID, string> byUUID = new Dictionary<TUUID, string>();

			public bool HasUUID(TUUID uuid) => byUUID.ContainsKey(uuid);

			public bool HasPath(string path) => byPath.ContainsKey(path);

			public bool TryGetUUIDByPath(string path, out TUUID uuid) => byPath.TryGetValue(path, out uuid);

			public bool TryGetPathByUUID(TUUID uuid, out string path) => byUUID.TryGetValue(uuid, out path);

			public bool TryAdd(string path, TUUID uuid)
			{
				if (byPath.ContainsKey(path)) return false;

				byPath[path] = uuid;

				byUUID[uuid] = path;

				return true;
			}

			public bool TryModifyPath(TUUID uuid, string path) => false;

			public bool TryModifyUUID(string path, TUUID uuid) => false;

			public bool TryRemove(TUUID uuid)
			{
				if (!byUUID.TryGetValue(uuid, out var path)) return false;

				byUUID.Remove(uuid);

				byPath.Remove(path);

				return true;
			}

			public bool TryRemove(string path)
			{
				if (!byPath.TryGetValue(path, out var uuid)) return false;

				byUUID.Remove(uuid);

				byPath.Remove(path);

				return true;
			}

			public IEnumerable<TUUID> AllUUIDs => byUUID.Keys;

			public IEnumerable<string> AllPaths => byPath.Keys;
		}

		private sealed class TestUUIDAllocationController<TUUID> : IUUIDAllocationController<TUUID>
			where TUUID : struct
		{
			private int next;

			private readonly HashSet<TUUID> allocated = new HashSet<TUUID>();

			public bool ValidateUUID(TUUID id) => true;

			public bool IsAllocated(TUUID id) => allocated.Contains(id);

			public bool AllocateUUID(out TUUID id)
			{
				id = (TUUID)System.Convert.ChangeType(next++, typeof(TUUID));

				allocated.Add(id);

				return true;
			}

			public bool FreeUUID(TUUID id) => allocated.Remove(id);
		}

		#endregion
	}
}