using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// A single node in a flow pipeline graph, part of a frozen
	/// <see cref="IFlowGraph{TOperation}"/>.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by this node
	/// (e.g. <see cref="Func{CancellationToken, Task}"/> for async pipelines).
	/// </typeparam>
	/// <remarks>
	/// Nodes are created by <see cref="IFlowGraphBuilder{TOperation}"/> and are
	/// never constructed by user code. The interface is truly read-only — there
	/// is no mutable variant in the public API. The builder retains internal
	/// mutable nodes; this interface is only exposed on the frozen graph
	/// snapshot produced by <see cref="IFlowGraphBuilder{TOperation}.Build"/>.
	/// <para>
	/// Equality is reference-based: nodes are singletons within a graph.
	/// </para>
	/// </remarks>
	public interface IFlowNode<TOperation>
	{
		/// <summary>
		/// Stable unique identifier assigned at node creation.
		/// </summary>
		/// <remarks>
		/// Used for debugging, FSM transition naming, and persistence.
		/// Never reused within a graph.
		/// </remarks>
		Guid Id { get; }

		/// <summary>
		/// The unit of work this node wraps.
		/// </summary>
		/// <remarks>
		/// May be <c>default</c> for stage boundary nodes that carry no
		/// operation payload.
		/// </remarks>
		TOperation Operation { get; }

		/// <summary>
		/// Ordered successors on the same execution path.
		/// </summary>
		/// <remarks>
		/// Empty if this is a terminal node (e.g. the pipeline finish boundary).
		/// Sequential edges define the primary execution order within a path.
		/// </remarks>
		IReadOnlyList<IFlowNode<TOperation>> SequentialNext { get; }

		/// <summary>
		/// Ordered predecessors on the same execution path.
		/// </summary>
		/// <remarks>
		/// Empty if this is a branch head (e.g. the pipeline start boundary or
		/// the first node of a parallel branch).
		/// </remarks>
		IReadOnlyList<IFlowNode<TOperation>> SequentialPrevious { get; }

		/// <summary>
		/// Concurrent successors (fork targets).
		/// </summary>
		/// <remarks>
		/// Empty if this node does not fork. Each parallel successor starts a
		/// new concurrent branch that runs independently until a join point.
		/// </remarks>
		IReadOnlyList<IFlowNode<TOperation>> ParallelNext { get; }

		/// <summary>
		/// Concurrent predecessors (join sources).
		/// </summary>
		/// <remarks>
		/// Empty if this node is not a join point. A node with multiple
		/// parallel predecessors awaits all of them before executing.
		/// </remarks>
		IReadOnlyList<IFlowNode<TOperation>> ParallelPrevious { get; }
	}
}
