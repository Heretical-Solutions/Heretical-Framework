namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Continuous interaction: active every tick while the source is
	/// actuated. The carrier for analog values (sticks, triggers, touch,
	/// mouse delta) and for held modifiers in mixed sets
	/// ([Ctrl(Continuous), R(Press)]).
	/// </summary>
	public struct ContinuousInteraction
		: IInputInteraction
	{
		public EInputInteraction Kind => EInputInteraction.Continuous;

		public InteractionResult Evaluate(
			ref InteractionState state,
			in InputValue value,
			double time,
			in InteractionParams p)
		{
			bool actuated = value.IsActuated(p.Threshold);

			bool risingEdge = actuated && !state.WasActuated;

			state.WasActuated = actuated;

			if (!actuated)
			{
				return InteractionResult.Inactive;
			}

			// Fired marks the rising edge so the manager can emit Started;
			// Active stays true every tick while actuated.

			return new InteractionResult(
				active: true,
				fired: risingEdge,
				progress: 0f);
		}
	}
}
