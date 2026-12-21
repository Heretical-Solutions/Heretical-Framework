namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Replaceable op-scoring function (spec §4.3 step 4). The default
	/// scores
	/// <c>w1·visibility + w2·(1/distance) + w3·(1/bytes) + w4·continuity</c>.
	/// Higher score = scheduled earlier; ties break by cell id ordinal
	/// (determinism, decision R5).
	/// </summary>
	public interface ISchedulingPolicy
	{
		/// <summary>Scores one pending operation. Deterministic.</summary>
		float Score(in StreamingOpInfo op);
	}
}
