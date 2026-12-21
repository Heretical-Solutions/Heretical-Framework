namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Tap interaction: fires when a press is released within
	/// <see cref="InteractionParams.TapMaxDuration"/>. A press held longer
	/// than the window never fires.
	/// </summary>
	public struct TapInteraction
		: IInputInteraction
	{
		public EInputInteraction Kind => EInputInteraction.Tap;

		public InteractionResult Evaluate(
			ref InteractionState state,
			in InputValue value,
			double time,
			in InteractionParams p)
		{
			bool actuated = value.IsActuated(p.Threshold);

			if (actuated && !state.WasActuated)
			{
				// Rising edge: stamp the press.

				state.StartTime = time;
			}

			bool fired = false;

			if (!actuated && state.WasActuated)
			{
				// Falling edge: valid tap iff within the window.

				double held = time - state.StartTime;

				fired = held <= p.TapMaxDuration;
			}

			state.WasActuated = actuated;

			return fired
				? InteractionResult.FiredNow
				: InteractionResult.Inactive;
		}
	}
}
