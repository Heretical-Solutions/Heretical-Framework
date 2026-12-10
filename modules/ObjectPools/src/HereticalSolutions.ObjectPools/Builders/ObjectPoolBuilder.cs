using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Builders;

namespace HereticalSolutions.ObjectPools.Builders
{
	/// <summary>
	/// Fluent builder for base (non-lease) sync pools. Pipeline:
	/// <see cref="New"/> → configure → <see cref="Build"/>, which runs
	/// <c>InitialBuildSteps</c> once, builds the core, runs <c>FinalBuildSteps</c>
	/// once (decorators), then populates the pool <b>after</b> the full stack
	/// exists (R1).
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class ObjectPoolBuilder<T>
		: ABuilder<PoolBuilderContext<T>>
	{
		private readonly IPoolCoreFactories factories;

		public ObjectPoolBuilder(
			IPoolCoreFactories factories)
		{
			this.factories = factories;
		}

		/// <summary>Starts a new build with defaults.</summary>
		public ObjectPoolBuilder<T> New()
		{
			context = new PoolBuilderContext<T>
			{
				Policy = PoolPolicy.Default,
				StorageKind = EPoolStorageKind.STACK,
				ValueAllocationDelegate = Activator.CreateInstance<T>,
				ValueAllocationCallback = null,
				SyncStrategy = NullSyncStrategy.Instance,
				Logger = null,
				InitialBuildSteps = new List<Action<PoolBuilderContext<T>>>(),
				FinalBuildSteps = new List<Action<PoolBuilderContext<T>>>(),
				CurrentPool = null,
			};

			return this;
		}

		#region Configuration

		/// <summary>Sets the lifecycle policy.</summary>
		public ObjectPoolBuilder<T> WithPolicy(
			PoolPolicy policy)
		{
			context.Policy = policy;

			return this;
		}

		/// <summary>Sets the storage strategy kind.</summary>
		public ObjectPoolBuilder<T> WithStorage(
			EPoolStorageKind kind)
		{
			context.StorageKind = kind;

			return this;
		}

		/// <summary>Sets the value allocation delegate.</summary>
		public ObjectPoolBuilder<T> WithAllocationDelegate(
			Func<T> allocationDelegate)
		{
			context.ValueAllocationDelegate = allocationDelegate;

			return this;
		}

		/// <summary>Sets the value allocation callback.</summary>
		public ObjectPoolBuilder<T> WithAllocationCallback(
			IAllocationCallback<T> callback)
		{
			context.ValueAllocationCallback = callback;

			return this;
		}

		/// <summary>Sets the synchronization strategy.</summary>
		public ObjectPoolBuilder<T> WithSyncStrategy(
			ISyncStrategy syncStrategy)
		{
			context.SyncStrategy = syncStrategy;

			return this;
		}

		/// <summary>Sets the logger.</summary>
		public ObjectPoolBuilder<T> WithLogger(
			Logging.ILogger logger)
		{
			context.Logger = logger;

			return this;
		}

		#endregion

		/// <summary>
		/// Builds the pool: initial steps → core → final steps (decorators) →
		/// populate (after the full stack exists, R1).
		/// </summary>
		public IPool<T> Build()
		{
			// Initial build steps (exactly once).
			foreach (var step in context.InitialBuildSteps)
				step?.Invoke(context);

			// Build the core.
			var storage = factories.Storage.Build<T>(
				context.StorageKind,
				context.Policy.InitialPopulation.Count);

			var allocationContext = new AllocationContext<T>(
				default,
				context.ValueAllocationDelegate,
				context.ValueAllocationCallback);

			context.CurrentPool = factories.Core.Build<T>(
				storage,
				context.Policy,
				allocationContext,
				context.SyncStrategy,
				context.Logger);

			// Final build steps / decorators (exactly once).
			foreach (var step in context.FinalBuildSteps)
				step?.Invoke(context);

			// Populate AFTER the full stack exists (R1). Skipped when the policy
			// defers population to first drain (LAZY).
			if (context.Policy.PopulationTiming == EPopulationTiming.EAGER
				&& context.Policy.InitialPopulation.Count > 0
				&& context.CurrentPool is INumericalResizable resizable)
			{
				resizable.Resize(context.Policy.InitialPopulation.Count);
			}

			var result = context.CurrentPool;

			Cleanup();

			return result;
		}
	}
}
