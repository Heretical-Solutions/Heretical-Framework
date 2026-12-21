using System;

namespace HereticalSolutions.VideoPlayer.ImGui
{
	/// <summary>
	/// Options for <see cref="VideoPlayerContent"/>.
	/// </summary>
	public sealed class VideoPlayerContentOptions
	{
		/// <summary>
		/// Host-provided file-open callback returning a path/URL, or null when the
		/// host cannot open files (player builds, non-Unity hosts). When null the
		/// load button renders disabled with a tooltip.
		/// The Unity editor host passes an EditorUtility.OpenFilePanel wrapper.
		/// </summary>
		public Func<string> OpenFileCallback;

		/// <summary>Show the playlist pane.</summary>
		public bool ShowPlaylist = true;

		/// <summary>Initial fit mode; <see cref="EVideoFitMode.Letterbox"/> by default.</summary>
		public EVideoFitMode InitialFitMode = EVideoFitMode.Letterbox;

		/// <summary>Show audio/subtitle track selectors.</summary>
		public bool ShowTrackSelectors = true;

		/// <summary>Show the playback-rate slider.</summary>
		public bool ShowRateControl = true;
	}
}
