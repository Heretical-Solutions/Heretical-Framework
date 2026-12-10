using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;
using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools.Builders
{
	/// <summary>
	/// Mutable build bag for <see cref="LeaseObjectPoolBuilder{T}"/>. Build steps
	/// read and write these fields.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class LeasePoolBuilderContext<T>
	{
		/// <summary>The lifecycle policy.</summary>
		public PoolPolicy Policy;

		/// <summary>The storage kind.</summary>
		public EPoolStorageKind StorageKind;

		/// <summary>How to allocate one value.</summary>
		public Func<T> ValueAllocationDelegate;

		/// <summary>Optional callback invoked with each allocated value.</summary>
		public IAllocationCallback<T> ValueAllocationCallback;

		/// <summary>Optional callback invoked with each allocated lease.</summary>
		public IAllocationCallback<IPoolLease<T>> LeaseAllocationCallback;

		/// <summary>
		/// Metadata descriptors registered on each lease. Each descriptor's
		/// <see cref="MetadataBindingDescriptor.BindingType"/> is the key the value is
		/// looked up by, and its <see cref="MetadataBindingDescriptor.ConcreteType"/> is
		/// the runtime type the value is created from.
		/// </summary>
		public List<MetadataBindingDescriptor> MetadataDescriptors;

		/// <summary>The synchronization strategy.</summary>
		public ISyncStrategy SyncStrategy;

		/// <summary>The logger.</summary>
		public ILogger Logger;

		/// <summary>Steps that run before the core is built. Run exactly once.</summary>
		public List<Action<LeasePoolBuilderContext<T>>> InitialBuildSteps;

		/// <summary>Steps that run after the core is built (decorators). Run exactly once.</summary>
		public List<Action<LeasePoolBuilderContext<T>>> FinalBuildSteps;

		/// <summary>The built lease pool (set by the core build step, possibly wrapped by decorators).</summary>
		public ILeasePool<T> CurrentPool;
	}
}
