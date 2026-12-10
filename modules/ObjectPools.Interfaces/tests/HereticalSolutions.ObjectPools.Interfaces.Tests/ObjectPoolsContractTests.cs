using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Interfaces.Tests
{
	[TestFixture]
	public class ObjectPoolsContractTests
	{
		[Test]
		public void PoolEnums_PreserveSourceNumericValues()
		{
			Assert.AreEqual(0, (int)EPopulationTiming.EAGER);
			Assert.AreEqual(1, (int)EPopulationTiming.LAZY);

			Assert.AreEqual(0, (int)EGrowthRule.ADD_ONE);
			Assert.AreEqual(1, (int)EGrowthRule.ADD_FIXED);
			Assert.AreEqual(2, (int)EGrowthRule.DOUBLE);
			Assert.AreEqual(3, (int)EGrowthRule.SCALE_BY);
			Assert.AreEqual(4, (int)EGrowthRule.CUSTOM);

			Assert.AreEqual(0, (int)EValueInit.EAGER);
			Assert.AreEqual(1, (int)EValueInit.LAZY);

			Assert.AreEqual(0, (int)EShrinkTrigger.NEVER);
			Assert.AreEqual(1, (int)EShrinkTrigger.ON_PUSH_RATIO);
			Assert.AreEqual(2, (int)EShrinkTrigger.ON_IDLE);
			Assert.AreEqual(3, (int)EShrinkTrigger.MANUAL_ONLY);

			Assert.AreEqual(0, (int)EShrinkAmount.REMOVE_FIXED);
			Assert.AreEqual(1, (int)EShrinkAmount.HALVE);
			Assert.AreEqual(2, (int)EShrinkAmount.DOWN_TO_MIN);

			Assert.AreEqual(0, (int)EElementDisposal.DISPOSE);
			Assert.AreEqual(1, (int)EElementDisposal.DROP);

			Assert.AreEqual(0, (int)EDrainResponse.EXPAND);
			Assert.AreEqual(1, (int)EDrainResponse.TRY_POP);
			Assert.AreEqual(2, (int)EDrainResponse.THROW);
			Assert.AreEqual(3, (int)EDrainResponse.RECYCLE_OLDEST);
			Assert.AreEqual(4, (int)EDrainResponse.RECYCLE_LRU);
			Assert.AreEqual(5, (int)EDrainResponse.WAIT);

			Assert.AreEqual(0, (int)EPoolLeaseStatus.UNINITIALIZED);
			Assert.AreEqual(1, (int)EPoolLeaseStatus.POPPED);
			Assert.AreEqual(2, (int)EPoolLeaseStatus.PUSHED);

			Assert.AreEqual(0, (int)EPoolStorageKind.STACK);
			Assert.AreEqual(1, (int)EPoolStorageKind.QUEUE);
			Assert.AreEqual(2, (int)EPoolStorageKind.LINKED_LIST);
			Assert.AreEqual(3, (int)EPoolStorageKind.PACKED_ARRAY);
		}

		[Test]
		public void PoolExceptionHierarchy_PreservesMessageAndInnerException()
		{
			var inner = new InvalidOperationException("inner");
			var baseException = new PoolException("base", inner);

			Assert.AreEqual("base", baseException.Message);
			Assert.AreSame(inner, baseException.InnerException);

			Assert.IsInstanceOf<PoolException>(new DoublePushException("double"));
			Assert.IsInstanceOf<PoolException>(new ForeignElementException("foreign"));
			Assert.IsInstanceOf<PoolException>(new PoolCapacityException("capacity"));
			Assert.IsInstanceOf<PoolException>(new PoolExhaustedException("exhausted"));
			Assert.IsInstanceOf<PoolException>(new PoolPolicyException("policy"));
			Assert.AreEqual("double", new DoublePushException("double").Message);
		}

		[Test]
		public void AllocationAmount_FactoriesPreserveCounts()
		{
			Assert.AreEqual(0, AllocationAmount.Zero().Count);
			Assert.AreEqual(1, AllocationAmount.One().Count);
			Assert.AreEqual(12, AllocationAmount.Fixed(12).Count);
		}

		[Test]
		public void GrowthRule_FactoriesPreserveRuleAndParameter()
		{
			var addOne = GrowthRule.AddOne();
			Assert.AreEqual(EGrowthRule.ADD_ONE, addOne.Rule);
			Assert.AreEqual(1, addOne.FixedAmount);
			Assert.AreEqual(1f, addOne.Factor);
			Assert.IsNull(addOne.CustomResolver);

			var fixedRule = GrowthRule.Fixed(7);
			Assert.AreEqual(EGrowthRule.ADD_FIXED, fixedRule.Rule);
			Assert.AreEqual(7, fixedRule.FixedAmount);

			var doubleRule = GrowthRule.Double();
			Assert.AreEqual(EGrowthRule.DOUBLE, doubleRule.Rule);
			Assert.AreEqual(2f, doubleRule.Factor);

			var scaleRule = GrowthRule.ScaleBy(1.5f);
			Assert.AreEqual(EGrowthRule.SCALE_BY, scaleRule.Rule);
			Assert.AreEqual(1.5f, scaleRule.Factor);

			var customRule = GrowthRule.Custom(capacity => capacity * 3);
			Assert.AreEqual(EGrowthRule.CUSTOM, customRule.Rule);
			Assert.AreEqual(9, customRule.CustomResolver(3));
		}

		[Test]
		public void PoolPolicy_DefaultIsEagerExpandDoublingWithoutLimits()
		{
			var policy = PoolPolicy.Default;

			Assert.AreEqual(8, policy.InitialPopulation.Count);
			Assert.AreEqual(EPopulationTiming.EAGER, policy.PopulationTiming);
			Assert.AreEqual(EValueInit.LAZY, policy.ValueInit);
			Assert.AreEqual(EDrainResponse.EXPAND, policy.DrainResponse);
			Assert.AreEqual(EDrainResponse.THROW, policy.OnMaxCapacity);
			Assert.AreEqual(EGrowthRule.DOUBLE, policy.Growth.Rule);
			Assert.IsNull(policy.MaxCapacity);
			Assert.AreEqual(0, policy.MinCapacity);
			Assert.AreEqual(EShrinkTrigger.NEVER, policy.ShrinkTrigger);
			Assert.AreEqual(0f, policy.ShrinkRatio);
			Assert.AreEqual(TimeSpan.Zero, policy.IdleDuration);
			Assert.AreEqual(EShrinkAmount.DOWN_TO_MIN, policy.ShrinkAmount);
			Assert.AreEqual(0, policy.ShrinkFixedAmount);
			Assert.AreEqual(EElementDisposal.DISPOSE, policy.ShrinkDisposal);
			Assert.IsFalse(policy.TrackPoppedOnDispose);
		}

		[Test]
		public void PoolPolicy_ConstructorPerformsNoValidation()
		{
			var policy = new PoolPolicy(
				AllocationAmount.Zero(),
				EPopulationTiming.LAZY,
				EValueInit.LAZY,
				EDrainResponse.WAIT,
				EDrainResponse.EXPAND,
				GrowthRule.Fixed(0),
				maxCapacity: -1,
				minCapacity: -2,
				shrinkTrigger: EShrinkTrigger.ON_PUSH_RATIO,
				shrinkRatio: 2f,
				idleDuration: TimeSpan.FromSeconds(-1),
				shrinkAmount: EShrinkAmount.REMOVE_FIXED,
				shrinkFixedAmount: 0,
				shrinkDisposal: EElementDisposal.DROP,
				trackPoppedOnDispose: true);

			Assert.AreEqual(EDrainResponse.WAIT, policy.DrainResponse);
			Assert.AreEqual(EDrainResponse.EXPAND, policy.OnMaxCapacity);
			Assert.AreEqual(-1, policy.MaxCapacity);
			Assert.AreEqual(-2, policy.MinCapacity);
			Assert.AreEqual(2f, policy.ShrinkRatio);
			Assert.IsTrue(policy.TrackPoppedOnDispose);
		}

		[Test]
		public void PoolPolicyBuilder_DefaultBuildMatchesDefaultPolicy()
		{
			var built = new PoolPolicyBuilder().Build();
			var expected = PoolPolicy.Default;

			Assert.AreEqual(expected.InitialPopulation.Count, built.InitialPopulation.Count);
			Assert.AreEqual(expected.PopulationTiming, built.PopulationTiming);
			Assert.AreEqual(expected.ValueInit, built.ValueInit);
			Assert.AreEqual(expected.DrainResponse, built.DrainResponse);
			Assert.AreEqual(expected.OnMaxCapacity, built.OnMaxCapacity);
			Assert.AreEqual(expected.Growth.Rule, built.Growth.Rule);
			Assert.AreEqual(expected.MaxCapacity, built.MaxCapacity);
			Assert.AreEqual(expected.MinCapacity, built.MinCapacity);
			Assert.AreEqual(expected.ShrinkTrigger, built.ShrinkTrigger);
			Assert.AreEqual(expected.ShrinkAmount, built.ShrinkAmount);
			Assert.AreEqual(expected.ShrinkDisposal, built.ShrinkDisposal);
			Assert.IsFalse(built.TrackPoppedOnDispose);
		}

		[Test]
		public void PoolPolicyBuilder_IsFluentAndMapsEverySetting()
		{
			var builder = new PoolPolicyBuilder();

			Assert.AreSame(builder, builder.WithInitialPopulation(AllocationAmount.Fixed(4)));
			Assert.AreSame(builder, builder.WithPopulationTiming(EPopulationTiming.LAZY));
			Assert.AreSame(builder, builder.WithValueInit(EValueInit.EAGER));
			Assert.AreSame(builder, builder.WithDrainResponse(EDrainResponse.TRY_POP));
			Assert.AreSame(builder, builder.OnMaxCapacity(EDrainResponse.THROW));
			Assert.AreSame(builder, builder.WithGrowth(GrowthRule.Fixed(2)));
			Assert.AreSame(builder, builder.WithMaxCapacity(16));
			Assert.AreSame(builder, builder.WithMinCapacity(2));
			Assert.AreSame(builder, builder.WithManualShrink(EShrinkAmount.REMOVE_FIXED, 3, EElementDisposal.DROP));
			Assert.AreSame(builder, builder.TrackPoppedOnDispose());

			var policy = builder.Build();

			Assert.AreEqual(4, policy.InitialPopulation.Count);
			Assert.AreEqual(EPopulationTiming.LAZY, policy.PopulationTiming);
			Assert.AreEqual(EValueInit.EAGER, policy.ValueInit);
			Assert.AreEqual(EDrainResponse.TRY_POP, policy.DrainResponse);
			Assert.AreEqual(EDrainResponse.THROW, policy.OnMaxCapacity);
			Assert.AreEqual(EGrowthRule.ADD_FIXED, policy.Growth.Rule);
			Assert.AreEqual(2, policy.Growth.FixedAmount);
			Assert.AreEqual(16, policy.MaxCapacity);
			Assert.AreEqual(2, policy.MinCapacity);
			Assert.AreEqual(EShrinkTrigger.MANUAL_ONLY, policy.ShrinkTrigger);
			Assert.AreEqual(EShrinkAmount.REMOVE_FIXED, policy.ShrinkAmount);
			Assert.AreEqual(3, policy.ShrinkFixedAmount);
			Assert.AreEqual(EElementDisposal.DROP, policy.ShrinkDisposal);
			Assert.IsTrue(policy.TrackPoppedOnDispose);
		}

		[Test]
		public void PoolPolicyBuilder_RejectsEveryIllegalCombination()
		{
			var cases = new List<(string Name, Action<PoolPolicyBuilder, bool, bool> Build)>
			{
				("negative min capacity", (b, a, l) => b.WithMinCapacity(-1).Build(a, l)),
				("min above initial", (b, a, l) => b.WithMinCapacity(9).Build(a, l)),
				("max below min", (b, a, l) => b.WithMinCapacity(4).WithMaxCapacity(3).Build(a, l)),
				("on-max expand", (b, a, l) => b.OnMaxCapacity(EDrainResponse.EXPAND).Build(a, l)),
				("sync wait drain", (b, a, l) => b.WithDrainResponse(EDrainResponse.WAIT).Build(a, l)),
				("sync wait on-max", (b, a, l) => b.OnMaxCapacity(EDrainResponse.WAIT).Build(a, l)),
				("non-lease recycle-oldest", (b, a, l) => b.WithDrainResponse(EDrainResponse.RECYCLE_OLDEST).Build(a, l)),
				("non-lease recycle-lru", (b, a, l) => b.WithDrainResponse(EDrainResponse.RECYCLE_LRU).Build(a, l)),
				("non-lease on-max recycle", (b, a, l) => b.OnMaxCapacity(EDrainResponse.RECYCLE_LRU).Build(a, l)),
				("add-fixed zero", (b, a, l) => b.WithGrowth(GrowthRule.Fixed(0)).Build(a, l)),
				("scale below one", (b, a, l) => b.WithGrowth(GrowthRule.ScaleBy(0.99f)).Build(a, l)),
				("custom without resolver", (b, a, l) => b.WithGrowth(GrowthRule.Custom(null)).Build(a, l)),
				("push ratio zero", (b, a, l) => b.WithShrinkOnPushRatio(0f, EShrinkAmount.HALVE).Build(a, l)),
				("push ratio one", (b, a, l) => b.WithShrinkOnPushRatio(1f, EShrinkAmount.HALVE).Build(a, l)),
				("non-positive idle", (b, a, l) => b.WithShrinkOnIdle(TimeSpan.Zero, EShrinkAmount.HALVE).Build(a, l)),
				("remove-fixed zero", (b, a, l) => b.WithManualShrink(EShrinkAmount.REMOVE_FIXED, 0).Build(a, l))
			};

			foreach (var testCase in cases)
			{
				Assert.Throws<PoolPolicyException>(
					() => testCase.Build(new PoolPolicyBuilder(), false, false),
					testCase.Name);
			}
		}

		[Test]
		public void PoolPolicyBuilder_AcceptsBoundaryAndPolicyLegitimateCombinations()
		{
			var asyncWait = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT)
				.OnMaxCapacity(EDrainResponse.THROW)
				.Build(isAsync: true);
			Assert.AreEqual(EDrainResponse.WAIT, asyncWait.DrainResponse);

			var leaseRecycle = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.RECYCLE_LRU)
				.OnMaxCapacity(EDrainResponse.RECYCLE_OLDEST)
				.Build(isLease: true);
			Assert.AreEqual(EDrainResponse.RECYCLE_LRU, leaseRecycle.DrainResponse);
			Assert.AreEqual(EDrainResponse.RECYCLE_OLDEST, leaseRecycle.OnMaxCapacity);

			var boundary = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(4))
				.WithMinCapacity(4)
				.WithMaxCapacity(4)
				.WithGrowth(GrowthRule.ScaleBy(1f))
				.WithShrinkOnPushRatio(0.5f, EShrinkAmount.REMOVE_FIXED, 1)
				.Build();
			Assert.AreEqual(4, boundary.MinCapacity);
			Assert.AreEqual(4, boundary.MaxCapacity);
			Assert.AreEqual(1f, boundary.Growth.Factor);
			Assert.AreEqual(0.5f, boundary.ShrinkRatio);
			Assert.AreEqual(1, boundary.ShrinkFixedAmount);

			var idle = new PoolPolicyBuilder()
				.WithShrinkOnIdle(TimeSpan.FromSeconds(1), EShrinkAmount.HALVE)
				.Build();
			Assert.AreEqual(EShrinkTrigger.ON_IDLE, idle.ShrinkTrigger);
			Assert.AreEqual(TimeSpan.FromSeconds(1), idle.IdleDuration);
		}

		[Test]
		public void PoolPopArgumentExtensions_SelectsFirstMatchingTypedArgument()
		{
			var duration = new DurationArgument { Seconds = 2f };
			var variant = new VariantArgument { Name = "wide" };
			var args = new IPoolPopArgument[] { duration, variant, new VariantArgument { Name = "second" } };

			Assert.IsTrue(args.TryGet(out VariantArgument found));
			Assert.AreSame(variant, found);

			Assert.IsTrue(args.TryGet(out DurationArgument durationFound));
			Assert.AreSame(duration, durationFound);

			Assert.IsFalse(args.TryGet(out AddressArgument missing));
			Assert.IsNull(missing);

			Assert.IsFalse(((IPoolPopArgument[])null).TryGet(out VariantArgument nullArgs));
			Assert.IsNull(nullArgs);

			Assert.IsFalse(Array.Empty<IPoolPopArgument>().TryGet(out VariantArgument empty));
			Assert.IsNull(empty);
		}

		[Test]
		public void PoolContracts_ExposeExpectedInterfaceSurface()
		{
			var contracts = new[]
			{
				typeof(IPool<int>),
				typeof(IAsyncPool<int>),
				typeof(IResizable),
				typeof(INumericalResizable),
				typeof(IPoolPopArgument),
				typeof(IPoolStorage<int>),
				typeof(IPackedArrayStorage<int>),
				typeof(IPoolLease<int>),
				typeof(IAsyncPoolLease<int>),
				typeof(ILeasePool<int>),
				typeof(IAsyncLeasePool<int>),
				typeof(IPoolLeaseInternal<int>),
				typeof(IAsyncPoolLeaseInternal<int>),
				typeof(ILeasePoolInternal<int>),
				typeof(IAsyncLeasePoolInternal<int>),
				typeof(ISyncStrategy),
				typeof(IPoolCoreFactory),
				typeof(IAsyncPoolCoreFactory),
				typeof(IPoolStorageFactory),
				typeof(IPoolLeaseFactory),
				typeof(IPoolCoreFactories),
				typeof(ILeasePoolFactories),
				typeof(IDecoratorFactories)
			};

			foreach (var contract in contracts)
			{
				Assert.IsTrue(contract.IsInterface, contract.FullName);
				Assert.AreEqual(
					"HereticalSolutions.ObjectPools.Interfaces",
					contract.Assembly.GetName().Name,
					contract.FullName);
			}

			Assert.IsTrue(typeof(ILeasePool<int>).GetInterfaces().Contains(typeof(IPool<IPoolLease<int>>)));
			Assert.IsTrue(typeof(IAsyncLeasePool<int>).GetInterfaces().Contains(typeof(IAsyncPool<IAsyncPoolLease<int>>)));
			Assert.IsTrue(typeof(IPackedArrayStorage<int>).GetInterfaces().Contains(typeof(IPoolStorage<int>)));
		}

		[Test]
		public void IPool_IsImplementableAndFollowsTryPopSemantics()
		{
			IPool<int> pool = new StackPool();

			Assert.IsFalse(pool.TryPop(out int empty));
			Assert.AreEqual(0, empty);

			pool.Push(5);
			pool.Push(9);

			Assert.AreEqual(9, pool.Pop());
			Assert.AreEqual(5, pool.Pop(Array.Empty<IPoolPopArgument>()));

			Assert.Throws<PoolExhaustedException>(() => pool.Pop());
		}

		[Test]
		public void IAsyncPool_IsImplementableWithAsyncExecutionContext()
		{
			IAsyncPool<string> pool = new AsyncStackPool();

			pool.Push("a", new AsyncExecutionContext()).GetAwaiter().GetResult();
			pool.Push("b", new AsyncExecutionContext()).GetAwaiter().GetResult();

			Assert.AreEqual("b", pool.Pop(new AsyncExecutionContext()).GetAwaiter().GetResult());

			var (success, value) = pool.TryPop(new AsyncExecutionContext()).GetAwaiter().GetResult();
			Assert.IsTrue(success);
			Assert.AreEqual("a", value);

			var (emptySuccess, emptyValue) = pool.TryPop(new AsyncExecutionContext()).GetAwaiter().GetResult();
			Assert.IsFalse(emptySuccess);
			Assert.IsNull(emptyValue);
		}

		[Test]
		public void IPoolStorage_IsImplementableAndReportsCounts()
		{
			IPoolStorage<int> storage = new ListStorage();

			storage.Grow(3, () => 7);
			Assert.AreEqual(3, storage.AvailableCount);
			Assert.AreEqual(3, storage.Capacity);
			Assert.AreEqual(3, new List<int>(storage.PushedElements).Count);

			Assert.IsTrue(storage.TryTake(out int taken));
			Assert.AreEqual(7, taken);
			Assert.AreEqual(2, storage.AvailableCount);

			storage.Add(11);
			Assert.AreEqual(3, storage.AvailableCount);

			var evicted = new List<int>();
			Assert.AreEqual(2, storage.RemoveAvailable(2, evicted.Add));
			Assert.AreEqual(2, evicted.Count);
			Assert.AreEqual(1, storage.AvailableCount);
		}

		[Test]
		public void IPoolLease_IsImplementableWithAdoptedMetadataContract()
		{
			IPoolLease<string> lease = new Lease();

			Assert.AreEqual(EPoolLeaseStatus.UNINITIALIZED, lease.Status);

			lease.Value = "value";
			lease.Push();

			Assert.AreEqual("value", lease.Value);
			Assert.AreEqual(EPoolLeaseStatus.POPPED, lease.Status);
			Assert.IsNotNull(lease.Metadata);
			Assert.IsTrue(lease.Metadata.TryAdd("meta"));
			Assert.AreEqual("meta", lease.Metadata.Get<string>());
		}

		private sealed class DurationArgument : IPoolPopArgument
		{
			public float Seconds { get; set; }
		}

		private sealed class VariantArgument : IPoolPopArgument
		{
			public string Name { get; set; }
		}

		private sealed class AddressArgument : IPoolPopArgument
		{
		}

		private sealed class StackPool : IPool<int>
		{
			private readonly List<int> elements = new List<int>();

			public int Pop()
			{
				if (!TryPop(out int element))
				{
					throw new PoolExhaustedException("empty");
				}

				return element;
			}

			public int Pop(IPoolPopArgument[] args) => Pop();

			public bool TryPop(out int element)
			{
				if (elements.Count == 0)
				{
					element = 0;

					return false;
				}

				element = elements[elements.Count - 1];
				elements.RemoveAt(elements.Count - 1);

				return true;
			}

			public void Push(int element) => elements.Add(element);
		}

		private sealed class AsyncStackPool : IAsyncPool<string>
		{
			private readonly List<string> elements = new List<string>();

			public Task<string> Pop(AsyncExecutionContext asyncContext)
			{
				var value = elements[elements.Count - 1];
				elements.RemoveAt(elements.Count - 1);

				return Task.FromResult(value);
			}

			public Task<string> Pop(IPoolPopArgument[] args, AsyncExecutionContext asyncContext) => Pop(asyncContext);

			public Task<(bool Success, string Value)> TryPop(AsyncExecutionContext asyncContext)
			{
				if (elements.Count == 0)
				{
					return Task.FromResult((false, (string)null));
				}

				var value = elements[elements.Count - 1];
				elements.RemoveAt(elements.Count - 1);

				return Task.FromResult((true, value));
			}

			public Task Push(string element, AsyncExecutionContext asyncContext)
			{
				elements.Add(element);

				return Task.CompletedTask;
			}
		}

		private sealed class ListStorage : IPoolStorage<int>
		{
			private readonly List<int> elements = new List<int>();

			public bool TryTake(out int element)
			{
				if (elements.Count == 0)
				{
					element = 0;

					return false;
				}

				element = elements[elements.Count - 1];
				elements.RemoveAt(elements.Count - 1);

				return true;
			}

			public void Add(int element) => elements.Add(element);

			public int AvailableCount => elements.Count;

			public int Capacity => elements.Count;

			public void Grow(int additionalAmount, Func<int> allocationDelegate)
			{
				for (int i = 0; i < additionalAmount; i++)
				{
					elements.Add(allocationDelegate());
				}
			}

			public int RemoveAvailable(int maxCount, Action<int> onEvict)
			{
				var removed = 0;

				while (removed < maxCount && elements.Count > 0)
				{
					var element = elements[elements.Count - 1];
					onEvict?.Invoke(element);
					elements.RemoveAt(elements.Count - 1);
					removed++;
				}

				return removed;
			}

			public IEnumerable<int> PushedElements => elements;
		}

		private sealed class Lease : IPoolLease<string>
		{
			private readonly IMetadata metadata = new MetadataStub();

			public string Value { get; set; }

			public EPoolLeaseStatus Status { get; private set; }

			public IMetadata Metadata => metadata;

			public void Push()
			{
				Status = EPoolLeaseStatus.POPPED;
			}
		}

		private sealed class MetadataStub : IMetadata
		{
			private readonly Dictionary<Type, object> values = new Dictionary<Type, object>();

			public bool Has<T>() => values.ContainsKey(typeof(T));

			public bool Has(Type valueType) => values.ContainsKey(valueType);

			public T Get<T>() => (T)values[typeof(T)];

			public object Get(Type valueType) => values[valueType];

			public bool TryGet<T>(out T value)
			{
				if (values.TryGetValue(typeof(T), out object stored))
				{
					value = (T)stored;

					return true;
				}

				value = default;

				return false;
			}

			public bool TryGet(Type valueType, out object valueObject)
				=> values.TryGetValue(valueType, out valueObject);

			public IEnumerable<Type> Keys => values.Keys;

			public bool TryAdd<T>(T value)
			{
				if (values.ContainsKey(typeof(T)))
				{
					return false;
				}

				values[typeof(T)] = value;

				return true;
			}

			public bool TryAdd(Type valueType, object valueObject)
			{
				if (values.ContainsKey(valueType))
				{
					return false;
				}

				values[valueType] = valueObject;

				return true;
			}

			public void Set<T>(T value) => values[typeof(T)] = value;

			public void Set(Type valueType, object valueObject) => values[valueType] = valueObject;

			public bool Remove<T>() => values.Remove(typeof(T));

			public bool Remove(Type valueType) => values.Remove(valueType);

			public void Clear() => values.Clear();
		}
	}
}
