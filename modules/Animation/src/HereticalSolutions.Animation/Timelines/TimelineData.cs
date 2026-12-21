using HereticalSolutions.Animation.Curves;

namespace HereticalSolutions.Animation.Timelines
{
	/// <summary>
	/// A timeline: named animation tracks plus marker tracks over a fixed
	/// duration in seconds. Plain data — evaluation semantics live in
	/// <see cref="TimelineInstance"/>.
	/// </summary>
	public sealed class TimelineData
	{
		/// <summary>Timeline name (authoring/serialization aid).</summary>
		public string Name = string.Empty;

		/// <summary>Timeline duration in seconds.</summary>
		public float Duration;

		/// <summary>
		/// The animation tracks. The first track is the base track; every
		/// later track blends over the accumulated result of the previous
		/// ones.
		/// </summary>
		public TimelineTrack[] Tracks = new TimelineTrack[0];

		/// <summary>The marker tracks of this timeline.</summary>
		public MarkerTrack[] Markers = new MarkerTrack[0];

		/// <summary>
		/// Out-of-range behaviour of the playhead:
		/// <see cref="ECurveWrap.Clamp"/> stops at
		/// <see cref="Duration"/> (and <see cref="TimelineInstance.Playing"/>
		/// flips to <c>false</c> when the boundary is reached or passed);
		/// <see cref="ECurveWrap.Loop"/> wraps the time into
		/// [0, <see cref="Duration"/>).
		/// </summary>
		public ECurveWrap Wrap = ECurveWrap.Clamp;
	}
}
