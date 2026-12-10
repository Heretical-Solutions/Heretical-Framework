using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for structured progress reporting during transitions.
	/// </summary>
	[TestFixture]
	public class ProgressReportingTests
	{
		/// <summary>
		/// Synchronous IProgress implementation. Unlike System.Progress,
		/// which posts callbacks to the SynchronizationContext (deferred past
		/// the end of an EditMode test), this invokes the callback immediately
		/// on the calling thread — required for assertions to see the reports.
		/// </summary>
		private class SyncProgress<T> : IProgress<T>
		{
			private readonly Action<T> callback;

			public SyncProgress(Action<T> callback)
			{
				this.callback = callback;
			}

			public void Report(T value)
			{
				callback(value);
			}
		}

		private TestSubscribableFactory subscribableFactory;

		private StateMachineBuilder<string, TestState> builder;

		[SetUp]
		public void SetUp()
		{
			subscribableFactory = new TestSubscribableFactory();

			builder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);
		}

		[Test]
		public void Transition_ReportsExitAndEnterProgress()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var progressReports = new List<STransitionProgress>();

			var progress = new SyncProgress<STransitionProgress>(
				p => progressReports.Add(p));

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// Use a request so we can attach progress
			var request = machine.PopRequest();
			request.IsEventTransition = false;
			request.TargetStateKey = "B";
			request.AsyncContext = ctx;
			request.Progress = progress;

			AsyncTestHelpers.RunSync(
				machine.ScheduleTransition(request, ctx));

			// Should have exit 0, exit 1, enter 0, enter 1
			Assert.GreaterOrEqual(progressReports.Count, 4);

			// Check exit reports
			Assert.AreEqual(ETransitionPhase.EXIT, progressReports[0].Phase);
			Assert.AreEqual(0f, progressReports[0].Percentage);

			Assert.AreEqual(ETransitionPhase.EXIT, progressReports[1].Phase);
			Assert.AreEqual(1f, progressReports[1].Percentage);

			// Check enter reports
			Assert.AreEqual(ETransitionPhase.ENTER, progressReports[2].Phase);
			Assert.AreEqual(0f, progressReports[2].Percentage);

			Assert.AreEqual(ETransitionPhase.ENTER, progressReports[3].Phase);
			Assert.AreEqual(1f, progressReports[3].Percentage);
		}

		[Test]
		public void Transition_WithoutRequest_NoProgressReported()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			// Direct transition without request — no progress to verify,
			// just ensure it doesn't throw
			var result = AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					"B",
					AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
		}
	}
}
