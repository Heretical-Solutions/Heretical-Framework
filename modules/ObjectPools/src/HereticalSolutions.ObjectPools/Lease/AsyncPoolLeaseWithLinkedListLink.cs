using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Async pool lease carrying intrusive linked-list links, used by the
	/// linked-list async lease pool for O(1) unlink.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class AsyncPoolLeaseWithLinkedListLink<T>
		: AsyncPoolLease<T>,
		  ILinkedListLink<T>
	{
		public AsyncPoolLeaseWithLinkedListLink(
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
