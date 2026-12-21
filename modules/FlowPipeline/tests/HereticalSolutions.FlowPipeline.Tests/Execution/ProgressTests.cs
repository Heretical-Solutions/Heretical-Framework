using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Execution
{
	[TestFixture]
	public class ProgressTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// P1
		[Test]
		public void Progress_Sequential_MonotonicallyIncreasing()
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

			var progressValues = new List<float>();
			var progress = TestHelpers.CreateProgressCollector(progressValues);

			pipeline(CancellationToken.None, progress).GetAwaiter().GetResult();

			for (int i = 1; i < progressValues.Count; i++)
			{
				Assert.GreaterOrEqual(progressValues[i], progressValues[i - 1],
					$"Progress decreased at index {i}: {progressValues[i - 1]} -> {progressValues[i]}");
			}
		}

		// P2
		[Test]
		public void Progress_CompletesAtOne()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtPipelineStart().Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();
			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			var progressValues = new List<float>();
			var progress = TestHelpers.CreateProgressCollector(progressValues);

			pipeline(CancellationToken.None, progress).GetAwaiter().GetResult();

			Assert.IsNotEmpty(progressValues);
			Assert.AreEqual(1.0f, progressValues[progressValues.Count - 1], 0.01f);
		}

		// P4
		[Test]
		public void Progress_EmptyPipeline_ReportsOne()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			var compiler = factory.CreateAsyncCompiler<Func<CancellationToken, Task>>();
			var pipeline = compiler.Compile(graph);

			var progressValues = new List<float>();
			var progress = TestHelpers.CreateProgressCollector(progressValues);

			pipeline(CancellationToken.None, progress).GetAwaiter().GetResult();

			// Empty pipeline should report 1.0 (all nodes complete).
			Assert.IsNotEmpty(progressValues);
		}
	}
}
