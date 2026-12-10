using System.Collections.Generic;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// A point-in-time copy of a board's local entries. Value containers
	/// are cloned at capture time (shallow copy of the stored value), so
	/// later mutations of the board do not affect the snapshot.
	/// </summary>
	public sealed class BlackboardSnapshot
	{
		public readonly struct Entry
		{
			public Entry(IBlackboardKey key, IBlackboardValue value)
			{
				Key = key;

				Value = value;
			}

			public IBlackboardKey Key { get; }

			public IBlackboardValue Value { get; }
		}

		private readonly List<Entry> entries;

		internal BlackboardSnapshot(List<Entry> entries)
		{
			this.entries = entries;
		}

		public IReadOnlyList<Entry> Entries => entries;
	}
}
