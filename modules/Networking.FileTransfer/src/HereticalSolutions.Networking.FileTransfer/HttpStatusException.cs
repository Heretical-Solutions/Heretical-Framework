using System;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// An HTTP response whose status code prevented the requested operation.
	/// Carries the status code so the error classifier (spec §8) can distinguish
	/// retryable (408/429/5xx) from fatal (401/403/404/410) outcomes without
	/// parsing message strings.
	/// </summary>
	public sealed class HttpStatusException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public HttpStatusException(int statusCode, string reason, string url)
			: base($"Server returned {statusCode} {reason} for URL: {url}")
		{
			StatusCode = statusCode;
			Url = url;
		}

		/// <summary>HTTP status code.</summary>
		public int StatusCode { get; }

		/// <summary>Request URL.</summary>
		public string Url { get; }
	}
}
