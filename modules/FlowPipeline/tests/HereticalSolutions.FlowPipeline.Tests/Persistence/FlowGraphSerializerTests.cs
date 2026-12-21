using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HereticalSolutions.FlowPipeline.Factories;
using NUnit.Framework;
using HereticalSolutions.FlowPipeline.Persistence;

namespace HereticalSolutions.FlowPipeline.Tests.Persistence
{
	[TestFixture]
	public class FlowGraphSerializerTests
	{
		private IFlowPipelineFactory factory;

		[SetUp]
		public void SetUp()
		{
			factory = new FlowPipelineFactory();
		}

		[Test]
		public void Serialize_EmptyGraph_ProducesValidDTO()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => node.Id.ToString("N"));

			Assert.IsNotNull(dto);
			Assert.IsNotNull(dto.Nodes);
			Assert.IsNotNull(dto.Edges);
			Assert.IsNotNull(dto.StageNames);
			Assert.IsNotNull(dto.PipelineStartId);
			Assert.IsNotNull(dto.PipelineFinishId);
			Assert.AreEqual(2, dto.Nodes.Length); // PipelineStart + PipelineFinish
		}

		[Test]
		public void Serialize_GraphWithStages_PreservesStageNames()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("Init");
			builder.AddStage("Load");
			builder.AddStage("Play");

			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => node.Id.ToString("N"));

			Assert.AreEqual(3, dto.StageNames.Length);
			Assert.Contains("Init", dto.StageNames);
			Assert.Contains("Load", dto.StageNames);
			Assert.Contains("Play", dto.StageNames);
		}

		[Test]
		public void Serialize_GraphWithOperations_PreservesOperationHints()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add(TestHelpers.TrackOp("op2", tracker));

			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => $"op_{node.Id:N}");

			// Find operation nodes (non-stage-boundary).
			var opNodes = new List<FlowNodeDTO>();
			foreach (var node in dto.Nodes)
			{
				if (!node.IsStageBoundary)
					opNodes.Add(node);
			}

			Assert.AreEqual(2, opNodes.Count);
			Assert.IsNotNull(opNodes[0].OperationHint);
			Assert.IsNotNull(opNodes[1].OperationHint);
		}

		[Test]
		public void RoundTrip_EmptyGraph_PreservesStructure()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => node.Id.ToString("N"));

			var restored = FlowGraphSerializer.Deserialize(
				dto,
				hint => (Func<CancellationToken, Task>)((ct) => Task.CompletedTask));

			Assert.AreEqual(graph.NodeCount, restored.NodeCount);
			Assert.AreEqual(graph.StageNames.Count, restored.StageNames.Count);
			Assert.AreEqual(graph.PipelineStart.Id, restored.PipelineStart.Id);
			Assert.AreEqual(graph.PipelineFinish.Id, restored.PipelineFinish.Id);
		}

		[Test]
		public void RoundTrip_GraphWithStages_PreservesStages()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("Init");
			builder.AddStage("Load");

			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => node.Id.ToString("N"));

			var restored = FlowGraphSerializer.Deserialize(
				dto,
				hint => (Func<CancellationToken, Task>)((ct) => Task.CompletedTask));

			Assert.AreEqual(2, restored.StageNames.Count);
			Assert.IsTrue(restored.TryGetStageStart("Init", out _));
			Assert.IsTrue(restored.TryGetStageFinish("Init", out _));
			Assert.IsTrue(restored.TryGetStageStart("Load", out _));
			Assert.IsTrue(restored.TryGetStageFinish("Load", out _));
		}

		[Test]
		public void RoundTrip_GraphWithEdges_PreservesEdges()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker))
				.Add(TestHelpers.TrackOp("op2", tracker));

			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => node.Id.ToString("N"));

			var restored = FlowGraphSerializer.Deserialize(
				dto,
				hint => (Func<CancellationToken, Task>)((ct) => Task.CompletedTask));

			// Verify edge count matches.
			int originalEdgeCount = 0;
			foreach (var node in graph.AllNodes)
			{
				originalEdgeCount += node.SequentialNext.Count;
				originalEdgeCount += node.ParallelNext.Count;
			}

			int restoredEdgeCount = 0;
			foreach (var node in restored.AllNodes)
			{
				restoredEdgeCount += node.SequentialNext.Count;
				restoredEdgeCount += node.ParallelNext.Count;
			}

			Assert.AreEqual(originalEdgeCount, restoredEdgeCount);
		}

		[Test]
		public void RoundTrip_NodeIds_ArePreserved()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			builder.AddStage("A");

			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => node.Id.ToString("N"));

			var restored = FlowGraphSerializer.Deserialize(
				dto,
				hint => (Func<CancellationToken, Task>)((ct) => Task.CompletedTask));

			// All node IDs should be preserved.
			foreach (var node in graph.AllNodes)
			{
				Assert.IsTrue(restored.TryGetNode(node.Id, out var found),
					$"Node {node.Id} not found in restored graph");
			}
		}

		[Test]
		public void RoundTrip_OperationRebinder_ReceivesHints()
		{
			var builder = factory.CreateBuilder<Func<CancellationToken, Task>>();
			var tracker = TestHelpers.CreateOrderTracker();

			builder.AtPipelineStart()
				.Add(TestHelpers.TrackOp("op1", tracker));

			var graph = builder.Build();

			var dto = FlowGraphSerializer.Serialize(
				graph,
				node => "my_hint");

			var receivedHints = new List<string>();

			var restored = FlowGraphSerializer.Deserialize(
				dto,
				hint =>
				{
					receivedHints.Add(hint);
					return (Func<CancellationToken, Task>)((ct) => Task.CompletedTask);
				});

			Assert.IsNotEmpty(receivedHints);
			Assert.Contains("my_hint", receivedHints);
		}
	}
}
