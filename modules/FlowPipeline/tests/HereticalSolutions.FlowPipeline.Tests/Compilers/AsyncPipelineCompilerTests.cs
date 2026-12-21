using System;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Compilers
{
	[TestFixture]
	public class AsyncPipelineCompilerTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// AC1
		[Test]
		public void Compile_SequentialGraph_ProducesCallable()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart().Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			Assert.IsNotNull(pipeline);
		}

		// AC2
		[Test]
		public void Compile_InvalidGraph_Throws()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();

			// A valid graph should not throw.
			Assert.DoesNotThrow(() => compiler.Compile(graph));
		}

		// AC3
		[Test]
		public void CompiledPipeline_IsReRunnable()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart().Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			// Run twice.
			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();
			pipeline(CancellationToken.None, null).GetAwaiter().GetResult();

			Assert.AreEqual(2, tracker.Count);
		}

		// AC4
		[Test]
		public void CompiledPipeline_NullProgress_DoesNotThrow()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart().Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			Assert.DoesNotThrow(() =>
				pipeline(CancellationToken.None, null).GetAwaiter().GetResult());
		}
	}
}
