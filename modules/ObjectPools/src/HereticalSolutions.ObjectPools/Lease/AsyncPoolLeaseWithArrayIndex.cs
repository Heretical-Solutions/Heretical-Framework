using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Async pool lease carrying an array index, used by the packed-array async
	/// lease pool for O(1) push-back.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class AsyncPoolLeaseWithArrayIndex<T>
		: AsyncPoolLease<T>,
		  IIndexed
	{
		public AsyncPoolLeaseWithArrayIndex(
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
