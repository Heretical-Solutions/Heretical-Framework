using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.Hierarchy;
using HereticalSolutions.Hierarchy.Factories;
using HereticalSolutions.Hierarchy.Associative;
using HereticalSolutions.Hierarchy.Associative.Factories;

namespace HereticalSolutions.Hierarchy.Tests
{
	[TestFixture]
	public class HierarchyNodeTests
	{
		private static HierarchyNode<string> NewNode(string contents)
		{
			return new HierarchyNode<string>(
				new List<IReadOnlyHierarchyNode<string>>())
			{
				Contents = contents
			};
		}

		private static AssociativeHierarchyFactory NewAssociativeFactory()
		{
			return new AssociativeHierarchyFactory(
				new RepositoryFactory(null));
		}

		private static AssociativeHierarchyNode<string, string> NewAssociativeNode(
			AssociativeHierarchyFactory factory,
			string key,
			string contents)
		{
			return factory.BuildAssociativeHierarchyNode<string, string>(
				key,
				contents);
		}

		private static IReadOnlyRepository<string, IReadOnlyAssociativeHierarchyNode<string, string>>
			AssociativeChildren(AssociativeHierarchyNode<string, string> node)
		{
			return ((IReadOnlyAssociativeHierarchyNode<string, string>)node).Children;
		}

		#region Plain node - basic surface

		[Test]
		public void Contents_GetSet_RoundTrips()
		{
			var node = NewNode("A");

			Assert.AreEqual("A", node.Contents);

			node.Contents = "B";

			Assert.AreEqual("B", node.Contents);
		}

		[Test]
		public void NewNode_IsRootAndLeaf()
		{
			var node = NewNode("A");

			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
			Assert.IsNull(node.Parent);
			Assert.AreEqual(0, node.ChildCount);
		}

		[Test]
		public void IsRoot_And_IsLeaf_Transition()
		{
			var parent = NewNode("P");
			var child = NewNode("C");

			parent.AddChild(child);

			Assert.IsTrue(parent.IsRoot);
			Assert.IsFalse(parent.IsLeaf);
			Assert.IsFalse(child.IsRoot);
			Assert.IsTrue(child.IsLeaf);
			Assert.AreEqual(1, parent.ChildCount);
		}

		[Test]
		public void Children_ReflectsAddedChildren()
		{
			var parent = NewNode("P");
			var first = NewNode("A");
			var second = NewNode("B");

			parent.AddChild(first);
			parent.AddChild(second);

			Assert.That(
				parent.Children,
				Is.EquivalentTo(new IReadOnlyHierarchyNode<string>[] { first, second }));
		}

		#endregion

		#region Plain node - AddChild

		[Test]
		public void AddChild_LinksCounterpart()
		{
			var parent = NewNode("P");
			var child = NewNode("C");

			parent.AddChild(child);

			Assert.AreEqual(1, parent.ChildCount);
			Assert.That(child.Parent, Is.SameAs(parent));
			Assert.IsFalse(child.IsRoot);
		}

		[Test]
		public void AddChild_Duplicate_IsSilentNoOp()
		{
			var parent = NewNode("P");
			var child = NewNode("C");

			parent.AddChild(child);
			Assert.DoesNotThrow(() => parent.AddChild(child));

			Assert.AreEqual(1, parent.ChildCount);
		}

		[Test]
		public void AddChild_SetAsChildsParentFalse_DoesNotSetParent()
		{
			var parent = NewNode("P");
			var child = NewNode("C");

			parent.AddChild(child, false);

			Assert.AreEqual(1, parent.ChildCount);
			Assert.IsNull(child.Parent);
			Assert.IsTrue(child.IsRoot);
		}

		[Test]
		public void AddChild_NullChild_DoesNotThrow()
		{
			var parent = NewNode("P");

			Assert.DoesNotThrow(() => parent.AddChild(null));

			Assert.AreEqual(1, parent.ChildCount);
		}

		[Test]
		public void AddChild_ForeignImplementation_ThrowsInvalidCast_AfterAddingChild()
		{
			var parent = NewNode("P");

			IReadOnlyHierarchyNode<string> foreign = new ForeignNode();

			Assert.Throws<InvalidCastException>(() => parent.AddChild(foreign));

			Assert.AreEqual(1, parent.ChildCount);
			CollectionAssert.Contains(parent.Children, foreign);
		}

		#endregion

		#region Plain node - RemoveChild

		[Test]
		public void RemoveChild_RemovesAndClearsCounterpartParent()
		{
			var parent = NewNode("P");
			var child = NewNode("C");

			parent.AddChild(child);
			parent.RemoveChild(child);

			Assert.AreEqual(0, parent.ChildCount);
			Assert.IsNull(child.Parent);
			Assert.IsTrue(child.IsRoot);
		}

		[Test]
		public void RemoveChild_AbsentChild_IsSilent()
		{
			var parent = NewNode("P");
			var stranger = NewNode("S");

			Assert.DoesNotThrow(() => parent.RemoveChild(stranger));

			Assert.AreEqual(0, parent.ChildCount);
		}

		[Test]
		public void RemoveChild_RemoveFromChildsParentFalse_KeepsCounterpartParent()
		{
			var parent = NewNode("P");
			var child = NewNode("C");

			parent.AddChild(child);
			parent.RemoveChild(child, false);

			Assert.AreEqual(0, parent.ChildCount);
			Assert.That(child.Parent, Is.SameAs(parent));
		}

		#endregion

		#region Plain node - SetParent / RemoveParent / reparent

		[Test]
		public void SetParent_LinksBothDirections()
		{
			var parent = NewNode("P");
			var node = NewNode("N");

			node.SetParent(parent);

			Assert.That(node.Parent, Is.SameAs(parent));
			Assert.AreEqual(1, parent.ChildCount);
			Assert.IsFalse(node.IsRoot);
		}

		[Test]
		public void SetParent_AddToParentsChildrenFalse_OnlySetsOwnParent()
		{
			var parent = NewNode("P");
			var node = NewNode("N");

			node.SetParent(parent, false);

			Assert.That(node.Parent, Is.SameAs(parent));
			Assert.AreEqual(0, parent.ChildCount);
			Assert.IsFalse(node.IsRoot);
		}

		[Test]
		public void SetParent_Reparent_RemovesFromOldParent()
		{
			var oldParent = NewNode("old");
			var newParent = NewNode("new");
			var node = NewNode("N");

			oldParent.AddChild(node);
			node.SetParent(newParent);

			Assert.AreEqual(0, oldParent.ChildCount);
			Assert.AreEqual(1, newParent.ChildCount);
			Assert.That(node.Parent, Is.SameAs(newParent));
		}

		[Test]
		public void SetParent_NullParent_DoesNotThrow()
		{
			var node = NewNode("N");

			Assert.DoesNotThrow(() => node.SetParent(null));

			Assert.IsNull(node.Parent);
			Assert.IsTrue(node.IsRoot);
		}

		[Test]
		public void SetParent_ForeignImplementation_ThrowsInvalidCast_AfterSettingParent()
		{
			var node = NewNode("N");

			IReadOnlyHierarchyNode<string> foreign = new ForeignNode();

			Assert.Throws<InvalidCastException>(() => node.SetParent(foreign));

			Assert.That(node.Parent, Is.SameAs(foreign));
		}

		[Test]
		public void RemoveParent_RemovesFromParentsChildren()
		{
			var parent = NewNode("P");
			var node = NewNode("N");

			parent.AddChild(node);
			node.RemoveParent();

			Assert.IsTrue(node.IsRoot);
			Assert.IsNull(node.Parent);
			Assert.AreEqual(0, parent.ChildCount);
		}

		[Test]
		public void RemoveParent_RemoveFromParentsChildrenFalse_KeepsParentsChild()
		{
			var parent = NewNode("P");
			var node = NewNode("N");

			parent.AddChild(node);
			node.RemoveParent(false);

			Assert.IsTrue(node.IsRoot);
			Assert.AreEqual(1, parent.ChildCount);
		}

		#endregion

		#region Plain node - RemoveAllChildren / Cleanup

		[Test]
		public void RemoveAllChildren_ClearsAndOrphansChildren()
		{
			var parent = NewNode("P");
			var first = NewNode("A");
			var second = NewNode("B");

			parent.AddChild(first);
			parent.AddChild(second);

			parent.RemoveAllChildren();

			Assert.AreEqual(0, parent.ChildCount);
			Assert.IsTrue(parent.IsLeaf);
			Assert.IsNull(first.Parent);
			Assert.IsNull(second.Parent);
		}

		[Test]
		public void RemoveAllChildren_RemoveFromChildrensParentFalse_KeepsChildrenParents()
		{
			var parent = NewNode("P");
			var first = NewNode("A");
			var second = NewNode("B");

			parent.AddChild(first);
			parent.AddChild(second);

			parent.RemoveAllChildren(false);

			Assert.AreEqual(0, parent.ChildCount);
			Assert.That(first.Parent, Is.SameAs(parent));
			Assert.That(second.Parent, Is.SameAs(parent));
		}

		[Test]
		public void Cleanup_ClearsNodeAndCounterparts()
		{
			var grandparent = NewNode("GP");
			var node = NewNode("N");
			var first = NewNode("A");
			var second = NewNode("B");

			grandparent.AddChild(node);
			node.AddChild(first);
			node.AddChild(second);

			node.Cleanup();

			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
			Assert.AreEqual(0, node.ChildCount);
			Assert.IsNull(node.Parent);
			Assert.IsNull(node.Contents);

			Assert.IsNull(first.Parent);
			Assert.IsNull(second.Parent);

			Assert.AreEqual(0, grandparent.ChildCount);
			Assert.IsTrue(grandparent.IsLeaf);
		}

		#endregion

		#region Plain node - factory and subject

		[Test]
		public void HierarchyFactory_BuildHierarchyNode_YieldsEmptyNode()
		{
			var factory = new HierarchyFactory();

			var node = factory.BuildHierarchyNode<string>();

			Assert.IsNotNull(node);
			Assert.AreEqual(0, node.ChildCount);
			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
			Assert.IsNull(node.Contents);
		}

		[Test]
		public void HierarchyFactory_BuildHierarchyNodeWithContents_SetsContents()
		{
			var factory = new HierarchyFactory();

			var node = factory.BuildHierarchyNode<string>("hello");

			Assert.AreEqual("hello", node.Contents);
			Assert.AreEqual(0, node.ChildCount);
			Assert.IsTrue(node.IsLeaf);
		}

		[Test]
		public void HierarchySubject_PropertyRoundTrips()
		{
			var node = NewNode("N");

			IHierarchySubject<string> subject = new PlainSubject
			{
				HierarchyNode = node
			};

			Assert.That(subject.HierarchyNode, Is.SameAs(node));
		}

		#endregion

		#region Associative node - Key / Contents

		[Test]
		public void Associative_Contents_GetSet_RoundTrips()
		{
			var factory = NewAssociativeFactory();

			var node = NewAssociativeNode(factory, "k", "A");

			Assert.AreEqual("A", node.Contents);

			node.Contents = "B";

			Assert.AreEqual("B", node.Contents);
		}

		[Test]
		public void Associative_Key_Setter_WithoutParent_Succeeds()
		{
			var factory = NewAssociativeFactory();

			var node = NewAssociativeNode(factory, "k", "A");

			node.Key = "k2";

			Assert.AreEqual("k2", node.Key);
		}

		[Test]
		public void Associative_Key_Setter_WithParent_ThrowsInvalidOperation()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "parent", "P");
			var child = NewAssociativeNode(factory, "child", "C");

			parent.AddChild(child);

			var exception = Assert.Throws<InvalidOperationException>(
				() => child.Key = "other");

			Assert.AreEqual(
				"Cannot change the key of a node that has a parent. " +
				"Please remove the node from its parent first.",
				exception.Message);
		}

		[Test]
		public void Associative_Key_Change_AfterRemoveParent_Succeeds()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "parent", "P");
			var child = NewAssociativeNode(factory, "child", "C");

			parent.AddChild(child);

			Assert.Throws<InvalidOperationException>(() => child.Key = "other");

			child.RemoveParent();

			Assert.DoesNotThrow(() => child.Key = "other");
			Assert.AreEqual("other", child.Key);
		}

		[Test]
		public void Associative_IsRoot_And_IsLeaf_Transition()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "p", "P");
			var child = NewAssociativeNode(factory, "c", "C");

			Assert.IsTrue(parent.IsRoot);
			Assert.IsTrue(parent.IsLeaf);

			parent.AddChild(child);

			Assert.IsTrue(parent.IsRoot);
			Assert.IsFalse(parent.IsLeaf);
			Assert.IsFalse(child.IsRoot);
			Assert.IsTrue(child.IsLeaf);
			Assert.AreEqual(1, parent.ChildCount);
		}

		#endregion

		#region Associative node - AddChild / RemoveChild

		[Test]
		public void Associative_AddChild_KeyedOnChildKey_LinksAndRegisters()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");
			var child = NewAssociativeNode(factory, "child", "C");

			parent.AddChild(child);

			Assert.AreEqual(1, parent.ChildCount);
			Assert.That(child.Parent, Is.SameAs(parent));

			var children = AssociativeChildren(parent);

			Assert.IsTrue(children.Has("child"));
			Assert.That(children.Get("child"), Is.SameAs(child));
		}

		[Test]
		public void Associative_AddChild_DuplicateKey_IsSilentNoOp()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");
			var first = NewAssociativeNode(factory, "dup", "1");
			var second = NewAssociativeNode(factory, "dup", "2");

			parent.AddChild(first);
			Assert.DoesNotThrow(() => parent.AddChild(second));

			Assert.AreEqual(1, parent.ChildCount);
			Assert.IsNull(second.Parent);
			Assert.That(AssociativeChildren(parent).Get("dup"), Is.SameAs(first));
		}

		[Test]
		public void Associative_RemoveChild_ByKey_RemovesAndOrphans()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");
			var child = NewAssociativeNode(factory, "child", "C");

			parent.AddChild(child);
			parent.RemoveChild("child");

			Assert.AreEqual(0, parent.ChildCount);
			Assert.IsNull(child.Parent);
			Assert.IsFalse(AssociativeChildren(parent).Has("child"));
		}

		[Test]
		public void Associative_RemoveChild_AbsentKey_IsSilent()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");

			Assert.DoesNotThrow(() => parent.RemoveChild("missing"));

			Assert.AreEqual(0, parent.ChildCount);
		}

		[Test]
		public void Associative_RemoveChild_RemoveFromChildsParentFalse_KeepsCounterpartParent()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");
			var child = NewAssociativeNode(factory, "child", "C");

			parent.AddChild(child);
			parent.RemoveChild("child", false);

			Assert.AreEqual(0, parent.ChildCount);
			Assert.That(child.Parent, Is.SameAs(parent));
		}

		#endregion

		#region Associative node - SetParent / RemoveParent

		[Test]
		public void Associative_SetParent_AddToParentsChildrenFalse_OnlySetsOwnParent()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "p", "P");
			var node = NewAssociativeNode(factory, "n", "N");

			node.SetParent(parent, false);

			Assert.That(node.Parent, Is.SameAs(parent));
			Assert.AreEqual(0, parent.ChildCount);
			Assert.IsFalse(node.IsRoot);
		}

		[Test]
		public void Associative_SetParent_Reparent_RemovesFromOldParentByKey()
		{
			var factory = NewAssociativeFactory();

			var oldParent = NewAssociativeNode(factory, "old", "O");
			var newParent = NewAssociativeNode(factory, "new", "N");
			var node = NewAssociativeNode(factory, "node", "X");

			oldParent.AddChild(node);
			node.SetParent(newParent);

			Assert.AreEqual(0, oldParent.ChildCount);
			Assert.AreEqual(1, newParent.ChildCount);
			Assert.That(node.Parent, Is.SameAs(newParent));
			Assert.IsTrue(AssociativeChildren(newParent).Has("node"));
		}

		[Test]
		public void Associative_RemoveParent_RemovesFromParentsChildrenByKey()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "p", "P");
			var node = NewAssociativeNode(factory, "n", "N");

			parent.AddChild(node);
			node.RemoveParent();

			Assert.IsTrue(node.IsRoot);
			Assert.IsNull(node.Parent);
			Assert.AreEqual(0, parent.ChildCount);
		}

		#endregion

		#region Associative node - RemoveAllChildren / Cleanup / Children

		[Test]
		public void Associative_RemoveAllChildren_ClearsAndOrphans()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "parent", "P");
			var first = NewAssociativeNode(factory, "a", "A");
			var second = NewAssociativeNode(factory, "b", "B");

			parent.AddChild(first);
			parent.AddChild(second);

			parent.RemoveAllChildren();

			Assert.AreEqual(0, parent.ChildCount);
			Assert.IsTrue(parent.IsLeaf);
			Assert.IsNull(first.Parent);
			Assert.IsNull(second.Parent);
		}

		[Test]
		public void Associative_Cleanup_ClearsNodeAndCounterparts()
		{
			var factory = NewAssociativeFactory();

			var grandparent = NewAssociativeNode(factory, "gp", "GP");
			var node = NewAssociativeNode(factory, "n", "N");
			var first = NewAssociativeNode(factory, "a", "A");
			var second = NewAssociativeNode(factory, "b", "B");

			grandparent.AddChild(node);
			node.AddChild(first);
			node.AddChild(second);

			node.Cleanup();

			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
			Assert.AreEqual(0, node.ChildCount);
			Assert.IsNull(node.Parent);
			Assert.IsNull(node.Contents);
			Assert.AreEqual("n", node.Key);

			Assert.IsNull(first.Parent);
			Assert.IsNull(second.Parent);

			Assert.AreEqual(0, grandparent.ChildCount);
			Assert.IsTrue(grandparent.IsLeaf);
		}

		[Test]
		public void Associative_Children_BothExplicitImplementationsShareRepository()
		{
			var factory = NewAssociativeFactory();

			var node = NewAssociativeNode(factory, "n", "N");

			IRepository<string, IReadOnlyAssociativeHierarchyNode<string, string>> mutableChildren =
				((IAssociativeHierarchyNode<string, string>)node).Children;

			IReadOnlyRepository<string, IReadOnlyAssociativeHierarchyNode<string, string>>
				readOnlyChildren = AssociativeChildren(node);

			Assert.That(mutableChildren, Is.SameAs(readOnlyChildren));

			var child = NewAssociativeNode(factory, "c", "C");

			node.AddChild(child);

			Assert.IsTrue(readOnlyChildren.Has("c"));
			Assert.That(readOnlyChildren.Get("c"), Is.SameAs(child));
		}

		#endregion

		#region Associative node - factory and subject

		[Test]
		public void AssociativeFactory_Build_WithKey_YieldsKeyedNodeWithRealRepository()
		{
			var factory = NewAssociativeFactory();

			var node = factory.BuildAssociativeHierarchyNode<string, string>("root");

			Assert.AreEqual("root", node.Key);
			Assert.AreEqual(0, node.ChildCount);

			var child = factory.BuildAssociativeHierarchyNode<string, string>("child");

			node.AddChild(child);

			var children = AssociativeChildren(node);

			Assert.IsTrue(children.Has("child"));
			Assert.That(children.Get("child"), Is.SameAs(child));
			Assert.AreEqual(1, children.Count);
		}

		[Test]
		public void AssociativeFactory_BuildWithContents_SetsContents()
		{
			var factory = NewAssociativeFactory();

			var node = factory.BuildAssociativeHierarchyNode<string, string>("k", "value");

			Assert.AreEqual("k", node.Key);
			Assert.AreEqual("value", node.Contents);
			Assert.AreEqual(0, node.ChildCount);
		}

		[Test]
		public void AssociativeHierarchySubject_PropertyRoundTrips()
		{
			var factory = NewAssociativeFactory();

			var node = NewAssociativeNode(factory, "n", "N");

			IAssociativeHierarchySubject<string, string> subject = new AssociativeSubject
			{
				HierarchyNode = node
			};

			Assert.That(subject.HierarchyNode, Is.SameAs(node));
		}

		#endregion

		#region Correction tests - flag-false arms, associative cast sharp edge, boundary cells

		[Test]
		public void Associative_AddChild_SetAsChildsParentFalse_DoesNotSetParent()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");
			var child = NewAssociativeNode(factory, "child", "C");

			parent.AddChild(child, false);

			Assert.AreEqual(1, parent.ChildCount);
			Assert.IsNull(child.Parent);
			Assert.IsTrue(child.IsRoot);
			Assert.IsTrue(AssociativeChildren(parent).Has("child"));
		}

		[Test]
		public void Associative_RemoveParent_RemoveFromParentsChildrenFalse_KeepsParentsChild()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "p", "P");
			var node = NewAssociativeNode(factory, "n", "N");

			parent.AddChild(node);
			node.RemoveParent(false);

			Assert.IsTrue(node.IsRoot);
			Assert.AreEqual(1, parent.ChildCount);
			Assert.IsTrue(AssociativeChildren(parent).Has("n"));
		}

		[Test]
		public void Associative_RemoveAllChildren_RemoveFromChildrensParentFalse_KeepsChildrenParents()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "parent", "P");
			var first = NewAssociativeNode(factory, "a", "A");
			var second = NewAssociativeNode(factory, "b", "B");

			parent.AddChild(first);
			parent.AddChild(second);

			parent.RemoveAllChildren(false);

			Assert.AreEqual(0, parent.ChildCount);
			Assert.That(first.Parent, Is.SameAs(parent));
			Assert.That(second.Parent, Is.SameAs(parent));
		}

		[Test]
		public void Associative_AddChild_ForeignImplementation_ThrowsInvalidCast_AfterAddingChild()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");

			IReadOnlyAssociativeHierarchyNode<string, string> foreign =
				new ForeignAssociativeNode("foreign");

			Assert.Throws<InvalidCastException>(() => parent.AddChild(foreign));

			Assert.AreEqual(1, parent.ChildCount);
			Assert.IsTrue(AssociativeChildren(parent).Has("foreign"));
		}

		[Test]
		public void Associative_SetParent_ForeignNewParent_ThrowsInvalidCast_AfterSettingParent()
		{
			var factory = NewAssociativeFactory();

			var node = NewAssociativeNode(factory, "n", "N");

			IReadOnlyAssociativeHierarchyNode<string, string> foreign =
				new ForeignAssociativeNode("foreign");

			Assert.Throws<InvalidCastException>(() => node.SetParent(foreign));

			Assert.That(node.Parent, Is.SameAs(foreign));
		}

		[Test]
		public void Associative_SetParent_ForeignExistingParent_ThrowsInvalidCast_DetachesFromRealParent()
		{
			var factory = NewAssociativeFactory();

			var realParent = NewAssociativeNode(factory, "real", "R");
			var node = NewAssociativeNode(factory, "n", "N");

			realParent.AddChild(node);

			IReadOnlyAssociativeHierarchyNode<string, string> foreign =
				new ForeignAssociativeNode("foreign");

			Assert.Throws<InvalidCastException>(() => node.SetParent(foreign));

			Assert.AreEqual(0, realParent.ChildCount);
			Assert.That(node.Parent, Is.SameAs(foreign));
		}

		[Test]
		public void Associative_RemoveChild_ForeignStoredValue_ThrowsInvalidCast_KeepsKey()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");

			IReadOnlyAssociativeHierarchyNode<string, string> foreign =
				new ForeignAssociativeNode("foreign");

			IRepository<string, IReadOnlyAssociativeHierarchyNode<string, string>> children =
				((IAssociativeHierarchyNode<string, string>)parent).Children;

			children.Add("foreign", foreign);

			Assert.Throws<InvalidCastException>(() => parent.RemoveChild("foreign"));

			Assert.IsTrue(children.Has("foreign"));
			Assert.AreEqual(1, parent.ChildCount);
		}

		[Test]
		public void Associative_RemoveAllChildren_ForeignImplementation_Throws_KeepsAllChildren()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");

			IReadOnlyAssociativeHierarchyNode<string, string> foreign =
				new ForeignAssociativeNode("foreign");

			IRepository<string, IReadOnlyAssociativeHierarchyNode<string, string>> children =
				((IAssociativeHierarchyNode<string, string>)parent).Children;

			children.Add("foreign", foreign);

			Assert.Throws<InvalidCastException>(() => parent.RemoveAllChildren());

			Assert.AreEqual(1, parent.ChildCount);
			Assert.IsTrue(children.Has("foreign"));
		}

		[Test]
		public void Associative_AddChild_Null_ThrowsNullReference()
		{
			var factory = NewAssociativeFactory();

			var parent = NewAssociativeNode(factory, "root", "R");

			Assert.Throws<NullReferenceException>(() => parent.AddChild(null));

			Assert.AreEqual(0, parent.ChildCount);
		}

		[Test]
		public void RemoveChild_ForeignImplementation_ThrowsInvalidCast_KeepsChild()
		{
			var parent = NewNode("P");

			IReadOnlyHierarchyNode<string> foreign = new ForeignNode();

			Assert.Throws<InvalidCastException>(() => parent.AddChild(foreign));

			Assert.Throws<InvalidCastException>(() => parent.RemoveChild(foreign));

			Assert.AreEqual(1, parent.ChildCount);
			CollectionAssert.Contains(parent.Children, foreign);
		}

		[Test]
		public void RemoveAllChildren_ForeignImplementation_Throws_KeepsAllChildren()
		{
			var parent = NewNode("P");

			IReadOnlyHierarchyNode<string> foreign = new ForeignNode();

			Assert.Throws<InvalidCastException>(() => parent.AddChild(foreign));

			Assert.Throws<InvalidCastException>(() => parent.RemoveAllChildren());

			Assert.AreEqual(1, parent.ChildCount);
			CollectionAssert.Contains(parent.Children, foreign);
		}

		[Test]
		public void SetParent_WithExistingParent_AddToParentsChildrenFalse_DetachesOldAndSkipsNew()
		{
			var oldParent = NewNode("old");
			var newParent = NewNode("new");
			var node = NewNode("N");

			oldParent.AddChild(node);
			node.SetParent(newParent, false);

			Assert.AreEqual(0, oldParent.ChildCount);
			Assert.AreEqual(0, newParent.ChildCount);
			Assert.That(node.Parent, Is.SameAs(newParent));
		}

		[Test]
		public void Associative_SetParent_WithExistingParent_AddToParentsChildrenFalse_DetachesOldAndSkipsNew()
		{
			var factory = NewAssociativeFactory();

			var oldParent = NewAssociativeNode(factory, "old", "O");
			var newParent = NewAssociativeNode(factory, "new", "N");
			var node = NewAssociativeNode(factory, "n", "X");

			oldParent.AddChild(node);
			node.SetParent(newParent, false);

			Assert.AreEqual(0, oldParent.ChildCount);
			Assert.AreEqual(0, newParent.ChildCount);
			Assert.That(node.Parent, Is.SameAs(newParent));
		}

		[Test]
		public void RemoveParent_OnRoot_IsNoOp()
		{
			var node = NewNode("N");

			Assert.DoesNotThrow(() => node.RemoveParent());

			Assert.IsNull(node.Parent);
			Assert.IsTrue(node.IsRoot);
		}

		[Test]
		public void RemoveAllChildren_OnLeaf_IsNoOp()
		{
			var node = NewNode("N");

			Assert.DoesNotThrow(() => node.RemoveAllChildren());

			Assert.AreEqual(0, node.ChildCount);
			Assert.IsTrue(node.IsLeaf);
		}

		[Test]
		public void Cleanup_OnRootLeafNode_ClearsContentsOnly()
		{
			var node = NewNode("N");

			node.Cleanup();

			Assert.IsNull(node.Contents);
			Assert.IsNull(node.Parent);
			Assert.AreEqual(0, node.ChildCount);
			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
		}

		[Test]
		public void Associative_RemoveAllChildren_OnLeaf_IsNoOp()
		{
			var factory = NewAssociativeFactory();

			var node = NewAssociativeNode(factory, "n", "N");

			Assert.DoesNotThrow(() => node.RemoveAllChildren());

			Assert.AreEqual(0, node.ChildCount);
			Assert.IsTrue(node.IsLeaf);
		}

		[Test]
		public void Associative_Cleanup_OnRootLeafNode_ClearsContentsOnly()
		{
			var factory = NewAssociativeFactory();

			var node = NewAssociativeNode(factory, "n", "N");

			node.Cleanup();

			Assert.IsNull(node.Contents);
			Assert.IsNull(node.Parent);
			Assert.AreEqual(0, node.ChildCount);
			Assert.IsTrue(node.IsRoot);
			Assert.IsTrue(node.IsLeaf);
			Assert.AreEqual("n", node.Key);
		}

		#endregion

		private sealed class PlainSubject
			: IHierarchySubject<string>
		{
			public IHierarchyNode<string> HierarchyNode { get; set; }
		}

		private sealed class AssociativeSubject
			: IAssociativeHierarchySubject<string, string>
		{
			public IAssociativeHierarchyNode<string, string> HierarchyNode { get; set; }
		}

		private sealed class ForeignNode
			: IReadOnlyHierarchyNode<string>
		{
			public string Contents => "foreign";

			public bool IsRoot => true;

			public bool IsLeaf => true;

			public IReadOnlyHierarchyNode<string> Parent => null;

			public int ChildCount => 0;

			public IEnumerable<IReadOnlyHierarchyNode<string>> Children
				=> new IReadOnlyHierarchyNode<string>[0];
		}

		private sealed class ForeignAssociativeNode
			: IReadOnlyAssociativeHierarchyNode<string, string>
		{
			private readonly string key;

			public ForeignAssociativeNode(string key)
			{
				this.key = key;
			}

			public string Key => key;

			public string Contents => "foreign";

			public bool IsRoot => true;

			public bool IsLeaf => true;

			public IReadOnlyAssociativeHierarchyNode<string, string> Parent => null;

			public IReadOnlyRepository<string, IReadOnlyAssociativeHierarchyNode<string, string>> Children
				=> null;
		}
	}
}
