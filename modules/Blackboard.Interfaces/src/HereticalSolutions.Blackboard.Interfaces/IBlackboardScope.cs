namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// A hierarchical blackboard. Reads fall through to the parent on a
	/// local miss; writes always stay local. Removing a local key
	/// re-exposes the parent's value for that key.
	/// </summary>
	public interface IBlackboardScope
		: IBlackboard,
		  IBlackboardWriter
	{
		IBlackboard Parent { get; }

		IBlackboardScope CreateChild();
	}
}
