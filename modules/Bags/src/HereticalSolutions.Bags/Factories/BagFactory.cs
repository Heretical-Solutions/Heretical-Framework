using System.Collections.Generic;

namespace HereticalSolutions.Bags.Factories
{
	/// <summary>
	/// Builds plain linked-list bags. Allocation happens per push (one
	/// linked-list node); no construction-time dependencies.
	/// </summary>
	public class BagFactory
		: IBagFactory
	{
		#region IBagFactory

		/// <inheritdoc/>
		public IBag<T> BuildLinkedListBag<T>()
		{
			var linkedList = new LinkedList<T>();

			return new LinkedListBag<T>(
				linkedList);
		}

		#endregion
	}
}
