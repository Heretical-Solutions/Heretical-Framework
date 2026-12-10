using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Allocations.Async
{
	/// <summary>
	/// An async callback invoked with each newly allocated instance.
	/// </summary>
	/// <typeparam name="T">The type of the allocated instance.</typeparam>
	public interface IAsyncAllocationCallback<T>
	{
		/// <summary>
		/// Called when a new instance has been allocated.
		/// </summary>
		/// <param name="instance">The newly allocated instance.</param>
		/// <param name="asyncContext">The async execution context.</param>
		/// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
		Task OnAllocated(
			T instance,

			// Async tail
			AsyncExecutionContext asyncContext);
	}
}
