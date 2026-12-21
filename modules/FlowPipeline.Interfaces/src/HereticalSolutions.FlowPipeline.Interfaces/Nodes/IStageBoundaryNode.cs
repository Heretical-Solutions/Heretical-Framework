namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// A stage boundary node — either the start or finish boundary of a named
	/// stage in the pipeline.
	/// </summary>
	/// <typeparam name="TOperation">
	/// The type of the operation payload carried by this node.
	/// </typeparam>
	/// <remarks>
	/// Every stage has exactly two boundary nodes: a start boundary
	/// (<see cref="IsStart"/> = <c>true</c>) and a finish boundary
	/// (<see cref="IsStart"/> = <c>false</c>). Operations inserted
	/// "at stage start" go immediately after the start boundary; operations
	/// inserted "at stage end" go immediately before the finish boundary.
	/// <para>
	/// The pipeline itself has an implicit start/finish boundary pair
	/// (<see cref="IFlowGraph{TOperation}.PipelineStart"/> and
	/// <see cref="IFlowGraph{TOperation}.PipelineFinish"/>) that bracket the
	/// entire graph.
	/// </para>
	/// </remarks>
	public interface IStageBoundaryNode<TOperation>
		: IFlowNode<TOperation>
	{
		/// <summary>
		/// The stage identifier (case-sensitive string).
		/// </summary>
		/// <remarks>
		/// Shared by the start and finish boundary nodes of the same stage.
		/// Unique within a graph — no two stages share the same identifier.
		/// </remarks>
		string Stage { get; }

		/// <summary>
		/// Whether this is the stage's start boundary.
		/// </summary>
		/// <remarks>
		/// <c>true</c> for the start boundary, <c>false</c> for the finish
		/// boundary. Operations inserted at "stage start" go immediately after
		/// this node; operations inserted at "stage end" go immediately before
		/// the finish counterpart.
		/// </remarks>
		bool IsStart { get; }
	}
}
