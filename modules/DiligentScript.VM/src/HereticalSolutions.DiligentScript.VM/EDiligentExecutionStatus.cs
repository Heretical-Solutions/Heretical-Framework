namespace HereticalSolutions.DiligentScript.VM
{
	public enum EDiligentExecutionStatus : byte
	{
		Idle = 0,

		Running,

		Paused,

		Finished,

		Faulted
	}
}
