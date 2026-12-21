using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>Event args for <see cref="IScreenRecorder.RecordingCompleted"/>.</summary>
	public sealed class RecordingCompletedEventArgs
		: EventArgs
	{
		public RecordingResult Result { get; }

		public RecordingCompletedEventArgs(RecordingResult result)
		{
			Result = result ?? throw new ArgumentNullException(nameof(result));
		}
	}
}
