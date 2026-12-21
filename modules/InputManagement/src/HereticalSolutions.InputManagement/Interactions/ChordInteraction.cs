namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Chord interaction: fires when ALL member sources are actuated and the
	/// last member's rising edge occurred within
	/// <see cref="InteractionParams.SimultaneousWindow"/> of the first.
	/// Evaluated by the set evaluator over per-member actuation snapshots,
	/// since it spans multiple sources.
	/// </summary>
	public struct ChordInteraction
	{
		public EInputInteraction Kind => EInputInteraction.Chord;

		/// <summary>
		/// Advances the chord one tick.
		/// </summary>
		/// <param name="state">Pooled mutable state.</param>
		/// <param name="memberActuated">Per-member actuation this tick.</param>
		/// <param name="memberRisingEdgeTime">
		/// Per-member timestamp of its most recent rising edge (valid when
		/// the member is actuated).
		/// </param>
		/// <param name="time">Normalized manager clock, seconds.</param>
		/// <param name="p">Tuning parameters.</param>
		public InteractionResult Evaluate(
			ref InteractionState state,
			bool[] memberActuated,
			double[] memberRisingEdgeTime,
			double time,
			in InteractionParams p)
		{
			int memberCount = memberActuated.Length;

			if (memberCount == 0)
			{
				return InteractionResult.Inactive;
			}

			bool allActuated = true;

			double earliest = double.MaxValue;

			double latest = double.MinValue;

			for (int i = 0; i < memberCount; i++)
			{
				if (!memberActuated[i])
				{
					allActuated = false;

					break;
				}

				if (memberRisingEdgeTime[i] < earliest)
				{
					earliest = memberRisingEdgeTime[i];
				}

				if (memberRisingEdgeTime[i] > latest)
				{
					latest = memberRisingEdgeTime[i];
				}
			}

			if (!allActuated)
			{
				state.HasFired = false;

				return InteractionResult.Inactive;
			}

			bool withinWindow =
				(latest - earliest) <= p.SimultaneousWindow;

			if (!withinWindow)
			{
				return InteractionResult.Inactive;
			}

			// All members actuated within the window: fire once per chord.

			if (state.HasFired)
			{
				return new InteractionResult(
					active: true,
					fired: false,
					progress: 1f);
			}

			state.HasFired = true;

			return InteractionResult.FiredNow;
		}
	}
}
