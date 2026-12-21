using System;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// The mutable construction API for a flow pipeline graph. Fluent,
	/// stage-centric. The only way to create nodes and edges.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by nodes in the graph.
	/// </typeparam>
	/// <remarks>
	/// <para>
	/// The builder uses a <b>cursor model</b>: position the cursor with one of
	/// the <c>At*/Before*/After*</c> methods, then insert operations at the
	/// cursor with <see cref="Add"/> or <see cref="AddParallel"/>. The cursor
	/// persists across insertions, so consecutive <see cref="Add"/> calls chain
	/// sequentially.
	/// </para>
	/// <para>
	/// The builder is not thread-safe. Construct graphs on one thread at setup;
	/// the frozen <see cref="IFlowGraph{TOperation}"/> produced by
	/// <see cref="Build"/> is then safe for concurrent reads.
	/// </para>
	/// </remarks>
	public interface IFlowGraphBuilder<TOperation>
	{
		#region Stage management

		/// <summary>
		/// Creates a new stage with start/finish boundary nodes, appended to
		/// the pipeline end (before the pipeline finish boundary).
		/// </summary>
		/// <param name="stageId">
		/// Case-sensitive stage identifier. Must be unique within this builder.
		/// </param>
		/// <returns>This builder, for chaining.</returns>
		/// <exception cref="ArgumentException">
		/// Thrown if <paramref name="stageId"/> is null, empty, or already
		/// registered.
		/// </exception>
		IFlowGraphBuilder<TOperation> AddStage(string stageId);

		/// <summary>
		/// Creates a new stage positioned after an existing stage.
		/// </summary>
		/// <param name="stageId">The new stage's identifier.</param>
		/// <param name="predecessorStageId">
		/// The identifier of the stage after which to insert.
		/// </param>
		/// <returns>This builder, for chaining.</returns>
		/// <exception cref="ArgumentException">
		/// Thrown if <paramref name="stageId"/> is already registered or
		/// <paramref name="predecessorStageId"/> does not exist.
		/// </exception>
		IFlowGraphBuilder<TOperation> AddStageAfter(
			string stageId,
			string predecessorStageId);

		/// <summary>
		/// Creates a new stage positioned before an existing stage.
		/// </summary>
		/// <param name="stageId">The new stage's identifier.</param>
		/// <param name="successorStageId">
		/// The identifier of the stage before which to insert.
		/// </param>
		/// <returns>This builder, for chaining.</returns>
		/// <exception cref="ArgumentException">
		/// Thrown if <paramref name="stageId"/> is already registered or
		/// <paramref name="successorStageId"/> does not exist.
		/// </exception>
		IFlowGraphBuilder<TOperation> AddStageBefore(
			string stageId,
			string successorStageId);

		/// <summary>
		/// Checks whether a stage with the given identifier exists.
		/// </summary>
		/// <param name="stageId">The case-sensitive stage identifier.</param>
		/// <returns><c>true</c> if the stage exists.</returns>
		bool HasStage(string stageId);

		#endregion

		#region Cursor positioning (stage-centric)

		/// <summary>
		/// Moves the insertion cursor to immediately after the stage's start
		/// boundary. Operations added here run first within the stage.
		/// </summary>
		/// <param name="stageId">The case-sensitive stage identifier.</param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> AtStageStart(string stageId);

		/// <summary>
		/// Moves the insertion cursor to immediately before the stage's finish
		/// boundary. Operations added here run last within the stage.
		/// </summary>
		/// <param name="stageId">The case-sensitive stage identifier.</param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> AtStageEnd(string stageId);

		/// <summary>
		/// Moves the insertion cursor to the gap between the previous stage's
		/// finish boundary and this stage's start boundary. Operations added
		/// here run before the stage begins.
		/// </summary>
		/// <param name="stageId">The case-sensitive stage identifier.</param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> BeforeStage(string stageId);

		/// <summary>
		/// Moves the insertion cursor to the gap between this stage's finish
		/// boundary and the next stage's start boundary. Operations added here
		/// run after the stage completes.
		/// </summary>
		/// <param name="stageId">The case-sensitive stage identifier.</param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> AfterStage(string stageId);

		/// <summary>
		/// Moves the insertion cursor to immediately after the pipeline start
		/// boundary. Operations added here run first in the pipeline.
		/// </summary>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> AtPipelineStart();

		/// <summary>
		/// Moves the insertion cursor to immediately before the pipeline finish
		/// boundary. Operations added here run last in the pipeline.
		/// </summary>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> AtPipelineEnd();

		#endregion

		#region Cursor positioning (node-centric)

		/// <summary>
		/// Moves the insertion cursor to immediately after the specified node.
		/// </summary>
		/// <param name="nodeId">
		/// The <see cref="IFlowNode{TOperation}.Id"/> of the target node.
		/// </param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> AfterNode(Guid nodeId);

		/// <summary>
		/// Moves the insertion cursor to immediately before the specified node.
		/// </summary>
		/// <param name="nodeId">
		/// The <see cref="IFlowNode{TOperation}.Id"/> of the target node.
		/// </param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> BeforeNode(Guid nodeId);

		#endregion

		#region Operation insertion (at cursor)

		/// <summary>
		/// Inserts a sequential operation at the current cursor position.
		/// The operation is linked into the sequential chain at the cursor.
		/// </summary>
		/// <param name="operation">The operation to insert.</param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> Add(TOperation operation);

		/// <summary>
		/// Inserts multiple operations as parallel branches at the current
		/// cursor position (fork). Each operation starts a new concurrent
		/// branch. Call <see cref="Join"/> to merge the branches back.
		/// </summary>
		/// <param name="operations">The operations to run in parallel.</param>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> AddParallel(
			params TOperation[] operations);

		/// <summary>
		/// Joins all open parallel branches at the current cursor position
		/// back into the main sequential flow. The join node awaits all
		/// predecessor branches before executing.
		/// </summary>
		/// <returns>This builder, for chaining.</returns>
		IFlowGraphBuilder<TOperation> Join();

		#endregion

		#region Terminal

		/// <summary>
		/// Validates the graph and produces an immutable
		/// <see cref="IFlowGraph{TOperation}"/> snapshot.
		/// </summary>
		/// <returns>The frozen, read-only graph.</returns>
		/// <exception cref="InvalidOperationException">
		/// Thrown if the graph fails validation (cycles, unreachable nodes,
		/// missing start-to-finish path, etc.).
		/// </exception>
		IFlowGraph<TOperation> Build();

		#endregion
	}
}
