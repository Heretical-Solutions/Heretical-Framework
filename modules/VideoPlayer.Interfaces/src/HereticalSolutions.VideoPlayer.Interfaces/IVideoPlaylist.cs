using System;
using System.Collections.Generic;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// An ordered video playlist with a current selection. Pure data + policy;
	/// no playback logic (the player loads what the playlist selects).
	/// </summary>
	public interface IVideoPlaylist
		: IReadOnlyList<VideoSource>
	{
		/// <summary>Index of the current selection; -1 when empty.</summary>
		int CurrentIndex { get; }

		/// <summary>Current selection; throws when empty (guard via <see cref="CurrentIndex"/>).</summary>
		VideoSource Current { get; }

		/// <summary>Adds a source; adding an existing source just selects it (dedup).</summary>
		void Add(VideoSource source);

		bool RemoveAt(int index);

		void Clear();

		/// <summary>Selects the next entry (wraps); returns the new index or -1 when empty.</summary>
		int MoveNext();

		/// <summary>Selects the previous entry (wraps); returns the new index or -1 when empty.</summary>
		int MovePrevious();

		void Select(int index);

		event EventHandler PlaylistChanged;

		event EventHandler CurrentChanged;
	}
}
