namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// What the machine should do after a handler returns.
	/// </summary>
	public enum EDiligentHandlerResult : byte
	{
		/// <summary>PC advanced by the machine; keep executing.</summary>
		Advance = 0,

		/// <summary>Stop this tick; resume next tick (cooperative yield).</summary>
		Yield,

		/// <summary>The fiber suspended (timer/event/task/join); machine must stop driving it.</summary>
		Suspend,

		/// <summary>The fiber finished (HALT or final RET).</summary>
		Halt
	}
}
