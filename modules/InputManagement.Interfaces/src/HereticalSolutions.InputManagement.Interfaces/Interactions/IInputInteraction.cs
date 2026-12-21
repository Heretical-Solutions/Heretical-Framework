namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A single interaction state machine. Implemented as structs; one
	/// instance's mutable memory lives in a pooled <see cref="InteractionState"/>
	/// owned by the compiled requirement, so evaluation allocates nothing.
	/// The single implementation of each interaction's semantics — pinned
	/// by the interaction test matrix.
	/// </summary>
	public interface IInputInteraction
	{
		/// <summary>The interaction kind this evaluator implements.</summary>
		EInputInteraction Kind { get; }

		/// <summary>
		/// Advances the state machine one tick.
		/// </summary>
		/// <param name="state">Pooled mutable state for this requirement.</param>
		/// <param name="value">Current (already coerced and processed) source value.</param>
		/// <param name="time">Normalized manager clock time in seconds.</param>
		/// <param name="p">Tuning parameters.</param>
		InteractionResult Evaluate(
			ref InteractionState state,
			in InputValue value,
			double time,
			in InteractionParams p);
	}
}
