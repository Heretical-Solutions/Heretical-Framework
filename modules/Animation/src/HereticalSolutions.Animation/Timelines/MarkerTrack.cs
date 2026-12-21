using HereticalSolutions.Animation.Clips;

namespace HereticalSolutions.Animation.Timelines
{
	/// <summary>
	/// A named set of timeline-time markers. Markers reuse the
	/// <see cref="ClipEvent"/> payload; <see cref="ClipEvent.Time"/> is a
	/// timeline time in seconds. Crossed markers are raised through
	/// <see cref="TimelineInstance.DrainEvents"/>.
	/// </summary>
	public sealed class MarkerTrack
	{
		/// <summary>Track name (authoring/serialization aid).</summary>
		public string Name = string.Empty;

		/// <summary>
		/// The markers of this track at timeline times (need not be
		/// sorted; crossing enumeration is order-stable by array index).
		/// </summary>
		public ClipEvent[] Markers = new ClipEvent[0];
	}
}
