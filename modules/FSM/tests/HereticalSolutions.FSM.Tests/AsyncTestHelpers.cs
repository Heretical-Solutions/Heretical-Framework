using System;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM.Tests
{
	public static class AsyncTestHelpers
	{
		/// <summary>
		/// Blocks on a ValueTask for test assertions.
		/// </summary>
		/// <remarks>
		/// Only safe for tasks that complete SYNCHRONOUSLY (no Task.Yield /
		/// Task.Delay / real I/O in the chain). If the task suspends and its
		/// continuation is posted to Unity's main-thread SynchronizationContext,
		/// this deadlocks the editor: the main thread is blocked here while the
		/// continuation waits for the main thread. For genuinely-async chains,
		/// use <see cref="RunSyncDetached"/> instead.
		/// </remarks>
		public static void RunSync(ValueTask task)
		{
			task.GetAwaiter().GetResult();
		}

		/// <summary>
		/// Blocks on a ValueTask and returns the result.
		/// Same deadlock caveat as <see cref="RunSync(ValueTask)"/>.
		/// </summary>
		public static T RunSync<T>(ValueTask<T> task)
		{
			return task.GetAwaiter().GetResult();
		}

		/// <summary>
		/// Runs an async operation on a thread-pool thread (where
		/// SynchronizationContext.Current is null) and blocks the calling
		/// thread until it completes. Continuations inside the operation are
		/// scheduled on the thread pool, not the main thread, so this cannot
		/// deadlock the editor the way RunSync can.
		/// </summary>
		public static void RunSyncDetached(Func<Task> action)
		{
			Exception captured = null;

			using (var done = new ManualResetEventSlim(false))
			{
				ThreadPool.QueueUserWorkItem(async _ =>
				{
					try
					{
						await action();
					}
					catch (Exception ex)
					{
						captured = ex;
					}
					finally
					{
						done.Set();
					}
				});

				done.Wait();
			}

			if (captured != null)
			{
				throw captured;
			}
		}

		/// <summary>
		/// Runs an async operation on a thread-pool thread and returns its
		/// result. See <see cref="RunSyncDetached"/> for why this exists.
		/// </summary>
		public static T RunSyncDetached<T>(Func<Task<T>> action)
		{
			Exception captured = null;

			T result = default;

			using (var done = new ManualResetEventSlim(false))
			{
				ThreadPool.QueueUserWorkItem(async _ =>
				{
					try
					{
						result = await action();
					}
					catch (Exception ex)
					{
						captured = ex;
					}
					finally
					{
						done.Set();
					}
				});

				done.Wait();
			}

			if (captured != null)
			{
				throw captured;
			}

			return result;
		}

		/// <summary>
		/// Creates a default AsyncExecutionContext with CancellationToken.None.
		/// </summary>
		public static AsyncExecutionContext CreateContext()
		{
			return new AsyncExecutionContext
			{
				CancellationToken = CancellationToken.None,
				Progress = null,
				ProgressLogger = null,
			};
		}
	}
}
