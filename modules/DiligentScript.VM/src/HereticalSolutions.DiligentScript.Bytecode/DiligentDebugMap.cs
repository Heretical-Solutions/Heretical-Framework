using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Maps instruction indices to source positions for debugging and
	/// line-mapped faults. Data, not opcodes.
	/// </summary>
	public sealed class DiligentDebugMap
	{
		public struct Entry
		{
			public int InstructionIndex;

			public string File;

			public int Line;

			public int Column;
		}

		public static readonly DiligentDebugMap Empty = new DiligentDebugMap(new Entry[0]);

		private readonly Entry[] entries;

		public DiligentDebugMap(Entry[] entries)
		{
			this.entries = entries;
		}

		public IReadOnlyList<Entry> Entries => entries;

		public bool TryGet(int instructionIndex, out Entry entry)
		{
			// Entries are appended in emission order (ascending) — binary search.
			int lo = 0;

			int hi = entries.Length - 1;

			while (lo <= hi)
			{
				int mid = (lo + hi) >> 1;

				if (entries[mid].InstructionIndex == instructionIndex)
				{
					entry = entries[mid];

					return true;
				}

				if (entries[mid].InstructionIndex < instructionIndex)
					lo = mid + 1;
				else
					hi = mid - 1;
			}

			entry = default;

			return false;
		}

		public string FormatLocation(int instructionIndex)
		{
			if (TryGet(instructionIndex, out var entry))
				return $"{entry.File}:{entry.Line}:{entry.Column}";

			return null;
		}
	}
}
