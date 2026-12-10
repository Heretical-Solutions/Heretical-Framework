using System;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Thrown when a checkpoint's schema version is not supported by this build.
	/// Treated as a corrupt/skip case by the checkpoint store (spec §7).
	/// </summary>
	public sealed class CheckpointVersionException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public CheckpointVersionException(int foundVersion, int expectedVersion)
			: base(
				$"Unsupported checkpoint version {foundVersion} (expected {expectedVersion}).")
		{
			FoundVersion = foundVersion;
			ExpectedVersion = expectedVersion;
		}

		/// <summary>Version found in the file.</summary>
		public int FoundVersion { get; }

		/// <summary>Version supported by this build.</summary>
		public int ExpectedVersion { get; }
	}
}
