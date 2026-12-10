using System.Collections.Generic;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.Hierarchy.Associative
{
	public class AssociativeHierarchyNode<TKey, TContents>
		: IAssociativeHierarchyNode<TKey, TContents>,
		  ICleanuppable
	{
		private readonly IRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>> children;

		private IReadOnlyAssociativeHierarchyNode<TKey, TContents> parent;

		private TKey key;

		private TContents contents;

		public AssociativeHierarchyNode(
			IRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>> children,
			TKey key)
		{
			this.children = children;

			parent = null;

			this.key = key;

			contents = default;
		}

		#region IAssociativeHierarchyNode

		#region IReadOnlyAssociativeHierarchyNode

		public TKey Key
		{
			get => key;
			set
			{
				if (parent != null)
				{
					throw new System.InvalidOperationException(
						"Cannot change the key of a node that has a parent. " +
						"Please remove the node from its parent first.");
				}

				key = value;
			}

			// Commenting this out because I have a feeling it will be SOO prone to errors
			// set
			// {
			// var previousKey = key;
			//
			// key = value;
			//
			// if (parent != null
			// && parent is IAssociativeHierarchyNode<TKey, TContents>
			// associativeParent)
			// {
			// if (associativeParent
			// .Children
			// .TryGet(
			// previousKey,
			// out IReadOnlyAssociativeHierarchyNode<TKey, TContents>
			// previousChild)
			// && previousChild == this)
			// {
			// associativeParent.Children.TryRemove(
			// previousKey);
			// }
			//
			// associativeParent.Children.TryAdd(
			// key,
			// this);
			// }
			// }
		}

		public TContents Contents
		{
			get => contents;
			set => contents = value;
		}

		public bool IsRoot { get => parent == null; }

		public bool IsLeaf { get => children.Count == 0; }

		public IReadOnlyAssociativeHierarchyNode<TKey, TContents> Parent
		{
			get => parent;
		}

		public int ChildCount { get => children.Count; }

		/// <inheritdoc/>
		IReadOnlyRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>>
			IReadOnlyAssociativeHierarchyNode<TKey, TContents>.Children
		{
			get => children;
		}

		/// <inheritdoc/>
		IRepository<TKey, IReadOnlyAssociativeHierarchyNode<TKey, TContents>>
			IAssociativeHierarchyNode<TKey, TContents>.Children
		{
			get => children;
		}

		#endregion

		public void SetParent(
			IReadOnlyAssociativeHierarchyNode<TKey, TContents> parent,
			bool addToParentsChildren = true)
		{
			if (this.parent != null)
			{
				((IAssociativeHierarchyNode<TKey, TContents>)this.parent)?.RemoveChild(

					// this,
					Key,
					false);
			}

			this.parent = parent;

			if (addToParentsChildren)
			{
				((IAssociativeHierarchyNode<TKey, TContents>)parent)?.AddChild(
					this,
					false);
			}
		}

		public void RemoveParent(
			bool removeFromParentsChildren = true)
		{
			if (removeFromParentsChildren)
			{
				((IAssociativeHierarchyNode<TKey, TContents>)parent)?.RemoveChild(

					// this,
					Key,
					false);
			}

			parent = null;
		}

		public void AddChild(
			IReadOnlyAssociativeHierarchyNode<TKey, TContents> child,
			bool setAsChildsParent = true)
		{
			if (children.Has(child.Key))
			{
				return;
			}

			children.Add(
				child.Key,
				child);

			if (setAsChildsParent)
			{
				((IAssociativeHierarchyNode<TKey, TContents>)child)?.SetParent(
					this,
					false);
			}
		}

		public void RemoveChild(

			// IReadOnlyAssociativeHierarchyNode<TKey, TContents> child,
			TKey childKey,
			bool removeFromChildsParent = true)
		{
			// if (!children.Has(child.Key))
			if (!children.Has(childKey))
			{
				return;
			}

			if (removeFromChildsParent)
			{
				// ((IAssociativeHierarchyNode<TKey, TContents>)child)?.RemoveParent(
				// false);
				if (children.TryGet(
					childKey,
					out IReadOnlyAssociativeHierarchyNode<TKey, TContents> child))
				{
					((IAssociativeHierarchyNode<TKey, TContents>)child)?.RemoveParent(
						false);
				}
			}

			// children.Remove(child.Key);
			children.Remove(childKey);
		}

		public void RemoveAllChildren(
			bool removeFromChildrensParent = true)
		{
			if (removeFromChildrensParent)
			{
				foreach (var child in children.Values)
				{
					((IAssociativeHierarchyNode<TKey, TContents>)child)?.RemoveParent(
						false);
				}
			}

			children.Clear();
		}

		#endregion

		#region ICleanUppable

		public void Cleanup()
		{
			RemoveAllChildren();

			RemoveParent();

			parent = null;

			contents = default;

			children.Clear();
		}

		#endregion
	}
}
