namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// One action evaluation result, dispatched to subscribers.
	/// </summary>
	public readonly struct ActionEvent
	{
		/// <summary>Runtime handle of the action.</summary>
		public readonly int ActionHandle;

		/// <summary>What happened this tick.</summary>
		public readonly EActionPhase Phase;

		/// <summary>
		/// Accumulated, coerced, processed value in the action's declared
		/// <see cref="EInputValueKind"/>.
		/// </summary>
		public readonly InputValue Value;

		/// <summary>Handle of the device that produced the value (-1 when none).</summary>
		public readonly int DeviceHandle;

		/// <summary>Normalized manager clock time of the event, seconds.</summary>
		public readonly double Time;

		public ActionEvent(
			int actionHandle,
			EActionPhase phase,
			InputValue value,
			int deviceHandle,
			double time)
		{
			ActionHandle = actionHandle;

			Phase = phase;

			Value = value;

			DeviceHandle = deviceHandle;

			Time = time;
		}
	}
}
