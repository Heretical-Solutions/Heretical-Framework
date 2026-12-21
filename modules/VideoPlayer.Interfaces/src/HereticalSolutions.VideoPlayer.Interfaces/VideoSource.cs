using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// A media source (local file path or network URL) for <see cref="IVideoPlayer.LoadAsync"/>.
	/// </summary>
	public readonly struct VideoSource
		: IEquatable<VideoSource>
	{
		/// <summary>The file path or URL.</summary>
		public readonly string Uri;

		/// <summary>The kind of source (sniffed from the URI scheme).</summary>
		public readonly EVideoSourceKind Kind;

		private VideoSource(
			string uri,
			EVideoSourceKind kind)
		{
			Uri = uri;
			Kind = kind;
		}

		/// <summary>True when the source is a network stream (not a local file).</summary>
		public bool IsNetwork => Kind != EVideoSourceKind.LocalFile;

		/// <summary>Creates a local-file source.</summary>
		public static VideoSource FromPath(string path)
		{
			if (string.IsNullOrEmpty(path))
				throw new ArgumentException("Path must not be null or empty", nameof(path));

			return new VideoSource(path, EVideoSourceKind.LocalFile);
		}

		/// <summary>
		/// Creates a source from a URI string; the kind is sniffed from the scheme
		/// (http/https/rtsp/rtmp); anything else is treated as a local file.
		/// </summary>
		public static VideoSource FromUri(string uri)
		{
			if (string.IsNullOrEmpty(uri))
				throw new ArgumentException("URI must not be null or empty", nameof(uri));

			return new VideoSource(uri, SniffKind(uri));
		}

		private static EVideoSourceKind SniffKind(string uri)
		{
			if (uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
				|| uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
				return EVideoSourceKind.Http;

			if (uri.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase))
				return EVideoSourceKind.Rtsp;

			if (uri.StartsWith("rtmp://", StringComparison.OrdinalIgnoreCase))
				return EVideoSourceKind.Rtmp;

			return EVideoSourceKind.LocalFile;
		}

		public bool Equals(VideoSource other)
		{
			return Uri == other.Uri && Kind == other.Kind;
		}

		public override bool Equals(object obj)
		{
			return obj is VideoSource other && Equals(other);
		}

		public override int GetHashCode()
		{
			return (Uri != null ? Uri.GetHashCode() : 0) * 397 ^ (int)Kind;
		}

		public override string ToString()
		{
			return Uri ?? string.Empty;
		}
	}
}
