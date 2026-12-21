using System;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Thread-safe remote-open handle (progress, result, cancel). State
	/// transitions are terminal-state-exclusive (exactly one of
	/// completed/faulted/cancelled wins) and guarded by an internal gate, so
	/// callers may interact from any thread.
	///
	/// The handle owns the opened archive until <see cref="Result"/> transfers
	/// ownership exactly once. Cancelling/disposing before the transfer disposes
	/// any already-opened archive and invokes the cancel hook (which cancels the
	/// in-flight transfer best effort).
	/// </summary>
	internal sealed class RemoteArchiveOpenHandle : IAsyncArchiveOpen
	{
		private readonly object _gate = new object();

		private readonly ArchiveLocator _locator;

		/// <summary>Cancel hook assigned by the owning source once a transfer is active.</summary>
		internal Action CancelHook;

		private IAssetArchive _archive; // null after Result() transferred ownership

		private float _progress;

		private bool _completed;

		private bool _canceled;

		private Exception _error;

		private bool _resultTransferred;

		public RemoteArchiveOpenHandle(ArchiveLocator locator)
		{
			_locator = locator;
			_progress = 0f;
		}

		/// <inheritdoc/>
		public ArchiveLocator Locator
		{
			get { return _locator; }
		}

		/// <inheritdoc/>
		public float Progress
		{
			get
			{
				lock (_gate)
				{
					return _progress;
				}
			}
		}

		/// <inheritdoc/>
		public bool IsCompleted
		{
			get
			{
				lock (_gate)
				{
					return _completed;
				}
			}
		}

		/// <inheritdoc/>
		public bool IsCanceled
		{
			get
			{
				lock (_gate)
				{
					return _canceled;
				}
			}
		}

		/// <inheritdoc/>
		public Exception Error
		{
			get
			{
				lock (_gate)
				{
					return _error;
				}
			}
		}

		/// <inheritdoc/>
		public IAssetArchive Result()
		{
			lock (_gate)
			{
				if (_resultTransferred)
					throw new InvalidOperationException("Result() may only be called once.");

				if (_canceled)
					throw new InvalidOperationException("The open was cancelled.");

				if (_error != null)
					throw new InvalidOperationException("The open faulted: " + _error.Message, _error);

				if (!_completed)
					throw new InvalidOperationException("The open has not completed yet.");

				_resultTransferred = true;

				IAssetArchive archive = _archive;

				_archive = null; // ownership transferred; the handle no longer disposes it

				return archive;
			}
		}

		/// <inheritdoc/>
		public void Cancel()
		{
			Action cancelHook = null;
			IAssetArchive archiveToDispose = null;

			lock (_gate)
			{
				if (_canceled)
				{
					// Idempotent: nothing to do.
				}
				else if (_completed || _error != null)
				{
					// Past completion/fault there is no transfer to cancel; only an
					// untransferred completed archive needs cleanup (Dispose path).
					if (_completed && !_resultTransferred && _archive != null)
					{
						archiveToDispose = _archive;
						_archive = null;
					}
				}
				else
				{
					_canceled = true;
					_progress = 1f;

					cancelHook = CancelHook;

					if (_archive != null)
					{
						archiveToDispose = _archive;
						_archive = null;
					}
				}
			}

			if (cancelHook != null)
			{
				try
				{
					cancelHook.Invoke();
				}
				catch
				{
					// Best effort: cancellation must never throw back at the caller.
				}
			}

			if (archiveToDispose != null)
			{
				try
				{
					archiveToDispose.Dispose();
				}
				catch
				{
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Cancel();
		}

		// ------------------------------------------------------------------
		// Internal state machine (driven by the owning source)
		// ------------------------------------------------------------------

		/// <summary>Coarse progress report; ignored once terminal.</summary>
		internal void SetProgress(float progress)
		{
			lock (_gate)
			{
				if (_completed || _canceled || _error != null)
					return;

				if (progress > _progress || progress < 0f)
					_progress = progress; // -1 = indeterminate; monotonic otherwise
			}
		}

		/// <summary>Completes the handle with an opened archive (owned by the handle).</summary>
		internal void Complete(IAssetArchive archive)
		{
			lock (_gate)
			{
				if (_canceled || _error != null || _completed)
				{
					// Lost the race against cancel/fault: dispose the straggler.
					if (archive != null)
					{
						try { archive.Dispose(); } catch { }
					}

					return;
				}

				_archive = archive;
				_completed = true;
				_progress = 1f;
			}
		}

		/// <summary>Faults the handle.</summary>
		internal void Fault(Exception error)
		{
			lock (_gate)
			{
				if (_completed || _canceled || _error != null)
					return;

				_error = error;
				_progress = 1f;

				if (_archive != null)
				{
					try { _archive.Dispose(); } catch { }
					_archive = null;
				}
			}
		}
	}
}
