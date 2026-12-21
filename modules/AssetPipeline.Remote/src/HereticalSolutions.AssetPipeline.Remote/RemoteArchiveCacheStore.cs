using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;

using HereticalSolutions.AssetPipeline.Archives;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Local, content-addressed cache of remote archives (cache-first).
	///
	/// Layout: <c>&lt;cacheDir&gt;/&lt;sha256(url)&gt;.ap3cache</c> per cached
	/// archive plus <c>&lt;cacheDir&gt;/cache-index.json</c> holding one entry per
	/// completed download. An entry is only ever persisted in the
	/// <c>Completed</c> state — after the transfer layer has verified the
	/// whole-file checksum of the download (transport integrity) — so any
	/// "complete" record on disk means "transport-verified bytes".
	///
	/// Cache-hit policy: the URL resolves to an entry, the entry's expectation
	/// (checksum + algorithm) matches what the current open asks for, and the
	/// file exists with the recorded length. Anything else = refetch.
	///
	/// Corruption handling: on archive open, <see cref="FileArchive"/> performs
	/// the archive layer's own integrity checks (magic/version, directory
	/// bounds, directory xxHash64 — storage integrity). A failure there means
	/// the cached copy cannot be trusted even if it was transport-verified once;
	/// the entry is evicted and the archive is refetched. Corrupt-bytes-that-
	/// still-parse are caught by the per-payload xxHash64 checks on first read.
	/// A malformed index file is quarantined (renamed aside) and the cache
	/// starts empty; a corrupt index never blocks the cache.
	/// </summary>
	public sealed class RemoteArchiveCacheStore
	{
		/// <summary>Cache index file name inside the cache directory.</summary>
		public const string IndexFileName = "cache-index.json";

		/// <summary>File extension of cached archive copies.</summary>
		public const string ArchiveFileExtension = ".ap3cache";

		/// <summary>Index format version persisted in the JSON root object.</summary>
		public const long CurrentIndexVersion = 1;

		private readonly object _gate = new object();

		private readonly string _cacheDirectory;

		private readonly Dictionary<string, Entry> _entriesByUrl =
			new Dictionary<string, Entry>(StringComparer.Ordinal);

		/// <summary>One cache index entry. Instances are immutable after load.</summary>
		public sealed class Entry
		{
			/// <summary>Source URL (map key; ordinal-compared).</summary>
			public string Url;

			/// <summary>
			/// Local file name (relative to the cache directory, no separators).
			/// Content-addressed by URL hash.
			/// </summary>
			public string LocalFileName;

			/// <summary>
			/// Per-entry lifecycle state. Only <c>Completed</c> is ever persisted:
			/// an entry enters the index after the transfer layer has verified the
			/// whole-file checksum of the finished download.
			/// </summary>
			public string State;

			/// <summary>Transport-verified content checksum (lowercase hex).</summary>
			public string ContentChecksum;

			/// <summary>Algorithm of <see cref="ContentChecksum"/>.</summary>
			public string ChecksumType;

			/// <summary>Recorded file size in bytes.</summary>
			public long TotalBytes;

			/// <summary>UTC ticks of the completion timestamp.</summary>
			public long CompletedUtcTicks;

			/// <summary>
			/// Host-pinned expectation the entry was verified against (lowercase
			/// hex), or null for trust-on-first-use entries.
			/// </summary>
			public string ExpectedChecksum;

			/// <summary>Algorithm of <see cref="ExpectedChecksum"/>, when present.</summary>
			public string ExpectedChecksumType;
		}

		/// <summary>
		/// Creates the store over a cache directory. The directory is created on
		/// first write, not on construction.
		/// </summary>
		public RemoteArchiveCacheStore(string cacheDirectory)
		{
			if (string.IsNullOrEmpty(cacheDirectory))
				throw new ArgumentException("Cache directory must not be null or empty.", nameof(cacheDirectory));

			_cacheDirectory = cacheDirectory;
		}

		/// <summary>The cache directory this store manages.</summary>
		public string CacheDirectory
		{
			get { return _cacheDirectory; }
		}

		/// <summary>
		/// The local file name for a URL: <c>sha256(url as UTF8)</c> hex + the
		/// cache extension. Deterministic; the URL never touches the filesystem.
		/// </summary>
		public static string ComputeLocalFileName(string url)
		{
			return ComputeSha256Hex(Encoding.UTF8.GetBytes(url)) + ArchiveFileExtension;
		}

		/// <summary>Absolute local path for a URL's cache copy.</summary>
		public string GetLocalPath(string url)
		{
			return Path.Combine(_cacheDirectory, ComputeLocalFileName(url));
		}

		/// <summary>
		/// Loads the index from disk. A missing file = empty cache. A malformed
		/// file is renamed aside (best effort) and the cache starts empty.
		/// </summary>
		public void Load()
		{
			lock (_gate)
			{
				_entriesByUrl.Clear();

				string indexPath = Path.Combine(_cacheDirectory, IndexFileName);

				if (!File.Exists(indexPath))
					return;

				Dictionary<string, Entry> loaded;

				try
				{
					loaded = ParseIndex(File.ReadAllText(indexPath));
				}
				catch (Exception exception)
				{
					// Quarantine: keep the evidence under a new name, never fail the mount.
					try
					{
						string quarantinePath = indexPath + ".corrupt-"
							+ DateTime.UtcNow.Ticks.ToString("x16");

						File.Move(indexPath, quarantinePath);
					}
					catch
					{
					}

					throw new RemoteCacheIndexException(
						"Cache index '" + indexPath + "' is malformed and was quarantined: "
						+ exception.Message);
				}

				foreach (KeyValuePair<string, Entry> pair in loaded)
					_entriesByUrl[pair.Key] = pair.Value;
			}
		}

		/// <summary>
		/// Returns the local path of a reusable cached copy for
		/// <paramref name="url"/>, or null when the cache must be (re)populated.
		/// A non-hit also evicts the stale entry (and its file, on size mismatch
		/// or expectation change), guaranteeing "corrupt cache entry = refetch".
		/// </summary>
		public string TryGetVerifiedLocalCopy(
			string url,
			string expectedChecksum,
			string expectedChecksumType)
		{
			lock (_gate)
			{
				Entry entry;

				if (!_entriesByUrl.TryGetValue(url, out entry))
					return null;

				if (entry.State != "Completed")
				{
					Evict(entry, deleteFile: false);
					return null;
				}

				if (!ExpectationMatches(entry, expectedChecksum, expectedChecksumType))
				{
					Evict(entry, deleteFile: true);
					return null;
				}

				string localPath = Path.Combine(_cacheDirectory, entry.LocalFileName);

				bool valid = false;

				try
				{
					valid = File.Exists(localPath)
						&& new FileInfo(localPath).Length == entry.TotalBytes;
				}
				catch
				{
				}

				if (!valid)
				{
					Evict(entry, deleteFile: true);
					return null;
				}

				return localPath;
			}
		}

		/// <summary>
		/// Removes the entry for <paramref name="url"/> and deletes its cached
		/// file (best effort). Used when the archive layer's own integrity checks
		/// reject a cached copy.
		/// </summary>
		public void Invalidate(string url)
		{
			lock (_gate)
			{
				Entry entry;

				if (_entriesByUrl.TryGetValue(url, out entry))
					Evict(entry, deleteFile: true);
			}
		}

		/// <summary>
		/// Records a completed, transport-verified download and persists the
		/// index (atomic: temp file + move over).
		/// </summary>
		public void RecordCompleted(
			string url,
			string localFileName,
			long totalBytes,
			string contentChecksum,
			string checksumType,
			string expectedChecksum,
			string expectedChecksumType)
		{
			var entry = new Entry
			{
				Url = url,
				LocalFileName = localFileName,
				State = "Completed",
				ContentChecksum = contentChecksum,
				ChecksumType = checksumType,
				TotalBytes = totalBytes,
				CompletedUtcTicks = DateTime.UtcNow.Ticks,
				ExpectedChecksum = expectedChecksum,
				ExpectedChecksumType = expectedChecksum != null ? expectedChecksumType : null
			};

			lock (_gate)
			{
				_entriesByUrl[url] = entry;

				Persist();
			}
		}

		/// <summary>Normalizes a hex checksum to its canonical lowercase form.</summary>
		public static string NormalizeChecksum(string checksum)
		{
			if (checksum == null)
				return null;

			return checksum.Trim().ToLowerInvariant();
		}

		/// <summary>Computes the lowercase-hex SHA-256 of a byte buffer.</summary>
		public static string ComputeSha256Hex(byte[] bytes)
		{
			using (var sha = SHA256.Create())
			{
				byte[] hash = sha.ComputeHash(bytes);

				return ToHex(hash);
			}
		}

		/// <summary>Computes the lowercase-hex SHA-256 of a file (streamed).</summary>
		public static string ComputeFileSha256Hex(string path)
		{
			using (var sha = SHA256.Create())
			using (Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
			{
				byte[] hash = sha.ComputeHash(stream);

				return ToHex(hash);
			}
		}

		/// <summary>Lowercase hex, allocation-tight (two chars per byte).</summary>
		public static string ToHex(byte[] bytes)
		{
			const string digits = "0123456789abcdef";

			var builder = new StringBuilder(bytes.Length * 2);

			for (int i = 0; i < bytes.Length; i++)
			{
				builder.Append(digits[bytes[i] >> 4]);
				builder.Append(digits[bytes[i] & 0x0F]);
			}

			return builder.ToString();
		}

		// ------------------------------------------------------------------
		// Internals
		// ------------------------------------------------------------------

		private bool ExpectationMatches(Entry entry, string expectedChecksum, string expectedChecksumType)
		{
			if (expectedChecksum == null)
				return true; // no host expectation: any completed entry is reusable

			if (entry.ExpectedChecksum == null)
				return false; // TOFU entry must not satisfy a host-pinned expectation

			return string.Equals(entry.ExpectedChecksum, expectedChecksum, StringComparison.Ordinal)
				&& string.Equals(entry.ExpectedChecksumType, expectedChecksumType, StringComparison.Ordinal);
		}

		private void Evict(Entry entry, bool deleteFile)
		{
			_entriesByUrl.Remove(entry.Url);

			if (deleteFile)
			{
				try
				{
					string path = Path.Combine(_cacheDirectory, entry.LocalFileName);

					if (File.Exists(path))
						File.Delete(path);
				}
				catch
				{
				}
			}

			try
			{
				Persist();
			}
			catch
			{
			}
		}

		private void Persist()
		{
			Directory.CreateDirectory(_cacheDirectory);

			var builder = new StringBuilder();

			builder.Append("{\"version\":");
			builder.Append(CurrentIndexVersion);
			builder.Append(",\"entries\":[");

			bool first = true;

			foreach (KeyValuePair<string, Entry> pair in _entriesByUrl)
			{
				Entry entry = pair.Value;

				if (!first)
					builder.Append(',');

				first = false;

				builder.Append('{');

				WriteField(builder, "url", entry.Url, false);
				WriteField(builder, "localFileName", entry.LocalFileName, true);
				WriteField(builder, "state", entry.State, true);
				WriteField(builder, "contentChecksum", entry.ContentChecksum, true);
				WriteField(builder, "checksumType", entry.ChecksumType, true);

				builder.Append(",\"totalBytes\":");
				builder.Append(entry.TotalBytes);
				builder.Append(",\"completedUtcTicks\":");
				builder.Append(entry.CompletedUtcTicks);

				WriteField(builder, "expectedChecksum", entry.ExpectedChecksum, true);
				WriteField(builder, "expectedChecksumType", entry.ExpectedChecksumType, true);

				builder.Append('}');
			}

			builder.Append("]}");

			string indexPath = Path.Combine(_cacheDirectory, IndexFileName);

			string tempPath = indexPath + ".tmp";

			File.WriteAllText(tempPath, builder.ToString());

			if (File.Exists(indexPath))
				File.Delete(indexPath);

			File.Move(tempPath, indexPath);
		}

		private static void WriteField(StringBuilder builder, string name, string value, bool leadingComma)
		{
			if (leadingComma)
				builder.Append(',');

			RemoteCacheJson.WriteString(builder, name);
			builder.Append(':');

			if (value == null)
				builder.Append("null");
			else
				RemoteCacheJson.WriteString(builder, value);
		}

		private static Dictionary<string, Entry> ParseIndex(string text)
		{
			object root = RemoteCacheJson.ReadValue(text);

			Dictionary<string, object> rootObject = AsObject(root, "root");

			long version = AsLong(GetRequired(rootObject, "version"), "version");

			if (version != CurrentIndexVersion)
			{
				throw new RemoteCacheIndexException(
					"Cache index version " + version + " is not supported (expected "
					+ CurrentIndexVersion + ").");
			}

			List<object> entries = AsList(GetRequired(rootObject, "entries"), "entries");

			var result = new Dictionary<string, Entry>(StringComparer.Ordinal);

			for (int i = 0; i < entries.Count; i++)
			{
				Dictionary<string, object> entryObject = AsObject(entries[i], "entries[" + i + "]");

				var entry = new Entry
				{
					Url = AsString(GetRequired(entryObject, "url"), "url"),
					LocalFileName = AsString(GetRequired(entryObject, "localFileName"), "localFileName"),
					State = AsString(GetRequired(entryObject, "state"), "state"),
					ContentChecksum = AsString(GetRequired(entryObject, "contentChecksum"), "contentChecksum"),
					ChecksumType = AsString(GetRequired(entryObject, "checksumType"), "checksumType"),
					TotalBytes = AsLong(GetRequired(entryObject, "totalBytes"), "totalBytes"),
					CompletedUtcTicks = AsLong(GetRequired(entryObject, "completedUtcTicks"), "completedUtcTicks"),
					ExpectedChecksum = AsNullableString(entryObject, "expectedChecksum"),
					ExpectedChecksumType = AsNullableString(entryObject, "expectedChecksumType")
				};

				result[entry.Url] = entry;
			}

			return result;
		}

		private static object GetRequired(Dictionary<string, object> container, string name)
		{
			object value;

			if (!container.TryGetValue(name, out value))
				throw new RemoteCacheIndexException("Missing field '" + name + "'.");

			return value;
		}

		private static Dictionary<string, object> AsObject(object value, string context)
		{
			Dictionary<string, object> result = value as Dictionary<string, object>;

			if (result == null)
				throw new RemoteCacheIndexException("Expected an object at " + context + ".");

			return result;
		}

		private static List<object> AsList(object value, string context)
		{
			List<object> result = value as List<object>;

			if (result == null)
				throw new RemoteCacheIndexException("Expected an array at " + context + ".");

			return result;
		}

		private static string AsString(object value, string context)
		{
			string result = value as string;

			if (result == null)
				throw new RemoteCacheIndexException("Expected a string at " + context + ".");

			return result;
		}

		private static long AsLong(object value, string context)
		{
			if (!(value is long))
				throw new RemoteCacheIndexException("Expected an integer at " + context + ".");

			return (long)value;
		}

		private static string AsNullableString(Dictionary<string, object> container, string name)
		{
			object value;

			if (!container.TryGetValue(name, out value))
				return null;

			return value as string; // null stays null; wrong type => null (non-load-bearing field)
		}
	}
}
