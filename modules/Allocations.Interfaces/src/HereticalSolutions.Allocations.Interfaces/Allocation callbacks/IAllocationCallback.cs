namespace HereticalSolutions.Allocations
{
	/// <summary>
	/// A callback invoked with each newly allocated instance.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public interface IAllocationCallback<T>
	{
		/// <summary>
		/// Called when a new instance has been allocated.
		/// </summary>
		/// <param name="instance">The newly allocated instance.</param>
		void OnAllocated(
			T instance);
	}
}
