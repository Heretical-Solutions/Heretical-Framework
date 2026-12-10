using System.Collections.Generic;

using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Variants;
using HereticalSolutions.ObjectPools.Decorators.Variants.Builders;
using HereticalSolutions.ObjectPools.Decorators.Variants.Factories;
using HereticalSolutions.RandomGeneration;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// The weighted-random variant router: <c>DecoratedWithVariants</c> wraps the
	/// built pool in a <see cref="VariantDecoratorLeasePool{T}"/> over real child
	/// lease pools, a <see cref="VariantArgument"/> forces a variant, an unforced pop
	/// rolls the injected generator, the chosen variant index is stamped onto the
	/// lease metadata, and pushes route back by that stamp.
	/// </summary>
	public class VariantDecoratorTests
	{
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
					BindingType = typeof(IContainsVariant),
					ConcreteType = typeof(VariantMetadata),
				});
		}

		private static LeaseObjectPoolBuilder<int> NewChildBuilderWithoutVariantMetadata(
			int baseValue)
		{
			return new LeaseObjectPoolBuilder<int>(
					Factories.PoolCoreFactories.Instance,
					Factories.LeasePoolFactories.Instance)
				.New()
				.WithAllocationDelegate(() => baseValue);
		}

		private static VariantDecoratorLeasePool<int> BuildRouter(
			float[] chances,
			IRandomGenerator randomGenerator,
			out IRepository<int, ILeasePool<int>> childPools)
		{
			childPools = new RepositoryFactory(null)
				.BuildDictionaryRepository<int, ILeasePool<int>>();

			var pool = new LeaseObjectPoolBuilder<int>(
					Factories.PoolCoreFactories.Instance,
					Factories.LeasePoolFactories.Instance)
				.New()
				.WithAllocationDelegate(() => -1)
				.DecoratedWithVariants<int, float[], float>(
					chances,
					context => context.Length,
					(context, index) => context[index],
					context => context,
					context => NewChildBuilder((int)(context * 100)),
					VariantDecoratorPoolFactory.Instance,
					childPools,
					randomGenerator)
				.Build();

			return (VariantDecoratorLeasePool<int>)pool;
		}

		[Test]
		public void DecoratedWithVariants_WrapsBuiltPoolAsVariantRouter()
		{
			var pool = BuildRouter(
				new[] { 0.5f, 0.5f },
				new ScriptedRandomGenerator(0f),
				out var childPools);

			// The built CurrentPool is the router itself, not the bare core.
			Assert.IsInstanceOf<VariantDecoratorLeasePool<int>>(pool);
			Assert.AreSame(childPools, pool.ChildPools);
			Assert.AreEqual(2, childPools.Count);
		}

		[Test]
		public void VariantArgument_ForcesTheNamedVariant()
		{
			var pool = BuildRouter(
				new[] { 0.3f, 0.7f },
				new ScriptedRandomGenerator(0f),
				out _);

			var forced = pool.Pop(new IPoolPopArgument[]
			{
				new VariantArgument { Variant = 1 },
			});

			// Child 1 allocates 0.7 * 100 = 70.
			Assert.AreEqual(70, forced.Value);
		}

		[Test]
		public void WeightedRoll_SelectsTheVariantByCumulativeWeight()
		{
			// roll 0.1 <= 0.3 => variant 0 (value 30).
			var lowRoll = BuildRouter(
				new[] { 0.3f, 0.7f },
				new ScriptedRandomGenerator(0.1f),
				out _);

			Assert.AreEqual(30, lowRoll.Pop().Value);

			// roll 0.5 > 0.3, then 0.5 - 0.3 = 0.2 <= 0.7 => variant 1 (value 70).
			var highRoll = BuildRouter(
				new[] { 0.3f, 0.7f },
				new ScriptedRandomGenerator(0.5f),
				out _);

			Assert.AreEqual(70, highRoll.Pop().Value);
		}

		[Test]
		public void Pop_StampsTheChosenVariantOntoTheLeaseMetadata()
		{
			var pool = BuildRouter(
				new[] { 0.3f, 0.7f },
				new ScriptedRandomGenerator(0f),
				out _);

			var lease = pool.Pop(new IPoolPopArgument[]
			{
				new VariantArgument { Variant = 1 },
			});

			Assert.IsTrue(lease.Metadata.TryGet<IContainsVariant>(out var metadata));
			Assert.AreEqual(1, metadata.Variant);

			var concrete = lease.Metadata.Get<IContainsVariant>();

			Assert.IsInstanceOf<VariantMetadata>(concrete);
			Assert.AreEqual(1, ((VariantMetadata)concrete).Variant);
		}

		[Test]
		public void Push_RoutesBackToTheStampedVariant()
		{
			var pool = BuildRouter(
				new[] { 0.5f, 0.5f },
				new ScriptedRandomGenerator(0f, 0f),
				out _);

			var lease = pool.Pop(new IPoolPopArgument[]
			{
				new VariantArgument { Variant = 1 },
			});

			pool.Push(lease);

			// The lease returned to child 1, so forcing variant 1 hands it back.
			var again = pool.Pop(new IPoolPopArgument[]
			{
				new VariantArgument { Variant = 1 },
			});

			Assert.AreSame(lease, again);
		}

		[Test]
		public void Push_LeaseWithoutVariantMetadata_ThrowsForeignElementException()
		{
			var childPools = new RepositoryFactory(null)
				.BuildDictionaryRepository<int, ILeasePool<int>>();

			var pool = new LeaseObjectPoolBuilder<int>(
					Factories.PoolCoreFactories.Instance,
					Factories.LeasePoolFactories.Instance)
				.New()
				.WithAllocationDelegate(() => -1)
				.DecoratedWithVariants<int, float[], float>(
					new[] { 1f },
					context => context.Length,
					(context, index) => context[index],
					context => context,
					context => NewChildBuilderWithoutVariantMetadata((int)(context * 100)),
					VariantDecoratorPoolFactory.Instance,
					childPools,
					new ScriptedRandomGenerator(0f))
				.Build();

			var lease = pool.Pop();

			Assert.Throws<ForeignElementException>(() => pool.Push(lease));
		}

		[Test]
		public void VariantMetadata_DefaultsToMinusOne()
		{
			Assert.AreEqual(-1, new VariantMetadata().Variant);
		}

		[Test]
		public void VariantArgumentAndContainer_RoundTripTheirValues()
		{
			var argument = new VariantArgument { Variant = 3 };

			Assert.AreEqual(3, argument.Variant);

			var container = new VariantContainer<int>
			{
				Index = 2,
				Chance = 0.25f,
			};

			Assert.AreEqual(2, container.Index);
			Assert.AreEqual(0.25f, container.Chance);
		}

		private sealed class ScriptedRandomGenerator
			: IRandomGenerator
		{
			private readonly Queue<float> values;

			public ScriptedRandomGenerator(
				params float[] values)
			{
				this.values = new Queue<float>(values);
			}

			public float Random(
				float min,
				float max)
			{
				return values.Count > 0
					? values.Dequeue()
					: min;
			}
		}
	}
}
