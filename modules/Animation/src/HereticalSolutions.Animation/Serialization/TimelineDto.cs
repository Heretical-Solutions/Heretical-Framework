using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.Animation.Timelines.TimelineData"/>:
	/// named tracks plus marker tracks over a fixed duration. Primitive
	/// fields only; <see cref="Wrap"/> is a string (ordinal,
	/// case-sensitive: <c>"Clamp"</c> or <c>"Loop"</c>).
	/// </summary>
	[Serializable]
	public sealed class TimelineDto
	{
		/// <summary>Timeline name (authoring/serialization aid).</summary>
		public string Name;

		/// <summary>Timeline duration in seconds.</summary>
		public float Duration;

		/// <summary>
		/// The animation tracks; the first track is the base track.
		/// </summary>
		public TimelineTrackDto[] Tracks;

		/// <summary>The marker tracks of this timeline.</summary>
		public MarkerTrackDto[] Markers;

		/// <summary>
		/// Out-of-range playhead behaviour: <c>"Clamp"</c> or
		/// <c>"Loop"</c> (ordinal, case-sensitive).
		/// </summary>
		public string Wrap;
	}
}
