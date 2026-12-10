using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Internal surface of an async pool lease, used by the pool core and builder.
	/// Not intended for consumers.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface IAsyncPoolLeaseInternal<T>
	{
		/// <summary>
		/// The pool this lease returns to. Set once via <see cref="SetPool"/>.
		/// </summary>
		IAsyncLeasePool<T> Pool { get; }

		/// <summary>
		/// Sets the pool this lease returns to. Set-once; a second call throws
		/// <see cref="PoolException"/>.
		/// </summary>
		/// <param name="pool">The outermost pool layer.</param>
		void SetPool(
			IAsyncLeasePool<T> pool);

		/// <summary>
		/// Sets the lifecycle status. Called only by the pool core.
		/// </summary>
		/// <param name="status">The new status.</param>
		void SetStatus(
			EPoolLeaseStatus status);
	}
}
