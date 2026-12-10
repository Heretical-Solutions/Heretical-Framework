using System.Collections.Generic;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Request DTO for a new transfer (spec §3). Mutable by design: it is filled by the
	/// caller and handed to <see cref="ITransferClient.BeginAsync"/>; the runner copies
	/// what it needs and never mutates the request afterwards.
	/// </summary>
	public sealed class TransferRequest
	{
		/// <summary>Remote resource URL (http/https). Required.</summary>
		public string Url;

		/// <summary>Local destination file path (a file, not a directory). Required.</summary>
		public string DestinationPath;

		/// <summary>
		/// Optional expected checksum of the complete file, as a lowercase/uppercase hex
		/// string. When supplied, compared after finalize; a mismatch deletes the file
		/// and fails the job (spec §8).
		/// </summary>
		public string ExpectedChecksum;

		/// <summary>
		/// Checksum algorithm to verify with when <see cref="ExpectedChecksum"/> is supplied.
		/// D6: default is <see cref="EChecksumType.Sha256"/>; <see cref="EChecksumType.Md5"/>
		/// remains selectable for legacy servers; <see cref="EChecksumType.None"/> available
		/// but not recommended.
		/// </summary>
		public EChecksumType ChecksumType = EChecksumType.Sha256;

		/// <summary>
		/// Default true. When false, a Stream probe result fails fast instead of falling
		/// back to the non-resumable stream pipeline.
		/// </summary>
		public bool AllowStreamFallback = true;

		/// <summary>Optional extra request headers (e.g. Authorization).</summary>
		public IReadOnlyDictionary<string, string> Headers;
	}
}
