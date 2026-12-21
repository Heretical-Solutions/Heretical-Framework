using System;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Schema constants and exceptions for the versioned JSON manifest
	/// format (spec §4.2: "schema versioned from day one").
	/// </summary>
	public static class StreamingManifestFormat
	{
		/// <summary>Current (and only) manifest schema version.</summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>Root field carrying the schema version.</summary>
		public const string SchemaField = "schema";
	}

	/// <summary>
	/// Thrown when a manifest JSON document is malformed or violates the
	/// schema (mirrors AP3's ArchiveFormatException).
	/// </summary>
	public sealed class StreamingManifestFormatException : Exception
	{
		public StreamingManifestFormatException(string message)
			: base(message)
		{
		}

		public StreamingManifestFormatException(string message, int offset)
			: base($"[StreamingManifestSerializer] {message} (at char {offset})")
		{
		}
	}

	/// <summary>
	/// Thrown when the schema version of a manifest document is not
	/// supported by this serializer (mirrors AP3's ArchiveVersionException).
	/// </summary>
	public sealed class StreamingManifestVersionException : Exception
	{
		/// <summary>Version found in the document.</summary>
		public readonly int Found;

		/// <summary>Highest version this serializer supports.</summary>
		public readonly int Supported;

		public StreamingManifestVersionException(int found, int supported)
			: base($"[StreamingManifestSerializer] Unsupported manifest schema version {found} (this build supports {supported})")
		{
			Found = found;
			Supported = supported;
		}
	}
}
