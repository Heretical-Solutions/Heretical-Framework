namespace HereticalSolutions.Synchronization.Time
{
	/// <summary>
	/// What to do with the accumulated remainder when the fixed-step emission cap
	/// (<see cref="TimeUpdaterDescriptor.MaxEmissionsPerSync"/>) is hit.
	/// </summary>
	public enum EFixedDeltaOverflowPolicy
	{
		/// <summary>
		/// Discard the remainder (logged). Prevents catch-up spirals after long
		/// stalls; time is lost.
		/// </summary>
		DiscardRemainder,

		/// <summary>
		/// Keep the remainder for subsequent synchronizations. Catch-up is spread
		/// over multiple frames; no time is lost, but quantization lags behind
		/// real time until caught up.
		/// </summary>
		PreserveRemainder,
	}
}
