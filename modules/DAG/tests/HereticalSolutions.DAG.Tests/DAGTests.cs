using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.DAG.Factories;

using NUnit.Framework;

namespace HereticalSolutions.DAG.Tests
{
	[TestFixture]
	public class DAGTests
	{
		[Test]
		public void NewNode_IsRootAndLeaf()
		{
			var node = new DAGNode<string>("root");

			Assert.AreEqual("root", node.Contents);
			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
			Assert.AreEqual(0, node.ChildCount);
			Assert.AreEqual(0, node.ParentCount);
		}

		[Test]
		public void AddChild_MaintainsReciprocalLinksAndAvoidsDuplicates()
		{
			var parent = new DAGNode<string>("parent");
			var child = new DAGNode<string>("child");

			parent.AddChild(child);
			parent.AddChild(child);

			Assert.IsTrue(parent.HasChild(child));
			Assert.IsTrue(child.HasParent(parent));
			Assert.AreEqual(1, parent.ChildCount);
			Assert.AreEqual(1, child.ParentCount);
		}

		[Test]
		public void AddParent_MaintainsReciprocalLinks()
		{
			var parent = new DAGNode<string>("parent");
			var child = new DAGNode<string>("child");

			child.AddParent(parent);

			Assert.IsTrue(child.HasParent(parent));
			Assert.IsTrue(parent.HasChild(child));
		}

		[Test]
		public void RemoveChildAndParent_RemovesBothSides()
		{
			var parent = new DAGNode<string>("parent");
			var child = new DAGNode<string>("child");
			parent.AddChild(child);

			parent.RemoveChild(child);
			Assert.IsFalse(parent.HasChild(child));
			Assert.IsFalse(child.HasParent(parent));

			child.AddParent(parent);
			child.RemoveParent(parent);
			Assert.IsFalse(parent.HasChild(child));
			Assert.IsFalse(child.HasParent(parent));
		}

		[Test]
		public void AddNode_UsesContentsAndAvoidsDuplicateExistingNode()
		{
			var graph = new DAG<string>(new List<IReadOnlyDAGNode<string>>());
			var created = graph.AddNode("node");
			graph.AddNode(created);

			Assert.AreEqual("node", created.Contents);
			Assert.AreEqual(1, graph.NodeCount);
			Assert.AreSame(created, graph.Nodes.Single());
		}

		[Test]
		public void AddEdge_LinksNodesAndRootsLeavesAreComputed()
		{
			var graph = new DAG<string>(new List<IReadOnlyDAGNode<string>>());
			var root = graph.AddNode("root");
			var leaf = graph.AddNode("leaf");

			Assert.IsTrue(graph.AddEdge(root, leaf));

			Assert.IsTrue(root.HasChild(leaf));
			Assert.IsTrue(leaf.HasParent(root));
			Assert.AreSame(root, graph.GetRootNodes().Single());
			Assert.AreSame(leaf, graph.GetLeafNodes().Single());
		}

		[Test]
		public void IsReachable_HandlesIdentityPathsAndDisconnectedNodes()
		{
			var graph = new DAG<string>(new List<IReadOnlyDAGNode<string>>());
			var a = graph.AddNode("a");
			var b = graph.AddNode("b");
			var c = graph.AddNode("c");
			var disconnected = graph.AddNode("disconnected");
			graph.AddEdge(a, b);
			graph.AddEdge(b, c);

			Assert.IsTrue(graph.IsReachable(a, a));
			Assert.IsTrue(graph.IsReachable(a, c));
			Assert.IsFalse(graph.IsReachable(c, a));
			Assert.IsFalse(graph.IsReachable(a, disconnected));
		}

		[Test]
		public void CycleEdge_IsRejectedWithoutMutatingGraph()
		{
			var graph = new DAG<string>(new List<IReadOnlyDAGNode<string>>());
			var a = graph.AddNode("a");
			var b = graph.AddNode("b");
			graph.AddEdge(a, b);

			Assert.IsTrue(graph.WouldCreateCycle(b, a));
			Assert.IsTrue(graph.WouldCreateCycle(a, a));
			Assert.IsFalse(graph.AddEdge(b, a));
			Assert.IsFalse(graph.AddEdge(a, a));
			Assert.IsFalse(a.HasParent(b));
			Assert.IsFalse(b.HasChild(a));
		}

		[Test]
		public void TopologicalSort_PlacesParentsBeforeChildren()
		{
			var graph = new DAG<string>(new List<IReadOnlyDAGNode<string>>());
			var a = graph.AddNode("a");
			var b = graph.AddNode("b");
			var c = graph.AddNode("c");
			var d = graph.AddNode("d");
			graph.AddEdge(a, b);
			graph.AddEdge(a, c);
			graph.AddEdge(b, d);
			graph.AddEdge(c, d);

			var sorted = graph.TopologicalSort().ToList();

			Assert.AreEqual(4, sorted.Count);
			Assert.Less(sorted.IndexOf(a), sorted.IndexOf(b));
			Assert.Less(sorted.IndexOf(a), sorted.IndexOf(c));
			Assert.Less(sorted.IndexOf(b), sorted.IndexOf(d));
			Assert.Less(sorted.IndexOf(c), sorted.IndexOf(d));
		}

		[Test]
		public void RemoveNode_RemovesAllConnections()
		{
			var graph = new DAG<string>(new List<IReadOnlyDAGNode<string>>());
			var parent = graph.AddNode("parent");
			var middle = graph.AddNode("middle");
			var child = graph.AddNode("child");
			graph.AddEdge(parent, middle);
			graph.AddEdge(middle, child);

			graph.RemoveNode(middle);

			Assert.AreEqual(2, graph.NodeCount);
			Assert.IsFalse(parent.HasChild(middle));
			Assert.IsFalse(child.HasParent(middle));
		}

		[Test]
		public void Factory_BuildsEmptyGraphAndIndependentNodes()
		{
			var factory = new DAGFactory();

			var graph = factory.BuildDAG<int>();
			var node = factory.BuildDAGNode(42);

			Assert.AreEqual(0, graph.NodeCount);
			Assert.AreEqual(42, node.Contents);
			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
		}
	}
}
