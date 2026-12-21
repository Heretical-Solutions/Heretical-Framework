namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Double-tap interaction: fires on the second valid tap — each tap a
	/// press of at most <see cref="InteractionParams.TapMaxDuration"/>, the
	/// gap between them at most <see cref="InteractionParams.DoubleTapWindow"/>.
	/// A third tap starts a new pair (no triple-fire).
	/// </summary>
	public struct DoubleTapInteraction
		: IInputInteraction
	{
		public EInputInteraction Kind => EInputInteraction.DoubleTap;

		public InteractionResult Evaluate(
			ref InteractionState state,
			in InputValue value,
			double time,
			in InteractionParams p)
		{
			bool actuated = value.IsActuated(p.Threshold);

			bool fired = false;

			if (actuated && !state.WasActuated)
			{
				// Rising edge: stamp press start.

				state.StartTime = time;
			}
			else if (!actuated && state.WasActuated)
			{
				// Falling edge: a completed press.

				double held = time - state.StartTime;

				bool validTap = held <= p.TapMaxDuration;

				if (validTap)
				{
					if (state.TapCount == 1
						&& (time - state.LastEdgeTime) <= p.DoubleTapWindow)
					{
						// Second valid tap in window.

						fired = true;

						state.TapCount = 0;
					}
					else
					{
						// First tap of a new pair (or too late — restart).

						state.TapCount = 1;

						state.LastEdgeTime = time;
					}
				}
				else
				{
					// Slow press breaks the pair.

					state.TapCount = 0;
				}
			}

			state.WasActuated = actuated;

			return fired
				? InteractionResult.FiredNow
				: InteractionResult.Inactive;
		}
	}
}
