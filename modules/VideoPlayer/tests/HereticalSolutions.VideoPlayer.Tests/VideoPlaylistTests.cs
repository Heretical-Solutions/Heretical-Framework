using System;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Tests
{
	[TestFixture]
	public sealed class VideoPlaylistTests
	{
		private static VideoSource Src(string path) => VideoSource.FromPath(path);

		[Test]
		public void Add_FirstEntry_BecomesCurrent()
		{
			var playlist = new Playlist.VideoPlaylist();

			playlist.Add(Src("/a.mp4"));

			Assert.AreEqual(1, playlist.Count);
			Assert.AreEqual(0, playlist.CurrentIndex);
			Assert.AreEqual("/a.mp4", playlist.Current.Uri);
		}

		[Test]
		public void Add_Duplicate_SelectsInsteadOfAdding()
		{
			var playlist = new Playlist.VideoPlaylist();

			playlist.Add(Src("/a.mp4"));
			playlist.Add(Src("/b.mp4"));
			playlist.Add(Src("/a.mp4")); // duplicate

			Assert.AreEqual(2, playlist.Count);
			Assert.AreEqual(0, playlist.CurrentIndex, "Adding a duplicate selects the existing entry");
		}

		[Test]
		public void MoveNext_WrapsAround()
		{
			var playlist = new Playlist.VideoPlaylist();

			playlist.Add(Src("/a.mp4"));
			playlist.Add(Src("/b.mp4"));
			playlist.Add(Src("/c.mp4"));

			Assert.AreEqual(0, playlist.CurrentIndex);

			Assert.AreEqual(1, playlist.MoveNext());
			Assert.AreEqual(2, playlist.MoveNext());
			Assert.AreEqual(0, playlist.MoveNext(), "Wraps to the start");
		}

		[Test]
		public void MovePrevious_WrapsAround()
		{
			var playlist = new Playlist.VideoPlaylist();

			playlist.Add(Src("/a.mp4"));
			playlist.Add(Src("/b.mp4"));
			playlist.Add(Src("/c.mp4"));

			Assert.AreEqual(2, playlist.MovePrevious(), "Wraps to the end");
			Assert.AreEqual(1, playlist.MovePrevious());
		}

		[Test]
		public void MoveNext_Empty_ReturnsMinusOne()
		{
			var playlist = new Playlist.VideoPlaylist();

			Assert.AreEqual(-1, playlist.MoveNext());
			Assert.AreEqual(-1, playlist.MovePrevious());
		}

		[Test]
		public void RemoveAt_Current_AdjustsSelection()
		{
			var playlist = new Playlist.VideoPlaylist();

			playlist.Add(Src("/a.mp4"));
			playlist.Add(Src("/b.mp4"));
			playlist.Add(Src("/c.mp4"));
			playlist.Select(1);

			playlist.RemoveAt(1); // removes current

			Assert.AreEqual(2, playlist.Count);
			Assert.AreEqual(1, playlist.CurrentIndex, "Selection clamps to the last valid index");
			Assert.AreEqual("/c.mp4", playlist.Current.Uri);
		}

		[Test]
		public void RemoveAt_LastEntry_ResetsToEmpty()
		{
			var playlist = new Playlist.VideoPlaylist();

			playlist.Add(Src("/a.mp4"));
			playlist.RemoveAt(0);

			Assert.AreEqual(0, playlist.Count);
			Assert.AreEqual(-1, playlist.CurrentIndex);
		}

		[Test]
		public void Current_OnEmpty_Throws()
		{
			var playlist = new Playlist.VideoPlaylist();

			Assert.Throws<InvalidOperationException>(() =>
			{
				var _ = playlist.Current;
			});
		}

		[Test]
		public void Events_FireOnAddAndSelect()
		{
			var playlist = new Playlist.VideoPlaylist();

			int playlistChanged = 0;
			int currentChanged = 0;

			playlist.PlaylistChanged += (s, e) => playlistChanged++;
			playlist.CurrentChanged += (s, e) => currentChanged++;

			playlist.Add(Src("/a.mp4")); // PlaylistChanged + auto-select (CurrentChanged)
			playlist.Add(Src("/b.mp4")); // PlaylistChanged only
			playlist.Select(1);          // CurrentChanged
			playlist.Select(1);          // no-op (already current)

			Assert.AreEqual(2, playlistChanged);
			Assert.AreEqual(2, currentChanged, "First-add auto-select + explicit Select to a different index");
		}
	}
}
