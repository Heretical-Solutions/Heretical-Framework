using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.RandomGeneration;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.ObjectPools.Decorators.Variants
{
	/// <summary>
	/// A weighted-random router over multiple child lease pools. On pop without a
	/// <see cref="VariantArgument"/>, rolls a weighted random to pick a variant; with
	/// the argument, pops from the forced variant. Push routes by the lease's
	/// <see cref="IContainsVariant"/> metadata.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class VariantDecoratorLeasePool<T>
		: CompositePoolRouter<int, T>
	{
		private readonly List<VariantContainer<T>> variants;

		private readonly IRandomGenerator randomGenerator;

		public VariantDecoratorLeasePool(
			IRepository<int, ILeasePool<T>> childPools,
			List<VariantContainer<T>> variants,
			IRandomGenerator randomGenerator,
			ILogger logger)
			: base(childPools, logger)
		{
			this.variants = variants;
			this.randomGenerator = randomGenerator;
		}

		/// <inheritdoc/>
		protected override int SelectKey(
			IPoolPopArgument[] args)
		{
			// Forced variant via argument.
			if (args != null && args.TryGet<VariantArgument>(out var variantArgument))
				return variantArgument.Variant;

			// Weighted random selection.
			float roll = randomGenerator.Random(0f, 1f);

			for (int i = 0; i < variants.Count; i++)
			{
				var variant = variants[i];

				if (roll <= variant.Chance)
					return variant.Index;

				roll -= variant.Chance;
			}

			// Fallback: last variant (guards against chances summing to < 1).
			return variants.Count > 0
				? variants[variants.Count - 1].Index
				: 0;
		}

		/// <inheritdoc/>
		protected override int ExtractKeyFromLease(
			IPoolLease<T> lease)
		{
			if (lease != null
				&& lease.Metadata != null
				&& lease.Metadata.TryGet<IContainsVariant>(out var variantMetadata))
			{
				return variantMetadata.Variant;
			}

			logger?.LogError(
				$"VariantDecoratorLeasePool<{typeof(T).Name}>.Push: lease has no IContainsVariant metadata.");

			throw new ForeignElementException(
				$"VariantDecoratorLeasePool<{typeof(T).Name}>: lease has no IContainsVariant metadata.");
		}

		/// <inheritdoc/>
		protected override void StampMetadata(
			IPoolLease<T> lease,
			int key)
		{
			if (lease != null
				&& lease.Metadata != null
				&& lease.Metadata.TryGet<IContainsVariant>(out var variantMetadata)
				&& variantMetadata is VariantMetadata concrete)
			{
				concrete.Variant = key;
			}
		}

		/// <summary>Registers a variant with its selection weight.</summary>
		public void AddVariant(
			int index,
			float chance,
			ILeasePool<T> pool)
		{
			variants.Add(
				new VariantContainer<T>
				{
					Index = index,
					Chance = chance,
				});

			AddChild(index, pool);
		}
	}
}
