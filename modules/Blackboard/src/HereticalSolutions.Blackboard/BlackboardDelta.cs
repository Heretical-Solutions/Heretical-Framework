using System.Collections.Generic;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// An ordered list of changes captured from a board's journal since the
	/// last capture. Apply to another board to bring it up to date.
	/// </summary>
	public sealed class BlackboardDelta
	{
		public BlackboardDelta(List<BlackboardChange> changes)
		{
			Changes = changes ?? new List<BlackboardChange>();
		}

		public List<BlackboardChange> Changes { get; }
	}
}
