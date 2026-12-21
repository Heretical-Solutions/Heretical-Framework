using System;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Execution
{
	[TestFixture]
	public class ExceptionPropagationTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// X1
		[Test]
		public void Exception_InSequential_PropagatesToCaller()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();

			builder.AtPipelineStart()
				.Add(TestHelpers.ThrowOp("thrower", new InvalidOperationException("test")));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			Assert.Throws<InvalidOperationException>(
				() => pipeline(CancellationToken.None, null).GetAwaiter().GetResult());
		}

		// X3
		[Test]
		public void Exception_StopsSubsequentSequential()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add(TestHelpers.ThrowOp("thrower", new InvalidOperationException("test")))
				.Add(TestHelpers.TrackOp("op3", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			try
			{
				pipeline(CancellationToken.None, null).GetAwaiter().GetResult();
			}
			catch (InvalidOperationException)
			{
				// Expected.
			}

			Assert.IsTrue(tracker.Contains("op1"));
			Assert.IsFalse(tracker.Contains("op3"));
		}
	}
}
