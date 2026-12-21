using System;
using System.Collections;
using System.Collections.Generic;

namespace HereticalSolutions.VideoPlayer.Playlist
{
	/// <summary>
	/// Ordered video playlist with a current selection. Pure data + policy;
	/// contains no playback logic.
	/// </summary>
	public sealed class VideoPlaylist
		: IVideoPlaylist
	{
		private readonly List<VideoSource> sources = new List<VideoSource>();

		private int currentIndex = -1;

		public int CurrentIndex => currentIndex;

		public VideoSource Current
		{
			get
			{
				if (currentIndex < 0 || currentIndex >= sources.Count)
					throw new InvalidOperationException("Playlist is empty; check CurrentIndex first");

				return sources[currentIndex];
			}
		}

		public int Count => sources.Count;

		public VideoSource this[int index] => sources[index];

		public void Add(VideoSource source)
		{
			int existing = sources.IndexOf(source);

			if (existing >= 0)
			{
				// Dedup: adding an existing source just selects it.
				Select(existing);

				return;
			}

			sources.Add(source);

			PlaylistChanged?.Invoke(this, EventArgs.Empty);

			// First-ever entry becomes current automatically.
			if (currentIndex < 0)
				Select(sources.Count - 1);
		}

		public bool RemoveAt(int index)
		{
			if (index < 0 || index >= sources.Count)
				return false;

			sources.RemoveAt(index);

			if (sources.Count == 0)
			{
				currentIndex = -1;

				PlaylistChanged?.Invoke(this, EventArgs.Empty);
				CurrentChanged?.Invoke(this, EventArgs.Empty);

				return true;
			}

			if (index < currentIndex)
			{
				currentIndex--;

				PlaylistChanged?.Invoke(this, EventArgs.Empty);
				CurrentChanged?.Invoke(this, EventArgs.Empty);

				return true;
			}

			if (index == currentIndex)
			{
				currentIndex = Math.Min(currentIndex, sources.Count - 1);

				PlaylistChanged?.Invoke(this, EventArgs.Empty);
				CurrentChanged?.Invoke(this, EventArgs.Empty);

				return true;
			}

			PlaylistChanged?.Invoke(this, EventArgs.Empty);

			return true;
		}

		public void Clear()
		{
			if (sources.Count == 0)
				return;

			sources.Clear();

			currentIndex = -1;

			PlaylistChanged?.Invoke(this, EventArgs.Empty);
			CurrentChanged?.Invoke(this, EventArgs.Empty);
		}

		public int MoveNext()
		{
			if (sources.Count == 0)
				return -1;

			Select((currentIndex + 1) % sources.Count);

			return currentIndex;
		}

		public int MovePrevious()
		{
			if (sources.Count == 0)
				return -1;

			int next = currentIndex - 1;

			if (next < 0)
				next = sources.Count - 1;

			Select(next);

			return currentIndex;
		}

		public void Select(int index)
		{
			if (index < 0 || index >= sources.Count)
				throw new ArgumentOutOfRangeException(nameof(index));

			if (index == currentIndex)
				return;

			currentIndex = index;

			CurrentChanged?.Invoke(this, EventArgs.Empty);
		}

		public IEnumerator<VideoSource> GetEnumerator()
		{
			return sources.GetEnumerator();
		}

		IEnumerator IEnumerable.GetEnumerator()
		{
			return GetEnumerator();
		}

		public event EventHandler PlaylistChanged;

		public event EventHandler CurrentChanged;
	}
}
