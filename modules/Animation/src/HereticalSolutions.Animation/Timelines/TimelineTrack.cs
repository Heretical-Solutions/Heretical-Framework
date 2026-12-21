namespace HereticalSolutions.Animation.Timelines
{
	/// <summary>
	/// One track of a timeline: an ordered set of clip placements.
	/// </summary>
	/// <remarks>
	/// The first track of a <see cref="TimelineData"/> is the base track:
	/// its active refs establish the pose every later track blends over
	/// (override or additive per ref). Overlapping refs on one track are
	/// blended with each other in array order via override semantics,
	/// each weighted by its effective weight.
	/// </remarks>
	public sealed class TimelineTrack
	{
		/// <summary>Track name (authoring/serialization aid).</summary>
		public string Name = string.Empty;

		/// <summary>
		/// The clip placements of this track, sorted by
		/// <see cref="TimelineClipRef.Start"/>. Overlaps are allowed and
		/// blended.
		/// </summary>
		public TimelineClipRef[] Clips = new TimelineClipRef[0];

		/// <summary>
		/// When <c>true</c> the track is skipped during evaluation: it
		/// contributes no channels and raises no clip events.
		/// </summary>
		public bool Muted;
	}
}
