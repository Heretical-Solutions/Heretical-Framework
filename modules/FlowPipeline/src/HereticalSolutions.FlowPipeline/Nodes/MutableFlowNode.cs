using System;
using System.Collections.Generic;

namespace HereticalSolutions.FlowPipeline
{
	/// <summary>
	/// Internal mutable node used by the builder. Never exposed publicly —
	/// the frozen <see cref="FlowGraph{TOperation}"/> wraps these in read-only
	/// interface references.
	/// </summary>
	internal class MutableFlowNode<TOperation>
	{
		public Guid Id;
		public TOperation Operation;
		public string Stage;           // null for non-stage nodes
		public bool IsStageBoundary;   // true for stage start/finish nodes
		public bool IsStageStart;      // true = start boundary, false = finish

		public List<MutableFlowNode<TOperation>> SequentialNext =
			new List<MutableFlowNode<TOperation>>();

		public List<MutableFlowNode<TOperation>> SequentialPrevious =
			new List<MutableFlowNode<TOperation>>();

		public List<MutableFlowNode<TOperation>> ParallelNext =
			new List<MutableFlowNode<TOperation>>();

		public List<MutableFlowNode<TOperation>> ParallelPrevious =
			new List<MutableFlowNode<TOperation>>();
	}
}
