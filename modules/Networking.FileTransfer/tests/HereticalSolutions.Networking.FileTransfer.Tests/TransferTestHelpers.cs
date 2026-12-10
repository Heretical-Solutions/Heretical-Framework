using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// Shared helpers for the transfer test suites: client construction over a
	/// fake handler, terminal-state polling, and file assertions.
	/// </summary>
	internal static class TransferTestHelpers
	{
		/// <summary>Generous ceiling for async test completion.</summary>
		public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

		/// <summary>
		/// Creates a client wired to the given protocol handlers with the given
		/// settings (checkpointing over the standard store).
		/// </summary>
		public static TransferClient CreateClient(
			FileTransferSettings settings,
			params IProtocolHandler[] handlers)
		{
			return new TransferClient(
				settings,
				new BufferPool(),
				new CheckpointStore(
					new CheckpointJsonSerializer(),
					settings.CheckpointMinIntervalMs),
				handlers);
		}

		/// <summary>
		/// Creates a client with zero-delay retry backoff (tests assert the
		/// backoff policy separately on <see cref="TransferErrorClassifier"/>).
		/// </summary>
		public static TransferClient CreateClientFastRetry(
			FileTransferSettings settings,
			params IProtocolHandler[] handlers)
		{
			return new TransferClient(
				settings,
				new BufferPool(),
				new CheckpointStore(
					new CheckpointJsonSerializer(),
					settings.CheckpointMinIntervalMs),
				handlers,
				null,
				_ => TimeSpan.Zero);
		}

		/// <summary>Fast settings for tests (small chunks, low retry delay).</summary>
		public static FileTransferSettings CreateSettings(
			int chunkSizeBytes = 4096,
			int maxChannels = 4,
			Action<FileTransferSettings> mutate = null)
		{
			var settings = new FileTransferSettings
			{
				ChunkSizeBytes = chunkSizeBytes,
				MaxChannels = maxChannels,
				IoBufferSize = 1024,
				MaxChunkRetries = 3,
				MaxRetryDelayMs = 250,
				ConnectTimeoutMs = 5000,
				CheckpointMinIntervalMs = 0
			};

			mutate?.Invoke(settings);

			return settings;
		}

		/// <summary>The fake-handler URL every test uses (CanHandle accepts it).</summary>
		public const string FakeUrl = "http://fake.test/file.bin";

		/// <summary>
		/// Polls until the job reaches a terminal status; fails the test on
		/// timeout.
		/// </summary>
		public static async Task<TransferSnapshot> AwaitTerminalAsync(
			TransferClient client,
			string jobId,
			TimeSpan? timeout = null)
		{
			DateTime deadline = DateTime.UtcNow + (timeout ?? DefaultTimeout);

			while (DateTime.UtcNow < deadline)
			{
				TransferSnapshot snapshot = client.GetSnapshot(jobId);

				if (snapshot != null && IsTerminal(snapshot.Status))
					return snapshot;

				await Task.Delay(10).ConfigureAwait(false);
			}

			TransferSnapshot last = client.GetSnapshot(jobId);

			Assert.Fail(
				$"Job {jobId} did not reach a terminal state " +
				$"(last status: {last?.Status.ToString() ?? "none"}).");

			return null; // unreachable
		}

		/// <summary>
		/// Polls until the job reaches <paramref name="status"/>; fails on
		/// timeout.
		/// </summary>
		public static async Task<TransferSnapshot> AwaitStatusAsync(
			TransferClient client,
			string jobId,
			ETransferStatus status,
			TimeSpan? timeout = null)
		{
			DateTime deadline = DateTime.UtcNow + (timeout ?? DefaultTimeout);

			while (DateTime.UtcNow < deadline)
			{
				TransferSnapshot snapshot = client.GetSnapshot(jobId);

				if (snapshot != null && snapshot.Status == status)
					return snapshot;

				if (snapshot != null && IsTerminal(snapshot.Status))
				{
					Assert.Fail(
						$"Job {jobId} terminated with {snapshot.Status} " +
						$"before reaching {status} (error: {snapshot.Error}).");
				}

				await Task.Delay(10).ConfigureAwait(false);
			}

			Assert.Fail($"Job {jobId} did not reach {status}.");

			return null;
		}

		public static bool IsTerminal(ETransferStatus status)
		{
			return status == ETransferStatus.Completed
				|| status == ETransferStatus.Failed
				|| status == ETransferStatus.Cancelled;
		}

		/// <summary>
		/// Polls <see cref="FakeProtocolHandler.BytesWritten"/> until
		/// <paramref name="threshold"/> bytes were written to sinks; fails on
		/// timeout. Pairs with
		/// <see cref="FakeProtocolHandler.PauseGateThresholdBytes"/>: the
		/// counter is the gate's own engagement signal, so this wait (unlike a
		/// client-snapshot poll) cannot lag behind the gate under the Unity
		/// EditMode frame pump.
		/// </summary>
		public static async Task WaitForFakeBytesAsync(
			FakeProtocolHandler fake,
			long threshold)
		{
			DateTime deadline = DateTime.UtcNow + DefaultTimeout;

			while (DateTime.UtcNow < deadline)
			{
				if (fake.BytesWritten >= threshold)
					return;

				await Task.Delay(5).ConfigureAwait(false);
			}

			Assert.Fail(
				$"Fake wrote {fake.BytesWritten} bytes, never reached {threshold}.");
		}

		/// <summary>
		/// Awaits <paramref name="action"/> and asserts it throws
		/// <typeparamref name="T"/> (optionally containing
		/// <paramref name="messageMustContain"/>). Unity-safe replacement for
		/// NUnit's <c>Assert.ThrowsAsync</c>, which synchronously blocks the
		/// calling thread waiting for the delegate's task — under the Unity
		/// EditMode test pump (which runs async tests on the editor main thread
		/// via a custom synchronization context) that blocking wait wedges the
		/// runtime (observed: Mono SIGSEGV in the editor on
		/// <c>BeginAsync_FatalProbeError_Throws</c>). Awaiting instead keeps the
		/// continuation on the pump the test framework provides.
		/// </summary>
		public static async Task<T> AssertThrowsAsync<T>(
			Func<Task> action,
			string messageMustContain = null)
			where T : Exception
		{
			try
			{
				await action().ConfigureAwait(false);
			}
			catch (T ex)
			{
				if (messageMustContain != null)
				{
					Assert.True(
						ex.Message.Contains(messageMustContain),
						$"Expected message to contain '{messageMustContain}', got: '{ex.Message}'");
				}

				return ex;
			}
			catch (Exception ex)
			{
				Assert.Fail(
					$"Expected {typeof(T).Name}, got {ex.GetType().Name}: {ex.Message}");

				throw; // unreachable
			}

			Assert.Fail($"Expected {typeof(T).Name}, but nothing was thrown.");

			return null; // unreachable
		}

		/// <summary>Asserts a file's bytes equal the payload byte-for-byte.</summary>
		public static void AssertFileIdentical(byte[] expected, string path)
		{
			TempScope.AssertBytesEqual(
				expected,
				System.IO.File.ReadAllBytes(path),
				$"file '{path}'");
		}

		/// <summary>Collects every snapshot published by the client.</summary>
		public static List<TransferSnapshot> CollectSnapshots(TransferClient client)
		{
			var snapshots = new List<TransferSnapshot>();

			client.SnapshotChanged += snapshot =>
			{
				lock (snapshots)
				{
					snapshots.Add(snapshot);
				}
			};

			return snapshots;
		}

		/// <summary>Thread-safe snapshot copy.</summary>
		public static List<TransferSnapshot> CopyOf(List<TransferSnapshot> snapshots)
		{
			lock (snapshots)
			{
				return new List<TransferSnapshot>(snapshots);
			}
		}
	}
}
