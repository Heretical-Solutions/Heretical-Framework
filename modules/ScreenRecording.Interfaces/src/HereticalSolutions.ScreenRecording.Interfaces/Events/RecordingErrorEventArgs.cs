using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Event args for <see cref="IScreenRecorder.ErrorOccurred"/>.
	/// </summary>
	public sealed class RecordingErrorEventArgs
		: EventArgs
	{
		public string ErrorMessage { get; }

		public Exception Exception { get; }

		/// <summary>
		/// True if the error is unrecoverable and the recording cannot continue
		/// (the recorder transitions to <see cref="RecordingState.Error"/>). False
		/// for recoverable warnings (e.g. a dropped-frame burst) that recording
		/// survives.
		/// </summary>
		public bool IsFatal { get; }

		public RecordingErrorEventArgs(string errorMessage, Exception exception = null, bool isFatal = true)
		{
			ErrorMessage = errorMessage;
			Exception = exception;
			IsFatal = isFatal;
		}
	}
}
