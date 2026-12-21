namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Press interaction: fires on the rising edge of actuation, once.
	/// Timing: active ONLY on the tick the source crosses the threshold
	/// upward; holding does not refire; release re-arms.
	/// </summary>
	public struct PressInteraction
		: IInputInteraction
	{
		public EInputInteraction Kind => EInputInteraction.Press;

		public InteractionResult Evaluate(
			ref InteractionState state,
			in InputValue value,
			double time,
			in InteractionParams p)
		{
			bool actuated = value.IsActuated(p.Threshold);

			bool risingEdge = actuated && !state.WasActuated;

			state.WasActuated = actuated;

			return risingEdge
				? InteractionResult.FiredNow
				: InteractionResult.Inactive;
		}
	}
}
