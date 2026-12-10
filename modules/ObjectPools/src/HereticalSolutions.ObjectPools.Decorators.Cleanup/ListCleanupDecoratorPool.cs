using System.Collections;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Clears each element that implements <see cref="IList"/> after pop and before
	/// push (plain pool variant).
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class ListCleanupDecoratorPool<T>
		: ADecoratorPool<T>
	{
		public ListCleanupDecoratorPool(
			IPool<T> innerPool)
			: base(innerPool)
		{
		}

		/// <inheritdoc/>
		protected override void OnAfterPop(
			T element,
			IPoolPopArgument[] args)
		{
			if (element is IList list)
				list.Clear();
		}

		/// <inheritdoc/>
		protected override void OnBeforePush(
			T element)
		{
			if (element is IList list)
				list.Clear();
		}
	}
}
