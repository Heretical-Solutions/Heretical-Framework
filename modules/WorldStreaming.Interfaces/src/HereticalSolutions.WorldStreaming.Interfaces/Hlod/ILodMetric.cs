using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Interchangeable LOD metric (spec §4.4): decides at which pyramid
	/// level a cell should resolve, given the camera-relative view data.
	/// Implementations: distance bands (GTA-era) and screen-space error
	/// (Cesium/3D-Tiles style).
	/// </summary>
	/// <remarks>
	/// Hysteresis is built into implementations: promote to the parent when
	/// the metric says the coarser level, demote to children only once the
	/// metric crosses a strictly stronger band — no oscillation on a
	/// boundary orbit. Positions are in streaming space.
	/// </remarks>
	public interface ILodMetric
	{
		/// <summary>
		/// Computes the target LOD level for one cell.
		/// </summary>
		/// <param name="cell">The cell's baked descriptor.</param>
		/// <param name="viewPosition">View position (streaming space).</param>
		/// <param name="distanceToCellBounds">
		/// Unsigned distance from the view position to the cell's bounds.
		/// </param>
		/// <param name="viewportHeightPixels">
		/// Viewport height in pixels (screen-error metric; ignored by the
		/// distance metric).
		/// </param>
		/// <param name="tanHalfVerticalFov">
		/// tan(vertical fov / 2) of the view (screen-error metric; ignored
		/// by the distance metric).
		/// </param>
		/// <returns>Target pyramid level; 0 = full detail.</returns>
		int ComputeTargetLevel(
			in StreamingCellDescriptor cell,
			Vector3 viewPosition,
			float distanceToCellBounds,
			float viewportHeightPixels,
			float tanHalfVerticalFov);
	}
}
