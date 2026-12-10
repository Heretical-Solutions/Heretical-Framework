using System.Collections;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Async variant of <see cref="ListCleanupDecoratorPool{T}"/>. Clears the
	/// element itself when it implements <see cref="IList"/>.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class ListCleanupDecoratorAsyncPool<T>
		: AAsyncDecoratorPool<T>
	{
		public ListCleanupDecoratorAsyncPool(
			IAsyncPool<T> innerPool)
			: base(innerPool)
		{
		}

		/// <inheritdoc/>
		protected override Task OnAfterPop(
			T element,
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext)
		{
			if (element is IList list)
				list.Clear();

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		protected override Task OnBeforePush(
			T element,
			AsyncExecutionContext asyncContext)
		{
			if (element is IList list)
				list.Clear();

			return Task.CompletedTask;
		}
	}
}
