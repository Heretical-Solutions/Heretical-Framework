namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Hold interaction: while actuated, reports active (state class) with
	/// progress 0→1; fires once when held for at least
	/// <see cref="InteractionParams.HoldDuration"/>. With
	/// <see cref="InteractionParams.RepeatRate"/> &gt; 0, refires at that
	/// rate after completion. With <see cref="InteractionParams.CancelOnRelease"/>,
	/// releasing before completion resets progress silently.
	/// </summary>
	public struct HoldInteraction
		: IInputInteraction
	{
		public EInputInteraction Kind => EInputInteraction.Hold;

		public InteractionResult Evaluate(
			ref InteractionState state,
			in InputValue value,
			double time,
			in InteractionParams p)
		{
			bool actuated = value.IsActuated(p.Threshold);

			if (!actuated)
			{
				// Released.

				if (state.WasActuated
					&& !state.HasFired
					&& p.CancelOnRelease)
				{
					state.Reset();
				}
				else
				{
					state.WasActuated = false;

					state.HasFired = false;
				}

				return InteractionResult.Inactive;
			}

			// Actuated this tick.

			if (!state.WasActuated)
			{
				// Rising edge: start the hold.

				state.StartTime = time;

				state.HasFired = false;

				state.LastRepeatTime = 0.0;
			}

			state.WasActuated = true;

			float held = (float)(time - state.StartTime);

			float progress = p.HoldDuration > 0f
				? (held / p.HoldDuration)
				: 1f;

			if (progress > 1f)
			{
				progress = 1f;
			}

			if (held < p.HoldDuration)
			{
				// Holding, not yet complete: active (state class), no fire.

				return new InteractionResult(
					active: true,
					fired: false,
					progress: progress);
			}

			// Hold complete.

			if (!state.HasFired)
			{
				state.HasFired = true;

				state.LastRepeatTime = time;

				return new InteractionResult(
					active: true,
					fired: true,
					progress: 1f);
			}

			// Already fired: optional repeat.

			if (p.RepeatRate > 0f)
			{
				double interval = 1.0 / p.RepeatRate;

				if (time - state.LastRepeatTime >= interval)
				{
					state.LastRepeatTime = time;

					return new InteractionResult(
						active: true,
						fired: true,
						progress: 1f);
				}
			}

			return new InteractionResult(
				active: true,
				fired: false,
				progress: 1f);
		}
	}
}
