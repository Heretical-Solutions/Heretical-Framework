using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.FlowPipeline.Tests
{
	/// <summary>
	/// Shared test utilities for Flow pipeline tests.
	/// </summary>
	internal static class TestHelpers
	{
		/// <summary>
		/// Creates a thread-safe list for tracking execution order.
		/// </summary>
		public static List<string> CreateOrderTracker()
		{
			return new List<string>();
		}

		/// <summary>
		/// Creates an async operation that records its name in the tracker.
		/// </summary>
		public static Func<CancellationToken, Task> TrackOp(
			string name,
			List<string> tracker)
		{
			return (ct) =>
			{
				lock (tracker)
				{
					tracker.Add(name);
				}
				return Task.CompletedTask;
			};
		}

		/// <summary>
		/// Creates an async operation that throws the specified exception.
		/// </summary>
		public static Func<CancellationToken, Task> ThrowOp(
			string name,
			Exception ex)
		{
			return (ct) => throw ex;
		}

		/// <summary>
		/// Creates an async operation that delays then records its name.
		/// NOTE: Task.Delay does not work in headless EditMode tests
		/// (no message loop to pump the timer). Use SpinOp instead.
		/// </summary>
		public static Func<CancellationToken, Task> DelayOp(
			string name,
			int ms,
			List<string> tracker)
		{
			return async (ct) =>
			{
				await Task.Delay(ms, ct);
				lock (tracker)
				{
					tracker.Add(name);
				}
			};
		}

		/// <summary>
		/// Creates an operation that spin-waits then records its name.
		/// Works in headless EditMode tests (no message loop required).
		/// </summary>
		public static Func<CancellationToken, Task> SpinOp(
			string name,
			int spinIterations,
			List<string> tracker)
		{
			return (ct) =>
			{
				// Spin-wait to simulate work without Task.Delay.
				for (int i = 0; i < spinIterations; i++)
				{
					ct.ThrowIfCancellationRequested();
				}

				lock (tracker)
				{
					tracker.Add(name);
				}

				return Task.CompletedTask;
			};
		}

		/// <summary>
		/// Creates a progress reporter that collects values into a list.
		/// Uses a synchronous reporter (not Progress<T>) because Progress<T>
		/// reports asynchronously on the synchronization context, which
		/// doesn't exist in headless EditMode tests.
		/// </summary>
		public static IProgress<float> CreateProgressCollector(
			List<float> values)
		{
			return new SyncProgressReporter(values);
		}

		/// <summary>
		/// Synchronous progress reporter for headless testing.
		/// </summary>
		private class SyncProgressReporter : IProgress<float>
		{
			private readonly List<float> values;

			public SyncProgressReporter(List<float> values)
			{
				this.values = values;
			}

			public void Report(float value)
			{
				lock (values)
				{
					values.Add(value);
				}
			}
		}
	}
}
