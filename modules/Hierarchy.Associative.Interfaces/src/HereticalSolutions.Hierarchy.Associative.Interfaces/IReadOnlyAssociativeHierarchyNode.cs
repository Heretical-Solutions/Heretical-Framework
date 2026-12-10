using System.Collections.Generic;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.Hierarchy.Associative
{
	public interface IReadOnlyAssociativeHierarchyNode<TKey, TContents>
	{
		TKey Key { get; }

		TContents Contents { get; }

		bool IsRoot { get; }

		bool IsLeaf { get; }

		IReadOnlyAssociativeHierarchyNode<TKey, TContents> Parent { get; }

		IReadOnlyRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>> Children { get; }
	}
}
