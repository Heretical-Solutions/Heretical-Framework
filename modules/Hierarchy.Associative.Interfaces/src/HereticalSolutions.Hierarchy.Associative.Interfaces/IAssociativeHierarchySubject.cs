namespace HereticalSolutions.Hierarchy.Associative
{
	public interface IAssociativeHierarchySubject<TKey, TValue>
	{
		IAssociativeHierarchyNode<TKey, TValue> HierarchyNode { get; }
	}
}
