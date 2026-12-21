namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Sequence interaction: members must be pressed in order, completing
	/// within <see cref="InteractionParams.SequenceTimeout"/> of the first
	/// step. With <see cref="InteractionParams.StrictSequenceTiming"/>, each
	/// step must also follow the previous within
	/// <see cref="InteractionParams.SequenceStepWindow"/>. Reports progress
	/// as completed/total steps.
	/// </summary>
	public struct SequenceInteraction
	{
		public EInputInteraction Kind => EInputInteraction.Sequence;

		/// <summary>
		/// Advances the sequence one tick.
		/// </summary>
		/// <param name="state">Pooled mutable state.</param>
		/// <param name="memberPressedThisTick">
		/// Per-member rising edge this tick.
		/// </param>
		/// <param name="memberCount">Total steps in the sequence.</param>
		/// <param name="time">Normalized manager clock, seconds.</param>
		/// <param name="p">Tuning parameters.</param>
		public InteractionResult Evaluate(
			ref InteractionState state,
			bool[] memberPressedThisTick,
			int memberCount,
			double time,
			in InteractionParams p)
		{
			if (memberCount == 0)
			{
				return InteractionResult.Inactive;
			}

			// Timeout checks apply once the sequence has started.

			if (state.Step > 0)
			{
				double sinceStart = time - state.StartTime;

				if (sinceStart > p.SequenceTimeout)
				{
					state.Step = 0;

					return InteractionResult.Inactive;
				}

				if (p.StrictSequenceTiming
					&& (time - state.LastEdgeTime) > p.SequenceStepWindow)
				{
					state.Step = 0;

					return InteractionResult.Inactive;
				}
			}

			// Advance on the expected member's press. A press of any OTHER
			// member does not advance but does not reset either (lenient
			// ordering); strictness is about timing, not exclusivity.

			int expected = state.Step;

			if (expected < memberCount
				&& memberPressedThisTick[expected])
			{
				if (state.Step == 0)
				{
					state.StartTime = time;
				}

				state.LastEdgeTime = time;

				state.Step++;

				if (state.Step >= memberCount)
				{
					// Sequence complete.

					state.Step = 0;

					return InteractionResult.FiredNow;
				}
			}

			if (state.Step > 0)
			{
				float progress = (float)state.Step / memberCount;

				return new InteractionResult(
					active: true,
					fired: false,
					progress: progress);
			}

			return InteractionResult.Inactive;
		}
	}
}
