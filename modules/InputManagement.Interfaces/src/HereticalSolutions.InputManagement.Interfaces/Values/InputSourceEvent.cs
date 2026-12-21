namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A single timestamped change of a source's value, produced by a backend
	/// and drained by the core. Timestamps make cross-source timing
	/// (chords, sequences) correct by construction.
	/// </summary>
	public readonly struct InputSourceEvent
	{
		/// <summary>Handle of the device the source belongs to.</summary>
		public readonly int DeviceHandle;

		/// <summary>Backend-local handle of the source on that device.</summary>
		public readonly int SourceHandle;

		/// <summary>The new value.</summary>
		public readonly InputValue Value;

		/// <summary>Backend clock time of the change, in seconds.</summary>
		public readonly double Time;

		/// <summary>Backend frame counter at the change.</summary>
		public readonly long FrameIndex;

		public InputSourceEvent(
			int deviceHandle,
			int sourceHandle,
			InputValue value,
			double time,
			long frameIndex)
		{
			DeviceHandle = deviceHandle;

			SourceHandle = sourceHandle;

			Value = value;

			Time = time;

			FrameIndex = frameIndex;
		}
	}
}
