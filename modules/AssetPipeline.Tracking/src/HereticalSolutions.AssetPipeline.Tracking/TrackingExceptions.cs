using System;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Thrown when a tracking operation cannot be completed.
	/// </summary>
	public class TrackingException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public TrackingException(string message)
			: base(message)
		{
		}

		/// <summary>Creates the exception with an inner exception.</summary>
		public TrackingException(string message, Exception inner)
			: base(message, inner)
		{
		}
	}

	/// <summary>
	/// Thrown when a <c>.tracker-root</c> or <c>.assetmeta</c> file is malformed.
	/// Corrupt metadata is never silently dropped — loading fails loudly with a
	/// typed exception carrying the offending file path.
	/// </summary>
	public sealed class TrackingMetadataFormatException : TrackingException
	{
		/// <summary>Creates the exception.</summary>
		public TrackingMetadataFormatException(string filePath, string reason)
			: base("Malformed tracking metadata in '" + filePath + "': " + reason)
		{
			FilePath = filePath;
			Reason = reason;
		}

		/// <summary>Creates the exception with an inner exception.</summary>
		public TrackingMetadataFormatException(string filePath, string reason, Exception inner)
			: base("Malformed tracking metadata in '" + filePath + "': " + reason, inner)
		{
			FilePath = filePath;
			Reason = reason;
		}

		/// <summary>Path of the offending file.</summary>
		public string FilePath { get; }

		/// <summary>Human-readable failure reason.</summary>
		public string Reason { get; }
	}

	/// <summary>
	/// Thrown when two or more tracked files map to the same archive coordinate
	/// <c>(vfsPath, pathInsideVFS)</c>. Non-chainlink files must have unique VFS
	/// coordinates; chainlink variants are manifest-level data authored at bake
	/// time, not tracker-side collisions.
	/// </summary>
	public sealed class DuplicateVfsPathException : TrackingException
	{
		/// <summary>Creates the exception.</summary>
		public DuplicateVfsPathException(
			string vfsPath,
			string pathInsideVFS,
			Guid[] offendingGuids)
			: base("Duplicate VFS coordinate '" + vfsPath + ":" + pathInsideVFS
				+ "' shared by " + (offendingGuids != null ? offendingGuids.Length : 0)
				+ " tracked files (guids: " + Join(offendingGuids) + ").")
		{
			VfsPath = vfsPath;
			PathInsideVFS = pathInsideVFS;
			OffendingGuids = offendingGuids != null
				? (Guid[])offendingGuids.Clone()
				: new Guid[0];
		}

		/// <summary>Archive identifier of the colliding coordinate.</summary>
		public string VfsPath { get; }

		/// <summary>Path inside the archive of the colliding coordinate.</summary>
		public string PathInsideVFS { get; }

		/// <summary>Guids of the files that share the coordinate.</summary>
		public Guid[] OffendingGuids { get; }

		private static string Join(Guid[] guids)
		{
			if (guids == null || guids.Length == 0)
				return string.Empty;

			string[] parts = new string[guids.Length];

			for (int i = 0; i < guids.Length; i++)
				parts[i] = guids[i].ToString("N");

			return string.Join(", ", parts);
		}
	}
}
