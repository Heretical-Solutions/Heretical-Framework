using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Payload for <see cref="IVideoPlayerBackend.BackendError"/>.</summary>
	public sealed class BackendErrorEventArgs
		: EventArgs
	{
		public BackendErrorEventArgs(
			string message,
			bool isFatal)
		{
			Message = message;
			IsFatal = isFatal;
		}

		public string Message { get; }

		/// <summary>
		/// Fatal errors may be recoverable by the core (network reconnect policy)
		/// before they surface as fatal to consumers.
		/// </summary>
		public bool IsFatal { get; }
	}
}
