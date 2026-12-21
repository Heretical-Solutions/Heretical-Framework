using System;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Execution
{
	[TestFixture]
	public class CancellationTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// C1
		[Test]
		public void Cancel_BeforeStart_NoOperationsRun()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart().Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			var cts = new CancellationTokenSource();
			cts.Cancel();

			Assert.Throws<OperationCanceledException>(
				() => pipeline(cts.Token, null).GetAwaiter().GetResult());

			Assert.IsEmpty(tracker);
		}

		// C2
		[Test]
		public void Cancel_MidPipeline_StopsExecution()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			var cts = new CancellationTokenSource();

			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add((ct) => { cts.Cancel(); return Task.CompletedTask; })
				.Add(TestHelpers.TrackOp("op3", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			Assert.Throws<OperationCanceledException>(
				() => pipeline(cts.Token, null).GetAwaiter().GetResult());
		}

		// C4
		[Test]
		public void Cancel_ThrowsOperationCanceledException()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart().Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			var cts = new CancellationTokenSource();
			cts.Cancel();

			Assert.Throws<OperationCanceledException>(
				() => pipeline(cts.Token, null).GetAwaiter().GetResult());
		}
	}
}
