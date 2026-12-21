using System;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Compilers
{
	[TestFixture]
	public class SyncPipelineCompilerTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// SC1
		[Test]
		public void Compile_SequentialGraph_ProducesCallable()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart().Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateSyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			Assert.IsNotNull(pipeline);
		}

		// SC2
		[Test]
		public void SyncPipeline_ExecutesAllOperations()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add(TestHelpers.TrackOp("op2", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateSyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			pipeline(CancellationToken.None);

			Assert.AreEqual(2, tracker.Count);
			Assert.AreEqual("op1", tracker[0]);
			Assert.AreEqual("op2", tracker[1]);
		}

		// SC3
		[Test]
		public void SyncPipeline_Cancellation_StopsExecution()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			var cts = new CancellationTokenSource();

			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add((ct) =>
				{
					cts.Cancel();
					return Task.CompletedTask;
				})
				.Add(TestHelpers.TrackOp("op3", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateSyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			Assert.Throws<OperationCanceledException>(
				() => pipeline(cts.Token));
		}
	}
}
