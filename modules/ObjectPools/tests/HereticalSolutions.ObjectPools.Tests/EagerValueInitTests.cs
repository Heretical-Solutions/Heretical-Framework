using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Allocations;
using HereticalSolutions.Allocations.Async;
using HereticalSolutions.Asynchronous;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Address;
using HereticalSolutions.ObjectPools.Decorators.Address.Builders;
using HereticalSolutions.ObjectPools.Decorators.Address.Factories;
using HereticalSolutions.ObjectPools.Decorators.Cleanup;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Builders;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Factories;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.UUID.Generation;
using HereticalSolutions.UUID.Mapping;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Lease value-initialisation timing: a lease pool's <c>PoolPolicy.ValueInit</c>
	/// selects whether each lease's value is allocated during population
	/// (<see cref="EValueInit.EAGER"/>) or on first pop
	/// (<see cref="EValueInit.LAZY"/>). Every case pins real behaviour through the
	/// builder, the value-allocation ledger, and the value-allocation callback; no
	/// case is a tautology. <c>EAGER</c> must allocate the value before the first
	/// pop, must never allocate a second value on activation, must keep the
	/// status-based activation discriminator correct for both reference and value
	/// <c>T</c>, and must account every eagerly allocated value through the
	/// recycle/cleanup/dispose lifecycle.
	/// </summary>
	public class EagerValueInitTests
	{
		private interface IContainsNumber
		{
			int Number { get; set; }
		}

		private sealed class NumberMetadata
			: IContainsNumber
		{
			public int Number { get; set; }
		}

		private sealed class UnrelatedMetadata
		{
		}

		private struct ValueMetadata
			: IContainsNumber
		{
			public int Number { get; set; }
		}

		private sealed class LedgerElement
			: ICleanuppable,
			  IDisposable
		{
			public readonly int Id;

			public int CleanupCount;

			public int DisposeCount;

			public LedgerElement(
				int id)
			{
				Id = id;
			}

			public void Cleanup() => CleanupCount++;

			public void Dispose() => DisposeCount++;
		}

		/// <summary>
		/// The independent allocation ledger oracle: records every value produced by
		/// an allocation delegate so a test can prove every allocated value is
		/// accounted exactly once across the lease lifecycle.
		/// </summary>
		private sealed class AllocationLedger<T>
		{
			private readonly Func<T> factory;

			public readonly List<T> Produced = new List<T>();

			public AllocationLedger(
				Func<T> factory = null)
			{
				this.factory = factory;
			}

			public T Allocate()
			{
				var value = factory();

				Produced.Add(value);

				return value;
			}

			public T Record(
				T value)
			{
				Produced.Add(value);

				return value;
			}

			public int Count => Produced.Count;
		}

		private sealed class RecordingCallback<T>
			: IAllocationCallback<T>
		{
			public int Count;

			public readonly List<T> Instances = new List<T>();

			public void OnAllocated(
				T instance)
			{
				Count++;

				Instances.Add(instance);
			}
		}

		private static PoolPolicy EagerPolicy(
			int initialPopulation,
			EDrainResponse drain = EDrainResponse.EXPAND)
		{
			return new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(initialPopulation))
				.WithPopulationTiming(EPopulationTiming.EAGER)
				.WithValueInit(EValueInit.EAGER)
				.WithDrainResponse(drain)
				.Build(isLease: true);
		}

		private static PoolPolicy LazyValuePolicy(
			int initialPopulation)
		{
			return new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(initialPopulation))
				.WithPopulationTiming(EPopulationTiming.EAGER)
				.WithValueInit(EValueInit.LAZY)
				.Build(isLease: true);
		}

		private static LeaseObjectPoolBuilder<T> NewBuilder<T>()
		{
			return new LeaseObjectPoolBuilder<T>(
				Factories.PoolCoreFactories.Instance,
				Factories.LeasePoolFactories.Instance);
		}

		#region Eager reference type

		[Test]
		public void EagerValueInit_ReferenceType_AllocatesValueDuringBuildBeforeFirstPop()
		{
			var id = 0;

			var ledger = new AllocationLedger<LedgerElement>(
				() => new LedgerElement(++id));

			var pool = NewBuilder<LedgerElement>()
				.New()
				.WithPolicy(EagerPolicy(3))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			// The value for every eagerly populated lease is allocated before any
			// pop, not on activation.
			Assert.AreEqual(3, ledger.Count);
		}

		[Test]
		public void EagerValueInit_ReferenceType_AllocationCallbackFiresDuringBuild()
		{
			var id = 0;

			var ledger = new AllocationLedger<LedgerElement>(
				() => new LedgerElement(++id));

			var callback = new RecordingCallback<LedgerElement>();

			NewBuilder<LedgerElement>()
				.New()
				.WithPolicy(EagerPolicy(3))
				.WithAllocationDelegate(() => ledger.Allocate())
				.WithValueAllocationCallback(callback)
				.Build();

			Assert.AreEqual(3, ledger.Count);
			Assert.AreEqual(3, callback.Count);
		}

		[Test]
		public void EagerValueInit_ReferenceType_PopReusesEagerValueWithoutSecondAllocation()
		{
			var id = 0;

			var ledger = new AllocationLedger<LedgerElement>(
				() => new LedgerElement(++id));

			var pool = NewBuilder<LedgerElement>()
				.New()
				.WithPolicy(EagerPolicy(2))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			Assert.AreEqual(2, ledger.Count);

			var first = pool.Pop();
			var second = pool.Pop();

			Assert.AreEqual(EPoolLeaseStatus.POPPED, first.Status);
			Assert.AreEqual(EPoolLeaseStatus.POPPED, second.Status);

			CollectionAssert.Contains(ledger.Produced, first.Value);
			CollectionAssert.Contains(ledger.Produced, second.Value);

			// Activation must not allocate a second value.
			Assert.AreEqual(2, ledger.Count);
		}

		[Test]
		public void EagerValueInit_ReferenceType_EagerValuesAccountedOnCleanup()
		{
			var id = 0;

			var ledger = new AllocationLedger<LedgerElement>(
				() => new LedgerElement(++id));

			var pool = NewBuilder<LedgerElement>()
				.New()
				.WithPolicy(EagerPolicy(2))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			((ICleanuppable)pool).Cleanup();

			Assert.AreEqual(2, ledger.Count);

			foreach (var element in ledger.Produced)
				Assert.AreEqual(1, element.CleanupCount);
		}

		[Test]
		public void EagerValueInit_ReferenceType_EagerValuesAccountedOnDispose()
		{
			var id = 0;

			var ledger = new AllocationLedger<LedgerElement>(
				() => new LedgerElement(++id));

			var pool = NewBuilder<LedgerElement>()
				.New()
				.WithPolicy(EagerPolicy(2))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			((IDisposable)pool).Dispose();

			Assert.AreEqual(2, ledger.Count);

			foreach (var element in ledger.Produced)
				Assert.AreEqual(1, element.DisposeCount);
		}

		[Test]
		public void EagerValueInit_ReferenceType_RecycleReissuesEagerValueWithoutReallocation()
		{
			var id = 0;

			var ledger = new AllocationLedger<LedgerElement>(
				() => new LedgerElement(++id));

			var pool = NewBuilder<LedgerElement>()
				.New()
				.WithPolicy(EagerPolicy(2, EDrainResponse.RECYCLE_OLDEST))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			Assert.AreEqual(2, ledger.Count);

			var first = pool.Pop();
			pool.Pop();

			// Drained: the recycle drain re-issues the oldest checkout with its
			// already-allocated eager value; no new value is allocated.
			var recycled = pool.Pop();

			Assert.AreSame(first, recycled);
			Assert.AreEqual(EPoolLeaseStatus.POPPED, recycled.Status);
			Assert.AreEqual(2, ledger.Count);
		}

		#endregion

		#region Eager value type

		[Test]
		public void EagerValueInit_ValueType_AllocatesValueDuringBuildBeforeFirstPop()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			NewBuilder<int>()
				.New()
				.WithPolicy(EagerPolicy(3))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			Assert.AreEqual(3, ledger.Count);
			CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, ledger.Produced);
		}

		[Test]
		public void EagerValueInit_ValueType_PopReturnsEagerValueWithoutSecondAllocation()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = NewBuilder<int>()
				.New()
				.WithPolicy(EagerPolicy(2))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			Assert.AreEqual(2, ledger.Count);

			var first = pool.Pop();
			var second = pool.Pop();

			CollectionAssert.Contains(ledger.Produced, first.Value);
			CollectionAssert.Contains(ledger.Produced, second.Value);

			Assert.AreEqual(2, ledger.Count);
		}

		[Test]
		public void EagerValueInit_ValueType_StatusLifecycleKeepsDefaultOutOfTheDiscriminator()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = NewBuilder<int>()
				.New()
				.WithPolicy(EagerPolicy(1))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			// An eager value lease is available (PUSHED) with a value already
			// allocated; default(T) is never mistaken for an initialised value
			// because activation is status-based, not value-based.
			var lease = pool.Pop();

			Assert.AreEqual(EPoolLeaseStatus.POPPED, lease.Status);
			Assert.AreEqual(1, lease.Value);

			pool.Push(lease);

			Assert.AreEqual(EPoolLeaseStatus.PUSHED, lease.Status);

			var again = pool.Pop();

			Assert.AreSame(lease, again);
			Assert.AreEqual(1, again.Value);

			// No reallocation across the pop/push/pop cycle.
			Assert.AreEqual(1, ledger.Count);
		}

		#endregion

		#region Lazy value init (unchanged)

		[Test]
		public void LazyValueInit_EagerPopulation_AllocatesNothingDuringBuildAndOnceOnFirstPop()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = NewBuilder<int>()
				.New()
				.WithPolicy(LazyValuePolicy(2))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			Assert.AreEqual(0, ledger.Count);

			var lease = pool.Pop();

			Assert.AreEqual(1, ledger.Count);
			Assert.AreEqual(1, lease.Value);
		}

		[Test]
		public void LazyValueInit_DefaultPolicy_AllocatesOnFirstPopOnly()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = NewBuilder<int>()
				.New()
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			Assert.AreEqual(0, ledger.Count);

			pool.Pop();

			Assert.AreEqual(1, ledger.Count);
		}

		#endregion

		#region Adoption (EAGER has no uninitialized lease; adoption requires LAZY)

		[Test]
		public void EagerValueInit_AdoptionFindsNoUninitializedLease()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = NewBuilder<int>()
				.New()
				.WithPolicy(EagerPolicy(2))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			// Every eagerly populated lease carries an allocated value, so there is
			// no value-uninitialized lease for adoption to fill.
			var adopted = pool.TryAdopt(999, out _);

			Assert.IsFalse(adopted);
		}

		[Test]
		public void LazyValueInit_AdoptionStillFillsAnUninitializedLease()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = NewBuilder<int>()
				.New()
				.WithPolicy(LazyValuePolicy(2))
				.WithAllocationDelegate(() => ledger.Allocate())
				.Build();

			var adopted = pool.TryAdopt(999, out var lease);

			Assert.IsTrue(adopted);
			Assert.AreEqual(999, lease.Value);
			Assert.AreEqual(0, ledger.Count);
		}

		#endregion

		#region Metadata mismatch

		[Test]
		public void EagerValueInit_MetadataMismatch_ThrowsDuringBuild()
		{
			var pool = NewBuilder<int>()
				.New()
				.WithPolicy(EagerPolicy(2))
				.WithMetadata(new MetadataBindingDescriptor
				{
					BindingType = typeof(IContainsNumber),
					ConcreteType = typeof(UnrelatedMetadata),
				});

			Assert.Throws<InvalidOperationException>(() => pool.Build());
		}

		[Test]
		public void EagerValueInit_ValueTypeMetadataSlot_Resolves()
		{
			var pool = NewBuilder<int>()
				.New()
				.WithPolicy(EagerPolicy(1))
				.WithMetadata(new MetadataBindingDescriptor
				{
					BindingType = typeof(IContainsNumber),
					ConcreteType = typeof(ValueMetadata),
				})
				.Build();

			var metadata = pool.Pop().Metadata;

			Assert.IsTrue(metadata.Has<IContainsNumber>());
			Assert.AreEqual(0, metadata.Get<IContainsNumber>().Number);
		}

		#endregion

		#region Decorator families

		[Test]
		public void EagerValueInit_CleanupDecorator_CleansTheValueOnPopAndPush()
		{
			var id = 0;

			var ledger = new AllocationLedger<LedgerElement>(
				() => new LedgerElement(++id));

			var pool = NewBuilder<LedgerElement>()
				.New()
				.WithPolicy(EagerPolicy(1))
				.WithAllocationDelegate(() => ledger.Allocate())
				.DecoratedWithCleanup(CleanupDecoratorPoolFactory.Instance)
				.Build();

			var lease = pool.Pop();

			Assert.IsNotNull(lease.Value);

			lease.Push();

			Assert.AreEqual(2, lease.Value.CleanupCount);
		}

		[Test]
		public void EagerValueInit_AddressRouter_ChildrenEagerlyAllocateDuringBuild()
		{
			var childLedger = new AllocationLedger<int>(
				() => 0);

			var pool = BuildAddressRouter(
				childLedger,
				out _);

			Assert.IsNotNull(pool);

			// Every child pool is an eagerly value-initialised lease pool, so both
			// child values are allocated when the router is built.
			Assert.AreEqual(2, childLedger.Count);
		}

		[Test]
		public void EagerValueInit_AddressRouter_PopReturnsTheEagerChildValue()
		{
			var childLedger = new AllocationLedger<int>(
				() => 0);

			var pool = BuildAddressRouter(
				childLedger,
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

		private static AddressDecoratorLeasePool<Guid, int> BuildAddressRouter(
			AllocationLedger<int> childLedger,
			out IRepository<Guid, ILeasePool<int>> childPools)
		{
			var values = new Dictionary<string, int>
			{
				{ "/a", 10 },
				{ "/b", 20 },
			};

			childPools = new RepositoryFactory(null)
				.BuildDictionaryRepository<Guid, ILeasePool<int>>();

			var pool = NewBuilder<int>()
				.New()
				.WithAllocationDelegate(() => -1)
				.DecoratedWithAddresses<Guid, int, string[], string>(
					new[] { "/a", "/b" },
					context => context.Length,
					(context, index) => context[index],
					context => context,
					context => NewEagerChildBuilder(
						values[context],
						childLedger),
					AddressDecoratorPoolFactory.Instance,
					childPools,
					new UUIDRegistry<Guid>(
						new OneToOneMapFactory(null)
							.BuildDictionaryOneToOneMap<string, Guid>()),
					new GUIDAllocationController(new HashSet<Guid>()))
				.Build();

			return (AddressDecoratorLeasePool<Guid, int>)pool;
		}

		private static LeaseObjectPoolBuilder<int> NewEagerChildBuilder(
			int baseValue,
			AllocationLedger<int> ledger)
		{
			return NewBuilder<int>()
				.New()
				.WithPolicy(EagerPolicy(1))
				.WithAllocationDelegate(() => ledger.Record(baseValue))
				.WithMetadata(new MetadataBindingDescriptor
				{
					BindingType = typeof(IContainsAddress<Guid>),
					ConcreteType = typeof(AddressMetadata<Guid>),
				});
		}

		#endregion

		#region Async lease core (no eager population path exists; unchanged lazy activation)

		[Test]
		public void AsyncLeaseCore_LazyActivation_AllocatesValueOnFirstPop()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = BuildAsyncLeasePool(LazyValuePolicyForAsync(), ledger);

			var lease = pool
				.Pop(new AsyncExecutionContext
				{
					CancellationToken = System.Threading.CancellationToken.None,
				})
				.GetAwaiter()
				.GetResult();

			Assert.AreEqual(1, ledger.Count);
			Assert.AreEqual(1, lease.Value);
		}

		[Test]
		public void AsyncLeaseCore_ValueInitEager_StillLazilyAllocatesCorrectValue()
		{
			var counter = 0;

			var ledger = new AllocationLedger<int>(
				() => ++counter);

			var pool = BuildAsyncLeasePool(EagerPolicyForAsync(2), ledger);

			var lease = pool
				.Pop(new AsyncExecutionContext
				{
					CancellationToken = System.Threading.CancellationToken.None,
				})
				.GetAwaiter()
				.GetResult();

			// The async lease core has no eager-population builder in the product;
			// its status-based activation still allocates exactly one value on
			// first pop, so no value-default lease is ever handed out.
			Assert.AreEqual(1, ledger.Count);
			Assert.AreEqual(1, lease.Value);
		}

		private static PoolPolicy LazyValuePolicyForAsync()
		{
			return new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(1))
				.WithPopulationTiming(EPopulationTiming.EAGER)
				.WithValueInit(EValueInit.LAZY)
				.Build(isAsync: true, isLease: true);
		}

		private static PoolPolicy EagerPolicyForAsync(
			int initialPopulation)
		{
			return new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(initialPopulation))
				.WithPopulationTiming(EPopulationTiming.EAGER)
				.WithValueInit(EValueInit.EAGER)
				.Build(isAsync: true, isLease: true);
		}

		private static AsyncLeasePoolCore<int> BuildAsyncLeasePool(
			PoolPolicy policy,
			AllocationLedger<int> ledger)
		{
			var leaseAllocationContext = new AsyncAllocationContext<IAsyncPoolLease<int>>(
				default,
				() => Task.FromResult<IAsyncPoolLease<int>>(
					new AsyncPoolLease<int>(new TestMetadata())),
				null);

			var valueAllocationContext = new AsyncAllocationContext<int>(
				default,
				() => Task.FromResult(ledger.Allocate()),
				null);

			var innerPool = new AsyncPoolCore<IAsyncPoolLease<int>>(
				new StackStorage<IAsyncPoolLease<int>>(0),
				policy,
				leaseAllocationContext,
				NullSyncStrategy.Instance,
				null);

			return new AsyncLeasePoolCore<int>(
				innerPool,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				NullSyncStrategy.Instance,
				null);
		}

		#endregion
	}
}
