using System;
using System.Collections.Generic;

using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Address;
using HereticalSolutions.ObjectPools.Decorators.Address.Builders;
using HereticalSolutions.ObjectPools.Decorators.Address.Factories;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.UUID.Generation;
using HereticalSolutions.UUID.Mapping;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// The address router: <c>DecoratedWithAddresses</c> wraps the built pool in an
	/// <see cref="AddressDecoratorLeasePool{TUUID, T}"/> over real child lease pools
	/// keyed by UUID, an <see cref="AddressArgument{TUUID}"/> routes the pop by
	/// address string (resolved through the real merged UUID registry), the resolved
	/// address is stamped onto the lease metadata, and pushes route back by that
	/// stamp. The registry and allocator are the real merged implementations, so a
	/// stub cannot make a wrong expectation self-confirming.
	/// </summary>
	public class AddressDecoratorTests
	{
		private static UUIDRegistry<Guid> NewRegistry()
		{
			return new UUIDRegistry<Guid>(
				new OneToOneMapFactory(null)
					.BuildDictionaryOneToOneMap<string, Guid>());
		}

		private static GUIDAllocationController NewAllocator()
		{
			return new GUIDAllocationController(
				new HashSet<Guid>());
		}

		private static LeaseObjectPoolBuilder<int> NewChildBuilder(
			int baseValue)
		{
			return new LeaseObjectPoolBuilder<int>(
					Factories.PoolCoreFactories.Instance,
					Factories.LeasePoolFactories.Instance)
				.New()
				.WithAllocationDelegate(() => baseValue)
				.WithMetadata(new MetadataBindingDescriptor
				{
					BindingType = typeof(IContainsAddress<Guid>),
					ConcreteType = typeof(AddressMetadata<Guid>),
				});
		}

		private static LeaseObjectPoolBuilder<int> NewChildBuilderWithoutAddressMetadata(
			int baseValue)
		{
			return new LeaseObjectPoolBuilder<int>(
					Factories.PoolCoreFactories.Instance,
					Factories.LeasePoolFactories.Instance)
				.New()
				.WithAllocationDelegate(() => baseValue);
		}

		private static AddressDecoratorLeasePool<Guid, int> BuildRouter(
			string[] addresses,
			IDictionary<string, int> values,
			IUUIDRegistry<Guid> registry,
			IUUIDAllocationController<Guid> allocator,
			out IRepository<Guid, ILeasePool<int>> childPools)
		{
			childPools = new RepositoryFactory(null)
				.BuildDictionaryRepository<Guid, ILeasePool<int>>();

			var pool = new LeaseObjectPoolBuilder<int>(
					Factories.PoolCoreFactories.Instance,
					Factories.LeasePoolFactories.Instance)
				.New()
				.WithAllocationDelegate(() => -1)
				.DecoratedWithAddresses<Guid, int, string[], string>(
					addresses,
					context => context.Length,
					(context, index) => context[index],
					context => context,
					context => NewChildBuilder(values[context]),
					AddressDecoratorPoolFactory.Instance,
					childPools,
					registry,
					allocator)
				.Build();

			return (AddressDecoratorLeasePool<Guid, int>)pool;
		}

		private static IDictionary<string, int> Values()
		{
			return new Dictionary<string, int>
			{
				{ "/a", 10 },
				{ "/b", 20 },
			};
		}

		[Test]
		public void DecoratedWithAddresses_WrapsBuiltPoolAsAddressRouter()
		{
			var registry = NewRegistry();

			var pool = BuildRouter(
				new[] { "/a", "/b" },
				Values(),
				registry,
				NewAllocator(),
				out var childPools);

			// The built CurrentPool is the router itself, not the bare core.
			Assert.IsInstanceOf<AddressDecoratorLeasePool<Guid, int>>(pool);
			Assert.AreSame(childPools, pool.ChildPools);
			Assert.AreEqual(2, childPools.Count);
		}

		[Test]
		public void Pop_RoutesToTheChildPoolRegisteredUnderTheAddress()
		{
			var pool = BuildRouter(
				new[] { "/a", "/b" },
				Values(),
				NewRegistry(),
				NewAllocator(),
				out _);

			var fromA = pool.Pop(new IPoolPopArgument[]
			{
				new AddressArgument<Guid> { FullAddress = "/a" },
			});

			var fromB = pool.Pop(new IPoolPopArgument[]
			{
				new AddressArgument<Guid> { FullAddress = "/b" },
			});

			Assert.AreEqual(10, fromA.Value);
			Assert.AreEqual(20, fromB.Value);
		}

		[Test]
		public void Pop_ResolvesAndStampsTheAddressMetadataOntoTheLease()
		{
			var registry = NewRegistry();

			var pool = BuildRouter(
				new[] { "/a" },
				Values(),
				registry,
				NewAllocator(),
				out _);

			var lease = pool.Pop(new IPoolPopArgument[]
			{
				new AddressArgument<Guid> { FullAddress = "/a" },
			});

			Assert.IsTrue(lease.Metadata.TryGet<IContainsAddress<Guid>>(out var metadata));
			Assert.AreEqual("/a", metadata.FullAddress);
			Assert.AreNotEqual(Guid.Empty, metadata.UUID);

			// The stamped UUID is the registry's resolution, not an invented one.
			Assert.IsTrue(registry.TryGetUUIDByPath("/a", out var resolved));

			Assert.AreEqual(resolved, metadata.UUID);

			Assert.IsInstanceOf<AddressMetadata<Guid>>(metadata);
		}

		[Test]
		public void Registry_RoundTripsTheAddressAndItsResolvedUuid()
		{
			var registry = NewRegistry();

			BuildRouter(
				new[] { "/a", "/b" },
				Values(),
				registry,
				NewAllocator(),
				out _);

			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsTrue(registry.TryGetUUIDByPath("/a", out var uuid));
			Assert.IsTrue(registry.HasUUID(uuid));
			Assert.IsTrue(registry.TryGetPathByUUID(uuid, out var path));
			Assert.AreEqual("/a", path);

			Assert.IsTrue(registry.TryGetUUIDByPath("/b", out var otherUuid));
			Assert.AreNotEqual(uuid, otherUuid);
		}

		[Test]
		public void Push_RoutesBackToTheStampedAddress()
		{
			var pool = BuildRouter(
				new[] { "/a", "/b" },
				Values(),
				NewRegistry(),
				NewAllocator(),
				out _);

			var lease = pool.Pop(new IPoolPopArgument[]
			{
				new AddressArgument<Guid> { FullAddress = "/b" },
			});

			pool.Push(lease);

			// The lease returned to the /b child, so popping /b hands it back.
			var again = pool.Pop(new IPoolPopArgument[]
			{
				new AddressArgument<Guid> { FullAddress = "/b" },
			});

			Assert.AreSame(lease, again);
		}

		[Test]
		public void Push_LeaseWithoutAddressMetadata_ThrowsForeignElementException()
		{
			var childPools = new RepositoryFactory(null)
				.BuildDictionaryRepository<Guid, ILeasePool<int>>();

			var pool = new LeaseObjectPoolBuilder<int>(
					Factories.PoolCoreFactories.Instance,
					Factories.LeasePoolFactories.Instance)
				.New()
				.WithAllocationDelegate(() => -1)
				.DecoratedWithAddresses<Guid, int, string[], string>(
					new[] { "/a" },
					context => context.Length,
					(context, index) => context[index],
					context => context,
					context => NewChildBuilderWithoutAddressMetadata(10),
					AddressDecoratorPoolFactory.Instance,
					childPools,
					NewRegistry(),
					NewAllocator())
				.Build();

			var lease = pool.Pop(new IPoolPopArgument[]
			{
				new AddressArgument<Guid> { FullAddress = "/a" },
			});

			Assert.Throws<ForeignElementException>(() => pool.Push(lease));
		}

		[Test]
		public void Pop_WithoutAnAddressArgument_ThrowsPoolException()
		{
			var pool = BuildRouter(
				new[] { "/a" },
				Values(),
				NewRegistry(),
				NewAllocator(),
				out _);

			Assert.Throws<PoolException>(() => pool.Pop());
		}

		[Test]
		public void Pop_ForAnUnregisteredAddress_ThrowsPoolException()
		{
			var pool = BuildRouter(
				new[] { "/a" },
				Values(),
				NewRegistry(),
				NewAllocator(),
				out _);

			Assert.Throws<PoolException>(
				() => pool.Pop(new IPoolPopArgument[]
				{
					new AddressArgument<Guid> { FullAddress = "/missing" },
				}));
		}

		[Test]
		public void AddPool_RollsBackTheRegistryAndAllocator_OnChildPoolConflict()
		{
			var childPools = new RepositoryFactory(null)
				.BuildDictionaryRepository<Guid, ILeasePool<int>>();

			var registry = NewRegistry();

			// Occupy the key the controller will hand out, so the child-pool
			// registration conflicts after the registry add has already succeeded.
			var uuid = Guid.NewGuid();

			childPools.Add(uuid, NewChildBuilder(5).Build());

			var controller = new FixedAllocationController(uuid);

			var router = new AddressDecoratorLeasePool<Guid, int>(
				childPools,
				registry,
				controller,
				null);

			Assert.IsFalse(router.AddPool("/x", NewChildBuilder(1).Build()));

			// The partially-applied registry entry and allocation are undone.
			Assert.IsFalse(registry.HasPath("/x"));
			Assert.IsFalse(registry.HasUUID(uuid));
			Assert.IsTrue(controller.Freed);
			Assert.AreEqual(1, childPools.Count);
		}

		[Test]
		public void RemovePool_UnregistersTheAddressAndFreesTheUuid()
		{
			var registry = NewRegistry();
			var controller = NewAllocator();
			var childPools = new RepositoryFactory(null)
				.BuildDictionaryRepository<Guid, ILeasePool<int>>();

			var router = new AddressDecoratorLeasePool<Guid, int>(
				childPools,
				registry,
				controller,
				null);

			Assert.IsTrue(router.AddPool("/a", NewChildBuilder(5).Build()));

			Assert.IsTrue(registry.TryGetUUIDByPath("/a", out var uuid));

			Assert.IsTrue(router.RemovePool("/a"));
			Assert.IsFalse(registry.HasPath("/a"));
			Assert.IsFalse(controller.IsAllocated(uuid));
			Assert.AreEqual(0, childPools.Count);
		}

		[Test]
		public void RemovePool_ReturnsFalse_ForAnUnknownAddress()
		{
			var router = new AddressDecoratorLeasePool<Guid, int>(
				new RepositoryFactory(null).BuildDictionaryRepository<Guid, ILeasePool<int>>(),
				NewRegistry(),
				NewAllocator(),
				null);

			Assert.IsFalse(router.RemovePool("/missing"));
		}

		[Test]
		public void AddressArgumentAndMetadata_RoundTripTheirValues()
		{
			var uuid = Guid.NewGuid();

			var argument = new AddressArgument<Guid>
			{
				FullAddress = "/a",
				UUID = uuid,
			};

			Assert.AreEqual("/a", argument.FullAddress);
			Assert.AreEqual(uuid, argument.UUID);

			IContainsAddress<Guid> metadata = new AddressMetadata<Guid>
			{
				FullAddress = "/a",
				UUID = uuid,
			};

			Assert.AreEqual("/a", metadata.FullAddress);
			Assert.AreEqual(uuid, metadata.UUID);

			Assert.AreEqual(Guid.Empty, new AddressArgument<Guid>().UUID);
			Assert.IsNull(new AddressMetadata<Guid>().FullAddress);
		}

		private sealed class FixedAllocationController
			: IUUIDAllocationController<Guid>
		{
			private readonly Guid uuid;

			private bool allocated = true;

			public bool Freed;

			public FixedAllocationController(
				Guid uuid)
			{
				this.uuid = uuid;
			}

			public bool ValidateUUID(
				Guid id)
			{
				return id != Guid.Empty;
			}

			public bool IsAllocated(
				Guid id)
			{
				return allocated && id == uuid;
			}

			public bool AllocateUUID(
				out Guid id)
			{
				id = uuid;

				allocated = true;

				return true;
			}

			public bool FreeUUID(
				Guid id)
			{
				allocated = false;

				Freed = true;

				return true;
			}
		}
	}
}
