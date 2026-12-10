using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Module-internal error classification and retry-backoff policy (spec §8
	/// table, §4.5). Public for testability; not part of the consumer API.
	///
	/// Retryable: 408, 429, 500, 502, 503, 504, socket resets and transport
	/// timeouts. Fatal: 401, 403, 404, 410, 416 inside a KnownSize map,
	/// Content-Range mismatches, checksum mismatches, destination I/O errors.
	/// Cancellation is never classified — it propagates as
	/// <see cref="OperationCanceledException"/> and is handled by the runner.
	/// </summary>
	public static class TransferErrorClassifier
	{
		/// <summary>Base backoff unit for attempt n: 2^n seconds (spec §4.5).</summary>
		public const int BackoffBaseSeconds = 2;

		/// <summary>Upper bound of the additive random jitter, in milliseconds.</summary>
		public const int JitterMaxMs = 1000;

		/// <summary>
		/// True when the exception represents a retryable outcome (spec §8).
		/// Unknown transport failures (DNS, TLS) are fatal — the spec classifies
		/// them as fatal at probe; mid-download they likewise exhaust no retries.
		/// </summary>
		public static bool IsRetryable(Exception exception)
		{
			if (exception is OperationCanceledException)
				return false; // never classified; the runner handles cancellation

			HttpStatusException status = exception as HttpStatusException;

			if (status != null)
				return IsRetryableStatus(status.StatusCode);

			// Socket reset / connect failures.
			if (exception is SocketException)
				return true;

			// Transport timeout (TaskCanceledException without a caller token is
			// a connect timeout; OperationCanceledException was excluded above).
			if (exception is TimeoutException)
				return true;

			if (exception is HttpRequestException)
				return IsRetryableTransport(exception);

			return false;
		}

		/// <summary>Retryable HTTP status codes per spec §8.</summary>
		public static bool IsRetryableStatus(int statusCode)
		{
			return statusCode == 408
				|| statusCode == 429
				|| statusCode == 500
				|| statusCode == 502
				|| statusCode == 503
				|| statusCode == 504;
		}

		/// <summary>
		/// Fatal HTTP status codes per spec §8 (401/403/404/410). Everything not
		/// listed there or as retryable is treated as fatal (permanent failure
		/// beats silent corruption, §4.5).
		/// </summary>
		public static bool IsFatalStatus(int statusCode)
		{
			return !IsRetryableStatus(statusCode);
		}

		/// <summary>
		/// Backoff delay before retry <paramref name="attempt"/> (1-based):
		/// 2^attempt seconds plus 0–1 s jitter, capped at
		/// <paramref name="maxRetryDelayMs"/> (spec §4.5).
		/// </summary>
		public static TimeSpan ComputeBackoff(
			int attempt,
			int maxRetryDelayMs,
			Random random)
		{
			double seconds = Math.Pow(BackoffBaseSeconds, attempt);

			double jitterMs = random != null
				? random.NextDouble() * JitterMaxMs
				: 0d;

			double delayMs = seconds * 1000d + jitterMs;

			if (delayMs > maxRetryDelayMs)
				delayMs = maxRetryDelayMs;

			return TimeSpan.FromMilliseconds(delayMs);
		}

		private static bool IsRetryableTransport(Exception exception)
		{
			// Unwrap HttpRequestException inner causes: socket-level failures are
			// retryable, TLS/DNS/protocol failures are not.
			for (Exception current = exception; current != null; current = current.InnerException)
			{
				if (current is SocketException)
					return true;

				if (current is IOException && !(current is EndOfStreamException))
				{
					// IOException from the transport stream typically wraps a
					// socket error on some runtimes.
					return current.InnerException is SocketException;
				}
			}

			return false;
		}
	}
}
