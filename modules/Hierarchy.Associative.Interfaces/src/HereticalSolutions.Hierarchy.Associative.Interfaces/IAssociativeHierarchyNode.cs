using HereticalSolutions.Repositories;

namespace HereticalSolutions.Hierarchy.Associative
{
	public interface IAssociativeHierarchyNode<TKey, TContents>
		: IReadOnlyAssociativeHierarchyNode<TKey, TContents>
	{
		// First I thought that changing Key may be supe dangerous, but then the TryMoveFolder
		// method implementation in VFS required the node to change its name before being
		// attached to the new parent so this is actually needed
		new TKey Key { get; set; }

		new TContents Contents { get; set; }

		new IRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>> Children { get; }

		void SetParent(
			IReadOnlyAssociativeHierarchyNode<TKey, TContents> parent,
			bool addToParentsChildren = true);

		void RemoveParent(
			bool removeFromParentsChildren = true);

		void AddChild(
			IReadOnlyAssociativeHierarchyNode<TKey, TContents> child,
			bool setAsChildsParent = true);

		void RemoveChild(

			// IReadOnlyAssociativeHierarchyNode<TKey, TContents> child,
			TKey childKey,
			bool removeFromChildsParent = true);

		void RemoveAllChildren(
			bool removeFromChildrensParent = true);
	}
}
