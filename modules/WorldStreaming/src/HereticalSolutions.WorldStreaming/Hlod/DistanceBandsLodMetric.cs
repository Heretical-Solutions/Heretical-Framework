using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Distance-band LOD metric (GTA-era, spec §4.4): per-level world-space
	/// distance thresholds on the pyramid. Band hysteresis is applied by the
	/// consuming controller (which knows the current level); this metric is
	/// a pure function of distance.
	/// </summary>
	public sealed class DistanceBandsLodMetric : ILodMetric
	{
		private readonly float[] thresholds;

		/// <summary>
		/// <paramref name="thresholds"/> is the ascending distance at which
		/// each level BECOMES sufficient: level L is the number of
		/// thresholds the distance exceeds. <c>[50, 150]</c> → level 0 under
		/// 50, level 1 under 150, level 2 beyond.
		/// </summary>
		public DistanceBandsLodMetric(float[] thresholds)
		{
			if (thresholds == null)
				throw new ArgumentNullException(nameof(thresholds));

			for (int i = 1; i < thresholds.Length; i++)
				if (thresholds[i] < thresholds[i - 1])
					throw new ArgumentException(
						"[DistanceBandsLodMetric] Thresholds must be ascending",
						nameof(thresholds));

			this.thresholds = thresholds;
		}

		/// <summary>The ascending per-level distance thresholds.</summary>
		public IReadOnlyList<float> Thresholds => thresholds;

		/// <inheritdoc/>
		public int ComputeTargetLevel(
			in StreamingCellDescriptor cell,
			Vector3 viewPosition,
			float distanceToCellBounds,
			float viewportHeightPixels,
			float tanHalfVerticalFov)
		{
			int level = 0;

			while (level < thresholds.Length
				&& distanceToCellBounds > thresholds[level])
			{
				level++;
			}

			return level;
		}
	}
}
