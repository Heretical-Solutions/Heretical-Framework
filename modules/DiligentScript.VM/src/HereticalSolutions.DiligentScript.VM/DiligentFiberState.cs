namespace HereticalSolutions.DiligentScript.VM
{
	public enum EDiligentFiberState : byte
	{
		Running = 0,

		SuspendedTimer,

		SuspendedEvent,

		SuspendedTask,

		SuspendedJoin,

		Dead
	}
}
