using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// A refcounted async-acquire handle.
	///
	/// Ownership model: the handle owns the lease it takes on completion, until
	/// <see cref="Result"/> is called exactly once — that call transfers the lease
	/// to the caller. After a successful <see cref="Result"/> call the handle is
	/// inert. Disposing or cancelling the handle before <see cref="Result"/>
	/// releases the lease (cancel = release semantics: never a dangling handle,
	/// never a leaked payload). All members are safe to call from any thread and
	/// in any order; the operations are idempotent where sensible.
	/// </summary>
	/// <typeparam name="T">The payload type this lease will be acquired as.</typeparam>
	public interface IAsyncAssetRef<T> : IDisposable
	{
		/// <summary>Guid of the asset this handle acquires.</summary>
		Guid Guid { get; }

		/// <summary>
		/// Coarse monotonic progress in [0..1]: 0 when requested, intermediate
		/// values while the payload bytes are being read and deserialized,
		/// 1 once the lease is completed, cancelled, or faulted.
		/// </summary>
		float Progress { get; }

		/// <summary>True once the payload has been loaded and the lease taken.</summary>
		bool IsCompleted { get; }

		/// <summary>True when the handle was cancelled or disposed before completion.</summary>
		bool IsCanceled { get; }

		/// <summary>
		/// The load failure, when the handle faulted. Faulted handles hold no
		/// lease — every lease taken during the acquire was rolled back.
		/// </summary>
		Exception Error { get; }

		/// <summary>
		/// Transfers the completed lease to the caller. May be called exactly
		/// once, only after <see cref="IsCompleted"/> is true; throws
		/// <see cref="InvalidOperationException"/> otherwise (wrong state,
		/// faulted, cancelled, or already transferred).
		/// </summary>
		IAssetRef<T> Result();

		/// <summary>
		/// Cancels the acquire, releasing the lease the handle holds (if any)
		/// without transferring it. Cancellation IS release semantics: idempotent,
		/// safe at any stage of the acquire — before
		/// the worker started, mid-load, or after completion. Equivalent to
		/// <see cref="IDisposable.Dispose"/>.
		/// </summary>
		void Cancel();
	}
}
