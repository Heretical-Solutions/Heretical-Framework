using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators
{
	/// <summary>
	/// Base class for sync pool decorators. Wraps an inner <see cref="IPool{T}"/>
	/// and routes each operation through before/after hooks so concrete decorators
	/// override only the behaviour they need.
	/// </summary>
	/// <typeparam name="T">The element type.</typeparam>
	public abstract class ADecoratorPool<T>
		: IPool<T>,
		  ICleanuppable,
		  System.IDisposable
	{
		/// <summary>The wrapped inner pool.</summary>
		protected readonly IPool<T> innerPool;

		protected ADecoratorPool(
			IPool<T> innerPool)
		{
			this.innerPool = innerPool;
		}

		/// <summary>The wrapped inner pool.</summary>
		public IPool<T> InnerPool => innerPool;

		#region IPool

		/// <inheritdoc/>
		public virtual T Pop()
		{
			OnBeforePop(null);

			var result = innerPool.Pop();

			OnAfterPop(result, null);

			return result;
		}

		/// <inheritdoc/>
		public virtual T Pop(
			IPoolPopArgument[] args)
		{
			OnBeforePop(args);

			var result = innerPool.Pop(args);

			OnAfterPop(result, args);

			return result;
		}

		/// <inheritdoc/>
		public virtual bool TryPop(
			out T element)
		{
			bool took = innerPool.TryPop(out element);

			if (took)
				OnAfterPop(element, null);

			return took;
		}

		/// <inheritdoc/>
		public virtual void Push(
			T element)
		{
			OnBeforePush(element);

			innerPool.Push(element);

			OnAfterPush(element);
		}

		#endregion

		#region Hooks

		/// <summary>Called before a pop.</summary>
		protected virtual void OnBeforePop(
			IPoolPopArgument[] args)
		{
		}

		/// <summary>Called after a successful pop.</summary>
		protected virtual void OnAfterPop(
			T element,
			IPoolPopArgument[] args)
		{
		}

		/// <summary>Called before a push.</summary>
		protected virtual void OnBeforePush(
			T element)
		{
		}

		/// <summary>Called after a push.</summary>
		protected virtual void OnAfterPush(
			T element)
		{
		}

		#endregion

		#region ICleanuppable / IDisposable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			if (innerPool is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();
		}

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			if (innerPool is System.IDisposable disposable)
				disposable.Dispose();
		}

		#endregion
	}
}
