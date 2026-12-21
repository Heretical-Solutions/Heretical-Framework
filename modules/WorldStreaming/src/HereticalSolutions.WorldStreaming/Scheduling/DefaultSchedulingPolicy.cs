using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Default op-scoring policy (spec §4.3 step 4):
	/// <c>w1·visibility + w2·(1/distance) + w3·(1/bytes) + w4·continuity</c>.
	/// Deterministic: a pure function of the op info.
	/// </summary>
	public sealed class DefaultSchedulingPolicy : ISchedulingPolicy
	{
		private readonly float visibilityWeight;
		private readonly float inverseDistanceWeight;
		private readonly float inverseBytesWeight;
		private readonly float continuityWeight;

		public DefaultSchedulingPolicy(
			float visibilityWeight = 2f,
			float inverseDistanceWeight = 1f,
			float inverseBytesWeight = 0.25f,
			float continuityWeight = 0.5f)
		{
			this.visibilityWeight = visibilityWeight;
			this.inverseDistanceWeight = inverseDistanceWeight;
			this.inverseBytesWeight = inverseBytesWeight;
			this.continuityWeight = continuityWeight;
		}

		/// <inheritdoc/>
		public float Score(in StreamingOpInfo op)
		{
			float score = 0f;

			if (op.Visible)
				score += visibilityWeight;

			float distance = op.DistanceToNearestAnchor;

			if (float.IsPositiveInfinity(distance) || distance == float.MaxValue)
				distance = 1e9f;

			score += inverseDistanceWeight / (1f + distance);

			long bytes = op.EstimatedBytes;

			if (bytes > 0)
				score += inverseBytesWeight / (1f + (float)bytes / (1024f * 1024f));

			score += continuityWeight * op.ConsecutiveDesiredPasses;

			return score;
		}
	}
}
