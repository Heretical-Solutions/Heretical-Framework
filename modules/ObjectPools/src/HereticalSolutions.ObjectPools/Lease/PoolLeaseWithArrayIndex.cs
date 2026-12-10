using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A pool lease carrying an array index, used by the packed-array lease pool
	/// for O(1) push-back (no linear search).
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class PoolLeaseWithArrayIndex<T>
		: PoolLease<T>,
		  IIndexed
	{
		public PoolLeaseWithArrayIndex(
			IMetadata metadata)
			: base(metadata)
		{
			Index = -1;
		}

		/// <inheritdoc/>
		public int Index { get; set; }

		/// <inheritdoc/>
		public override void Cleanup()
		{
			Index = -1;

			base.Cleanup();
		}

		/// <inheritdoc/>
		public override void Dispose()
		{
			Index = -1;

			base.Dispose();
		}
	}
}
