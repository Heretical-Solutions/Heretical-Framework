using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Execution
{
	[TestFixture]
	public class PipelineExecutionTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// E1
		[Test]
		public void Sequential_ExecutesInOrder()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add(TestHelpers.TrackOp("op2", tracker))
				.Add(TestHelpers.TrackOp("op3", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();

			Assert.AreEqual(3, tracker.Count);
			Assert.AreEqual("op1", tracker[0]);
			Assert.AreEqual("op2", tracker[1]);
			Assert.AreEqual("op3", tracker[2]);
		}

		// E2
		[Test]
		public void Parallel_BothBranchesExecute()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtPipelineStart()
				.AddParallel(
					TestHelpers.TrackOp("branch1", tracker),
					TestHelpers.TrackOp("branch2", tracker))
				.Join();

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();

			Assert.IsTrue(tracker.Contains("branch1"));
			Assert.IsTrue(tracker.Contains("branch2"));
		}

		// E5
		[Test]
		public void EmptyPipeline_CompletesImmediately()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();
			// Should complete without error.
		}

		// E6
		[Test]
		public void ParallelCompletion_PipelineWaitsForAll()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			// Use a spin-wait instead of Task.Delay to avoid headless
			// EditMode timer issues (Task.Delay requires a message loop
			// which doesn't exist in batch mode).
			builder.AtPipelineStart()
				.AddParallel(
					TestHelpers.SpinOp("slow", 1000, tracker),
					TestHelpers.TrackOp("fast", tracker))
				.Join();

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();

			// Both should have completed.
			Assert.IsTrue(tracker.Contains("slow"));
			Assert.IsTrue(tracker.Contains("fast"));
		}

		// E8
		[Test]
		public void StageStartOps_RunBeforeStageBody()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("A");

			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtStageStart("A").Add(TestHelpers.TrackOp("stage_start", tracker));
			builder.AtStageEnd("A").Add(TestHelpers.TrackOp("stage_end", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();

			Assert.AreEqual("stage_start", tracker[0]);
			Assert.AreEqual("stage_end", tracker[1]);
		}

		// E10
		[Test]
		public void BeforeStageOps_RunInGap()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("A");
			builder.AddStage("B");

			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtStageStart("A").Add(TestHelpers.TrackOp("in_A", tracker));
			builder.BeforeStage("B").Add(TestHelpers.TrackOp("before_B", tracker));
			builder.AtStageStart("B").Add(TestHelpers.TrackOp("in_B", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();

			int indexA = tracker.IndexOf("in_A");
			int indexBeforeB = tracker.IndexOf("before_B");
			int indexB = tracker.IndexOf("in_B");

			Assert.Less(indexA, indexBeforeB);
			Assert.Less(indexBeforeB, indexB);
		}
	}
}
