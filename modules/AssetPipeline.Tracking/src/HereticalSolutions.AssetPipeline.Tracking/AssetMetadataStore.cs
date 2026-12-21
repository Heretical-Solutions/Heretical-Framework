using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Loads and saves sibling <c>.assetmeta</c> files. Each tracked file
	/// <c>X</c> has a sibling <c>X.assetmeta</c> containing the metadata as JSON
	/// (the <c>.assetmeta</c> suffix avoids colliding with Unity's own
	/// <c>.meta</c> asset metadata files).
	///
	/// <para>Serialization is <see cref="TrackingJson"/> (deterministic,
	/// strictly escaped). The on-disk schema carries a <c>version</c> field:
	/// loading rejects a schema newer than this build supports and skips
	/// unknown members, so a future writer can evolve the format via a
	/// version bump.</para>
	/// </summary>
	public sealed class AssetMetadataStore
	{
		/// <summary>The metadata sibling-file suffix.</summary>
		public const string MetaExtension = ".assetmeta";

		/// <summary>Current on-disk schema version.</summary>
		public const int CurrentVersion = 1;

		/// <summary>Loads metadata for a file when its <c>.assetmeta</c> exists.</summary>
		/// <exception cref="TrackingMetadataFormatException">
		/// The metadata file exists but is malformed.
		/// </exception>
		public bool TryLoad(string filePath, out AssetMetadata metadata)
		{
			metadata = null;

			string metaPath = filePath + MetaExtension;

			if (!File.Exists(metaPath))
				return false;

			string json = File.ReadAllText(metaPath, Encoding.UTF8);

			metadata = Parse(json, metaPath);

			return true;
		}

		/// <summary>Saves metadata to the sibling <c>.assetmeta</c> file (deterministically).</summary>
		public void Save(string filePath, AssetMetadata metadata)
		{
			string metaPath = filePath + MetaExtension;

			File.WriteAllText(metaPath, ToJson(metadata), Encoding.UTF8);
		}

		/// <summary>Deletes the sibling <c>.assetmeta</c> file when present.</summary>
		public bool Delete(string filePath)
		{
			string metaPath = filePath + MetaExtension;

			if (!File.Exists(metaPath))
				return false;

			File.Delete(metaPath);

			return true;
		}

		/// <summary>
		/// Loads all <c>.assetmeta</c> files under a folder recursively.
		/// Folders containing a <see cref="AssetTracker.MarkerFileName"/> marker
		/// other than the root itself are skipped (they are separate tracker
		/// roots). Returns <c>(filePath, metadata)</c> pairs sorted by file path
		/// for determinism.
		/// </summary>
		/// <exception cref="TrackingMetadataFormatException">
		/// A metadata file is malformed.
		/// </exception>
		public IReadOnlyList<KeyValuePair<string, AssetMetadata>> LoadAll(string folderPath)
		{
			var result = new List<KeyValuePair<string, AssetMetadata>>();

			if (!Directory.Exists(folderPath))
				return result;

			Collect(folderPath, folderPath, result);

			result.Sort(ComparePairs);

			return result;
		}

		// ------------------------------------------------------------------
		// Serialization
		// ------------------------------------------------------------------

		internal static string ToJson(AssetMetadata metadata)
		{
			var builder = new StringBuilder(160);

			builder.Append('{');

			TrackingJson.AppendEscaped(builder, "version");
			builder.Append(':');
			builder.Append(CurrentVersion);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "guid");
			builder.Append(':');
			TrackingJson.AppendEscaped(builder, metadata.Guid.ToString("N"));

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "hash");
			builder.Append(':');
			TrackingJson.AppendEscaped(builder, metadata.ContentHash);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "vfsPath");
			builder.Append(':');
			TrackingJson.AppendEscaped(builder, metadata.VfsPath);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "pathInsideVFS");
			builder.Append(':');
			TrackingJson.AppendEscaped(builder, metadata.PathInsideVFS);

			builder.Append(',');
			TrackingJson.AppendEscaped(builder, "isVfsPathLocked");
			builder.Append(':');
			TrackingJson.AppendBool(builder, metadata.IsVfsPathLocked);

			builder.Append('}');

			return builder.ToString();
		}

		internal static AssetMetadata Parse(string json, string metaPath)
		{
			Dictionary<string, object> members;

			try
			{
				members = TrackingJson.ParseObject(json);
			}
			catch (FormatException exception)
			{
				throw new TrackingMetadataFormatException(metaPath, "invalid JSON: " + exception.Message, exception);
			}

			object versionValue;

			if (members.TryGetValue("version", out versionValue)
				&& versionValue is long
				&& (long)versionValue > CurrentVersion)
			{
				throw new TrackingMetadataFormatException(
					metaPath,
					"unsupported schema version " + versionValue + " (max supported: " + CurrentVersion + ")");
			}

			Guid guid;

			try
			{
				guid = Guid.ParseExact(ReadString(members, "guid", metaPath), "N");
			}
			catch (Exception exception) when (!(exception is TrackingMetadataFormatException))
			{
				throw new TrackingMetadataFormatException(metaPath, "malformed guid", exception);
			}

			return new AssetMetadata(
				guid,
				ReadString(members, "hash", metaPath),
				ReadString(members, "vfsPath", metaPath),
				ReadString(members, "pathInsideVFS", metaPath),
				ReadBool(members, "isVfsPathLocked", metaPath));
		}

		// ------------------------------------------------------------------
		// Internals
		// ------------------------------------------------------------------

		private static void Collect(
			string rootPath,
			string currentDir,
			List<KeyValuePair<string, AssetMetadata>> result)
		{
			foreach (string metaFile in Directory.EnumerateFiles(currentDir, "*" + MetaExtension))
			{
				string json = File.ReadAllText(metaFile, Encoding.UTF8);

				AssetMetadata metadata = Parse(json, metaFile);

				string filePath = metaFile.Substring(0, metaFile.Length - MetaExtension.Length);

				result.Add(new KeyValuePair<string, AssetMetadata>(
					AssetTracker.NormalizePath(filePath),
					metadata));
			}

			foreach (string dir in Directory.EnumerateDirectories(currentDir))
			{
				// Never descend into nested tracker roots.
				if (File.Exists(Path.Combine(dir, AssetTracker.MarkerFileName)))
					continue;

				Collect(rootPath, dir, result);
			}
		}

		private static int ComparePairs(
			KeyValuePair<string, AssetMetadata> a,
			KeyValuePair<string, AssetMetadata> b)
		{
			return string.CompareOrdinal(a.Key, b.Key);
		}

		private static string ReadString(
			Dictionary<string, object> members,
			string name,
			string metaPath)
		{
			object value;

			if (!members.TryGetValue(name, out value) || !(value is string))
				throw new TrackingMetadataFormatException(metaPath, "missing or non-string member '" + name + "'");

			return (string)value;
		}

		private static bool ReadBool(
			Dictionary<string, object> members,
			string name,
			string metaPath)
		{
			object value;

			if (!members.TryGetValue(name, out value) || !(value is bool))
				throw new TrackingMetadataFormatException(metaPath, "missing or non-boolean member '" + name + "'");

			return (bool)value;
		}
	}
}
