using System;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Thrown when checkpoint text is malformed or misses required fields.
	/// Caught by the checkpoint store and surfaced as "corrupt file" tolerance.
	/// </summary>
	public sealed class CheckpointSerializationException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public CheckpointSerializationException(string message)
			: base(message)
		{
		}

		/// <summary>Creates the exception.</summary>
		public CheckpointSerializationException(string message, Exception inner)
			: base(message, inner)
		{
		}
	}
}
