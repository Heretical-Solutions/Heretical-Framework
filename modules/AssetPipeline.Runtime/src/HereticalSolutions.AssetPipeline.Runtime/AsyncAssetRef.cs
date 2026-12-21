using System;

namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// Thread-safe async-acquire handle. Created by
	/// <see cref="AssetRuntime.AcquireAsync{T}(System.Guid)"/>. State transitions are
	/// terminal-state-exclusive (exactly one of completed/faulted/canceled wins)
	/// and guarded by an internal gate, so callers may interact from any thread.
	/// </summary>
	internal sealed class AsyncAssetRef<T> : IAsyncAssetRef<T>
	{
		private readonly object _gate = new object();

		private readonly Guid _guid;

		private AssetRuntime _runtime; // null after Result() transferred the lease

		private float _progress;

		private bool _completed;

		private bool _canceled;

		private Exception _error;

		private bool _resultTransferred;

		public AsyncAssetRef(AssetRuntime runtime, Guid guid)
		{
			_runtime = runtime;
			_guid = guid;
			_progress = 0f;
		}

		/// <inheritdoc/>
		public Guid Guid
		{
			get { return _guid; }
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
		public IAssetRef<T> Result()
		{
			AssetRuntime runtime;

			lock (_gate)
			{
				if (_resultTransferred)
				{
					throw new InvalidOperationException(
						"The result lease has already been transferred.");
				}

				if (_canceled)
				{
					throw new InvalidOperationException(
						"The async acquire was cancelled; there is no result lease.");
				}

				if (_error != null)
				{
					throw new InvalidOperationException(
						"The async acquire faulted; there is no result lease. See Error.",
						_error);
				}

				if (!_completed)
				{
					throw new InvalidOperationException(
						"The async acquire has not completed yet. Tick the runtime's completion pump and poll IsCompleted.");
				}

				_resultTransferred = true;

				runtime = _runtime;
				_runtime = null;
			}

			return new AssetRuntime.AssetRef<T>(runtime, _guid);
		}

		/// <summary>
		/// Releases the lease held by this handle (if any) without transferring it.
		/// Equivalent to <see cref="Dispose"/>; cancellation IS release.
		/// </summary>
		public void Cancel()
		{
			ReleaseLease(true);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			ReleaseLease(false);
		}

		// ----------------------------------------------------------------
		// Internal state transitions (called by the runtime / worker)
		// ----------------------------------------------------------------

		/// <summary>
		/// Monotonic progress write; never moves backwards, capped below 1 until
		/// a terminal transition.
		/// </summary>
		internal void SetProgress(float value)
		{
			lock (_gate)
			{
				if (value > _progress)
					_progress = value < 1f ? value : 0.999f;
			}
		}

		/// <summary>
		/// Terminal transition: the lease was taken. True when this call won the
		/// race; false when the handle was already cancelled/disposed.
		/// </summary>
		internal bool TryComplete()
		{
			lock (_gate)
			{
				if (_canceled || _error != null || _completed || _resultTransferred)
					return false;

				_completed = true;
				_progress = 1f;

				return true;
			}
		}

		/// <summary>
		/// Terminal transition: the acquire faulted; no lease is held. True when
		/// this call won the race.
		/// </summary>
		internal bool TryFault(Exception error)
		{
			lock (_gate)
			{
				if (_canceled || _error != null || _completed || _resultTransferred)
					return false;

				_error = error;
				_progress = 1f;

				return true;
			}
		}

		private void ReleaseLease(bool canceled)
		{
			AssetRuntime releaseWith = null;

			lock (_gate)
			{
				if (_canceled)
					return; // already released

				_canceled = true;
				_progress = 1f;

				if (_completed && !_resultTransferred && _runtime != null)
					releaseWith = _runtime;

				_runtime = null;
			}

			if (releaseWith != null)
				releaseWith.ReleaseInternal(_guid);
		}
	}
}
