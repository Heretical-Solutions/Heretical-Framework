using System;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Base type for all archive-format failures. Archive corruption is a typed
	/// exception, never silent wrong-bytes.
	/// </summary>
	public class ArchiveFormatException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public ArchiveFormatException(string message) : base(message)
		{
		}

		/// <summary>Creates the exception with an inner exception.</summary>
		public ArchiveFormatException(string message, Exception inner)
			: base(message, inner)
		{
		}
	}

	/// <summary>
	/// Thrown when the archive magic bytes do not match the asset-pipeline archive format.
	/// </summary>
	public sealed class ArchiveMagicMismatchException : ArchiveFormatException
	{
		/// <summary>Creates the exception.</summary>
		public ArchiveMagicMismatchException(uint expected, uint actual)
			: base(string.Format(
				"Not an asset-pipeline archive: magic 0x{0:X8}, expected 0x{1:X8}.",
				actual,
				expected))
		{
			Expected = expected;
			Actual = actual;
		}

		/// <summary>The expected magic value.</summary>
		public uint Expected { get; }

		/// <summary>The magic value found in the file.</summary>
		public uint Actual { get; }
	}

	/// <summary>
	/// Thrown when the archive format version is newer than this reader supports.
	/// Older versions are migrated through a versioned-deserializer table; newer
	/// versions are rejected explicitly.
	/// </summary>
	public sealed class ArchiveVersionException : ArchiveFormatException
	{
		/// <summary>Creates the exception.</summary>
		public ArchiveVersionException(ushort found, ushort supported)
			: base(string.Format(
				"Unsupported archive format version {0} (this reader supports up to {1}).",
				found,
				supported))
		{
			FoundVersion = found;
			SupportedVersion = supported;
		}

		/// <summary>Version found in the archive header.</summary>
		public ushort FoundVersion { get; }

		/// <summary>Highest version this reader supports.</summary>
		public ushort SupportedVersion { get; }
	}

	/// <summary>
	/// Thrown when an xxHash64 checksum verification fails (directory or payload).
	/// </summary>
	public sealed class ArchiveChecksumException : ArchiveFormatException
	{
		/// <summary>Creates the exception.</summary>
		public ArchiveChecksumException(string subject, ulong expected, ulong actual)
			: base(string.Format(
				"Checksum mismatch on {0}: expected 0x{1:X16}, computed 0x{2:X16}. The archive is corrupted.",
				subject,
				expected,
				actual))
		{
			Subject = subject;
			Expected = expected;
			Actual = actual;
		}

		/// <summary>What failed verification (e.g. "directory", "payload of 'foo/bar.bin'").</summary>
		public string Subject { get; }

		/// <summary>The checksum recorded in the archive.</summary>
		public ulong Expected { get; }

		/// <summary>The checksum computed over the read bytes.</summary>
		public ulong Actual { get; }
	}

	/// <summary>
	/// Thrown when a manifest fails validation (duplicate paths/guids, dependency
	/// cycles, dangling references, negative lengths).
	/// </summary>
	public sealed class ArchiveManifestValidationException : ArchiveFormatException
	{
		/// <summary>Creates the exception.</summary>
		public ArchiveManifestValidationException(string[] errors)
			: base("Archive manifest validation failed: " + string.Join("; ", errors))
		{
			Errors = errors;
		}

		/// <summary>Individual validation errors.</summary>
		public string[] Errors { get; }
	}
}
