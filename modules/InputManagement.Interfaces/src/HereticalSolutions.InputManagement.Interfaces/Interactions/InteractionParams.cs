using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Parameters tuning an interaction's behavior. One flat struct shared by
	/// all interaction kinds; each kind reads only the fields documented for
	/// it in <see cref="EInputInteraction"/>.
	/// </summary>
	[Serializable]
	public struct InteractionParams
	{
		/// <summary>
		/// Actuation threshold: magnitude at or above which a non-button
		/// source counts as actuated. Used by all interactions.
		/// </summary>
		public float Threshold;

		/// <summary><see cref="EInputInteraction.Hold"/>: seconds the source must stay actuated before firing.</summary>
		public float HoldDuration;

		/// <summary><see cref="EInputInteraction.Hold"/>: reset progress when released before completion.</summary>
		public bool CancelOnRelease;

		/// <summary><see cref="EInputInteraction.Hold"/>: refire rate in Hz after completion (0 = fire once).</summary>
		public float RepeatRate;

		/// <summary><see cref="EInputInteraction.Tap"/>/<see cref="EInputInteraction.DoubleTap"/>: max press duration of a valid tap, seconds.</summary>
		public float TapMaxDuration;

		/// <summary><see cref="EInputInteraction.DoubleTap"/>: max gap between the two taps, seconds.</summary>
		public float DoubleTapWindow;

		/// <summary><see cref="EInputInteraction.Chord"/>: max time between first and last member actuation, seconds.</summary>
		public float SimultaneousWindow;

		/// <summary><see cref="EInputInteraction.Sequence"/>: max total time to complete the sequence, seconds.</summary>
		public float SequenceTimeout;

		/// <summary><see cref="EInputInteraction.Sequence"/>: enforce a per-step time window.</summary>
		public bool StrictSequenceTiming;

		/// <summary><see cref="EInputInteraction.Sequence"/>: per-step window when strict, seconds.</summary>
		public float SequenceStepWindow;

		/// <summary>Sensible defaults matching common game feel.</summary>
		public static InteractionParams Default => new InteractionParams
		{
			Threshold = InputValue.DEFAULT_ACTUATION_THRESHOLD,
			HoldDuration = 0.5f,
			CancelOnRelease = true,
			RepeatRate = 0f,
			TapMaxDuration = 0.2f,
			DoubleTapWindow = 0.3f,
			SimultaneousWindow = 0.1f,
			SequenceTimeout = 2.0f,
			StrictSequenceTiming = false,
			SequenceStepWindow = 0.5f,
		};
	}
}
