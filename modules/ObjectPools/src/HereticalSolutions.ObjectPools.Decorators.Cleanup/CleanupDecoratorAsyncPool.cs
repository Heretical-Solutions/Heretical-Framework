using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Async variant of <see cref="CleanupDecoratorPool{T}"/>. Cleans the element
	/// itself.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class CleanupDecoratorAsyncPool<T>
		: AAsyncDecoratorPool<T>
	{
		public CleanupDecoratorAsyncPool(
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
			if (element is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		protected override Task OnBeforePush(
			T element,
			AsyncExecutionContext asyncContext)
		{
			if (element is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();

			return Task.CompletedTask;
		}
	}
}
