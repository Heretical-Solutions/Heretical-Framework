using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Builders;
using HereticalSolutions.Logging;
using HereticalSolutions.Metadata;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.ObjectPools.Builders
{
	/// <summary>
	/// Fluent builder for sync lease pools. Pipeline: <see cref="New"/> → configure
	/// → <see cref="Build"/>, which runs initial steps once, builds the lease core,
	/// runs final steps (decorators) once, injects the outermost layer into every
	/// lease (R2), then populates <b>after</b> the full stack exists (R1). Whether
	/// each populated lease's value is allocated during population or on first pop
	/// follows the policy's <c>EValueInit</c> setting.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class LeaseObjectPoolBuilder<T>
		: ABuilder<LeasePoolBuilderContext<T>>
	{
		private readonly IPoolCoreFactories coreFactories;

		private readonly ILeasePoolFactories leaseFactories;

		public LeaseObjectPoolBuilder(
			IPoolCoreFactories coreFactories,
			ILeasePoolFactories leaseFactories)
		{
			this.coreFactories = coreFactories;
			this.leaseFactories = leaseFactories;
		}

		/// <summary>Starts a new build with defaults.</summary>
		public LeaseObjectPoolBuilder<T> New()
		{
			context = new LeasePoolBuilderContext<T>
			{
				Policy = PoolPolicy.Default,
				StorageKind = EPoolStorageKind.LINKED_LIST,
				ValueAllocationDelegate = Activator.CreateInstance<T>,
				ValueAllocationCallback = null,
				LeaseAllocationCallback = null,
				MetadataDescriptors = new List<MetadataBindingDescriptor>(),
				SyncStrategy = NullSyncStrategy.Instance,
				Logger = null,
				InitialBuildSteps = new List<Action<LeasePoolBuilderContext<T>>>(),
				FinalBuildSteps = new List<Action<LeasePoolBuilderContext<T>>>(),
				CurrentPool = null,
			};

			return this;
		}

		#region Configuration

		/// <summary>Sets the lifecycle policy.</summary>
		public LeaseObjectPoolBuilder<T> WithPolicy(
			PoolPolicy policy)
		{
			context.Policy = policy;

			return this;
		}

		/// <summary>Sets the storage strategy kind.</summary>
		public LeaseObjectPoolBuilder<T> WithStorage(
			EPoolStorageKind kind)
		{
			context.StorageKind = kind;

			return this;
		}

		/// <summary>Sets the value allocation delegate.</summary>
		public LeaseObjectPoolBuilder<T> WithAllocationDelegate(
			Func<T> allocationDelegate)
		{
			context.ValueAllocationDelegate = allocationDelegate;

			return this;
		}

		/// <summary>Sets the value allocation callback.</summary>
		public LeaseObjectPoolBuilder<T> WithValueAllocationCallback(
			IAllocationCallback<T> callback)
		{
			context.ValueAllocationCallback = callback;

			return this;
		}

		/// <summary>Sets the lease allocation callback.</summary>
		public LeaseObjectPoolBuilder<T> WithLeaseAllocationCallback(
			IAllocationCallback<IPoolLease<T>> callback)
		{
			context.LeaseAllocationCallback = callback;

			return this;
		}

		/// <summary>
		/// Adds a metadata descriptor registered on each lease. The value is created
		/// from <see cref="MetadataBindingDescriptor.ConcreteType"/> via its
		/// parameterless constructor and looked up under
		/// <see cref="MetadataBindingDescriptor.BindingType"/>.
		/// </summary>
		public LeaseObjectPoolBuilder<T> WithMetadata(
			MetadataBindingDescriptor descriptor)
		{
			context.MetadataDescriptors.Add(descriptor);

			return this;
		}

		/// <summary>Sets the synchronization strategy.</summary>
		public LeaseObjectPoolBuilder<T> WithSyncStrategy(
			ISyncStrategy syncStrategy)
		{
			context.SyncStrategy = syncStrategy;

			return this;
		}

		/// <summary>Sets the logger.</summary>
		public LeaseObjectPoolBuilder<T> WithLogger(
			ILogger logger)
		{
			context.Logger = logger;

			return this;
		}

		#endregion

		/// <summary>
		/// Builds the lease pool: initial steps → core → final steps (decorators) →
		/// top-layer injection (R2) → populate (R1).
		/// </summary>
		public ILeasePool<T> Build()
		{
			// Initial build steps (exactly once).
			foreach (var step in context.InitialBuildSteps)
				step?.Invoke(context);

			// The mutable top-layer slot. The lease allocation delegate reads this
			// at creation time; the builder sets it after decorators run (R2).
			var topLayerHolder = new TopLayerHolder<T>();

			// Capture the build-time values the allocation delegate needs. The
			// delegate outlives Build(), and Cleanup() nulls the builder's context
			// field, so the closure must not dereference that field after Build()
			// returns (leases allocated on later growth or on the first allocation
			// of a pool that was not eagerly populated). The descriptor list
			// reference is final once Build() runs (WithMetadata only mutates the
			// list before Build), and Cleanup() nulls the field rather than the
			// list itself, so capturing the reference needs no defensive copy.
			var metadataDescriptors = context.MetadataDescriptors;
			var storageKind = context.StorageKind;
			var leaseAllocationCallback = context.LeaseAllocationCallback;
			var valueInit = context.Policy.ValueInit;
			var valueAllocationDelegate = context.ValueAllocationDelegate;
			var valueAllocationCallback = context.ValueAllocationCallback;

			// Lease allocation delegate: create a lease, initialise its value when
			// the policy allocates values eagerly, inject the current top layer
			// (set-once), invoke the lease allocation callback.
			Func<IPoolLease<T>> leaseAllocationDelegate = () =>
			{
				// Build a fresh metadata container per lease from the registered
				// descriptors (binding type + concrete type) and hand it to the
				// lease. Values are created via parameterless construction.
				var builder = new MetadataBuilder();

				foreach (var descriptor in metadataDescriptors)
				{
					if (descriptor == null)
						continue;

					builder.WithSlotUntyped(
						descriptor.BindingType,
						descriptor.ConcreteType);
				}

				var metadata = builder.Build();

				var lease = leaseFactories.Lease.Build<T>(
					storageKind,
					metadata);

				var internalLease = (IPoolLeaseInternal<T>)lease;

				// Inject the top layer if it is known yet. During population and
				// all later growth it is set; leases created before the top layer
				// is assigned (none — population runs after) would be set here.
				if (topLayerHolder.TopLayer != null)
				{
					internalLease.SetPool(topLayerHolder.TopLayer);
				}

				// Eager value initialisation: allocate the value now and mark the
				// lease available, so status-based activation does not allocate a
				// second value on first pop. Lazy (default) leaves the lease
				// UNINITIALIZED for activation to fill.
				if (valueInit == EValueInit.EAGER)
				{
					lease.Value = valueAllocationDelegate();

					valueAllocationCallback?.OnAllocated(lease.Value);

					internalLease.SetStatus(EPoolLeaseStatus.PUSHED);
				}

				leaseAllocationCallback?.OnAllocated(lease);

				return lease;
			};

			var leaseAllocationContext = new AllocationContext<IPoolLease<T>>(
				default,
				leaseAllocationDelegate,
				null); // callback already invoked inside the delegate

			var valueAllocationContext = new AllocationContext<T>(
				default,
				valueAllocationDelegate,
				valueAllocationCallback);

			// Build the lease storage (of leases).
			var leaseStorage = coreFactories.Storage.Build<IPoolLease<T>>(
				context.StorageKind,
				context.Policy.InitialPopulation.Count);

			// Build the lease core.
			var leaseCore = LeasePoolFactory.Instance.Build<T>(
				leaseStorage,
				context.Policy,
				leaseAllocationContext,
				valueAllocationContext,
				context.SyncStrategy,
				context.Logger);

			context.CurrentPool = leaseCore;

			// Final build steps / decorators (exactly once).
			foreach (var step in context.FinalBuildSteps)
				step?.Invoke(context);

			// Inject the outermost layer into the holder so all subsequently
			// created leases receive it (R2).
			topLayerHolder.TopLayer = context.CurrentPool;

			// Populate AFTER the full stack exists (R1). Leases created here get
			// the top layer injected by the allocation delegate above.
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

		/// <summary>
		/// Holds the outermost pool layer so the lease allocation delegate can
		/// inject it into leases created after the decorator stack is complete.
		/// The single deliberate point of build-time mutability (R2).
		/// </summary>
		private sealed class TopLayerHolder<TValue>
		{
			public ILeasePool<TValue> TopLayer;
		}
	}
}
