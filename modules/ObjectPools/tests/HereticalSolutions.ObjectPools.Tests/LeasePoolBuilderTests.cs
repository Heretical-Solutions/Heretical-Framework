using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Cleanup;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Factories;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Lease builder behaviour: metadata descriptor registration and per-lease
	/// resolution, build-step ordering, outermost-layer injection, and validation of
	/// incomplete descriptors.
	/// </summary>
	public class LeasePoolBuilderTests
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

		private interface IContainsText
		{
			string Text { get; set; }
		}

		private sealed class TextMetadata
			: IContainsText
		{
			public string Text { get; set; }
		}

		private static LeaseObjectPoolBuilder<int> NewBuilder()
		{
			return new LeaseObjectPoolBuilder<int>(
				Factories.PoolCoreFactories.Instance,
				Factories.LeasePoolFactories.Instance);
		}

		private static MetadataBindingDescriptor NumberDescriptor()
		{
			return new MetadataBindingDescriptor
			{
				BindingType = typeof(IContainsNumber),
				ConcreteType = typeof(NumberMetadata),
			};
		}

		[Test]
		public void WithMetadata_DescriptorRoundTripsIntoContext()
		{
			var descriptor = NumberDescriptor();

			var builder = NewBuilder();

			builder.New().WithMetadata(descriptor);

			Assert.AreEqual(1, builder.Context.MetadataDescriptors.Count);
			Assert.AreSame(descriptor, builder.Context.MetadataDescriptors[0]);
			Assert.AreEqual(typeof(IContainsNumber), builder.Context.MetadataDescriptors[0].BindingType);
			Assert.AreEqual(typeof(NumberMetadata), builder.Context.MetadataDescriptors[0].ConcreteType);
		}

		[Test]
		public void WithMetadata_MultipleDescriptorsAccumulateInOrder()
		{
			var first = NumberDescriptor();

			var second = new MetadataBindingDescriptor
			{
				BindingType = typeof(IContainsText),
				ConcreteType = typeof(TextMetadata),
			};

			var builder = NewBuilder();

			builder.New().WithMetadata(first).WithMetadata(second);

			Assert.AreEqual(2, builder.Context.MetadataDescriptors.Count);
			Assert.AreSame(first, builder.Context.MetadataDescriptors[0]);
			Assert.AreSame(second, builder.Context.MetadataDescriptors[1]);
		}

		[Test]
		public void Build_PerLeaseMetadataResolvesEachRegisteredSlot()
		{
			var pool = NewBuilder()
				.New()
				.WithMetadata(NumberDescriptor())
				.WithMetadata(new MetadataBindingDescriptor
				{
					BindingType = typeof(IContainsText),
					ConcreteType = typeof(TextMetadata),
				})
				.Build();

			var metadata = pool.Pop().Metadata;

			Assert.IsTrue(metadata.Has<IContainsNumber>());
			Assert.IsInstanceOf<NumberMetadata>(metadata.Get<IContainsNumber>());

			Assert.IsTrue(metadata.Has<IContainsText>());
			Assert.IsTrue(metadata.TryGet<IContainsText>(out var text));
			Assert.IsInstanceOf<TextMetadata>(text);
		}

		[Test]
		public void Build_MetadataIsKeyedByBindingType()
		{
			var pool = NewBuilder()
				.New()
				.WithMetadata(NumberDescriptor())
				.Build();

			var metadata = pool.Pop().Metadata;

			Assert.IsTrue(metadata.Has(typeof(IContainsNumber)));
			Assert.IsTrue(metadata.TryGet(typeof(IContainsNumber), out var value));
			Assert.AreSame(typeof(NumberMetadata), value.GetType());
			Assert.IsTrue(metadata.Keys.Contains(typeof(IContainsNumber)));

			// The concrete type is not itself a key; lookup is by binding type.
			Assert.IsFalse(metadata.Has(typeof(NumberMetadata)));
		}

		[Test]
		public void Build_EachLeaseGetsIndependentMetadata()
		{
			var pool = NewBuilder()
				.New()
				.WithMetadata(NumberDescriptor())
				.Build();

			var first = pool.Pop();
			var second = pool.Pop();

			Assert.AreNotSame(first.Metadata, second.Metadata);
			Assert.AreNotSame(
				first.Metadata.Get<IContainsNumber>(),
				second.Metadata.Get<IContainsNumber>());

			first.Metadata.Get<IContainsNumber>().Number = 7;

			Assert.AreEqual(7, first.Metadata.Get<IContainsNumber>().Number);
			Assert.AreEqual(0, second.Metadata.Get<IContainsNumber>().Number);
		}

		[Test]
		public void Build_RunsInitialAndFinalStepsOnceInOrder()
		{
			var order = new List<string>();

			var builder = NewBuilder();

			builder.New();

			builder.Context.InitialBuildSteps.Add(_ => order.Add("initial"));
			builder.Context.FinalBuildSteps.Add(_ => order.Add("final"));

			builder.Build();

			Assert.AreEqual(new[] { "initial", "final" }, order.ToArray());
		}

		[Test]
		public void Build_InjectsOutermostLayerIntoLeases()
		{
			var builder = NewBuilder();

			builder.New();

			RecordingLeasePool wrapper = null;

			builder.Context.FinalBuildSteps.Add(context =>
			{
				wrapper = new RecordingLeasePool(context.CurrentPool);

				context.CurrentPool = wrapper;
			});

			var pool = builder.Build();

			Assert.AreSame(wrapper, pool);

			var lease = pool.Pop();

			Assert.AreSame(wrapper, ((IPoolLeaseInternal<int>)lease).Pool);

			lease.Push();

			Assert.AreEqual(EPoolLeaseStatus.PUSHED, lease.Status);
		}

		[Test]
		public void Build_NullConcreteTypeDescriptor_ThrowsArgumentNullException()
		{
			var builder = NewBuilder();

			builder.New().WithMetadata(new MetadataBindingDescriptor
			{
				BindingType = typeof(IContainsNumber),
				ConcreteType = null,
			});

			var exception = Assert.Throws<ArgumentNullException>(() => builder.Build());

			Assert.AreEqual("concreteType", exception.ParamName);
		}

		[Test]
		public void Build_NullDescriptor_IsSkipped()
		{
			var pool = NewBuilder()
				.New()
				.WithMetadata(null)
				.Build();

			var metadata = pool.Pop().Metadata;

			Assert.IsNotNull(metadata);
			Assert.IsFalse(metadata.Has<IContainsNumber>());
		}

		[Test]
		public void Build_DecoratedPool_FirstPostBuildPopAllocatesLeaseWithMetadata()
		{
			var builder = NewBuilder();

			builder.New().WithMetadata(NumberDescriptor());

			CleanupDecoratorLeasePool<int> decorator = null;

			builder.Context.FinalBuildSteps.Add(context =>
			{
				decorator = CleanupDecoratorPoolFactory.Instance
					.BuildCleanupDecoratorLeasePool<int>(context.CurrentPool);

				context.CurrentPool = decorator;
			});

			var pool = builder.Build();

			// The cleanup decorator is not INumericalResizable, so Build() skipped
			// eager population and the pool is empty when Build() returns.
			Assert.AreSame(decorator, pool);
			Assert.IsFalse(pool is INumericalResizable);

			// The first allocation happens after Build() has released its context;
			// the allocation delegate must still produce a metadata-carrying lease.
			var lease = pool.Pop();

			Assert.IsNotNull(lease);
			Assert.IsTrue(lease.Metadata.Has<IContainsNumber>());
			Assert.IsInstanceOf<NumberMetadata>(lease.Metadata.Get<IContainsNumber>());
			Assert.AreSame(decorator, ((IPoolLeaseInternal<int>)lease).Pool);
		}

		[Test]
		public void Build_ResizablePool_GrowthBeyondInitialCapacity_AllocatesMetadataBearingLeases()
		{
			var policy = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(2))
				.WithGrowth(GrowthRule.Fixed(1))
				.Build();

			var pool = NewBuilder()
				.New()
				.WithPolicy(policy)
				.WithMetadata(NumberDescriptor())
				.Build();

			var resizable = pool as INumericalResizable;

			Assert.IsNotNull(resizable);

			// Growth after Build() reaches the allocation delegate with the
			// builder context already released.
			resizable.Resize(3);

			for (var i = 0; i < 5; i++)
			{
				var lease = pool.Pop();

				Assert.IsTrue(lease.Metadata.Has<IContainsNumber>());
				Assert.IsInstanceOf<NumberMetadata>(lease.Metadata.Get<IContainsNumber>());
			}
		}

		[Test]
		public void Build_InitialCapacityPop_StillCarriesMetadata()
		{
			// Regression: leases eagerly populated during Build() keep the
			// registered metadata after the closure-capture change.
			var pool = NewBuilder()
				.New()
				.WithMetadata(NumberDescriptor())
				.Build();

			var lease = pool.Pop();

			Assert.AreEqual(EPoolLeaseStatus.POPPED, lease.Status);
			Assert.IsTrue(lease.Metadata.Has<IContainsNumber>());
			Assert.IsInstanceOf<NumberMetadata>(lease.Metadata.Get<IContainsNumber>());
		}

		[Test]
		public void Constructor_HasNoMetadataFactoryParameter()
		{
			var constructors = typeof(LeaseObjectPoolBuilder<int>).GetConstructors();

			Assert.AreEqual(1, constructors.Length);

			var parameters = constructors[0].GetParameters();

			Assert.AreEqual(2, parameters.Length);
			Assert.AreEqual(typeof(IPoolCoreFactories), parameters[0].ParameterType);
			Assert.AreEqual(typeof(ILeasePoolFactories), parameters[1].ParameterType);

			foreach (var parameter in parameters)
			{
				Assert.IsFalse(parameter.ParameterType.Name.Contains("MetadataFactory"));
			}
		}

		private sealed class RecordingLeasePool
			: ILeasePool<int>,
			  INumericalResizable
		{
			private readonly ILeasePool<int> inner;

			public RecordingLeasePool(
				ILeasePool<int> inner)
			{
				this.inner = inner;
			}

			public IPoolLease<int> Pop() => inner.Pop();

			public IPoolLease<int> Pop(
				IPoolPopArgument[] args) => inner.Pop(args);

			public bool TryPop(
				out IPoolLease<int> lease) => inner.TryPop(out lease);

			public void Push(
				IPoolLease<int> lease) => inner.Push(lease);

			public bool TryAdopt(
				int externalValue,
				out IPoolLease<int> lease) => inner.TryAdopt(externalValue, out lease);

			public void Resize(
				int additionalAmount) => ((INumericalResizable)inner).Resize(additionalAmount);
		}
	}
}
