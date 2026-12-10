using System;
using System.Collections.Generic;

using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Builders
{
	/// <summary>
	/// Mutable build bag for <see cref="ObjectPoolBuilder{T}"/>. Build steps read
	/// and write these fields.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class PoolBuilderContext<T>
	{
		/// <summary>The lifecycle policy.</summary>
		public PoolPolicy Policy;

		/// <summary>The storage kind.</summary>
		public EPoolStorageKind StorageKind;

		/// <summary>How to allocate one value.</summary>
		public Func<T> ValueAllocationDelegate;

		/// <summary>Optional callback invoked with each allocated value.</summary>
		public IAllocationCallback<T> ValueAllocationCallback;

		/// <summary>The synchronization strategy.</summary>
		public ISyncStrategy SyncStrategy;

		/// <summary>The logger.</summary>
		public ILogger Logger;

		/// <summary>Steps that run before the core is built. Run exactly once.</summary>
		public List<Action<PoolBuilderContext<T>>> InitialBuildSteps;

		/// <summary>Steps that run after the core is built (e.g. decorators). Run exactly once.</summary>
		public List<Action<PoolBuilderContext<T>>> FinalBuildSteps;

		/// <summary>The built pool (set by the core build step, possibly wrapped by decorators).</summary>
		public IPool<T> CurrentPool;
	}
}
