namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Release interaction: fires on the falling edge of actuation, once.
	/// Timing: active ONLY on the tick the source crosses the threshold
	/// downward after having been actuated.
	/// </summary>
	public struct ReleaseInteraction
		: IInputInteraction
	{
		public EInputInteraction Kind => EInputInteraction.Release;

		public InteractionResult Evaluate(
			ref InteractionState state,
			in InputValue value,
			double time,
			in InteractionParams p)
		{
			bool actuated = value.IsActuated(p.Threshold);

			bool fallingEdge = !actuated && state.WasActuated;

			state.WasActuated = actuated;

			return fallingEdge
				? InteractionResult.FiredNow
				: InteractionResult.Inactive;
		}
	}
}
