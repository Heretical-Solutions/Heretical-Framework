using HereticalSolutions.Bags.Concurrent;

namespace HereticalSolutions.Bags.Factories
{
	/// <summary>
	/// Builds thread-safe bags: wraps instances produced by the base
	/// factories into lock-guarded <see cref="ConcurrentBag{T}"/> shells.
	/// </summary>
	public class ConcurrentBagFactory
		: IConcurrentBagFactory
	{
		private readonly BagFactory bagFactory;

		private readonly NonAllocBagFactory nonAllocBagFactory;

		public ConcurrentBagFactory(
			BagFactory bagFactory,
			NonAllocBagFactory nonAllocBagFactory)
		{
			this.bagFactory = bagFactory;

			this.nonAllocBagFactory = nonAllocBagFactory;
		}

		#region IConcurrentBagFactory

		/// <inheritdoc/>
		public IBag<T> BuildConcurrentLinkedListBag<T>()
		{
			return new ConcurrentBag<T>(
				bagFactory.BuildLinkedListBag<T>(),
				new object());
		}

		/// <inheritdoc/>
		public IBag<T> BuildConcurrentNonAllocLinkedListBag<T>()
		{
			return new ConcurrentBag<T>(
				nonAllocBagFactory.BuildNonAllocLinkedListBag<T>(),
				new object());
		}

		#endregion
	}
}
