namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A compiled action: declared value kind, OR-combined activation sets,
	/// and its runtime state for polling consumers.
	/// </summary>
	public sealed class RuntimeAction
	{
		/// <summary>Action id.</summary>
		public string ActionId;

		/// <summary>Runtime handle (index in the action registry).</summary>
		public int Handle;

		/// <summary>Declared value kind.</summary>
		public EInputValueKind ExpectedValue;

		/// <summary>Category for organization.</summary>
		public string Category;

		/// <summary>OR-combined activation sets.</summary>
		public RuntimeActivationSet[] Sets;

		/// <summary>Whether the action is enabled (context stack gates this).</summary>
		public bool Enabled;

		// Runtime polling state (written by the evaluator each tick).

		internal bool IsActive;

		internal bool StartedThisTick;

		internal bool CanceledThisTick;

		internal InputValue Value;

		internal float ActiveDuration;

		internal float Progress;

		internal int DeviceHandle;

		/// <summary>Builds the polling snapshot.</summary>
		public ActionState Snapshot()
		{
			return new ActionState(
				IsActive,
				StartedThisTick,
				CanceledThisTick,
				Value,
				ActiveDuration,
				Progress,
				DeviceHandle);
		}

		/// <summary>Resets runtime state and all set states.</summary>
		public void ResetState()
		{
			IsActive = false;

			StartedThisTick = false;

			CanceledThisTick = false;

			Value = InputValue.None;

			ActiveDuration = 0f;

			Progress = 0f;

			DeviceHandle = -1;

			for (int i = 0; i < Sets.Length; i++)
			{
				Sets[i].ResetState();
			}
		}

		/// <summary>(Re)resolves all sets.</summary>
		public void Resolve(DeviceRegistry registry)
		{
			for (int i = 0; i < Sets.Length; i++)
			{
				Sets[i].Resolve(registry);
			}
		}

		/// <summary>Drops bindings pointing at the device and resets state.</summary>
		public void UnresolveIfBoundTo(IInputDevice device)
		{
			for (int i = 0; i < Sets.Length; i++)
			{
				Sets[i].UnresolveIfBoundTo(device);
			}
		}
	}
}
