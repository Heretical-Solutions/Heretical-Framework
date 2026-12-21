using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.Animation.Timelines.MarkerTrack"/>:
	/// a named set of timeline-time markers. Primitive fields only.
	/// </summary>
	[Serializable]
	public sealed class MarkerTrackDto
	{
		/// <summary>Track name (authoring/serialization aid).</summary>
		public string Name;

		/// <summary>
		/// The markers of this track at timeline times (order is preserved;
		/// need not be sorted).
		/// </summary>
		public ClipEventDto[] Markers;
	}
}
