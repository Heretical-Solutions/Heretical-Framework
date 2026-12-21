using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The outcome of a recording session, returned by
	/// <see cref="IScreenRecorder.StopAsync"/> and surfaced via
	/// <see cref="IScreenRecorder.RecordingCompleted"/>.
	/// </summary>
	public sealed class RecordingResult
	{
		public bool Success { get; }

		public string OutputFilePath { get; }

		/// <summary>
		/// The real, post-finalize file size in bytes (from the file system),
		/// never a heuristic estimate.
		/// </summary>
		public long FileSizeBytes { get; }

		public TimeSpan Duration { get; }

		public string ErrorMessage { get; }

		public Exception Exception { get; }

		public DateTime StartTimeUtc { get; }

		public DateTime EndTimeUtc { get; }

		private RecordingResult(
			bool success,
			string outputFilePath,
			long fileSizeBytes,
			TimeSpan duration,
			string errorMessage,
			Exception exception,
			DateTime startTimeUtc,
			DateTime endTimeUtc)
		{
			Success = success;
			OutputFilePath = outputFilePath;
			FileSizeBytes = fileSizeBytes;
			Duration = duration;
			ErrorMessage = errorMessage;
			Exception = exception;
			StartTimeUtc = startTimeUtc;
			EndTimeUtc = endTimeUtc;
		}

		public static RecordingResult CreateSuccess(
			string outputFilePath,
			long fileSizeBytes,
			TimeSpan duration,
			DateTime startTimeUtc,
			DateTime endTimeUtc)
		{
			return new RecordingResult(
				true,
				outputFilePath,
				fileSizeBytes,
				duration,
				null,
				null,
				startTimeUtc,
				endTimeUtc);
		}

		public static RecordingResult CreateFailure(
			string errorMessage,
			Exception exception = null,
			DateTime startTimeUtc = default,
			DateTime endTimeUtc = default)
		{
			return new RecordingResult(
				false,
				null,
				0,
				TimeSpan.Zero,
				errorMessage,
				exception,
				startTimeUtc,
				endTimeUtc);
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			return Success
				? $"Recording successful: {OutputFilePath} ({FileSizeBytes / 1024 / 1024}MB, {Duration})"
				: $"Recording failed: {ErrorMessage}";
		}
	}
}
