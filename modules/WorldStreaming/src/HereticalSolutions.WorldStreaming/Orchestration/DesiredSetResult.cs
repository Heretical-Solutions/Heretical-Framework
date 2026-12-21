using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Output buffer of <see cref="DesiredSetComputer"/>: the desired set of
	/// one pass plus per-candidate interest data. Reused across passes —
	/// allocation-free after warmup.
	/// </summary>
	public sealed class DesiredSetResult
	{
		private readonly List<CellInterestInfo> candidates =
			new List<CellInterestInfo>();

		private readonly HashSet<int> desiredOrdinals = new HashSet<int>();

		private readonly HashSet<int> candidateOrdinals = new HashSet<int>();

		/// <summary>All broadphase candidates with their interest data (desired or not).</summary>
		public List<CellInterestInfo> Candidates => candidates;

		/// <summary>Number of desired cells this pass.</summary>
		public int DesiredCount => desiredOrdinals.Count;

		/// <summary>True when the cell is desired this pass.</summary>
		public bool IsDesired(StreamingCellId id)
		{
			return desiredOrdinals.Contains(id.Ordinal);
		}

		internal void Clear()
		{
			candidates.Clear();
			desiredOrdinals.Clear();
			candidateOrdinals.Clear();
		}

		/// <summary>
		/// Registers a broadphase candidate exactly once per pass.
		/// </summary>
		internal bool TryAddCandidate(
			in StreamingCellDescriptor descriptor,
			out int candidateIndex)
		{
			if (!candidateOrdinals.Add(descriptor.Id.Ordinal))
			{
				candidateIndex = -1;
				return false;
			}

			candidates.Add(new CellInterestInfo(
				in descriptor,
				false,
				float.MaxValue,
				false));

			candidateIndex = candidates.Count - 1;
			return true;
		}

		internal void SetInterest(
			int candidateIndex,
			bool desired,
			float minDistance,
			bool visible)
		{
			CellInterestInfo info = candidates[candidateIndex];

			candidates[candidateIndex] = new CellInterestInfo(
				in info.Descriptor,
				desired,
				minDistance,
				visible);

			if (desired)
				desiredOrdinals.Add(info.Descriptor.Id.Ordinal);
		}
	}
}
