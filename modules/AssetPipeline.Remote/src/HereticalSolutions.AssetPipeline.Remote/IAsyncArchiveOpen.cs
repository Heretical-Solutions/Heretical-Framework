using System;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Handle over an asynchronous remote-archive open: progress, result,
	/// and cancel over archive mounting.
	///
	/// Ownership model mirrors <c>IAsyncAssetRef&lt;T&gt;</c>: the handle owns the
	/// opened archive until <see cref="Result"/> is called exactly once — that call
	/// transfers ownership of the archive to the caller, and the caller must then
	/// dispose it. Disposing or cancelling the handle before <see cref="Result"/>
	/// disposes any already-opened archive and cancels the in-flight download
	/// (cancel = cleanup semantics: never a dangling handle, never a leaked
	/// archive). Terminal states (completed/faulted/cancelled) are
	/// race-exclusive behind an internal gate; all members are safe to call from
	/// any thread and in any order, idempotent where sensible.
	/// </summary>
	public interface IAsyncArchiveOpen : IDisposable
	{
		/// <summary>The locator being opened.</summary>
		ArchiveLocator Locator { get; }

		/// <summary>
		/// Coarse monotonic progress in [0..1]: transfer progress while
		/// downloading (mirrors the transfer snapshot progress), 1 once the
		/// handle is completed, cancelled, or faulted. -1 while the total size is
		/// indeterminate.
		/// </summary>
		float Progress { get; }

		/// <summary>True once the archive has been opened successfully.</summary>
		bool IsCompleted { get; }

		/// <summary>True when the handle was cancelled or disposed before completion.</summary>
		bool IsCanceled { get; }

		/// <summary>
		/// The open failure, when the handle faulted (probe failure, transport
		/// checksum mismatch, corrupt cached copy that could not be refetched,
		/// archive format/checksum rejection at open).
		/// </summary>
		Exception Error { get; }

		/// <summary>
		/// Transfers the opened archive to the caller. May be called exactly
		/// once, only after <see cref="IsCompleted"/> is true; throws
		/// <see cref="InvalidOperationException"/> otherwise (wrong state,
		/// faulted, cancelled, or already transferred).
		/// </summary>
		IAssetArchive Result();

		/// <summary>
		/// Cancels the open: cancels the in-flight transfer (best effort) and
		/// disposes any already-opened archive without transferring it.
		/// Idempotent, safe at any stage. Equivalent to
		/// <see cref="IDisposable.Dispose"/>.
		/// </summary>
		void Cancel();
	}
}
