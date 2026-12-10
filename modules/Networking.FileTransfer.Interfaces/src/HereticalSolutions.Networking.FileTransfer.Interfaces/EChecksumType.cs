namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Whole-file checksum algorithms supported for post-finalize verification (spec §6, D6).
	/// </summary>
	public enum EChecksumType
	{
		/// <summary>No verification. Available but not the recommended default (D6).</summary>
		None,

		/// <summary>MD5. Selectable for legacy servers (D6).</summary>
		Md5,

		/// <summary>SHA-1.</summary>
		Sha1,

		/// <summary>SHA-256. Default (D6).</summary>
		Sha256
	}
}
