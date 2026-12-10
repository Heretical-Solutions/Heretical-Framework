using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A pool lease carrying intrusive linked-list links, used by the linked-list
	/// lease pool for O(1) unlink without a separate node allocation.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class PoolLeaseWithLinkedListLink<T>
		: PoolLease<T>,
		  ILinkedListLink<T>
	{
		public PoolLeaseWithLinkedListLink(
			IMetadata metadata)
			: base(metadata)
		{
			Previous = null;

			Next = null;
		}

		/// <inheritdoc/>
		public ILinkedListLink<T> Previous { get; set; }

		/// <inheritdoc/>
		public ILinkedListLink<T> Next { get; set; }

		// ILinkedListLink<T>.Value is satisfied by the base PoolLease<T>.Value.

		/// <inheritdoc/>
		public override void Cleanup()
		{
			Previous = null;

			Next = null;

			base.Cleanup();
		}

		/// <inheritdoc/>
		public override void Dispose()
		{
			Previous = null;

			Next = null;

			base.Dispose();
		}
	}
}
