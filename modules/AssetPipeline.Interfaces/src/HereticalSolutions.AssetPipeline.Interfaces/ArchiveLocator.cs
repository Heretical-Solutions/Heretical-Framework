using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Locates an archive for opening: a local filesystem path or a remote
	/// absolute http/https URI.
	/// </summary>
	/// <remarks>
	/// Exactly one of <see cref="Path"/> / <see cref="Uri"/> is populated.
	/// File locators come from the path constructor or
	/// <see cref="FromFile(string)"/> (<see cref="IsUri"/> is false for them);
	/// the URI form is a separate, additive constructor path. Only absolute
	/// <c>http</c>/<c>https</c> URIs are accepted; other schemes fail loudly at
	/// construction instead of producing a mid-download error.
	/// </remarks>
	public readonly struct ArchiveLocator
	{
		/// <summary>
		/// Local filesystem path of the archive file. Null for URI locators.
		/// </summary>
		public readonly string Path;

		/// <summary>
		/// Remote URI of the archive (absolute http/https). Null for file locators.
		/// </summary>
		public readonly Uri Uri;

		/// <summary>
		/// Creates a locator for a local filesystem path.
		/// </summary>
		public ArchiveLocator(string path)
		{
			Path = path;
			Uri = null;
		}

		private ArchiveLocator(string path, Uri uri)
		{
			Path = path;
			Uri = uri;
		}

		/// <summary>True when this locator addresses a remote archive by URI.</summary>
		public bool IsUri
		{
			get { return Uri != null; }
		}

		/// <summary>
		/// Creates a locator for a local filesystem path.
		/// </summary>
		public static ArchiveLocator FromFile(string path)
		{
			if (string.IsNullOrEmpty(path))
				throw new ArgumentException("Archive path must not be null or empty.", nameof(path));

			return new ArchiveLocator(path);
		}

		/// <summary>
		/// Creates a locator for a remote archive at an absolute http/https URI.
		/// </summary>
		public static ArchiveLocator FromUri(Uri uri)
		{
			if (uri == null)
				throw new ArgumentNullException(nameof(uri));

			if (!uri.IsAbsoluteUri
				|| (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
			{
				throw new ArgumentException(
					"Archive URI must be an absolute http/https URI: '" + uri + "'.",
					nameof(uri));
			}

			return new ArchiveLocator(null, uri);
		}

		/// <summary>
		/// Creates a locator for a remote archive at an absolute http/https URI
		/// string.
		/// </summary>
		public static ArchiveLocator FromUri(string uri)
		{
			if (string.IsNullOrEmpty(uri))
				throw new ArgumentException("Archive URI must not be null or empty.", nameof(uri));

			Uri parsed;

			if (!System.Uri.TryCreate(uri, UriKind.Absolute, out parsed))
				throw new ArgumentException("Archive URI is not absolute: '" + uri + "'.", nameof(uri));

			return FromUri(parsed);
		}

		/// <inheritdoc/>
		public override string ToString()
		{
			if (Uri != null)
				return Uri.ToString();

			return Path ?? "<null>";
		}
	}
}
