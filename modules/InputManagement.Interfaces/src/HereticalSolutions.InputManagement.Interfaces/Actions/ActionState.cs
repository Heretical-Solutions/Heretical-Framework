namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Polling-friendly snapshot of an action's state. Struct — reading it
	/// allocates nothing.
	/// </summary>
	public readonly struct ActionState
	{
		/// <summary>True while any activation set of the action is satisfied.</summary>
		public readonly bool IsActive;

		/// <summary>True on the tick the action became active.</summary>
		public readonly bool StartedThisTick;

		/// <summary>True on the tick the action ceased to be active.</summary>
		public readonly bool CanceledThisTick;

		/// <summary>Current value in the action's declared kind.</summary>
		public readonly InputValue Value;

		/// <summary>Seconds the action has been continuously active.</summary>
		public readonly float ActiveDuration;

		/// <summary>
		/// Best progress 0..1 across the action's in-progress time-based
		/// interactions (Hold/Sequence), for UI progress indicators.
		/// </summary>
		public readonly float Progress;

		/// <summary>Handle of the device currently driving the action (-1 when none).</summary>
		public readonly int DeviceHandle;

		public ActionState(
			bool isActive,
			bool startedThisTick,
			bool canceledThisTick,
			InputValue value,
			float activeDuration,
			float progress,
			int deviceHandle)
		{
			IsActive = isActive;

			StartedThisTick = startedThisTick;

			CanceledThisTick = canceledThisTick;

			Value = value;

			ActiveDuration = activeDuration;

			Progress = progress;

			DeviceHandle = deviceHandle;
		}

		/// <summary>An inactive, empty state.</summary>
		public static ActionState Inactive => default;
	}
}
