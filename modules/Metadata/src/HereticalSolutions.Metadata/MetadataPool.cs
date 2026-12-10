using System;
using System.Collections.Generic;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Pool of reusable metadata containers backed by a stack. Renting a
	/// lease that is later disposed returns the container for reuse.
	/// Not thread-safe.
	/// </summary>
	public sealed class MetadataPool
		: IMetadataPool
	{
		private readonly Stack<PooledMetadataLease> pool;

		private readonly Func<IMetadata> metadataFactory;

		public MetadataPool(
			Func<IMetadata> metadataFactory = null,
			int capacity = 8)
		{
			this.metadataFactory = metadataFactory ?? (() => new TypeKeyedMetadata());

			pool = new Stack<PooledMetadataLease>(capacity);

			for (int i = 0; i < capacity; i++)
			{
				pool.Push(
					new PooledMetadataLease(
						this.metadataFactory()));
			}
		}

		#region IMetadataPool

		public IMetadataPoolLease Rent()
		{
			PooledMetadataLease lease = pool.Count > 0
				? pool.Pop()
				: new PooledMetadataLease(metadataFactory());

			lease.Activate(this);

			return lease;
		}

		#endregion

		internal void Return(PooledMetadataLease lease)
		{
			pool.Push(lease);
		}
	}
}
