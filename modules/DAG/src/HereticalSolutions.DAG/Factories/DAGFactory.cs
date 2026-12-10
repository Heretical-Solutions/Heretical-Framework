using System.Collections.Generic;

namespace HereticalSolutions.DAG.Factories
{
	public class DAGFactory
	{
		public DAG<TContents> BuildDAG<TContents>()
		{
			return new DAG<TContents>(
				new List<IReadOnlyDAGNode<TContents>>());
		}

		public DAGNode<TContents> BuildDAGNode<TContents>(
			TContents contents)
		{
			return new DAGNode<TContents>(
				contents);
		}
	}
}
