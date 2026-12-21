using System;
using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Floating-origin seam (spec §11): all world-space positions entering
	/// the orchestrator (anchor positions, volume origins) are expressed
	/// through this provider. Manifest data lives in GLOBAL coordinates and
	/// never moves; the streamer works in streaming (presentation) space.
	/// </summary>
	/// <remarks>
	/// The shipped implementation is identity
	/// (<c>ZeroWorldOffsetProvider</c>); the FloatingOrigin module supplies
	/// the real one via an adapter. On <see cref="OffsetChanged"/> the
	/// orchestrator re-expresses anchors/volumes, invalidates cached
	/// distances, and notifies adapters (which own engine objects and must
	/// physically move them).
	/// </remarks>
	public interface IWorldOffsetProvider
	{
		/// <summary>
		/// Global → streaming-space translation: a global point
		/// <c>p</c> is expressed in streaming space as
		/// <c>p - CurrentOffset</c>.
		/// </summary>
		Vector3 CurrentOffset { get; }

		/// <summary>
		/// Raised whenever <see cref="CurrentOffset"/> changed. Payload is
		/// the new offset.
		/// </summary>
		event Action<Vector3> OffsetChanged;
	}
}
