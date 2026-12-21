namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Mutable runtime state of one interaction instance. Pooled per compiled
	/// requirement at profile-load time — never allocated per frame.
	/// Contents are interaction-specific and opaque to consumers.
	/// </summary>
	public struct InteractionState
	{
		/// <summary>Timestamp of the last actuation edge (tap/hold/sequence timing).</summary>
		public double LastEdgeTime;

		/// <summary>Timestamp of the current hold/sequence start.</summary>
		public double StartTime;

		/// <summary>Tap count for tap-based interactions.</summary>
		public int TapCount;

		/// <summary>Current step for sequences.</summary>
		public int Step;

		/// <summary>Whether the source was actuated on the previous tick.</summary>
		public bool WasActuated;

		/// <summary>Whether the interaction has already fired for the current condition.</summary>
		public bool HasFired;

		/// <summary>Timestamp of the last repeat fire (Hold with RepeatRate).</summary>
		public double LastRepeatTime;

		/// <summary>Clears all fields.</summary>
		public void Reset()
		{
			LastEdgeTime = 0.0;

			StartTime = 0.0;

			TapCount = 0;

			Step = 0;

			WasActuated = false;

			HasFired = false;

			LastRepeatTime = 0.0;
		}
	}
}
