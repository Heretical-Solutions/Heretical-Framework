using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The main screen-recording interface. UI-agnostic and usable headlessly.
	///
	/// Lifecycle is asynchronous where the work is asynchronous: StartAsync /
	/// StopAsync / Finalize are awaited (StopAsync awaits the container finalize
	/// before returning, so the file is valid when it returns). There are no
	/// fire-and-forget calls and no async-void handlers; cancellation is threaded
	/// through every operation.
	///
	/// Usage: check <see cref="CanRecord"/>, then <see cref="StartAsync"/>;
	/// optionally <see cref="PauseAsync"/> / <see cref="ResumeAsync"/>; then
	/// <see cref="StopAsync"/> (which returns the final <see cref="RecordingResult"/>).
	/// A recorder instance is single-use per Start→Stop cycle but may record
	/// multiple sequential sessions; all state is instance-scoped (no mutable
	/// statics), so concurrent recorders are supported.
	/// </summary>
	public interface IScreenRecorder
		: IAsyncDisposable
	{
		/// <summary>The current lifecycle state.</summary>
		RecordingState State { get; }

		/// <summary>
		/// How much content has been recorded so far (excluding paused time), from
		/// the shared recording clock.
		/// </summary>
		TimeSpan RecordedDuration { get; }

		/// <summary>Running total of bytes written by the encoder (real, not estimated).</summary>
		long EncodedBytes { get; }

		/// <summary>Whether the recorder is currently recording (state == Recording).</summary>
		bool IsRecording { get; }

		/// <summary>Whether the recorder is currently paused (state == Paused).</summary>
		bool IsPaused { get; }

		/// <summary>Live telemetry for the current/last session.</summary>
		IRecordingStats Stats { get; }

		/// <summary>
		/// Cheap preflight check: validates the configuration against the active
		/// backend's capabilities. Returns true if <see cref="StartAsync"/> can be
		/// attempted; otherwise false with a human-readable reason.
		/// </summary>
		bool CanRecord(IRecordingConfiguration config, out string reason);

		/// <summary>
		/// Starts a recording. Assumes <see cref="CanRecord"/> passed; throws on
		/// unexpected failure (e.g. native environment invalid, encoder init error).
		/// </summary>
		ValueTask StartAsync(IRecordingConfiguration config, CancellationToken ct);

		/// <summary>Pauses capture and suspends the shared clock (paused time is not encoded).</summary>
		ValueTask PauseAsync(CancellationToken ct);

		/// <summary>Resumes a paused recording.</summary>
		ValueTask ResumeAsync(CancellationToken ct);

		/// <summary>
		/// Stops recording: drains the queues, awaits the encoder finalize (writes
		/// the container trailer), and returns the final result with the real,
		/// post-finalize file size.
		/// </summary>
		ValueTask<RecordingResult> StopAsync(CancellationToken ct);

		/// <summary>Raised when <see cref="State"/> changes.</summary>
		event EventHandler<RecordingStateChangedEventArgs> StateChanged;

		/// <summary>Raised when an error occurs (see <see cref="RecordingErrorEventArgs.IsFatal"/>).</summary>
		event EventHandler<RecordingErrorEventArgs> ErrorOccurred;

		/// <summary>Raised when a recording completes successfully (after StopAsync).</summary>
		event EventHandler<RecordingCompletedEventArgs> RecordingCompleted;
	}
}
