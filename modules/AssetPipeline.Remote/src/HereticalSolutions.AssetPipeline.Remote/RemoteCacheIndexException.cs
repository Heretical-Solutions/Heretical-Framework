using System;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Thrown when the persisted remote-cache index is malformed (unparseable
	/// JSON, unknown version, unexpected field shapes). A malformed index is
	/// treated as "no cache" by the store; the exception type exists so the
	/// reader fails loudly and deterministically rather than silently
	/// mis-binding entries.
	/// </summary>
	public sealed class RemoteCacheIndexException : Exception
	{
		/// <summary>Creates the exception with a diagnostic message.</summary>
		public RemoteCacheIndexException(string message) : base(message)
		{
		}
	}
}
