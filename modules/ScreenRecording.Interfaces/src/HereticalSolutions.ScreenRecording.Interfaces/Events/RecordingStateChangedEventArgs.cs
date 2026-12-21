using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>Event args for <see cref="IScreenRecorder.StateChanged"/>.</summary>
	public sealed class RecordingStateChangedEventArgs
		: EventArgs
	{
		public RecordingState OldState { get; }

		public RecordingState NewState { get; }

		public RecordingStateChangedEventArgs(RecordingState oldState, RecordingState newState)
		{
			OldState = oldState;
			NewState = newState;
		}
	}
}
