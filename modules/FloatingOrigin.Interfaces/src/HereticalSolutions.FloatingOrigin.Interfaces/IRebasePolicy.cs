using System.Numerics;

namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// Shift policy: decides when the presentation space is rebased and
	/// where the new offset lands.
	/// </summary>
	/// <remarks>
	/// A shift should trigger when the pivot anchor (usually the active
	/// camera) exceeds <see cref="Threshold"/> distance from the presentation
	/// origin, subject to a cooldown that prevents thrash. The new offset is
	/// pivot-snapped to a grid quantum (default 1 m) so that snapping and
	/// alignment stay stable across repeated rebases.
	/// </remarks>
	public interface IRebasePolicy
	{
		/// <summary>
		/// Distance from the presentation origin beyond which the pivot
		/// triggers a rebase (meters).
		/// </summary>
		float Threshold { get; }

		/// <summary>
		/// Minimum time between consecutive rebases (seconds), to prevent
		/// thrash when the pivot hovers near the threshold.
		/// </summary>
		float Cooldown { get; }

		/// <summary>
		/// Grid quantum (meters) the new offset is snapped to. Must be
		/// strictly positive.
		/// </summary>
		float SnapQuantum { get; }

		/// <summary>
		/// True when a rebase should trigger for the given pivot position in
		/// presentation space, given the time elapsed since the previous
		/// rebase.
		/// </summary>
		bool ShouldRebase(Vector3 pivotPresentation, float timeSinceLastRebase);

		/// <summary>
		/// Computes the new offset for a rebase requested with the given
		/// pivot position in presentation space. The pivot's global position
		/// is <c>currentOffset + pivotPresentation</c>; the result is that
		/// position snapped to <see cref="SnapQuantum"/>, so the pivot lands
		/// within half a quantum of the presentation origin.
		/// </summary>
		Vector3 ComputeNewOffset(Vector3 currentOffset, Vector3 pivotPresentation);
	}
}
