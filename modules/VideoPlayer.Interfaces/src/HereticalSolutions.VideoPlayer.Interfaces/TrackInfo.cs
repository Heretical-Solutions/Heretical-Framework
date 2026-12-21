namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// A selectable audio or subtitle track.
	/// </summary>
	public readonly struct TrackInfo
	{
		/// <summary>Opaque backend track id (e.g. VLC spu/audio id).</summary>
		public readonly int BackendId;

		/// <summary>ISO language code when known, else empty.</summary>
		public readonly string Language;

		/// <summary>Human-readable name for UI.</summary>
		public readonly string Label;

		public TrackInfo(
			int backendId,
			string language,
			string label)
		{
			BackendId = backendId;
			Language = language ?? string.Empty;
			Label = label ?? string.Empty;
		}

		public override string ToString()
		{
			return string.IsNullOrEmpty(Language)
				? Label
				: $"{Label} ({Language})";
		}
	}
}
