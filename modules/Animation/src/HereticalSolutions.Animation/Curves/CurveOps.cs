namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Bulk editing and processing operations for animation curves.
	/// </summary>
	/// <remarks>
	/// All operations maintain sortedness and re-solve tangents
	/// afterwards. Key indices passed in <c>keys</c> selections are
	/// resolved against the curve state at the time of the call and are
	/// invalidated by the operation (see <see cref="ICurve{TKey}"/>).
	/// </remarks>
	public static partial class CurveOps
	{
		/// <summary>
		/// Dense-sample count per segment used by the greedy
		/// <c>Reduce</c> passes for error measurement.
		/// </summary>
		private const int REDUCE_SAMPLES_PER_SEGMENT = 32;
	}
}
