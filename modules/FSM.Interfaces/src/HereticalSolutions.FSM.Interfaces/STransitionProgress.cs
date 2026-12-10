namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Structured progress report for a state transition.
	/// Carries the phase (exit or enter), completion percentage, and an
	/// optional human-readable message.
	/// </summary>
	public readonly struct STransitionProgress
	{
		/// <summary>
		/// Which phase of the transition is reporting progress.
		/// </summary>
		public readonly ETransitionPhase Phase;

		/// <summary>
		/// Completion percentage, from 0.0 to 1.0.
		/// </summary>
		public readonly float Percentage;

		/// <summary>
		/// Optional human-readable message describing the current step
		/// (e.g. "Loading scene...", "Playing animation...").
		/// </summary>
		public readonly string Message;

		public STransitionProgress(
			ETransitionPhase phase,
			float percentage,
			string message = null)
		{
			Phase = phase;
			Percentage = percentage;
			Message = message;
		}
	}
}
