using System;
using System.Collections.Generic;
using System.Threading;

using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Tests
{
	[TestFixture]
	public class ProgressExtensionsTests
	{
		private static void WaitFor(
			Func<bool> condition)
		{
			// Progress<T> delivers ProgressChanged asynchronously when no
			// SynchronizationContext is captured (the test host has none), so
			// the assertions poll with a generous timeout.
			DateTime deadline = DateTime.UtcNow.AddSeconds(10);

			while (!condition() && DateTime.UtcNow < deadline)
				Thread.Sleep(10);

			Assert.IsTrue(
				condition(),
				"Timed out waiting for the progress report to be delivered.");
		}

		[Test]
		public void NullProgressReturnsNullForEveryFactory()
		{
			RecordingLogger logger = new RecordingLogger();
			IProgress<float> progress = null;

			Assert.IsNull(progress.CreateLocalProgress(logger));
			Assert.IsNull(progress.CreateLocalProgressWithHandler((sender, value) => { }));
			Assert.IsNull(progress.CreateLocalProgressWithCalculationDelegate(v => v, logger));
			Assert.IsNull(progress.CreateLocalProgressWithRange(0f, 1f, logger));
			Assert.IsNull(progress.CreateLocalProgressWithRangeAndCalculationDelegate(0f, 1f, v => v, logger));
			Assert.IsNull(progress.CreateLocalProgressForStep(0f, 1f, 0, 1, logger));
			Assert.IsNull(progress.CreateLocalProgressForStepWithinList(0f, 1f, new List<float>(), 0, 1, logger));
		}

		[Test]
		public void CreateLocalProgress_ForwardsValueAndLogs()
		{
			RecordingLogger logger = new RecordingLogger();
			List<float> reported = new List<float>();
			IProgress<float> target = new DelegateProgress(reported.Add);

			IProgress<float> local = target.CreateLocalProgress(logger);

			local.Report(0.5f);

			WaitFor(() => reported.Count == 1);
			Assert.AreEqual(0.5f, reported[0]);
			CollectionAssert.Contains(
				logger.Entries,
				"LOG PROGRESS: " + string.Format("{0:0.00}", 0.5f));
		}

		[Test]
		public void CreateLocalProgressWithHandler_InvokesHandlerAndDoesNotForward()
		{
			// Pinned source behavior: the handler replaces forwarding — the
			// original progress target never receives the value.
			List<float> reported = new List<float>();
			List<float> handled = new List<float>();
			IProgress<float> target = new DelegateProgress(reported.Add);

			IProgress<float> local = target.CreateLocalProgressWithHandler(
				(sender, value) => handled.Add(value));

			local.Report(0.25f);

			WaitFor(() => handled.Count == 1);
			Assert.AreEqual(0.25f, handled[0]);
			Assert.IsEmpty(reported);
		}

		[Test]
		public void CreateLocalProgressWithCalculationDelegate_ScalesAndLogs()
		{
			RecordingLogger logger = new RecordingLogger();
			List<float> reported = new List<float>();
			IProgress<float> target = new DelegateProgress(reported.Add);

			IProgress<float> local = target.CreateLocalProgressWithCalculationDelegate(
				value => value * 2f,
				logger);

			local.Report(0.5f);

			WaitFor(() => reported.Count == 1);
			Assert.AreEqual(1.0f, reported[0]);
			CollectionAssert.Contains(
				logger.Entries,
				"LOG LOCAL PROGRESS: " + string.Format("{0:0.00}", 0.5f)
					+ " TOTAL PROGRESS: " + string.Format("{0:0.00}", 1.0f));
		}

		[Test]
		public void CreateLocalProgressWithRange_MapsValueIntoRange()
		{
			RecordingLogger logger = new RecordingLogger();
			List<float> reported = new List<float>();
			IProgress<float> target = new DelegateProgress(reported.Add);

			IProgress<float> local = target.CreateLocalProgressWithRange(
				10f,
				20f,
				logger);

			local.Report(0.5f);

			WaitFor(() => reported.Count == 1);
			Assert.AreEqual(15f, reported[0]);
		}

		[Test]
		public void CreateLocalProgressWithRangeAndCalculationDelegate_ScalesBoth()
		{
			RecordingLogger logger = new RecordingLogger();
			List<float> reported = new List<float>();
			IProgress<float> target = new DelegateProgress(reported.Add);

			IProgress<float> local = target.CreateLocalProgressWithRangeAndCalculationDelegate(
				10f,
				20f,
				value => value + 1f,
				logger);

			local.Report(0.5f);

			WaitFor(() => reported.Count == 1);
			Assert.AreEqual(10f + 10f * 1.5f, reported[0]);
		}

		[Test]
		public void CreateLocalProgressForStep_FoldsIndexAndCount()
		{
			RecordingLogger logger = new RecordingLogger();
			List<float> reported = new List<float>();
			IProgress<float> target = new DelegateProgress(reported.Add);

			IProgress<float> local = target.CreateLocalProgressForStep(
				0f,
				100f,
				1,
				4,
				logger);

			local.Report(0.5f);

			WaitFor(() => reported.Count == 1);
			Assert.AreEqual(
				100f * ((0.5f + 1f) / 4f),
				reported[0]);
		}

		[Test]
		public void CreateLocalProgressForStepWithinList_PreAddsZeroSynchronously()
		{
			// Pinned source behavior: the factory appends a zero to the list
			// before any report is delivered.
			List<float> values = new List<float> { 0f };

			IProgress<float> local = new DelegateProgress(_ => { })
				.CreateLocalProgressForStepWithinList(
					0f,
					100f,
					values,
					1,
					2,
					new RecordingLogger());

			Assert.AreEqual(2, values.Count);
			Assert.AreEqual(0f, values[1]);

			local.Report(0.25f);

			WaitFor(() => values.Count == 2 && values[1] == 0.25f);
		}

		[Test]
		public void CreateLocalProgressForStepWithinList_SumsListIntoTotal()
		{
			RecordingLogger logger = new RecordingLogger();
			List<float> reported = new List<float>();
			List<float> values = new List<float> { 0f };
			IProgress<float> target = new DelegateProgress(reported.Add);

			IProgress<float> local = target.CreateLocalProgressForStepWithinList(
				0f,
				100f,
				values,
				1,
				2,
				logger);

			local.Report(0.25f);

			WaitFor(() => reported.Count == 1);
			// After the synchronous pre-add and the handler's indexed write the
			// list is [0, 0.25]; the total is 100 * (0.25 / 2) + 0.
			Assert.AreEqual(12.5f, reported[0]);
			StringAssert.Contains(
				"TOTAL PROGRESS: " + string.Format("{0:0.00}", reported[0]),
				logger.Entries[0]);
		}

		private sealed class DelegateProgress : IProgress<float>
		{
			private readonly Action<float> onReport;

			public DelegateProgress(
				Action<float> onReport)
			{
				this.onReport = onReport;
			}

			public void Report(
				float value)
			{
				onReport(value);
			}
		}
	}
}