using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Calls <see cref="ICleanuppable.Cleanup"/> on each element after pop and
	/// before push (plain pool variant — acts on the element itself).
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public sealed class CleanupDecoratorPool<T>
		: ADecoratorPool<T>
	{
		public CleanupDecoratorPool(
			IPool<T> innerPool)
			: base(innerPool)
		{
		}

		/// <inheritdoc/>
		protected override void OnAfterPop(
			T element,
			IPoolPopArgument[] args)
		{
			if (element is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();
		}

		/// <inheritdoc/>
		protected override void OnBeforePush(
			T element)
		{
			if (element is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();
		}
	}
}
