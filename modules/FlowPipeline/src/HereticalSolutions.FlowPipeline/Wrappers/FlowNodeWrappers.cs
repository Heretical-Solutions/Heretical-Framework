using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Graph-agnostic operation decorators that wrap
	/// <see cref="Func{CancellationToken, Task}"/> with cross-cutting concerns
	/// (timeout, retry, progress, cancellation). These wrappers work with any
	/// async operation, not just Flow pipeline nodes.
	/// </summary>
	public static class FlowNodeWrappers
	{
		/// <summary>
		/// Wraps an operation with a timeout. If the operation doesn't complete
		/// within the specified time, a <see cref="TimeoutException"/> is thrown.
		/// </summary>
		public static Func<CancellationToken, Task> WithTimeout(
			Func<CancellationToken, Task> operation,
			TimeSpan timeout)
		{
			return async (cancellationToken) =>
			{
				using var cts = CancellationTokenSource
					.CreateLinkedTokenSource(cancellationToken);

				cts.CancelAfter(timeout);

				try
				{
					await operation(cts.Token).ConfigureAwait(false);
				}
				catch (OperationCanceledException)
					when (cts.IsCancellationRequested
						&& !cancellationToken.IsCancellationRequested)
				{
					throw new TimeoutException(
						$"Operation timed out after {timeout.TotalSeconds} seconds");
				}
			};
		}

		/// <summary>
		/// Wraps an operation with exponential backoff retry. The operation is
		/// retried up to <paramref name="maxRetries"/> times with doubling
		/// delays starting from <paramref name="initialDelay"/>.
		/// </summary>
		/// <remarks>
		/// For very small delays (&lt; 10ms), a spin-wait is used instead of
		/// <see cref="Task.Delay(int)"/> to avoid issues in headless environments
		/// where the timer message loop may not be pumped.
		/// </remarks>
		public static Func<CancellationToken, Task> WithRetry(
			Func<CancellationToken, Task> operation,
			int maxRetries,
			TimeSpan initialDelay)
		{
			return async (cancellationToken) =>
			{
				var delay = initialDelay;

				for (int attempt = 0; attempt <= maxRetries; attempt++)
				{
					cancellationToken.ThrowIfCancellationRequested();

					try
					{
						await operation(cancellationToken).ConfigureAwait(false);
						return;
					}
					catch (Exception) when (attempt < maxRetries)
					{
						// Use spin-wait for very small delays to avoid
						// Task.Delay issues in headless environments.
						if (delay.TotalMilliseconds < 10)
						{
							var spinUntil = DateTime.UtcNow + delay;

							while (DateTime.UtcNow < spinUntil)
							{
								cancellationToken.ThrowIfCancellationRequested();
							}
						}
						else
						{
							await Task.Delay(delay, cancellationToken)
								.ConfigureAwait(false);
						}

						delay = TimeSpan.FromMilliseconds(
							delay.TotalMilliseconds * 2);
					}
				}
			};
		}

		/// <summary>
		/// Wraps an operation with progress reporting. Reports
		/// <paramref name="weight"/> (0.0 to 1.0) when the operation completes.
		/// </summary>
		public static Func<CancellationToken, Task> WithProgress(
			Func<CancellationToken, Task> operation,
			IProgress<float> progress,
			float weight)
		{
			return async (cancellationToken) =>
			{
				await operation(cancellationToken).ConfigureAwait(false);
				progress?.Report(weight);
			};
		}

		/// <summary>
		/// Wraps an operation with an explicit cancellation check before
		/// execution. The operation itself receives the token as usual.
		/// </summary>
		public static Func<CancellationToken, Task> WithCancellation(
			Func<CancellationToken, Task> operation)
		{
			return async (cancellationToken) =>
			{
				cancellationToken.ThrowIfCancellationRequested();
				await operation(cancellationToken).ConfigureAwait(false);
			};
		}
	}
}
