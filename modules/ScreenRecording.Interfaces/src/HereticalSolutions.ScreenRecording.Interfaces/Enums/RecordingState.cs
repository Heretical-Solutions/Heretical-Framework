namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The recorder's lifecycle state.
	/// </summary>
	public enum RecordingState
	{
		/// <summary>Idle and ready to start.</summary>
		Idle,

		/// <summary>Allocating resources and initializing the pipeline.</summary>
		Initializing,

		/// <summary>Actively capturing and encoding.</summary>
		Recording,

		/// <summary>Recording is paused; the shared clock is suspended.</summary>
		Paused,

		/// <summary>Draining queues and finalizing the output file.</summary>
		Stopping,

		/// <summary>An unrecoverable error occurred.</summary>
		Error,
	}
}
