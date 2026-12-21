using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.Animation.Timelines.TimelineTrack"/>:
	/// an ordered set of clip placements. Primitive fields only.
	/// </summary>
	[Serializable]
	public sealed class TimelineTrackDto
	{
		/// <summary>Track name (authoring/serialization aid).</summary>
		public string Name;

		/// <summary>
		/// The clip placements of this track (kept in their stored order —
		/// the runtime treats them as sorted by
		/// <c>TimelineClipRef.Start</c>).
		/// </summary>
		public TimelineClipRefDto[] Clips;

		/// <summary>
		/// When <c>true</c> the track is skipped during evaluation.
		/// </summary>
		public bool Muted;
	}
}
