using System;
using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Screen-space-error LOD metric (Cesium/3D-Tiles style, spec §4.4):
	/// <c>error_on_screen = ScreenErrorMetric / distance</c>, projected to
	/// pixels. The target level rises while the on-screen error of the
	/// cell's current level drops below the threshold τ. Band hysteresis is
	/// applied by the consuming controller; this metric is a pure function.
	/// </summary>
	public sealed class ScreenSpaceErrorLodMetric : ILodMetric
	{
		private readonly float threshold;

		private readonly float hysteresis;

		public ScreenSpaceErrorLodMetric(float thresholdPixels, float hysteresis = 0.2f)
		{
			if (thresholdPixels <= 0f)
				throw new ArgumentOutOfRangeException(nameof(thresholdPixels));

			threshold = thresholdPixels;
			this.hysteresis = hysteresis < 0f ? 0f : hysteresis;
		}

		/// <summary>On-screen error threshold τ in pixels.</summary>
		public float ThresholdPixels => threshold;

		/// <summary>
		/// Hysteresis factor: demotion requires the error to exceed
		/// τ·(1+hysteresis) at the finer level.
		/// </summary>
		public float Hysteresis => hysteresis;

		/// <inheritdoc/>
		public int ComputeTargetLevel(
			in StreamingCellDescriptor cell,
			Vector3 viewPosition,
			float distanceToCellBounds,
			float viewportHeightPixels,
			float tanHalfVerticalFov)
		{
			if (distanceToCellBounds <= 1e-6f
				|| viewportHeightPixels <= 0f
				|| tanHalfVerticalFov <= 0f
				|| cell.ScreenErrorMetric <= 0f)
			{
				return 0;
			}

			// On-screen error in pixels of this cell's baked metric.
			float errorOnScreen =
				(cell.ScreenErrorMetric / distanceToCellBounds)
				* (viewportHeightPixels / (2f * tanHalfVerticalFov));

			// Level count is not baked into the metric; report one coarsening
			// step per order-of-threshold undershoot so deep pyramids resolve
			// proportionally.
			int level = 0;

			float limit = threshold * (1f + hysteresis);

			while (errorOnScreen < limit)
			{
				level++;
				errorOnScreen *= 2f;
			}

			return level;
		}
	}
}
