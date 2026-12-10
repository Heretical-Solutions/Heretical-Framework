using System.Collections.Generic;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Tracks currently-popped elements so the pool can dispose them on dispose
	/// (<see cref="PoolPolicy.TrackPoppedOnDispose"/>). Instantiated only when that
	/// policy flag is enabled; otherwise the core holds null and pays nothing.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class PoppedElementTracker<T>
	{
		private readonly HashSet<T> popped;

		public PoppedElementTracker()
		{
			popped = new HashSet<T>();
		}

		/// <summary>Marks an element as checked out.</summary>
		public void OnPopped(
			T element)
		{
			popped.Add(element);
		}

		/// <summary>Marks an element as returned.</summary>
		public void OnPushed(
			T element)
		{
			popped.Remove(element);
		}

		/// <summary>The currently checked-out elements.</summary>
		public IEnumerable<T> Popped => popped;

		/// <summary>The number of currently checked-out elements.</summary>
		public int Count => popped.Count;
	}
}
