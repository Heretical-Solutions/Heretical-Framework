using System;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Blackboard;

namespace HereticalSolutions.Blackboard.Tests
{
	[TestFixture]
	public class BlackboardScopeTests
	{
		private static readonly BlackboardKey<int> Health
			= new BlackboardKey<int>("health");

		private static readonly BlackboardKey<string> Name
			= new BlackboardKey<string>("name");

		[Test]
		public void Child_FallsThroughToParent()
		{
			var parent = new Blackboard();

			parent.Set(Health, 100);

			var child = parent.CreateChild();

			Assert.IsTrue(child.Has(Health));
			Assert.AreEqual(100, child.Get(Health));

			Assert.IsTrue(child.TryGet(Health, out int value));
			Assert.AreEqual(100, value);
		}

		[Test]
		public void ChildWrite_StaysLocal()
		{
			var parent = new Blackboard();

			parent.Set(Health, 100);

			var child = parent.CreateChild();

			child.Set(Health, 50);

			Assert.AreEqual(50, child.Get(Health));
			Assert.AreEqual(100, parent.Get(Health));
		}

		[Test]
		public void RemoveLocal_ReexposesParent()
		{
			var parent = new Blackboard();

			parent.Set(Health, 100);

			var child = parent.CreateChild();

			child.Set(Health, 50);

			child.Remove(Health);

			Assert.AreEqual(100, child.Get(Health));
		}

		[Test]
		public void Keys_UnionsLocalAndParent()
		{
			var parent = new Blackboard();

			parent.Set(Health, 100);

			var child = parent.CreateChild();

			child.Set(Name, "hero");

			var keys = child.Keys.ToList();

			Assert.AreEqual(2, keys.Count);
			Assert.IsTrue(keys.Any(k => k.Name == "health"));
			Assert.IsTrue(keys.Any(k => k.Name == "name"));
		}

		[Test]
		public void Clear_KeepsParentEntries()
		{
			var parent = new Blackboard();

			parent.Set(Health, 100);

			var child = parent.CreateChild();

			child.Set(Name, "hero");

			child.Clear();

			Assert.IsTrue(child.Has(Health));
			Assert.AreEqual(100, child.Get(Health));
			Assert.IsFalse(parent.Has(Name));
		}

		[Test]
		public void GrandChild_ResolvesThroughChain()
		{
			var root = new Blackboard();

			root.Set(Health, 100);

			var mid = root.CreateChild();

			var leaf = mid.CreateChild();

			Assert.AreEqual(100, leaf.Get(Health));

			mid.Set(Health, 75);

			Assert.AreEqual(75, leaf.Get(Health));
			Assert.AreEqual(100, root.Get(Health));
		}
	}
}
