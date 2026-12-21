using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;

namespace HereticalSolutions.FlowPipeline.Tests.Graph
{
	[TestFixture]
	public class FlowGraphTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		// G1
		[Test]
		public void PipelineStart_AlwaysExists()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			Assert.IsNotNull(graph.PipelineStart);
			Assert.IsTrue(graph.PipelineStart.IsStart);
		}

		// G2
		[Test]
		public void PipelineFinish_AlwaysExists()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			Assert.IsNotNull(graph.PipelineFinish);
			Assert.IsFalse(graph.PipelineFinish.IsStart);
		}

		// G3
		[Test]
		public void NodeCount_MatchesAllNodes()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("A");

			var graph = builder.Build();

			Assert.AreEqual(graph.AllNodes.Count, graph.NodeCount);
		}

		// G4
		[Test]
		public void StageNames_ContainsAllStages()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("Init");
			builder.AddStage("Load");
			builder.AddStage("Play");

			var graph = builder.Build();

			Assert.IsTrue(graph.StageNames.Contains("Init"));
			Assert.IsTrue(graph.StageNames.Contains("Load"));
			Assert.IsTrue(graph.StageNames.Contains("Play"));
			Assert.AreEqual(3, graph.StageNames.Count);
		}

		// G5
		[Test]
		public void TryGetNode_ById_FindsNode()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			foreach (var node in graph.AllNodes)
			{
				Assert.IsTrue(graph.TryGetNode(node.Id, out var found));
				Assert.AreEqual(node.Id, found.Id);
			}
		}

		// G6
		[Test]
		public void NodeIds_AreUnique()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("A");

			var tracker = TestHelpers.CreateOrderTracker();
			builder.AtStageStart("A")
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add(TestHelpers.TrackOp("op2", tracker));

			var graph = builder.Build();

			var ids = new System.Collections.Generic.HashSet<Guid>();
			foreach (var node in graph.AllNodes)
			{
				Assert.IsTrue(ids.Add(node.Id), $"Duplicate node ID: {node.Id}");
			}
		}

		// G7
		[Test]
		public void StageNames_DoesNotContainPipelineBoundaries()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("A");

			var graph = builder.Build();

			Assert.IsFalse(graph.StageNames.Contains("__PipelineStart"));
			Assert.IsFalse(graph.StageNames.Contains("__PipelineFinish"));
		}
	}
}
